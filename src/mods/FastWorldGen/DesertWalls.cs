// Wherever lava moves, the game first looks for desert walls in the 49 places around it, because it
// treats lava in the desert in its own way. This remembers which parts of the world have none.

using HarmonyLib;
using Terraria;
using Terraria.ID;

namespace FastWorldGen
{
    [HarmonyPatch]
    static class DesertWalls
    {
        static readonly Parts walls = new Parts(tile => tile.wall == WallID.Sandstone || tile.wall == WallID.HardenedSand);
        static bool settling; // from QuickWater to the last UpdateLiquid after it, the walls stay the same

        [HarmonyPatch(typeof(Liquid), "QuickWater"), HarmonyPrefix]
        static void Start()
        {
            walls.Forget();
            settling = true;
        }

        [HarmonyPatch(typeof(Liquid), "QuickWater"), HarmonyPostfix]
        static void End() { settling = false; }

        [HarmonyPatch(typeof(Liquid), "UpdateLiquid"), HarmonyPrefix]
        static void StartUpdate() { settling = true; }

        [HarmonyPatch(typeof(Liquid), "UpdateLiquid"), HarmonyPostfix]
        static void EndUpdate() { settling = false; }

        [HarmonyPatch(typeof(Liquid), "UndergroundDesertCheck"), HarmonyPrefix]
        static bool Look(int x, int y)
        {
            return !settling || walls.MayBeNear(x, y, 3); // false = don't look, the answer is no
        }
    }
}
