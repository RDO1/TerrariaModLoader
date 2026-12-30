// To find a place for the desert, the game tries one spot after another until one has no jungle or snow
// in the way. For every try, it measures again how high the ground is, block by block, in all of the
// hundreds of columns the desert would take. With some seeds that takes thousands of tries, and world
// creation seems to be stuck for seconds.
//
// Nothing in the world changes between two tries, so this remembers the height of each column.

using HarmonyLib;
using Terraria;
using Terraria.GameContent.Biomes.Desert;
using Terraria.ID;

namespace FastWorldGen
{
    [HarmonyPatch]
    static class DesertPlace
    {
        static short[] heights; // of every column, or 0 if it wasn't measured yet

        [HarmonyPatch(typeof(DesertDescription), "CreateFromPlacement"), HarmonyPrefix]
        static void Start()
        {
            if (heights == null || heights.Length != Main.maxTilesX) heights = new short[Main.maxTilesX];
        }

        // Once a place is found, the desert is made, and the ground changes.
        [HarmonyPatch(typeof(DesertDescription), "CreateFromPlacement"), HarmonyPostfix]
        static void End(DesertDescription __result)
        {
            if (__result.IsValid) heights = null;
        }

        [HarmonyPatch(typeof(SurfaceMap), "FromArea"), HarmonyPrefix]
        static bool Measure(int startX, int width, ref SurfaceMap __result)
        {
            if (heights == null) return true;
            var ground = new short[width];
            for (int i = 0; i < width; i++)
            {
                int x = startX + i;
                if (heights[x] == 0) heights[x] = Height(x);
                ground[i] = heights[x];
            }
            __result = (SurfaceMap)AccessTools.Constructor(typeof(SurfaceMap), new[] { typeof(short[]), typeof(int) }).Invoke(new object[] { ground, startX });
            return false;
        }

        // The highest block that has no cloud under it, in the upper half of the world.
        static short Height(int x)
        {
            int bottom = 50 + Main.maxTilesY / 2, top = bottom;
            for (int y = bottom - 1; y >= 50; y--)
            {
                Tile tile = Main.tile[x, y];
                if (!tile.active()) continue;
                if (TileID.Sets.Clouds[tile.type]) break;
                top = y;
            }
            return (short)top;
        }
    }
}
