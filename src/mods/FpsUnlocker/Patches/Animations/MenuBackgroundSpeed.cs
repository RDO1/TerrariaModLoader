// Title screen background speed: the game scrolls the background and its
// clouds one step per drawn frame, so at 240 FPS they went four times too fast.

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Terraria;
using Terraria.GameContent.Animations;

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

    // The characters in the menus and the credits: the game works out where to draw them by
    // adding the background's position and taking it off again, and drops what's after the
    // decimal point. Since the background no longer moves in whole steps, 640 could come out
    // as 639.99, so the character jumped a pixel to the left and back. While characters are
    // drawn, the position is therefore a whole number again, like in the normal game.
    [HarmonyPatch]
    static class MenuCharacterShake
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Main), "DrawMenu");
            yield return AccessTools.Method(typeof(Segments.PlayerSegment), "Draw"); // credits
        }

        static void Prefix(out float __state)
        {
            __state = Main.screenPosition.X - (float)Math.Floor(Main.screenPosition.X);
            Main.screenPosition.X -= __state;
        }

        static void Postfix(float __state) { Main.screenPosition.X += __state; }
    }
}
