// Rain speed: the game moves every raindrop one step per drawn frame, so at
// 240 FPS rain fell four times too fast.
//
// Now a frame that lasts a quarter of a tick moves the drops a quarter of a
// step. That fixes the speed and keeps the rain falling smoothly.

using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;

namespace FpsUnlocker
{
    // Moves one drop, and makes it splash when it hits something.
    [HarmonyPatch(typeof(Rain), "Update")]
    static class RainSpeed
    {
        static void Prefix(Rain __instance, out Vector2 __state)
        {
            __state = __instance.velocity;
            if (FpsManager.Unlocked && Config.FixAnimationSpeed) __instance.velocity *= FpsManager.TicksPassed;
        }

        static void Postfix(Rain __instance, Vector2 __state)
        {
            __instance.velocity = __state;
        }
    }
}
