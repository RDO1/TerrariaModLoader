// Tile lights: what the rays need to know about every tile around the screen.
//
// The game works out its light in steps. First it goes through the tiles, and notes
// how much light each one gives (torches, lava, crystals, the sky) and whether it
// blocks light. Then it spreads that light out from tile to tile.
//
// This takes the notes of the first step, and turns them into numbers for the rays:
// how bright a tile is, how much it dims light passing through, and what color of
// light bounces off it. Daylight.cs keeps the light of the sky apart. From the second
// step it takes the light of the normal game, for the darkest shadows.
//
// The game does one step every few frames. The largest jobs aren't needed before the next
// step, so those run in the background, while the game goes on with the frame.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.Graphics.Light;
using Terraria.ID;
using Terraria.Map;
using Terraria.Utilities;

namespace RayTracedLight
{
    // One value for each tile of an area, row after row.
    class TileMap<T>
    {
        public Rectangle Area;
        public T[] Values = new T[0];

        public void Cover(Rectangle area)
        {
            Area = area;
            if (Values.Length != area.Width * area.Height) Values = new T[area.Width * area.Height];
        }
    }

    static class TileLights
    {
        // How much light is lost in one tile. Light keeps exp(-0.05) = 95% of its
        // strength in a tile of air, and exp(-0.58) = 56% in a solid block, like in the normal game.
        // Light bounces off water, but not off open water without walls, so that rays can cross it
        // in large steps, see Room.cs. Less is lost there instead, which looks the same.
        const float Air = 0.05f, Water = 0.1f, OpenWater = 0.075f, Honey = 0.4f, Plants = 0.22f, Lava = 0.8f, Solid = 0.58f;

        // How much brighter glowing blocks have to be, like mushroom grass, to light up the ground
        // around them as much as in the normal game.
        const float GlowOfBlocks = 4.5f;

        // The same for lava in a large lake.
        const float GlowOfLakes = 2.2f;

        // The brightness of each tile, with the loss from above as the 4th number. Tiles that give no
        // light have a number below 0 in red: the room around them, see Room.cs.
        public static TileMap<HalfVector4> Glow = new TileMap<HalfVector4>();

        // The part of the light that bounces off each tile.
        public static readonly TileMap<Color> Bounce = new TileMap<Color>();

        // The least light a tile gets: what it gives itself, and a part of the normal game's light.
        // The 4th number is the light that the game draws the tile with, see EvenLight.cs.
        public static readonly TileMap<HalfVector4> Least = new TileMap<HalfVector4>();

        // The same for the liquids in front, which are in a picture of their own. Lava and shimmer light up by
        // themselves, so a block next to them shouldn't make them darker. That's why all tiles around them count as
        // lava or shimmer here.
        public static readonly TileMap<HalfVector4> LeastInFront = new TileMap<HalfVector4>();
        static readonly TileMap<Vector4> shining = new TileMap<Vector4>(), shine = new TileMap<Vector4>(); // see FindShine

        // The daylight on each tile. The 4th number is 1 for solid blocks and 0.5 for walls, see Relight.hlsl.
        // It's also 0.5 for slopes, which are half a block and half open.
        public static readonly TileMap<HalfVector4> Day = new TileMap<HalfVector4>();

        public static int Version;  // goes up by one when all of those are new
        public static bool Scanned; // whether the first step has run in this world

        static TileMap<HalfVector4> nextGlow = new TileMap<HalfVector4>(); // the background works on this one
        static readonly TileMap<Vector3> lights = new TileMap<Vector3>();
        static readonly TileMap<float> losses = new TileMap<float>();
        static readonly Crowd crowd = new Crowd();
        static float[] strengths;
        static byte[] kinds = new byte[0]; // for Room.cs
        static bool[] shiny = new bool[0]; // whether there is any lava or shimmer in a tile, for BehindBlocks.cs
        static Task background = Task.FromResult(0); // the job that goes on between two steps

        // The first step of the game: how much light each tile gives.
        [HarmonyPatch(typeof(LightingEngine), "ProcessScan")]
        static class AfterScan
        {
            static void Postfix(LightMap ____workingLightMap, Rectangle ____workingProcessedArea)
            {
                if (EvenLight.Screenshot) return;
                Timing.Start();
                background.Wait();
                Rectangle area = ____workingProcessedArea;
                lights.Cover(area);
                losses.Cover(area);
                Bounce.Cover(area);
                nextGlow.Cover(area);
                shining.Cover(area);
                shine.Cover(area);
                strengths = crowd.Clear(area);
                if (kinds.Length != lights.Values.Length)
                {
                    kinds = new byte[lights.Values.Length];
                    shiny = new bool[lights.Values.Length];
                }
                if (blockColors == null) FindColors();

                Daylight.Start(area, ____workingLightMap);
                ForEachTile(area, (x, y, i) => FindLight(____workingLightMap, x, y, i));
                background = Task.Run(() =>
                {
                    Daylight.Spread();
                    FindGlow(area);
                    FindShine(area);
                    BehindBlocks.Places = FindBlocks(area);
                });
                Scanned = true;
                Timing.Stop(TimeLogger.LightingByPass[2]);
            }
        }

