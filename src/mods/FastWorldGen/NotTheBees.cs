// Only for the "not the bees" seed and the Zenith seed, which is made of all special seeds.
//
// Seven times, the game goes through the whole world to turn it into hives and jungle. With the Zenith
// seed, that is only for the top and the bottom of the middle of the world, but the game asks for up to
// seven random numbers for every place before it knows that there's nothing to do.
//
// This goes past all of these places at once. It still uses up the same random numbers, because the
// steps after it would get others otherwise, and the world would be a different one.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Terraria;
using Terraria.Utilities;

namespace FastWorldGen
{
    [HarmonyPatch(typeof(WorldGen), "NotTheBees")]
    static class NotTheBees
    {
        static double ocean, coast, middle; // heights where the game does something else, as in its own method
        static int side;                    // how wide the left and the right part are
        static int[] borders;               // the rows where the number of random numbers changes

        static void Prefix()
        {
            ocean = WorldGen.oceanLevel;
            coast = (Main.worldSurface + Main.rockLayer * 2) / 3;
            middle = (Main.worldSurface * 2 + Main.rockLayer) / 3;
            side = Main.maxTilesX / 7;
            borders = new[] { (int)ocean + 1, (int)Math.Ceiling(coast), (int)Math.Ceiling(coast + 2), (int)(middle + 2) + 1, Main.maxTilesY - 352, Main.maxTilesY - 180 };
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            // The two places that set y, the fourth variable: "y = 5" and "y++". The third variable is x.
            foreach (CodeInstruction line in code)
            {
                if (line.opcode == OpCodes.Stloc_3)
                {
                    yield return new CodeInstruction(OpCodes.Ldloc_2);
                    yield return CodeInstruction.Call(typeof(NotTheBees), "Next");
                }
                yield return line;
            }
        }

        // The next row where there is something to do, or where it depends on a random number.
        static int Next(int y, int x)
        {
            if (!WorldGen.remixWorldGen) return y;
            int numbers = 0;
            while (y < Main.maxTilesY - 180)
            {
                int each = PerPlace(x, y);
                if (each == 0) break;
                int next = borders.Where(row => row > y).Min();
                numbers += each * (next - y);
                y = next;
            }
            if (numbers > 0) UseUp(numbers);
            return y;
        }

        // How many random numbers the game asks for before it leaves this place as it is, or 0 if it
        // isn't sure that it does. Each one moves a border by 0 to 2 places.
        static int PerPlace(int x, int y)
        {
            int width = Main.maxTilesX, beach = WorldGen.beachDistance, count;
            if (x < side) count = 1;
            else if (x < side + 2) return 0;
            else if (x >= width - side) count = 2;
            else if (x < width - side - 2 && y > middle + 2 && y < Main.maxTilesY - 352) count = 4;
            else return 0;

            if (WorldGen.oceanDepths(x, y)) return count;
            if (y >= coast + 2) return count + 1;
            if (y >= coast || x >= beach - 52 && x < beach - 50) return 0;
            return count + (x < beach - 52 ? 2 : 3);
        }

        static readonly FieldInfo numbersOf = AccessTools.Field(typeof(UnifiedRandom), "SeedArray");
        static readonly FieldInfo lastOf = AccessTools.Field(typeof(UnifiedRandom), "inext");

        // Each random number is the difference of two of the last 55, which are kept in places 1 to 55.
        static void UseUp(int count)
        {
            UnifiedRandom random = WorldGen.genRand;
            var numbers = (int[])numbersOf.GetValue(random);
            int last = (int)(uint)lastOf.GetValue(random);
            while (count > 0)
            {
                int first = last < 55 ? last + 1 : 1;
                last = Math.Min(55, first + count - 1);
                count -= last - first + 1;
                for (int i = first; i <= 34 && i <= last; i++) numbers[i] = Difference(numbers[i], numbers[i + 21]);
                for (int i = Math.Max(first, 35); i <= last; i++) numbers[i] = Difference(numbers[i], numbers[i - 34]);
            }
            lastOf.SetValue(random, (uint)last);
        }

        static int Difference(int a, int b)
        {
            int number = a - b;
            if (number == int.MaxValue) number--;
            return number + (number >> 31 & int.MaxValue); // adds it only to a negative number
        }
    }
}
