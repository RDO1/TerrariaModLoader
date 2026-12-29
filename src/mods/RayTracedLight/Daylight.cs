// Daylight: the light of the sky, almost the same as in the normal game.
//
// The normal game lets daylight sink a few blocks into the ground, and creep into caves.
// Rays stop at the first block, so with those the ground would be dark. This spreads the
// light of the sky once more with the game's own code, but without any torches, so the
// ray-traced light can be added to it. The glow of the underworld works the same way.
//
// One thing is different: how it fades in the ground. The game passes light on from tile to tile,
// only sideways, up and down. So it copies every step of the blocks above it, and it stops when
// just 2% is left, which shows as an edge in the dark. This looks from each block at the open tiles
// along the edge of the ground instead. The closer they are, the more they count. That makes the
// light round, and lets it fade out all the way, at about the same depth.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.Light;

namespace RayTracedLight
{
    static class Daylight
    {
        delegate void SkyLight(TileLightScanner scanner, Tile tile, int x, int y, ref Vector3 light);
        static readonly SkyLight surface = AccessTools.MethodDelegate<SkyLight>(AccessTools.Method(typeof(TileLightScanner), "ApplySurfaceLight"));
        static readonly SkyLight underworld = AccessTools.MethodDelegate<SkyLight>(AccessTools.Method(typeof(TileLightScanner), "ApplyHellLight"));
        public static readonly TileLightScanner Scanner =
            (TileLightScanner)AccessTools.Field(typeof(LightingEngine), "_tileScanner").GetValue(EvenLight.Engine);

        static readonly LightMap map = new LightMap { NonVisiblePadding = 18 }; // as in the game
        static Rectangle area;
        static bool any;

        // First, note for every tile what it gets from the sky, and what light goes through.
        public static void Start(Rectangle newArea, LightMap game)
        {
            area = newArea;
            any = false;
            map.SetSize(area.Width, area.Height);
            map.LightDecayThroughAir = game.LightDecayThroughAir;
            map.LightDecayThroughSolid = game.LightDecayThroughSolid;
            map.LightDecayThroughCrackedBrick = game.LightDecayThroughCrackedBrick;
            // In every tile of water, the game takes away another 1 or 2%, picked at random each time. In
            // light this smooth, that shows as a restless pattern. Honey doesn't have it, so here water
            // counts as honey and honey as water.
            map.LightDecayThroughHoney = game.LightDecayThroughWater * 0.985f;
            map.LightDecayThroughWater = game.LightDecayThroughHoney / 0.985f;
        }

        // Notes one tile, and returns its light. all: the light of the sky and the tile itself together.
        public static Vector3 Find(int x, int y, Vector3 all, LightMaskMode mask)
        {
            Vector3 light = Vector3.Zero;
            int worldX = area.X + x, worldY = area.Y + y;
            if (all != Vector3.Zero && worldY > Main.UnderworldLayer) underworld(Scanner, Main.tile[worldX, worldY], worldX, worldY, ref light);
            else if (all != Vector3.Zero && worldY <= (int)Main.worldSurface)
            {
                surface(Scanner, Main.tile[worldX, worldY], worldX, worldY, ref light);
                // The water of the ocean glows blue. The game picks at random how much, for each tile and each
                // time, which shows as a restless pattern too. So here all of it glows as much as it ever can.
                if (light.Z > 0f && light.X == 0f && light.Y == 0f)
                    light.Z = Math.Max(light.Z, Main.tileColor.B / 255f * 0.175f * 1.13f * Main.liquidAlpha[13] * (1f - Main.shimmerDarken));
            }
            if (light != Vector3.Zero) any = true;
            map[x, y] = light;
            map.SetMaskAt(x, y, mask == LightMaskMode.Water ? LightMaskMode.Honey : mask == LightMaskMode.Honey ? LightMaskMode.Water : mask);
            return light;
        }

        // Then, spread it. The ground gets its own light on top of what the game's code does.
        public static void Spread()
        {
            if (!any) return;
            map.Blur();
            if (edges.Length < area.Height) edges = Enumerable.Range(0, area.Height).Select(y => new List<int>()).ToArray();
            if (sums.Length < area.Width * area.Height) sums = new Vector4[area.Width * area.Height];
            Parallel.For(0, area.Height, FindEdges);
            Parallel.For(0, area.Height, LightGround);
        }

        // The daylight on a tile, after it has spread. x and y start at the corner of the area.
        public static Vector3 On(int x, int y)
        {
            return any ? map[x, y] * Lighting.GlobalBrightness : Vector3.Zero;
        }

        const int Deepest = 9; // how many tiles the light gets into the ground
        static readonly float[] shares = FindShares();
        static List<int>[] edges = new List<int>[0]; // for each row, where the open tiles are that touch the ground
        static Vector4[] sums = new Vector4[0];      // of the light that gets to each tile, and in W how much all of that counts

        // How much an open tile counts. It has a place for each distance up or down, and for each one sideways.
        static float[] FindShares()
        {
            return Enumerable.Range(0, (Deepest + 1) * (Deepest + 1)).Select(i =>
            {
                int up = i / (Deepest + 1), side = i % (Deepest + 1);
                double far = Math.Sqrt(side * side + up * up);
                return far > Deepest ? 0f : 1.32f * (float)Math.Exp(-0.9 * far);
            }).ToArray();
        }

        static void FindEdges(int y)
        {
            int width = area.Width;
            edges[y].Clear();
            for (int x = 1, i = y * width + 1; x < width - 1; x++, i++)
            {
                if (TileLights.IsSolid(i)) continue;
                if (TileLights.IsSolid(i - 1) || TileLights.IsSolid(i + 1) || y > 0 && TileLights.IsSolid(i - width)
                    || y < area.Height - 1 && TileLights.IsSolid(i + width)) edges[y].Add(x);
            }
        }

        // Lights the solid blocks in one row.
        static void LightGround(int y)
        {
            int width = area.Width, start = y * width;
            Array.Clear(sums, start, width);
            for (int row = Math.Max(y - Deepest, 0); row <= Math.Min(y + Deepest, area.Height - 1); row++)
            {
                int up = Math.Abs(y - row) * (Deepest + 1);
                foreach (int edge in edges[row])
                {
                    var found = new Vector4(map[edge, row], 1f);
                    for (int x = Math.Max(edge - Deepest, 0); x <= Math.Min(edge + Deepest, width - 1); x++)
                        sums[start + x] += found * shares[up + Math.Abs(x - edge)];
                }
            }

            for (int x = 0; x < width; x++)
            {
                if (!TileLights.IsSolid(start + x)) continue;
                Vector4 sum = sums[start + x];
                // The average of what it sees. That gets close to all of it at the edge, and to 0 deep down.
                float strength = sum.W == 0f ? 0f : (1f - (float)Math.Exp(-sum.W)) / sum.W;
                map[x, y] = new Vector3(sum.X, sum.Y, sum.Z) * strength;
            }
        }
    }
}