        static void ForEachTile(Rectangle area, Action<int, int, int> work)
        {
            Parallel.For(0, area.Height, y =>
            {
                for (int x = 0; x < area.Width; x++) work(x, y, y * area.Width + x);
            });
        }

        delegate void TileLight(TileLightScanner scanner, Tile tile, int x, int y, ref FastRandom random, ref Vector3 light);
        static readonly TileLight tileLight = AccessTools.MethodDelegate<TileLight>(AccessTools.Method(typeof(TileLightScanner), "ApplyTileLight"));

        // What kind of tile this is, and the light it gives itself.
        static void FindLight(LightMap map, int x, int y, int i)
        {
            lights.Values[i] = Vector3.Zero;
            losses.Values[i] = Air;
            Bounce.Values[i] = Color.Transparent;
            shining.Values[i] = Vector4.Zero;
            shiny[i] = false;
            LightMaskMode mask = map.GetMask(x, y);
            Vector3 light = map[x, y], sky = Daylight.Find(x, y, light, mask);
            int worldX = lights.Area.X + x, worldY = lights.Area.Y + y;
            if (!WorldGen.InWorld(worldX, worldY, 1) || Main.tile[worldX, worldY] == null) return;

            Tile tile = Main.tile[worldX, worldY];
            bool blocksLight = mask == LightMaskMode.Solid || mask == LightMaskMode.CrackedBricks;
            bool solid = blocksLight && Main.tileSolid[tile.type];
            bool lava = tile.lava() && tile.liquid > 60;
            bool openWater = mask == LightMaskMode.Water && tile.wall == 0;
            shiny[i] = tile.liquid > 0 && (tile.lava() || tile.shimmer());
            if (IsShimmer(tile)) shining.Values[i] = Vector4.One; // the game draws it at its full brightness

            losses.Values[i] = solid ? Solid : lava ? Lava : blocksLight ? Plants
                : mask == LightMaskMode.Honey ? Honey : openWater ? OpenWater : mask == LightMaskMode.Water ? Water : Air;
            Bounce.Values[i] = solid ? blockColors[tile.type] : lava || openWater ? Color.Black : tile.liquid > 60 ? Color.DimGray * 0.5f : wallColors[tile.wall];

            // The tile itself only gives light where it's brighter than the sky.
            light = new Vector3(light.X > sky.X ? light.X : 0f, light.Y > sky.Y ? light.Y : 0f, light.Z > sky.Z ? light.Z : 0f);
            if (sky != Vector3.Zero && tile.active() && Main.tileLighted[tile.type])
            {
                // The game only keeps the brightest of the two, so a torch in daylight doesn't show in it.
                Vector3 own = Vector3.Zero;
                FastRandom random = default(FastRandom);
                tileLight(Daylight.Scanner, tile, worldX, worldY, ref random, ref own);
                if (Strength(own) >= Strength(sky)) light = own;
            }
            lights.Values[i] = light;
            strengths[i] = Strength(light);
        }

        // How bright each tile is for the rays, and the room around it.
        static void FindGlow(Rectangle area)
        {
            crowd.Count();
            ForEachTile(area, (x, y, i) =>
            {
                Vector3 light = lights.Values[i];
                float loss = losses.Values[i];
                if (light != Vector3.Zero)
                {
                    var middle = new Vector2(x + 0.5f, y + 0.5f);
                    // Lava is mostly in lakes, which should light up a cave together.
                    float boost = loss == Lava
                        ? Math.Max(50f / Math.Max(crowd.Around(middle, 3.5f) / strengths[i], 2f), GlowOfLakes)
                        : crowd.Boost(middle, strengths[i]);
                    light = Spread(light * boost, loss);
                }
                nextGlow.Values[i] = new HalfVector4(new Vector4(light, loss));
                if (IsInside(x, y, i)) Bounce.Values[i] = Color.Transparent;
                Color bounce = Bounce.Values[i];
                bool dark = light == Vector3.Zero && bounce.R + bounce.G + bounce.B == 0;
                kinds[i] = dark ? (byte)(loss * 100f) : (byte)0;
            });
            byte[] room = Room.Find(kinds, area.Width);
            for (int i = 0; i < room.Length; i++)
                if (room[i] > 1) nextGlow.Values[i] = new HalfVector4(-room[i], 0f, 0f, losses.Values[i]);
        }

