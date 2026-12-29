// Star speed: the stars on the title screen and in the falling star minigame
// (creating a Zenith seed world) move, spin and twinkle one step per drawn
// frame, so at 240 FPS they fell four times too fast.
//
// This keeps one step per 60 Hz tick, as in vanilla at 60 FPS.

using System.Collections.Generic;
using HarmonyLib;
using Terraria;
using Terraria.Utilities;

namespace FpsUnlocker
{
    // Falling, spinning and twinkling.
    [HarmonyPatch(typeof(Star), "UpdateStars")]
    static class StarSpeed
    {
        // Returning false skips the game's own update. In a world the game already does
        // this once per tick.
        static bool Prefix() { return !Main.gameMenu || !FpsManager.HoldAnimations; }
    }

    // New stars in the minigame: on every drawn frame the game rolls a 60-sided
    // die, and on a 0 it brings back all stars that are gone.
    [HarmonyPatch(typeof(Main), "DrawSunAndMoon")]
    static class NewStarSpeed
    {
        // Only the first roll of a tick counts.
        static int OncePerTick(int roll) { return FpsManager.HoldAnimations ? 1 : roll; }

        // The die is the only random number in this method.
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            var roll = AccessTools.Method(typeof(UnifiedRandom), "Next", new[] { typeof(int) });
            foreach (CodeInstruction line in code)
            {
                yield return line;
                if (line.Calls(roll)) yield return CodeInstruction.Call(typeof(NewStarSpeed), "OncePerTick");
            }
        }
    }
}
