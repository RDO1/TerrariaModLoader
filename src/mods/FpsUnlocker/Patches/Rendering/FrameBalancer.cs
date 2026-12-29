// Frame balancer: shows the frames at even intervals, even when some take longer.
//
// Some frames have more to do than others, such as the ones that redraw a part
// of the world. Shown as soon as they are ready, they come at uneven moments,
// which you see as stutter.
//
// With this, a frame that is ready early waits until the slowest of the recent
// frames would have been ready too. So this is an FPS cap that sets itself: the
// FPS gets lower, but steady. FpsCap in FpsManager.cs does the waiting.

using System;

namespace FpsUnlocker
{
    static class FrameBalancer
    {
        // Looks back at the last second, at most 256 frames. Out of every 32 frames, the
        // slowest one is ignored. A few hitches, like the game saving, should not slow
        // down the frames after them.
        const int Most = 256, OneIgnoredPer = 32;
        const double Remembered = 1, Margin = 0.0001, Longest = 1.0 / 60; // seconds

        static readonly double[] times = new double[Most], shown = new double[Most], recent = new double[Most];
        static int next;

        // How long each frame should last. work = how long this one took to make.
        public static double FrameTime(double work, double now)
        {
            times[next] = work;
            shown[next] = now;
            next = (next + 1) % Most;

            int count = 0;
            for (int i = 0; i < Most; i++)
                if (now - shown[i] < Remembered) recent[count++] = times[i];
            Array.Sort(recent, 0, count);
            return Math.Min(recent[count - 1 - count / OneIgnoredPer] + Margin, Longest);
        }
    }
}
