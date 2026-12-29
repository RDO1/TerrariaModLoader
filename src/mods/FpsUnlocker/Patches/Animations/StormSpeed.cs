// Storm speed: how fast rain storms and blizzards build up and die down (the
// darker sky, the amount of rain and snow), and how fast the layer of clouds
// behind them fades in and drifts. The game does all this one step per drawn
// frame, so at 240 FPS it went four times too fast.
//
// This keeps one step per 60 Hz tick. The snow of blizzards and the sand of
// sandstorms already move on ticks.

using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Terraria;

namespace FpsUnlocker
{
    // Storm strength.
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class StormSpeed
    {
        static float OncePerTick(float speed) { return FpsManager.HoldAnimations ? 0f : speed; }

        // Sends each of these numbers in the game's code through OncePerTick.
        public static IEnumerable<CodeInstruction> Slow(IEnumerable<CodeInstruction> code, params float[] speeds)
        {
            foreach (CodeInstruction line in code)
            {
                yield return line;
                if (line.operand is float && speeds.Contains((float)line.operand))
                    yield return CodeInstruction.Call(typeof(StormSpeed), "OncePerTick");
            }
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            return Slow(code, 0.0005f);
        }
    }

    // The layer of clouds: 0.0005 is how fast it fades, 9 how fast it drifts.
    [HarmonyPatch(typeof(Main), "DrawSurfaceBG")]
    static class CloudLayerSpeed
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            return StormSpeed.Slow(code, 0.0005f, 9f);
        }
    }
}
