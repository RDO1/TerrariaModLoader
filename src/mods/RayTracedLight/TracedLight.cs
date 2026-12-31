// Traced light: makes the picture of the light, on the graphics card.
//
// The light is worked out for a grid of points, 4 pixels of the world apart at 270p.
// Rays.hlsl explains how, and has a program for each step of a round:
//   1. Bounce:  the light of each tile, plus the light that bounces off it
//   2. Sun:     how much of the sun gets to each point
//   3. Rays:    once for each level, starting with the farthest
//   4. Average: brings all of it together in the finished picture
//
// With RelightEvery = 2 or 4 in FpsUnlocker.cfg, each frame does an equal part of the rays, and the old
// picture is used until the new one is finished.

using System;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Terraria;
using TerrariaModLoader;

namespace RayTracedLight
{
    static class TracedLight
    {
        static int resolution; // the setting that these are for
        static int finer; // for each point, how many pixels of the sun, across and down
        static float spacing; // between two points, in tiles
        static float shortest; // rays, in tiles. Longer ones would miss torches far away
        static float margin; // how many tiles the points go on outside the screen, at least as far as they jump

        static RenderTarget2D[] levels = new RenderTarget2D[0];
        static RenderTarget2D tiles, sun;
        static RenderTarget2D light, sunlight; // the finished pictures. The second one is only the sun, and finer
        static Vector2 lightStart, lightSize; // the place of its first point, in tiles, and how many points it has now
        static bool finished;                 // whether there is anything in it

        // What the game knows about each tile, as pictures.
        static Texture2D glow, bounce, least, leastInFront, day, shade;
        static Rectangle area, leastArea, shadeArea; // the tiles in the first two, the next three, and the last
        static int tileVersion, shadeVersion;
        static readonly TileMap<HalfVector4> glowNow = new TileMap<HalfVector4>();

        // This round.
        static Vector2 start, view, largest; // in tiles: the place of the first point, what is on the screen, and that at normal zoom
        static Vector2 sunPlace;
        static bool sunny; // whether the sun gets anywhere

        // With RelightEvery at 2 or 4, each frame does one part of a round. The first one goes from borders[0]
        // to borders[1], and so on.
        static int part, parts;
        static float[] borders = new float[0], took = new float[0]; // took: how long the graphics card worked on each part

        // Without this, the world has to be drawn with the light of the normal game.
        public static bool Ready
        {
            get { return EvenLight.InUse && !EvenLight.Screenshot && finished; }
        }

        // The game has moved the camera, and is about to draw the world.
        [HarmonyPatch(typeof(Main), "RenderToTargets")]
        static class EveryFrame
        {
            // Harmony calls this when it loads the mod.
            static bool Prepare()
            {
                ExactLights.Start();
                return true;
            }

            static void Postfix()
            {
                if (!EvenLight.InUse)
                {
                    finished = false;
                    return;
                }
                Timing.Start();
                Sunlight.Update();
                MovingLights.Collect();
                if (!Main.mapFullscreen) Update();
                Timing.Stop();
            }
        }

        static void Update()
        {
            Vector2 atNormalZoom = new Vector2(Main.screenWidth, Main.screenHeight) / Main.ForcedMinimumZoom / 16f;
            if (atNormalZoom != largest || resolution != Config.Resolution || light.IsContentLost) MakePictures(atNormalZoom);
            if (tileVersion != TileLights.Version)
            {
                tileVersion = TileLights.Version;
                leastArea = TileLights.Least.Area;
                Upload(ref bounce, TileLights.Bounce, SurfaceFormat.Color);
                Upload(ref least, TileLights.Least, SurfaceFormat.HalfVector4);
                Upload(ref leastInFront, TileLights.LeastInFront, SurfaceFormat.HalfVector4);
                Upload(ref day, TileLights.Day, SurfaceFormat.HalfVector4);
            }

            // After a teleport or zooming out, there can be less in the last picture than what is on the screen
            // now. These are how much there is outside of it, at the left and top, and on the other sides.
            Vector2 newView = largest * Main.ForcedMinimumZoom / Main.GameViewMatrix.Zoom, middle = Main.Camera.Center / 16f;
            Vector2 before = middle - newView / 2f - lightStart, after = (lightSize - new Vector2(2f)) * spacing - newView - before;
            bool everything = !finished || Math.Min(before.X, before.Y) < 0f || Math.Min(after.X, after.Y) < 0f;
            if (everything) part = 0;

            if (part == 0)
            {
                parts = everything ? 1 : Config.RelightEvery;
                if (parts > 1) MoveBorders();
                view = newView;
                StartRound(middle - view / 2f - new Vector2(margin));
            }
            if (parts > 1)
            {
                Timing.Part = part;
                FollowRays(borders[part], borders[part + 1]);
            }
            else FollowRays(0f, 1f);
            if (++part >= parts) FinishRound();

            Main.instance.GraphicsDevice.SetRenderTarget(null);
        }

