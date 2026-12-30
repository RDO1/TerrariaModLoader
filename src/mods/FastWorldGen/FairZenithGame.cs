// The minigame of the Zenith seed: while the world is created, stars fall from the sky, and each one you
// hit puts a few more life crystals, chests, pots and traps into the world, up to 200 stars.
//
// About 5 stars fall per second, so a world that is done sooner would mean fewer of them. This lets more
// stars fall per second, so that the total stays the same. They don't fall faster.

using HarmonyLib;
using Terraria;

namespace FastWorldGen
{
    [HarmonyPatch(typeof(Main), "UpdateMenu")]
    static class FairZenithGame
    {
        // Runs 60 times a second in the menu, right after the game's own 1 in 12 chance of a falling star.
        static void Postfix()
        {
            if (!Config.FairZenithGame || !Main.starGame || !WorldGen.generatingWorld || !FocusHelper.LetStarsFallInMenu) return;

            // How many times faster this mod makes a Small, Medium and Large world with this seed.
            double faster = Main.maxTilesX < 5000 ? 1.3 : Main.maxTilesX < 7000 ? 1.5 : 1.7;
            if (Main.rand.NextDouble() * 12 >= faster - 1) return;

            Star star = Main.star[Main.rand.Next(Main.numStars)];
            if (star != null && !star.hidden && !star.falling) star.Fall();
        }
    }
}