        // How bright lava and shimmer are, for LeastInFront: shining is only for their own tiles, shine for those around
        // them too.
        static void FindShine(Rectangle area)
        {
            // Lava is as bright as the rays make it in the middle of a large lake: daylight outshines a part of
            // it, see Rays.hlsl, and strong light gets less, see Relight.hlsl.
            ForEachTile(area, (x, y, i) =>
            {
                if (losses.Values[i] != Lava) return;
                float left = Math.Max(1f - Strength(Daylight.On(x, y)), 0f);
                Vector3 light = lights.Values[i] * GlowOfLakes * left * Config.Brightness / 100f;
                shining.Values[i] = new Vector4(light / (float)Math.Sqrt(1f + Strength(light) * Strength(light)), 0f);
            });
            ForEachTile(area, (x, y, i) =>
            {
                Vector4 brightest = Vector4.Zero;
                for (int nearY = Math.Max(y - 1, 0); nearY <= Math.Min(y + 1, area.Height - 1); nearY++)
                    for (int nearX = Math.Max(x - 1, 0); nearX <= Math.Min(x + 1, area.Width - 1); nearX++)
                    {
                        Vector4 near = shining.Values[nearY * area.Width + nearX];
                        if (near.X > brightest.X) brightest = near;
                    }
                shine.Values[i] = brightest;
            });
        }

        // The blocks next to lava and shimmer, even if there is only a little of it.
        static List<Point> FindBlocks(Rectangle area)
        {
            var blocks = new List<Point>();
            int width = area.Width;
            for (int i = width; i < shiny.Length - width; i++)
            {
                if (!shiny[i] && !shiny[i - 1] && !shiny[i + 1] && !shiny[i - width] && !shiny[i + width]) continue;
                int x = area.X + i % width, y = area.Y + i / width;
                if (!WorldGen.InWorld(x, y, 1) || Main.tile[x, y] == null || !Main.tile[x, y].active()) continue;
                int type = Main.tile[x, y].type;
                // The game draws a few other things together with the blocks too, like open doors.
                if (Main.tileSolid[type] || TileID.Sets.DrawTileInSolidLayer[type] == true) blocks.Add(new Point(x, y));
            }
            return blocks;
        }

        public static float Strength(Vector3 light)
        {
            return Math.Max(light.X, Math.Max(light.Y, light.Z));
        }

        public static bool IsSolid(int i)
        {
            return losses.Values[i] == Solid;
        }

        // Whether a tile has solid blocks all around it. Light only bounces off the outside of the
        // ground. If it did so inside too, it would get much too deep into it.
        static bool IsInside(int x, int y, int i)
        {
            int width = losses.Area.Width;
            return IsSolid(i) && (x == 0 || IsSolid(i - 1)) && (x == width - 1 || IsSolid(i + 1))
                && (y == 0 || IsSolid(i - width)) && (y == losses.Area.Height - 1 || IsSolid(i + width));
        }

        // The rays gather light over the length they travel through a tile. In air they pick
        // up only a small part of it (as much as gets lost there), so make up for that.
        public static Vector3 Spread(Vector3 light, float loss)
        {
            return loss == Lava ? light : loss == Solid ? light * GlowOfBlocks : light / (1f - (float)Math.Exp(-loss));
        }

        static Color[] blockColors, wallColors;

        // The colors of the light that bounces off blocks and walls. The map has a color for
        // each of them, but only a quarter of that is used: light bounces many times, and gets
        // more colorful each time.
        static void FindColors()
        {
            var colors = (Color[])AccessTools.Field(typeof(MapHelper), "colorLookup").GetValue(null);
            blockColors = Array.ConvertAll(MapHelper.tileLookup, i => BounceColor(colors[i], 0.85f));
            wallColors = Array.ConvertAll(MapHelper.wallLookup, i => BounceColor(colors[i], 0.3f));
        }

        // Dark blocks bounce as much light as bright ones, as their own picture is dark already.
        static Color BounceColor(Color onMap, float strength)
        {
            Vector3 color = onMap.ToVector3();
            float most = Math.Max(color.X, Math.Max(color.Y, color.Z));
            if (most == 0f) return Color.Black;
            return new Color(Vector3.Lerp(Vector3.One, color / most, 0.25f) * strength);
        }

