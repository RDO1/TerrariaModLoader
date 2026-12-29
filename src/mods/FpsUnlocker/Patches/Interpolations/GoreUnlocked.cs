// Gore: draws body chunks, falling leaves, smoke puffs and similar between
// their last two 60 Hz positions.
//
// They are moved only while the gore is being drawn, and put back right
// after, so the game itself always sees the real positions.

using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Testing;

namespace FpsUnlocker
{
    // Once per tick: remember where each gore was before the tick moved it.
    [HarmonyPatch]
    static class GorePositions
    {
        public static readonly Vector2[] Previous = new Vector2[Main.gore.Length];

        // False for gore that no tick has moved yet: it has no previous position.
        public static readonly bool[] Smooth = new bool[Main.gore.Length];
        public static uint LastTick;

        // Just before the game moves all gore.
        [HarmonyPatch(typeof(Main), "UpdateWorld_Gores"), HarmonyPrefix]
        static void Remember()
        {
            LastTick = DetailedFPS.NonRepeatedFrameCount;
            for (int i = 0; i < Main.maxGore; i++)
            {
                Smooth[i] = Main.gore[i].active;
                Previous[i] = Main.gore[i].position;
            }
        }

        // New gore can take the slot of gore that just vanished.
        [HarmonyPatch(typeof(Gore), "NewGore"), HarmonyPostfix]
        static void Forget(int __result)
        {
            Smooth[__result] = false;
        }
    }

    // Around the drawing of gore. The game draws drips (water, lava, honey)
    // behind the blocks, in their own method.
    [HarmonyPatch]
    static class GoreUnlocked
    {
        // Gore that moves more pixels than this in one tick jumps.
        const float SnapDistance = 160f;

        static readonly Vector2[] real = new Vector2[Main.gore.Length];

        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Main), "DrawGore");
            yield return AccessTools.Method(typeof(Main), "DrawGoreBehind");
        }

        static void Prefix(out bool __state)
        {
            // No gore moved this tick if the game is paused.
            __state = FpsManager.Unlocked && Config.SmoothGore && GorePositions.LastTick == DetailedFPS.NonRepeatedFrameCount;
            if (!__state) return;

            float progress = FpsManager.TickProgress;
            for (int i = 0; i < Main.maxGore; i++)
            {
                if (!GorePositions.Smooth[i]) continue;
                Gore gore = Main.gore[i];
                real[i] = gore.position;
                if (Vector2.Distance(GorePositions.Previous[i], real[i]) <= SnapDistance)
                    gore.position = Vector2.Lerp(GorePositions.Previous[i], real[i], progress);
            }
        }

        // A finalizer runs even if drawing throws.
        static void Finalizer(bool __state)
        {
            if (!__state) return;
            for (int i = 0; i < Main.maxGore; i++)
                if (GorePositions.Smooth[i]) Main.gore[i].position = real[i];
        }
    }
}
