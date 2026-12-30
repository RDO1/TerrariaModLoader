// To let the water settle, the game goes through the whole world up to 13 times in a row, twice per world.
// Only a few of its 20 million places have water in them.
//
// This first looks where the water is, with all cores of the processor, and then sends the game's own
// loops from one of these places straight to the next. They still go through them in the same order.

using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Threading.Tasks;
using HarmonyLib;
using Terraria;

namespace FastWorldGen
{
    static class Water
    {
        public static bool IsSolid(Tile tile) { return tile.nactive() && Main.tileSolid[tile.type] && !Main.tileSolidTop[tile.type]; }
    }

    // Which places have water, lava, honey or shimmer: one bit for each. The bits of a line are next to
    // each other, 64 in a number. A line is a column of the world or a row.
    class WaterMap
    {
        readonly ulong[] bits;
        readonly int perLine;

        public WaterMap(bool columns)
        {
            int width = Main.maxTilesX, height = Main.maxTilesY;
            perLine = ((columns ? height : width) + 63) / 64;
            bits = new ulong[perLine * (columns ? width : height)];

            // Each part is 64 columns wide, so two cores never change the same number.
            Parallel.For(0, (width + 63) / 64, part =>
            {
                for (int x = part * 64; x < part * 64 + 64 && x < width; x++)
                    for (int y = 0; y < height; y++)
                    {
                        Tile tile = Main.tile[x, y];
                        if (!columns)
                        {
                            if (tile.liquid > 0) Add(y, x);
                            continue;
                        }

                        // For WaterCheck. It does this for every place in the world, but does nothing
                        // else in the middle of a lake.
                        if (tile.checkingLiquid()) tile.checkingLiquid(false);
                        if (tile.liquid > 0 && !IsCalm(tile, x, y)) Add(x, y);
                    }
            });
        }

        // Full of water, with nothing in it, and only the same water or solid blocks around it.
        static bool IsCalm(Tile tile, int x, int y)
        {
            if (tile.liquid < 255 || tile.active() || x < 1 || y < 1 || x > Main.maxTilesX - 2 || y > Main.maxTilesY - 2) return false;
            int kind = tile.liquidType();
            Tile above = Main.tile[x, y - 1];
            return IsCalmNextTo(Main.tile[x, y + 1], kind) && IsCalmNextTo(Main.tile[x - 1, y], kind) && IsCalmNextTo(Main.tile[x + 1, y], kind)
                && (above.liquid == 0 || above.liquidType() == kind);
        }

        static bool IsCalmNextTo(Tile tile, int kind)
        {
            return tile.liquid == 255 && tile.liquidType() == kind || tile.liquid == 0 && Water.IsSolid(tile);
        }

        public void Add(int line, int place)
        {
            bits[line * perLine + place / 64] |= 1UL << place % 64;
        }

        public bool Has(int line, int place)
        {
            return (bits[line * perLine + place / 64] >> place % 64 & 1) != 0;
        }

        // The next place with water from here on, or the end of the line. Skips 64 empty places at once.
        public int Up(int line, int place, int end)
        {
            while (place < end && !Has(line, place)) place = bits[line * perLine + place / 64] == 0 ? (place / 64 + 1) * 64 : place + 1;
            return place;
        }

        public int Down(int line, int place)
        {
            while (place > 0 && !Has(line, place)) place = bits[line * perLine + place / 64] == 0 ? place / 64 * 64 - 1 : place - 1;
            return place;
        }
    }

    // Goes through all columns from left to right, and through each one from the bottom up.
    [HarmonyPatch(typeof(WorldGen), "WaterCheck")]
    static class WaterCheck
    {
        static WaterMap water;

        static void Prefix()
        {
            Liquid.tilesIgnoreWater(true); // the game does this next: water goes through boulders
            water = new WaterMap(true);
        }

        static void Postfix() { water = null; }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            // The two places that set y: "y = maxTilesY - 2" and "y--". The first variable is x.
            List<CodeInstruction> lines = code.ToList();
            for (int i = lines.Count - 1; i > 0; i--)
                if (lines[i].IsStloc() && lines[i - 1].opcode == OpCodes.Sub)
                    lines.InsertRange(i, new[] { new CodeInstruction(OpCodes.Ldloc_0), CodeInstruction.Call(typeof(WaterCheck), "Next") });
            return lines;
        }

        static int Next(int y, int x) { return water.Down(x, y); }
    }

    // Goes through all rows from the bottom up, and through each one from left to right.
    [HarmonyPatch]
    static class QuickWater
    {
        static WaterMap water;
        static bool wholeWorld;

        [HarmonyPatch(typeof(Liquid), "QuickWater"), HarmonyPrefix]
        static void Start(int minY, int maxY)
        {
            water = null;
            wholeWorld = minY == -1 && maxY == -1;
        }

        [HarmonyPatch(typeof(Liquid), "QuickWater"), HarmonyPostfix]
        static void End() { water = null; }

        [HarmonyPatch(typeof(Liquid), "QuickWater"), HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Skip(IEnumerable<CodeInstruction> code)
        {
            // The two places that set x, the second variable: "x = 4" and "x++". The first variable is y.
            foreach (CodeInstruction line in code)
            {
                if (line.opcode == OpCodes.Stloc_1)
                {
                    yield return new CodeInstruction(OpCodes.Ldloc_0);
                    yield return CodeInstruction.Call(typeof(QuickWater), "Next");
                }
                yield return line;
            }
        }

        static int Next(int x, int y)
        {
            if (!wholeWorld) return x;
            if (water == null) water = new WaterMap(false);
            return water.Up(y, x, Main.maxTilesX);
        }

        // Every bit of water that flowed somewhere else comes through here with its new place.
        [HarmonyPatch(typeof(Liquid), "AttemptToMoveShimmer"), HarmonyPrefix]
        static void Moved(int X, int Y)
        {
            if (water != null) water.Add(Y, X);
        }
    }
}