        // The second step of the game: its light has spread.
        [HarmonyPatch(typeof(LightingEngine), "ProcessBlur")]
        static class AfterBlur
        {
            static void Postfix(LightMap ____workingLightMap, Rectangle ____workingProcessedArea)
            {
                if (EvenLight.Screenshot || !Scanned) return;
                Timing.Start();
                background.Wait();
                LightMap map = ____workingLightMap;
                Rectangle area = ____workingProcessedArea;
                Utils.Swap(ref Glow, ref nextGlow);
                Least.Cover(area);
                LeastInFront.Cover(area);
                Day.Cover(area);
                EvenLight.FindReach(map, losses);

                Player player = Main.SceneMetrics.PerspectivePlayer;
                float share = Config.MinimumLight / 100f * Lighting.GlobalBrightness;
                ForEachTile(area, (x, y, i) =>
                {
                    Vector3 day = Vector3.Min(Daylight.On(x, y), Vector3.One), own = OwnLight(player, area.X + x, area.Y + y);
                    Vector3 always = Vector3.Max(day, own);
                    float even = MathHelper.Clamp(Strength(always), EvenLight.Lowest, 1f);
                    // The tile that a light comes from is never darker than in the normal game.
                    Vector3 least = Vector3.Max(map[x, y] * share, lights.Values[i] * Lighting.GlobalBrightness);
                    Least.Values[i] = new HalfVector4(new Vector4(Vector3.Min(Vector3.Max(own, least), Vector3.One), even));
                    LeastInFront.Values[i] = shine.Values[i].X == 0f ? Least.Values[i] : new HalfVector4(Vector4.Max(Least.Values[i].ToVector4(), shine.Values[i]));
                    Day.Values[i] = new HalfVector4(new Vector4(day, IsSolid(i) ? 1f : IsWallOrSlope(area.X + x, area.Y + y) ? 0.5f : 0f));
                    if (always != Vector3.Zero || EvenLight.Map[x, y] != Vector3.Zero) EvenLight.Map[x, y] = new Vector3(even / Lighting.GlobalBrightness);
                });
                if (Sunlight.CanShine) background = Task.Run(() => Shade.Find(area));
                EvenLight.Ready = true;
                Version++;
                Timing.Stop(TimeLogger.LightingByPass[3]);
            }
        }

        // Whether a tile shows nothing but the wall at the back, or is a sloped block.
        static bool IsWallOrSlope(int x, int y)
        {
            if (!WorldGen.InWorld(x, y, 1) || Main.tile[x, y] == null) return false;
            Tile tile = Main.tile[x, y];
            return tile.active() ? tile.slope() != 0 && Main.tileSolid[tile.type] && Main.tileBlockLight[tile.type] : tile.wall > 0;
        }

        static readonly Func<Player, int, int, Tile, ushort, bool> isDangerous =
            AccessTools.MethodDelegate<Func<Player, int, int, Tile, ushort, bool>>(AccessTools.Method(typeof(TileDrawing), "IsTileDangerous"));

        // Tiles that light up without giving light: shimmer, glowing paint, and what the Dangersense,
        // Spelunker and Biome Sight Potions show. These have to stay visible in the dark.
        static Vector3 OwnLight(Player player, int x, int y)
        {
            Vector3 light = Vector3.Zero;
            if (!WorldGen.InWorld(x, y, 1) || Main.tile[x, y] == null) return light;

            Tile tile = Main.tile[x, y];
            bool solid = tile.active() && Main.tileSolid[tile.type];
            if (!solid && (IsShimmer(tile) || tile.fullbrightWall())) return Vector3.One;
            if (!tile.active()) return light;
            if (tile.fullbrightBlock()) return Vector3.One;

            Color sight = Color.White;
            if (player.dangerSense && isDangerous(player, x, y, tile, tile.type)) light = new Vector3(1f, 0.2f, 0.2f);
            if (player.findTreasure && Main.IsTileSpelunkable(tile.type, tile.frameX, tile.frameY))
                light = Vector3.Max(light, new Vector3(0.78f, 0.67f, 0f));
            if (player.biomeSight && Main.IsTileBiomeSightable(tile.type, tile.frameX, tile.frameY, ref sight))
                light = Vector3.Max(light, sight.ToVector3());
            return light;
        }

        static bool IsShimmer(Tile tile)
        {
            return tile != null && tile.liquid > 0 && tile.shimmer();
        }
    }
}
