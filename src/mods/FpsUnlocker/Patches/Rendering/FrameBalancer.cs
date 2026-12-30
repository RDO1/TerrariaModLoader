// Frame balancer: shows the frames at even intervals, even when some take longer.
//
// Some frames have more to do than others, such as the ones that redraw a part
// of the world. Shown as soon as they are ready, they come at uneven moments,
// which you see as stutter.
//
// With this, a frame that is ready early waits until the slowest of the recent
// frames would have been ready too. So this is an FPS cap that sets itself: the
// FPS gets lower, but steady. FpsCap in FpsManager.cs does the waiting.
//
// Each frame is made twice: the processor writes down what to draw, and then the
// graphics card draws it, while the processor is already busy with the next one.
// So the slower of the two decides how many frames there can be.
//
// The card can still be done with a frame a little early or late, and then shows it at that
// moment. With OneFrameAtATime, the card starts on a frame as soon as the processor is done with
// it, and both wait for each other. Then a finished frame waits, and is shown exactly on time.

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using TerrariaModLoader;

namespace FpsUnlocker
{
    static class FrameBalancer
    {
        // Looks back at the last second, at most 256 frames. Out of every 32 frames, the
        // slowest one is ignored. A few hitches, like the game saving, should not slow
        // down the frames after them.
        const int Most = 256, OneIgnoredPer = 32;
        const double Remembered = 1, Margin = 0.0001, Longest = 1.0 / 60; // seconds

        static readonly double[] processor = new double[Most], card = new double[Most], // how long they took
            shown = new double[Most], recent = new double[Most];
        static int next;
        static CardClock clock; // from the loader
        static double onCard;   // how long the card took for the newest frame that it's done with

        public static void StartFrame()
        {
            if (clock == null) clock = new CardClock(Main.instance.GraphicsDevice);
            onCard = clock.NextFrame() / 1000;
            clock.Mark();
        }

        static readonly Color[] color = new Color[1];
        static Texture2D pixel;

        // Hands this frame to the graphics card, and waits until the card is done with it.
        // The engine does that by itself when the game wants to read a picture back.
        public static void WaitForCard()
        {
            clock.Mark();
            if (pixel == null) pixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
            pixel.GetData(color);
        }

        // How long each frame should last. work = how long this one took, without the card if that isn't done yet.
        public static double FrameTime(double work, double now)
        {
            clock.Mark();
            processor[next] = work;
            card[next] = onCard;
            shown[next] = now;
            next = (next + 1) % Most;

            return Math.Min(Math.Max(Slowest(processor, now), Slowest(card, now)) + Margin, Longest);
        }

        static double Slowest(double[] times, double now)
        {
            int count = 0;
            for (int i = 0; i < Most; i++)
                if (now - shown[i] < Remembered) recent[count++] = times[i];
            Array.Sort(recent, 0, count);
            return recent[count - 1 - count / OneIgnoredPer];
        }
    }
}
