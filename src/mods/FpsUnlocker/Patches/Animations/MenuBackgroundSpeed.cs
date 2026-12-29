// Title screen background speed: the game scrolls the background and its
// clouds one step per drawn frame, so at 240 FPS they went four times too fast.

using HarmonyLib;
using Terraria;

namespace FpsUnlocker
{
    // The background: a frame that lasts a quarter of a tick now scrolls a
    // quarter of a step. That fixes the speed and keeps the scrolling smooth.
    [HarmonyPatch(typeof(Main), "DrawMenu")]
    static class MenuBackgroundSpeed
    {
        static void Postfix()
        {
            // The game has just scrolled a whole step: correct it.
            if (FpsManager.Unlocked && Config.FixAnimationSpeed)
                Main.screenPosition.X += Main.MenuXMovement * (FpsManager.TicksPassed - 1f);
        }
    }

    // The clouds: wind, fading and new clouds, once per tick.
    [HarmonyPatch(typeof(Cloud), "UpdateClouds")]
    static class MenuCloudSpeed
    {
        // Returning false skips the game's own update. In a world, that is not done per frame.
        static bool Prefix() { return !Main.gameMenu || !FpsManager.HoldAnimations; }
    }
}