        // Some steps take longer than others, and that depends on where you are. So this looks at how long the parts
        // took, and moves the borders between them a little, until all of them take equally long.
        static void MoveBorders()
        {
            if (borders.Length != parts + 1)
            {
                borders = Enumerable.Range(0, parts + 1).Select(i => i / (float)parts).ToArray();
                took = new float[parts];
            }
            if (took.Min() == 0f) return; // not all of them are known yet
            float all = took.Sum(), before = 0f;
            for (int i = 1; i < parts; i++)
            {
                before += took[i - 1] / all; // how much of the time went by before this border
                borders[i] = MathHelper.Clamp(borders[i] + (i / (float)parts - before) * 0.1f, borders[i - 1], 1f);
            }
        }

        // Timing.cs knows this 3 frames later.
        public static void Took(int part, float time)
        {
            if (part >= 0 && part < took.Length && time > 0f) took[part] = time;
        }

        static void StartRound(Vector2 corner)
        {
            // Points that move along with the camera would flicker, so they stay in place,
            // and the grid jumps along by one step of the farthest level at a time.
            float jump = spacing * (1 << (levels.Length - 1));
            start = new Vector2((float)Math.Floor(corner.X / jump), (float)Math.Floor(corner.Y / jump)) * jump;

            sunPlace = Sunlight.Place;
            if (shadeVersion != Shade.Version)
            {
                shadeVersion = Shade.Version;
                shadeArea = Shade.Result.Area;
                Upload(ref shade, Shade.Result, SurfaceFormat.HalfVector4);
            }
            sunny = Sunlight.Strength > 0f && shade != null;

            area = TileLights.Glow.Area;
            glowNow.Cover(area);
            Array.Copy(TileLights.Glow.Values, glowNow.Values, glowNow.Values.Length);
            MovingLights.AddTo(glowNow);
            Upload(ref glow, glowNow, SurfaceFormat.HalfVector4);
            if (tiles == null || tiles.Bounds != glow.Bounds) Replace(ref tiles, glow.Bounds.Size());

            Effect shader = Program("Bounce");
            Vector2 first = area.TopLeft(), last = first + tiles.Bounds.Size();
            shader.Parameters["LightStart"].SetValue(PlaceInLight(first));
            shader.Parameters["LightEnd"].SetValue(PlaceInLight(last));
            shader.Parameters["LightUsed"].SetValue(lightSize / light.Bounds.Size());
            shader.Parameters["DayStart"].SetValue(PlaceInLeast(first));
            shader.Parameters["DayEnd"].SetValue(PlaceInLeast(last));
            shader.Parameters["HidesTorches"].SetValue(Sunlight.HidesTorches);
            Shaders.Run(shader, tiles, tiles.Bounds, glow, bounce, light, day);
        }

        // Does the part of this round between from and to, both 0 to 1: first the sun, then all levels from the farthest on.
        static void FollowRays(float from, float to)
        {
            int steps = levels.Length + (sunny ? 1 : 0);
            for (int i = 0; i < steps; i++)
            {
                int level = steps - 1 - i;
                bool isSun = level == levels.Length;
                Vector2 size = isSun ? Points(0) : Points(level) * (2 << level); // of its picture
                int top = (int)(MathHelper.Clamp(from * steps - i, 0f, 1f) * size.Y + 0.5f);
                int bottom = (int)(MathHelper.Clamp(to * steps - i, 0f, 1f) * size.Y + 0.5f);
                if (bottom <= top) continue;
                var pixels = new Rectangle(0, top, (int)size.X, bottom - top);
                if (isSun) FollowSun(pixels);
                else FollowRays(level, pixels);
            }
        }

