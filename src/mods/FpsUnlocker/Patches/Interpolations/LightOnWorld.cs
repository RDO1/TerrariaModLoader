// Light on the world: puts the moving light of LightUnlocked.cs on the walls and blocks, on every frame.
//
// The game keeps finished pictures of the walls, the blocks, the water and the cave background, with
// the light drawn into them. This remembers which light that was. When the game shows such a picture,
// the graphics card (LightOnWorld.hlsl) makes each pixel as much brighter or darker as the light
// has changed since then. Where it hasn't changed, everything stays exactly the way the game drew it.
//
// The graphics card gets the light as small pictures, with one pixel for each corner of a tile.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics;
using TerrariaModLoader;

namespace FpsUnlocker
{
    static class LightOnWorld
    {
        class LightPicture
        {
            public Texture2D Texture;
            public Rectangle Area; // the tiles it covers
        }

        // One of the game's pictures, and the light that is in it.
        class Drawn
        {
            public Texture2D Picture;
            public Vector2 Place; // in tiles
            public int Kind;      // 2 for blocks, 1 for walls, 0 for the rest
            public LightPicture Light;
            public int Row;       // where its part of the changes starts
        }

        const int Size = 512; // tiles, the same number as in LightOnWorld.hlsl

        static readonly List<LightPicture> pictures = new List<LightPicture>();
        static readonly List<Drawn> drawn = new List<Drawn>();
        static LightPicture last, now; // of the last tick and of this one
        static ulong[] pixels = new ulong[0];
        static RenderTarget2D changes;
        static bool ready;
        static Effect shader;

        static GraphicsDevice Card { get { return Main.instance.GraphicsDevice; } }

        // The light moves on from the last one it got to.
        public static void NextTick()
        {
            last = now;
        }

        // ---- Making a picture of the light ----

        // Like the game, this lights each tile by its four corners, where the light is the middle
        // of the 4 tiles around it. So each pixel is the top left corner of a tile.
        public static void Take(Rectangle tiles, Vector3[] light)
        {
            int width = tiles.Width, height = tiles.Height;
            if (pixels.Length < width * height) pixels = new ulong[width * height];
            float brightness = Lighting.GlobalBrightness * 65535f / 4f;
            Parallel.For(0, width, x =>
            {
                int here = x * height, left = x > 0 ? here - height : here;
                Vector3 above = light[here] + light[left];
                for (int y = 0; y < height; y++)
                {
                    Vector3 row = light[here + y] + light[left + y], corner = (above + row) * brightness;
                    pixels[here + y] = Bits(corner.X) | Bits(corner.Y) << 16 | Bits(corner.Z) << 32;
                    above = row;
                }
            });

            if (shader == null) shader = new Effect(Card, Loader.Embedded("LightOnWorld.fxb"));
            // Take one that isn't used anymore.
            LightPicture free = pictures.Find(p => p != last && p != now && !drawn.Exists(d => d.Light == p));
            if (free == null)
            {
                free = new LightPicture { Texture = new Texture2D(Card, Size, Size, false, SurfaceFormat.Rgba64) };
                pictures.Add(free);
            }
            free.Area = tiles;
            free.Texture.SetData(0, new Rectangle(0, 0, height, width), pixels, 0, width * height);
            now = free;
            // After a teleport, there is nothing to glide from.
            if (last == null || Vector2.Distance(last.Area.TopLeft(), tiles.TopLeft()) > 20f) last = now;
        }

        // 16 bits for each color. Above 1, the game doesn't draw anything brighter.
        static ulong Bits(float light)
        {
            return light < 65535f ? (ulong)(uint)light : 65535;
        }

        // ---- Putting it on the world ----

        // The game has redrawn one of its pictures.
        [HarmonyPatch(typeof(WorldSceneLayerTarget), "UpdateContent")]
        static class Remember
        {
            static void Postfix(WorldSceneLayerTarget __instance, Action render)
            {
                Drawn picture = drawn.Find(d => d.Picture == __instance.Texture);
                if (picture == null)
                {
                    drawn.RemoveAll(d => d.Picture.IsDisposed); // from before the window changed its size
                    drawn.Add(picture = new Drawn { Picture = __instance.Texture });
                }
                string name = render.Method.Name;
                picture.Kind = name.StartsWith("RenderTiles") ? 2 : name == "RenderWallsAndBlacks" ? 1 : 0;
                picture.Place = __instance.Position / 16f;
                picture.Light = LightUnlocked.On ? now : null;
            }
        }

