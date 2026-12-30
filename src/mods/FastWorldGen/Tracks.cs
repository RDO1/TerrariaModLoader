// While the game looks for a way for a minecart track, it goes back and tries again whenever something
// is in the way. For every step it checks if there is another track within 30 blocks, which are 3721
// blocks to look at, and mostly for places that it has checked before.
//
// Nothing in the world changes until the whole way is found, so this remembers where there are tracks.

using System.Collections.Generic;
using HarmonyLib;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;

namespace FastWorldGen
{
    [HarmonyPatch]
    static class Tracks
    {
        static readonly Parts tracks = new Parts(tile => tile.active() && tile.type == TileID.MinecartTrack);
        static bool searching;

        [HarmonyPatch(typeof(TrackGenerator), "FindPath"), HarmonyPrefix]
        static void Start()
        {
            tracks.Forget();
            searching = true;
        }

        [HarmonyPatch(typeof(TrackGenerator), "FindPath"), HarmonyFinalizer]
        static void End() { searching = false; }

        [HarmonyPatch(typeof(TrackGenerator), "CalculateStateForLocation"), HarmonyTranspiler]
        static IEnumerable<CodeInstruction> UseParts(IEnumerable<CodeInstruction> code)
        {
            return code.MethodReplacer(AccessTools.Method(typeof(WorldGen), "IsTileNearby"), AccessTools.Method(typeof(Tracks), "IsNearby"));
        }

        static bool IsNearby(int x, int y, int type, int distance)
        {
            return (!searching || tracks.MayBeNear(x, y, distance)) && WorldGen.IsTileNearby(x, y, type, distance);
        }
    }
}