        static void FollowSun(Rectangle pixels)
        {
            Effect shader = Program("Sun", shade, shadeArea, pixels, spacing);
            shader.Parameters["SunPlace"].SetValue(sunPlace - shadeArea.TopLeft());
            Shaders.Run(shader, sun, pixels, shade, shade);
        }

        static void FollowRays(int level, Rectangle pixels)
        {
            bool farthest = level == levels.Length - 1;
            Texture2D above = farthest ? null : levels[level + 1];
            float longer = 1 << (2 * level); // 4 times as long with each level

            Effect shader = Program("Rays", tiles, area, pixels, spacing * (1 << level));
            shader.Parameters["Points"].SetValue(Points(level));
            shader.Parameters["AbovePoints"].SetValue(Points(level + 1));
            shader.Parameters["AboveSize"].SetValue(farthest ? Vector2.One : above.Bounds.Size());
            shader.Parameters["Side"].SetValue((float)(2 << level));
            shader.Parameters["RayStart"].SetValue(shortest * (longer - 1f) / 3f);
            shader.Parameters["RayEnd"].SetValue(shortest * (longer * 4f - 1f) / 3f);
            shader.Parameters["Farthest"].SetValue(farthest ? 1f : 0f);
            shader.Parameters["Lengths"].SetValue(0.5f / shortest); // about as many as there are rays that hit a torch at the end of a level
            Shaders.Run(shader, levels[level], pixels, tiles, above);
        }

        static void FinishRound()
        {
            part = 0;
            lightStart = start;
            lightSize = Points(0);
            finished = true;
            Effect shader = Program("Average");
            shader.Parameters["TilesSize"].SetValue(levels[0].Bounds.Size());
            shader.Parameters["AboveSize"].SetValue(sun.Bounds.Size());
            shader.Parameters["Points"].SetValue(lightSize);
            var pixels = new Rectangle(0, 0, (int)lightSize.X, (int)lightSize.Y);
            Shaders.Run(shader, light, pixels, levels[0], sun);
            if (!sunny) return;

            pixels = new Rectangle(0, 0, pixels.Width * finer, pixels.Height * finer);
            shader = Program("Edges", shade, shadeArea, pixels, spacing);
            shader.Parameters["CoarseSize"].SetValue(sun.Bounds.Size());
            shader.Parameters["Finer"].SetValue((float)finer);
            Shaders.Run(shader, sunlight, pixels, shade, shade, sun);
        }

        // One of the programs in Rays.hlsl.
        static Effect Program(string name)
        {
            Shaders.Rays.CurrentTechnique = Shaders.Rays.Techniques[name];
            return Shaders.Rays;
        }

        // The same for one that goes from tile to tile. known: the tiles that are in the picture.
        static Effect Program(string name, Texture2D picture, Rectangle known, Rectangle pixels, float distance)
        {
            Effect shader = Program(name);
            shader.Parameters["TilesSize"].SetValue(picture.Bounds.Size());
            shader.Parameters["KnownSize"].SetValue(known.Size());
            shader.Parameters["PartStart"].SetValue(pixels.TopLeft());
            shader.Parameters["PartSize"].SetValue(pixels.Size());
            shader.Parameters["GridStart"].SetValue(start - known.TopLeft());
            shader.Parameters["Spacing"].SetValue(distance); // between two points, in tiles
            return shader;
        }

        // How many points a level has, across and down.
        static Vector2 Points(int level)
        {
            Vector2 points = (view + new Vector2(margin * 2f)) / (spacing * (1 << level));
            return new Vector2((float)Math.Ceiling(points.X - 0.001f) + 2f, (float)Math.Ceiling(points.Y - 0.001f) + 2f);
        }

        // Makes them large enough for normal zoom. Zoomed in, only a part of them is used, which is faster.
        static void MakePictures(Vector2 atNormalZoom)
        {
            view = largest = atNormalZoom;
            if (resolution != Config.Resolution)
            {
                resolution = Config.Resolution;
                finer = (int)Math.Round(1080f / resolution);
                spacing = finer / 16f;
                shortest = Math.Min(spacing, 0.5f);
                margin = Math.Max(8f, spacing * 16f);
                foreach (RenderTarget2D level in levels) level.Dispose();
                // With more points, the shortest rays are shorter, so it takes one more level to get as far.
                levels = new RenderTarget2D[resolution <= 270 ? 5 : 6];
            }
            for (int level = 0; level < levels.Length; level++) Replace(ref levels[level], Points(level) * (2 << level));
            Replace(ref sun, Points(0), SurfaceFormat.HalfSingle);
            Replace(ref light, Points(0));
            Replace(ref sunlight, Points(0) * finer, SurfaceFormat.HalfSingle);
            Main.instance.GraphicsDevice.SetRenderTarget(light);
            Main.instance.GraphicsDevice.Clear(Color.Black);
            finished = false; // so all of it is redone
        }