        // When the game has redrawn what it wants to, this finds out how much the light in each picture has to
        // change on this frame. They all go below each other in one small picture, so that
        // the big ones have little left to do.
        [HarmonyPatch(typeof(Main), "RenderToTargets")]
        static class FindChanges
        {
            [HarmonyPriority(Priority.Last)]
            static void Postfix()
            {
                ready = LightUnlocked.On && LightUnlocked.Lit && drawn.Count > 0;
                if (!ready) return;
                if (!OwnFound) FindOwn(now.Area);

                int width = drawn[0].Picture.Width / 16 + 2, height = drawn[0].Picture.Height / 16 + 2; // in tiles
                if (changes == null || changes.Width != width * 2 || changes.Height < height * 2 * drawn.Count)
                {
                    if (changes != null) changes.Dispose();
                    changes = new RenderTarget2D(Card, width * 2, height * 2 * drawn.Count, false, SurfaceFormat.HalfVector4, DepthFormat.None);
                }
                Card.SetRenderTarget(changes);
                shader.CurrentTechnique = shader.Techniques["Change"];
                shader.Parameters["Tiles"].SetValue(new Vector2(width, height));
                shader.Parameters["Progress"].SetValue(FpsManager.TickProgress);
                Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, shader);
                for (int i = 0; i < drawn.Count; i++)
                {
                    Drawn picture = drawn[i];
                    if (picture.Light == null) continue;
                    picture.Row = i * height * 2;
                    Vector2 start = new Vector2((float)Math.Floor(picture.Place.X), (float)Math.Floor(picture.Place.Y));
                    shader.Parameters["OldStart"].SetValue(start - last.Area.TopLeft());
                    shader.Parameters["NewStart"].SetValue(start - now.Area.TopLeft());
                    shader.Parameters["DrawnStart"].SetValue(start - picture.Light.Area.TopLeft());
                    shader.Parameters["Kind"].SetValue((float)picture.Kind);
                    Use(4, last.Texture, SamplerState.PointClamp);
                    Use(5, now.Texture, SamplerState.PointClamp);
                    Use(6, picture.Light.Texture, SamplerState.PointClamp);
                    Main.spriteBatch.Draw(own, new Rectangle(0, picture.Row, width * 2, height * 2), Color.White);
                }
                Main.spriteBatch.End();
                Card.SetRenderTarget(null);
            }
        }

        // The game uses the first 4 itself.
        static void Use(int slot, Texture2D texture, SamplerState sampler)
        {
            Card.Textures[slot] = texture;
            Card.SamplerStates[slot] = sampler;
        }

        // Everywhere the game shows one of those pictures, it asks Draw instead. RayTracedLight changes the
        // same code, and has to find the game's, so this comes last.
        [HarmonyPatch]
        static class Show
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return new[] { "DoDraw", "DoDraw_WallsAndBlacks", "DoDraw_Tiles_Solid", "DoDraw_Tiles_NonSolid" }
                    .Select(name => AccessTools.Method(typeof(Main), name));
            }

            [HarmonyPriority(Priority.Last)]
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                return code.MethodReplacer(
                    AccessTools.Method(typeof(SpriteBatch), "Draw", new[] { typeof(Texture2D), typeof(Vector2), typeof(Color) }),
                    AccessTools.Method(typeof(LightOnWorld), "Draw"));
            }
        }

        static void Draw(SpriteBatch batch, Texture2D texture, Vector2 place, Color color)
        {
            Drawn picture = ready ? drawn.Find(d => d.Picture == texture) : null;
            if (picture == null || picture.Light == null)
            {
                batch.Draw(texture, place, color);
                return;
            }
            batch.End();
            shader.CurrentTechnique = shader.Techniques["Show"];
            shader.Parameters["Tiles"].SetValue(new Vector2(texture.Width, texture.Height) / 16f);
            shader.Parameters["Part"].SetValue(new Vector2(picture.Place.X % 1f, picture.Place.Y % 1f));
            shader.Parameters["Row"].SetValue(new Vector2(0f, picture.Row));
            shader.Parameters["Size"].SetValue(new Vector2(changes.Width, changes.Height));
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, shader, Main.Transform);
            batch.Draw(texture, place, color);
            Use(4, changes, SamplerState.LinearClamp);
            batch.End(); // this is when it is drawn
            Card.Textures[4] = null;
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
        }

        // ---- What lights up by itself ----

        public static bool OwnFound; // since the light of the world has changed
        static Texture2D own;
        static Color[] ownPixels = new Color[0];

        // Some tiles are drawn brighter than the light on them, and moving light changes nothing about
        // that part. For each tile: the least light its block is drawn with, and as the 4th number how much brighter
        // than the light it shines (ore, ice), in percent. 128 more there means that the wall glows.
        static void FindOwn(Rectangle tiles)
        {
            OwnFound = true;
            int count = tiles.Width * tiles.Height;
            if (ownPixels.Length < count) ownPixels = new Color[count];
            Player player = Main.LocalPlayer;
            Parallel.For(0, tiles.Width, x =>
            {
                for (int y = 0; y < tiles.Height; y++) ownPixels[x * tiles.Height + y] = OwnLight(player, tiles.X + x, tiles.Y + y);
            });
            if (own == null) own = new Texture2D(Card, Size, Size);
            own.SetData(0, new Rectangle(0, 0, tiles.Height, tiles.Width), ownPixels, 0, count);
        }

        static Color OwnLight(Player player, int x, int y)
        {
            Tile tile = WorldGen.InWorld(x, y, 1) ? Main.tile[x, y] : null;
            if (tile == null) return Color.Transparent;
            int wall = tile.fullbrightWall() ? 128 : 0;
            if (!tile.active()) return new Color(0, 0, 0, wall);

            Color light = tile.fullbrightBlock() || Main.tileGlowMask[tile.type] != -1 ? Color.White
                : PotionLight.LightUp(Color.Black, PotionLight.Find(player, x, y, tile));
            Vector3 shine = Vector3.One;
            if (Main.tileShine2[tile.type]) Main.shine(ref shine, tile.type);
            float most = MathHelper.Max(shine.X, MathHelper.Max(shine.Y, shine.Z));
            light.A = (byte)(wall + (int)(MathHelper.Clamp(most - 1f, 0f, 1f) * 100f));
            return light;
        }
    }
}
