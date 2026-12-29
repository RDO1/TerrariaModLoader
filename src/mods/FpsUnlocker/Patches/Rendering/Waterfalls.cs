// Waterfalls: looks for waterfalls on a frame that has little else to do.
//
// The game looks for waterfalls every 30 drawn frames, by checking every tile
// on screen and up to 100 tiles around it. That is 2 times a second at 60 FPS,
// but 9 times at 280 FPS. When it landed on the frame that draws the blocks,
// that frame took too long.
//
// This looks 2 times a second at any FPS, and waits for a frame that doesn't
// redraw a part of the world.

using System.Diagnostics;
using HarmonyLib;
using Terraria;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(WaterfallManager), "FindWaterfalls")]
    static class Waterfalls
    {
        const double SearchEvery = 0.5, WaitAtMost = 0.1; // seconds

        static readonly Stopwatch clock = Stopwatch.StartNew();
        static double lastSearch;

        // forced: the game needs them at once, after a teleport.
        static bool Prefix(ref bool forced)
        {
            if (!FpsManager.Unlocked || !Config.FastWaterfalls) return true;

            double now = clock.Elapsed.TotalSeconds, late = now - lastSearch - SearchEvery;
            bool busy = FpsManager.BusyFrame;
            // At a low FPS every frame can be busy, so after a short wait take
            // any frame that doesn't draw the blocks.
            if (late >= WaitAtMost) busy = FpsManager.TilesUnfinished || Main.renderCount == FpsManager.TilesStep;
            if (!forced && (late < 0 || busy)) return false;

            lastSearch = now;
            forced = true; // skip the game's own count of 30 frames
            return true;
        }
    }
}