        // The numbers in these pictures can be higher than 1, so they need a format with more room than usual.
        static void Replace(ref RenderTarget2D picture, Vector2 size, SurfaceFormat format = SurfaceFormat.HalfVector4)
        {
            if (picture != null) picture.Dispose();
            picture = new RenderTarget2D(Main.instance.GraphicsDevice, (int)size.X, (int)size.Y, false, format,
                DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }

        static void Upload<T>(ref Texture2D picture, TileMap<T> map, SurfaceFormat format) where T : struct
        {
            Rectangle used = new Rectangle(0, 0, map.Area.Width, map.Area.Height);
            if (picture == null || picture.Width < used.Width || picture.Height < used.Height)
            {
                if (picture != null) picture.Dispose();
                picture = new Texture2D(Main.instance.GraphicsDevice, used.Width + 4, used.Height + 4, false, format);
            }
            picture.SetData(0, used, map.Values, 0, map.Values.Length);
        }

        // Where a place in the world, in tiles, is in the picture of the light. 0 is its left or top side, 1 the other side.
        static Vector2 PlaceInLight(Vector2 place)
        {
            return ((place - lightStart) / spacing + Vector2.One) / light.Bounds.Size();
        }

        // The same in the pictures of the least light and the daylight.
        static Vector2 PlaceInLeast(Vector2 place)
        {
            return (place - leastArea.TopLeft()) / least.Bounds.Size();
        }

        // Draws the walls and blocks on top of what is behind them, with the light on them.
        public static void Relight(RenderTarget2D target, Texture2D world, Texture2D behind)
        {
            Timing.Start();
            // The places in the world of two corners of the screen.
            Matrix toWorld = Matrix.Invert(Main.Transform);
            Vector2 topLeft = Vector2.Transform(Vector2.Zero, toWorld) + Main.screenPosition;
            Vector2 bottomRight = Vector2.Transform(new Vector2(target.Width, target.Height), toWorld) + Main.screenPosition;
            Effect shader = LightFor(topLeft, bottomRight, false);
            Shaders.Run(shader, target, target.Bounds, world, behind, light, least, day, Sunlight.InView, sunlight);
            Timing.Stop();
        }

        // Draws the water, with the light on it, on top of what the game drew before.
        public static void DrawWater(Texture2D water, Vector2 place)
        {
            Timing.Start();
            Vector2 topLeft = place + Main.screenPosition, bottomRight = topLeft + new Vector2(water.Width, water.Height);
            Effect shader = LightFor(topLeft, bottomRight, true);
            var pixels = new Rectangle((int)place.X, (int)place.Y, water.Width, water.Height);
            Shaders.Draw(shader, BlendState.AlphaBlend, Main.Transform, pixels, water, Shaders.Empty, light, leastInFront, day, Sunlight.InView, sunlight);
            Timing.Stop();
        }

        // Sets up Relight.hlsl for a picture with these corners, in pixels of the world.
        static Effect LightFor(Vector2 topLeft, Vector2 bottomRight, bool waterInFront)
        {
            Effect shader = Shaders.Relight;
            shader.Parameters["LightStart"].SetValue(PlaceInLight(topLeft / 16f));
            shader.Parameters["LightEnd"].SetValue(PlaceInLight(bottomRight / 16f));
            shader.Parameters["LeastStart"].SetValue(PlaceInLeast(topLeft / 16f));
            shader.Parameters["LeastEnd"].SetValue(PlaceInLeast(bottomRight / 16f));
            shader.Parameters["Brightness"].SetValue(Config.Brightness / 100f);
            shader.Parameters["Zoom"].SetValue(Main.GameViewMatrix.Zoom.X);
            shader.Parameters["SmoothFading"].SetValue((float)Config.SmoothFading);
            Sunlight.SetUp(shader, topLeft, bottomRight, waterInFront);
            return shader;
        }
    }
}
