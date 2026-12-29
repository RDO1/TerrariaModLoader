// Backspace speed: holding backspace in a text box. The game waits a moment,
// then deletes faster and faster, and counts all of that in calls to
// GetInputText. Some text boxes call it in every drawn frame, so at 240 FPS
// they deleted four times too fast: character and world creation, search bars
// (crafting, duplication, bestiary), and the server IP, port and password.
//
// Chat, signs and chest names call it once per 60 Hz tick, so they were never
// too fast and this doesn't change them.
//
// Only holding is slowed down. Typing and single presses of backspace are
// still read in every frame.

using HarmonyLib;
using Terraria;
using Terraria.Testing;

namespace FpsUnlocker
{
    // The game's values:
    //   backSpaceCount  calls left until the next letter is deleted
    //   backSpaceRate   the wait between two letters, from 7 down to 0
    [HarmonyPatch(typeof(Main), "GetInputText")]
    static class BackspaceSpeed
    {
        const int Waiting = 1000; // far above the game's own values (15 at most)

        static uint lastTick;
        static bool extraCall; // this tick has already been counted once
        static int count;
        static float rate;

        // On extra calls within a tick, make the wait so long that holding
        // can't delete a letter.
        static void Prefix(ref int ___backSpaceCount, float ___backSpaceRate)
        {
            uint tick = DetailedFPS.NonRepeatedFrameCount;
            extraCall = FpsManager.Unlocked && Config.FixAnimationSpeed && tick == lastTick;
            lastTick = tick;
            if (!extraCall) return;

            count = ___backSpaceCount;
            rate = ___backSpaceRate;
            ___backSpaceCount = Waiting;
        }

        // Then put the real wait back. If backspace isn't held, the game has
        // started the wait over, and that stays.
        static void Postfix(ref int ___backSpaceCount, ref float ___backSpaceRate)
        {
            if (!extraCall || ___backSpaceCount < Waiting - 1) return;
            ___backSpaceCount = count;
            ___backSpaceRate = rate;
        }
    }
}
