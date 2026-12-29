// Memory cleanup: cleans up memory between frames instead of in the middle of one.
//
// The game makes many small objects that are only needed for a moment. Once they
// fill about 16 MB, .NET stops the whole game to clean them up. That can happen at
// any moment, so sometimes on a frame that is already heavy.
//
// This does the same after 2 MB, right after a light frame is drawn. There is
// usually time left then until the frame has to be shown.

using System;
using HarmonyLib;
using Terraria;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main), "EndDraw")]
    static class MemoryCleanup
    {
        const double Least = 256 * 1024, Most = 2 * 1024 * 1024;

        static double limit = Most; // clean up after making this many bytes of objects
        static long bytesThen;      // made until the last cleanup
        static int cleanups;
        static uint lastTick;

        [HarmonyPriority(Priority.High)] // before the wait of the FPS cap
        static void Prefix()
        {
            bool tick = lastTick != Main.GameUpdateCount;
            lastTick = Main.GameUpdateCount;
            if (!FpsManager.Unlocked || !Config.EarlyCleanup) return;

            // This only counts what is made on the game's main thread.
            double made = GC.GetAllocatedBytesForCurrentThread() - bytesThen;
            if (GC.CollectionCount(0) != cleanups)
            {
                // .NET was first, because other threads make objects too. Be earlier next time.
                limit = Math.Max(Least, Math.Min(limit, made * 0.7));
                StartCounting();
                return;
            }

            // At a low FPS every frame can have a tick, so don't wait too long for one without.
            bool light = !FpsManager.BusyFrame && (!tick || made > limit * 1.2);
            if (made < limit || !light) return;

            GC.Collect(0); // only the new objects, not the whole memory
            limit = Math.Min(Most, limit * 1.02);
            StartCounting();
        }

        static void StartCounting()
        {
            bytesThen = GC.GetAllocatedBytesForCurrentThread();
            cleanups = GC.CollectionCount(0);
        }
    }
}
