// Dropped item speed: items lying in the world, such as spinning coins, souls,
// fallen stars and Nebula pickups. The game moves their animation one step per
// drawn frame, so at 240 FPS they ran four times too fast. So did the pulsing
// light that souls and similar items give off.
//
// This keeps one step per 60 Hz tick.

using HarmonyLib;
using Terraria;

namespace FpsUnlocker
{
    // The pulsing light: the game changes its strength once in every DoDraw.
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class DroppedItemLightSpeed
    {
        static float scale;
        static int direction;

        static void Prefix()
        {
            scale = Main.essScale;
            direction = Main.essDir;
        }

        // On extra frames, undo the step the game took.
        static void Postfix()
        {
            if (!FpsManager.HoldAnimations) return;
            Main.essScale = scale;
            Main.essDir = direction;
        }
    }

    // The pictures: the game calls this to move one item's animation a step.
    [HarmonyPatch(typeof(Main), "DrawItem_AnimateSlot")]
    static class DroppedItemSpeed
    {
        // Returning false skips the step.
        static bool Prefix() { return !FpsManager.HoldAnimations; }
    }
}
