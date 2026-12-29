// Torch speed: the flickering flames of placed and held torches. The game picks
// a new random shape for them every 5 drawn frames, so at 240 FPS they
// flickered four times too fast.
//
// This counts 60 Hz ticks instead of drawn frames.

using HarmonyLib;
using Terraria;
using Terraria.Graphics.Renderers;

namespace FpsUnlocker
{
    // Placed torches. The game uses the same random number for candles, lamps,
    // chandeliers and other furniture with a flame, so those are fixed too.
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class TorchSpeed
    {
        // The counter goes from 0 to 4, and at 0 the game picks a new shape.
        static void Prefix(ref ulong ____drawCycleCounter, out ulong __state)
        {
            __state = ____drawCycleCounter;
            // On extra frames, any number but 0 keeps the shape as it is.
            if (FpsManager.HoldAnimations) ____drawCycleCounter = 1;
        }

        // On extra frames, put the counter back.
        static void Postfix(ref ulong ____drawCycleCounter, ulong __state)
        {
            if (FpsManager.HoldAnimations) ____drawCycleCounter = __state;
        }
    }

    // Held torches, and everything else with a flame that you hold or wear.
    // This method only counts down and picks the new shape.
    [HarmonyPatch(typeof(LegacyPlayerRenderer), "PrepareDrawForFrame")]
    static class HeldTorchSpeed
    {
        // Returning false skips the count.
        static bool Prefix() { return !FpsManager.HoldAnimations; }
    }
}
