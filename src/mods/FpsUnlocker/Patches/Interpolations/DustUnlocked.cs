// Dust: draws small particles (sparks, smoke, blood drops, dirt from digging)
// between their last two 60 Hz positions.
//
// They are moved only while the dust is being drawn, and put back right
// after, so the game itself always sees the real positions.

using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Testing;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main))]
    static class DustUnlocked
    {
        // Dust that moves more pixels than this in one tick jumps.
        const float SnapDistance = 160f;

        // Where each dust was before the last tick moved it.
        static readonly Vector2[] previous = new Vector2[Main.dust.Length];
        static readonly Vector2[] real = new Vector2[Main.dust.Length];

        // False for dust that no tick has moved yet: it has no previous position.
        static readonly bool[] smooth = new bool[Main.dust.Length];
        static uint lastTick;

        // Once per tick, just before the game moves all dust.
        [HarmonyPatch("UpdateWorld_Dust"), HarmonyPrefix]
        static void Remember()
        {
            lastTick = DetailedFPS.NonRepeatedFrameCount;
            for (int i = 0; i < Main.maxDustToDraw; i++)
            {
                smooth[i] = Main.dust[i].active;
                previous[i] = Main.dust[i].position;
            }
        }

        // New dust can take the slot of dust that just vanished.
        [HarmonyPatch(typeof(Dust), "NewDust"), HarmonyPostfix]
        static void Forget(int __result)
        {
            smooth[__result] = false;
        }

        [HarmonyPatch("DrawDust"), HarmonyPrefix]
        static void Move(out bool __state)
        {
            // No dust moved this tick if the game is paused.
            __state = FpsManager.Unlocked && Config.SmoothDust && lastTick == DetailedFPS.NonRepeatedFrameCount;
            if (!__state) return;

            float progress = FpsManager.TickProgress;
            for (int i = 0; i < Main.maxDustToDraw; i++)
            {
                if (!smooth[i]) continue;
                Dust dust = Main.dust[i];
                real[i] = dust.position;
                if (Vector2.Distance(previous[i], real[i]) <= SnapDistance)
                    dust.position = Vector2.Lerp(previous[i], real[i], progress);
            }
        }

        // A finalizer runs even if drawing throws.
        [HarmonyPatch("DrawDust"), HarmonyFinalizer]
        static void PutBack(bool __state)
        {
            if (!__state) return;
            for (int i = 0; i < Main.maxDustToDraw; i++)
                if (smooth[i]) Main.dust[i].position = real[i];
        }
    }
}
