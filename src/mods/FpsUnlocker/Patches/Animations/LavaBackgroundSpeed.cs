// Lava background speed: the glowing lava behind the deepest caves, just above
// the underworld. The game shows its next picture every 8 drawn frames, so at
// 240 FPS it moved four times too fast.
//
// This counts 60 Hz ticks instead of drawn frames.

using HarmonyLib;
using Terraria;

namespace FpsUnlocker
{
    // The game counts one step in every DoDraw.
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class LavaBackgroundSpeed
    {
        static int counter;
        static int picture;

        static void Prefix()
        {
            counter = Main.magmaBGFrameCounter;
            picture = Main.magmaBGFrame;
        }

        // On extra frames, undo the step the game took.
        static void Postfix()
        {
            if (!FpsManager.HoldAnimations) return;
            Main.magmaBGFrameCounter = counter;
            Main.magmaBGFrame = picture;
        }
    }
}
