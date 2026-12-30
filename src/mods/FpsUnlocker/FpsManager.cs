// FpsUnlocker: the FPS cap, and the values the scripts in Patches/ share.
//
// With Frame Skip set to Off, vanilla Terraria already draws every frame (up
// to the monitor's refresh rate), but the game logic runs in 60 Hz ticks, so
// the frames between two ticks all show the same picture. Each script in
// Patches/Interpolations/ makes one thing move on those frames too. Each script
// in Patches/Animations/ slows down one thing the game moves per drawn frame.
// Patches/Rendering/ makes the game do less work per drawn frame.
// Patches/Logic/ fixes things that go wrong when frames and ticks don't match.
//
// Frame Skip On and Subtle are untouched and stay at 60 FPS, so the in-game
// option switches the unlock on and off.

using System;
using System.Diagnostics;
using System.Threading;
using HarmonyLib;
using Terraria;
using Terraria.Enums;
using Terraria.Testing;

namespace FpsUnlocker
{
    static class FpsManager
    {
        // Goes up by one for every drawn frame.
        public static int Frame;

        // Whether an earlier frame has already shown this game tick.
        public static bool ExtraFrame;

        // How many ticks have passed since the last frame, for example 0.25 at 240 FPS.
        public static float TicksPassed;

        // How long the last frame took, from showing one to showing the next, in seconds.
        public static double LastFrame = 1.0 / 60;

        // The game redraws its pictures of the world in steps, 0 to 3, and this is
        // the one that draws the blocks.
        public const int TilesStep = 3;

        // The step of this frame. Main.renderCount changes to the next one halfway
        // through the frame, before the plants are drawn.
        public static int Step;

        // Set from the frame SplitRedraw.cs starts on the blocks, up to and including
        // the one it finishes them on.
        public static bool TilesUnfinished;

        // Whether this frame redraws a part of the world. Small jobs that can
        // wait are better done on another frame.
        public static bool BusyFrame
        {
            get { return TilesUnfinished || Step >= 1 && Step <= TilesStep; }
        }

        public static bool Unlocked
        {
            get { return Main.FrameSkipMode == FrameSkipMode.Off && !Main.dedServ; }
        }

        // True when animations that move one step per drawn frame have to stand still,
        // because this tick has already had its step.
        public static bool HoldAnimations
        {
            get { return ExtraFrame && Config.FixAnimationSpeed; }
        }

        // How far this frame is into the current tick, 0 to 1.
        public static float TickProgress
        {
            get { return (float)Math.Max(0.0, Math.Min(1.0, Main.UpdateTimeAccumulator / Main.TARGET_FRAME_TIME)); }
        }
    }

    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class FrameCounter
    {
        static uint lastTick;
        static double lastTime; // in ticks

        [HarmonyPriority(Priority.First)] // before the patches that use these
        static void Prefix()
        {
            FpsManager.Frame++;
            FpsManager.Step = Main.renderCount;

            uint tick = DetailedFPS.NonRepeatedFrameCount; // goes up by one in every tick
            FpsManager.ExtraFrame = FpsManager.Unlocked && tick == lastTick;
            lastTick = tick;

            // The limit is for a frame that comes very late.
            double time = tick + (double)FpsManager.TickProgress;
            FpsManager.TicksPassed = (float)Math.Max(0.0, Math.Min(3.0, time - lastTime));
            lastTime = time;
        }
    }

    // FPS cap: when a frame is drawn, wait until it is due before showing it.
    // Each frame then starts and appears at an even distance from the last one.
    [HarmonyPatch(typeof(Main), "EndDraw")]
    static class FpsCap
    {
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static double due, started, settled;

        static void Prefix()
        {
            if (!FpsManager.Unlocked) return;
            double now = clock.Elapsed.TotalSeconds;
            double frame = Config.FpsCap > 0 ? 1.0 / Config.FpsCap : 0;

            // The balancer shouldn't remember frames that are slow for another reason: behind
            // another window the game slows itself down to 60 FPS, and while a world loads, up
            // to a moment after you enter it, there is a lot of work that doesn't come back.
            if (Main.gameMenu) settled = now + 2;
            if (Config.BalanceFrames && !Main.instance.IsFixedTimeStep && now > settled)
            {
                DetailedFPS.Begin(DetailedFPS.OperationCategory.Present); // pink in the F7 chart, like waiting for the graphics card
                if (Config.OneFrameAtATime)
                {
                    FrameBalancer.WaitForCard();
                    now = clock.Elapsed.TotalSeconds;
                }
                double balanced = FrameBalancer.FrameTime(now - started, now);
                if (balanced > frame) frame = balanced;
                else DetailedFPS.Begin(DetailedFPS.OperationCategory.Idle); // grey if it's for the FPS cap
            }

            // After a frame that came late, count on from that one.
            due = Math.Max(due, now);
            double remaining;
            while ((remaining = due - clock.Elapsed.TotalSeconds) > 0)
            {
                if (remaining > 0.002) Thread.Sleep(1);
                else Thread.SpinWait(64);
            }
            due += frame;
        }

        // The game has shown the frame and starts on the next one. Showing it
        // can include waiting for the monitor, so that isn't counted as work.
        static void Postfix()
        {
            double now = clock.Elapsed.TotalSeconds;
            FpsManager.LastFrame = now - started;
            started = now;
            if (Config.BalanceFrames) FrameBalancer.StartFrame();
        }
    }
}
