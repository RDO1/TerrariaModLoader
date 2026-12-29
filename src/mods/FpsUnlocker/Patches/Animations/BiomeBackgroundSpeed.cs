// Biome background speed: when you walk into another biome, the background behind
// the world fades into that of the new one. The game waits a number of drawn
// frames and then fades a bit more in each one, so at 240 FPS it all went four
// times too fast. The title screen does the same between day and night.
//
// Now the wait counts 60 Hz ticks. A frame that lasts a quarter of a tick fades
// a quarter of a step, which also makes it smoother.

using System.Collections.Generic;
using HarmonyLib;
using Terraria;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main), "DrawBG")]
    static class BiomeBackgroundSpeed
    {
        static float PartOfTick(float speed)
        {
            return FpsManager.Unlocked && Config.FixAnimationSpeed ? speed * FpsManager.TicksPassed : speed;
        }

        // The two speeds: in a world, and on the title screen.
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            foreach (CodeInstruction line in code)
            {
                yield return line;
                if (line.operand is float && ((float)line.operand == 0.05f || (float)line.operand == 0.02f))
                    yield return CodeInstruction.Call(typeof(BiomeBackgroundSpeed), "PartOfTick");
            }
        }

        static void Prefix(out int __state) { __state = Main.bgDelay; }

        // On extra frames, undo the step of the wait after a change.
        static void Postfix(int __state)
        {
            if (FpsManager.HoldAnimations) Main.bgDelay = __state;
        }
    }

    // The wait before a change, and the change itself.
    [HarmonyPatch(typeof(Main), "DrawBG_HandleBackgroundTransition")]
    static class BiomeChangeSpeed
    {
        // Returning false skips it.
        static bool Prefix() { return !FpsManager.HoldAnimations; }
    }
}
