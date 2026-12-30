// At the end, the game follows the wire of every trap to see if it still leads to something. It keeps a
// list of the places it has been to, and looks through the whole list for each new one.
//
// This keeps the same places sorted in a second list, where one can be found at once.

using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;

namespace FastWorldGen
{
    [HarmonyPatch(typeof(WorldGen), "ClearBrokenTraps")]
    static class TrapWires
    {
        static readonly HashSet<Point> sorted = new HashSet<Point>(new PerTile());
        static List<Point> places;
        static int count;

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            return code.MethodReplacer(AccessTools.Method(typeof(List<Point>), "Contains"), AccessTools.Method(typeof(TrapWires), "Contains"));
        }

        static bool Contains(List<Point> list, Point place)
        {
            if (list != places)
            {
                places = list;
                sorted.Clear();
                count = 0;
            }
            for (; count < list.Count; count++) sorted.Add(list[count]); // the game only adds to it
            return sorted.Contains(place);
        }
    }
}
