// Fade speed: things that appear and disappear slowly. The game counts drawn
// frames for them, so at 240 FPS they went four times too fast. The bar of an
// invasion was gone again after 0.75 seconds instead of 3.
//
// All three patches do the same: on extra frames within a 60 Hz tick, they undo
// the step that the game took.

using HarmonyLib;
using Terraria;

namespace FpsUnlocker
{
    // The progress bar of invasions, and of events like the Pumpkin Moon.
    [HarmonyPatch(typeof(Main), "DrawInvasionProgress")]
    static class InvasionBarSpeed
    {
        static int left; // how long it stays
        static float strength;

        static void Prefix()
        {
            left = Main.invasionProgressDisplayLeft;
            strength = Main.invasionProgressAlpha;
        }

        static void Postfix()
        {
            if (!FpsManager.HoldAnimations) return;
            Main.invasionProgressDisplayLeft = left;
            Main.invasionProgressAlpha = strength;
        }
    }

    // The text that says you can skip the wait after you died.
    [HarmonyPatch(typeof(Main), "DrawInterface_35_YouDied")]
    static class RespawnTextSpeed
    {
        static void Prefix(int ____framesWithRespawnSkipAvailable, out int __state)
        {
            __state = ____framesWithRespawnSkipAvailable;
        }

        static void Postfix(ref int ____framesWithRespawnSkipAvailable, int __state)
        {
            if (FpsManager.HoldAnimations) ____framesWithRespawnSkipAvailable = __state;
        }
    }

    // The title screen, right after the loading screen.
    [HarmonyPatch(typeof(Main), "DrawMenu")]
    static class TitleScreenFadeSpeed
    {
        static void Prefix(out int __state) { __state = Main.fadeCounter; }

        static void Postfix(int __state)
        {
            if (FpsManager.HoldAnimations) Main.fadeCounter = __state;
        }
    }
}
