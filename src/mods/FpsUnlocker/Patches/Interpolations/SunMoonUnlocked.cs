// Sun and moon: draws them on the title screen between their last two 60 Hz
// positions, and makes them follow the mouse at the full frame rate while you drag
// them, or steer the moon in the falling star minigame (creating a Zenith seed world).
//
// Everything is changed only while they are being drawn, and put back right after.
// Hitting stars still uses the mouse position from the 60 Hz tick, as in vanilla.

using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.Testing;

namespace FpsUnlocker
{
    // On their path. The game works out where they are from the time of day.
    [HarmonyPatch(typeof(Main), "DrawSunAndMoon")]
    static class SunMoonUnlocked
    {
        // The title screen adds about 30 per tick. A bigger change than this is
        // the switch between day and night: jump, don't glide.
        const double SnapTime = 1000.0;

        static double previous, current;
        static uint lastTick;

        static bool moved;
        static double real, drawn;

        static void Prefix()
        {
            if (!FpsManager.Unlocked || !Config.SmoothSunMoon || !Main.gameMenu) return;

            // Start over while you drag them, or if they weren't drawn last tick.
            uint tick = DetailedFPS.NonRepeatedFrameCount;
            if (Main.alreadyGrabbingSunOrMoon || tick > lastTick + 1) previous = current = Main.time;
            else if (tick != lastTick)
            {
                previous = current;
                current = Main.time;
            }
            lastTick = tick;

            if (Math.Abs(current - previous) > SnapTime) return;

            real = Main.time;
            drawn = previous + (current - previous) * FpsManager.TickProgress;
            Main.time = drawn;
            moved = true;
        }

        // A finalizer runs even if drawing throws.
        static void Finalizer()
        {
            if (!moved) return;
            moved = false;
            // Dragging the sun or moon sets the time while drawing: keep that.
            if (Main.time == drawn) Main.time = real;
        }
    }

    // While you drag them.
    [HarmonyPatch(typeof(Main), "DrawSunAndMoon")]
    static class SunMoonDragUnlocked
    {
        // The time of day the last drag set, which is what places the sun and moon.
        static bool dragged, draggedDay;
        static double draggedTime;

        static void Prefix(out Point __state)
        {
            __state = new Point(Main.mouseX, Main.mouseY);
            bool active = FpsManager.Unlocked && Config.SmoothSunMoon && Main.gameMenu && Main.alreadyGrabbingSunOrMoon;
            if (!active)
            {
                dragged = false;
                return;
            }

            // Each tick also moves the time on. Undo that, or the moon shakes:
            // it would be off by a step on the first frame of every tick.
            if (dragged && Main.dayTime == draggedDay) Main.time = draggedTime;

            // Leave the mouse alone when something else, like a gamepad, placed it.
            if (!FocusHelper.AllowInputProcessing) return;
            float zoom = Main.BackgroundViewMatrix.RenderZoom.X;
            Point tick = CursorUnlocked.ToScreen(PlayerInput.MouseInfo);
            if (tick != new Point(PlayerInput.MouseX, PlayerInput.MouseY) || CursorUnlocked.WithoutZoom(tick, zoom) != __state) return;

            Point now = CursorUnlocked.WithoutZoom(CursorUnlocked.ToScreen(Mouse.GetState()), zoom);
            Main.mouseX = now.X;
            Main.mouseY = now.Y;
        }

        // A finalizer runs even if drawing throws.
        static void Finalizer(Point __state)
        {
            Main.mouseX = __state.X;
            Main.mouseY = __state.Y;
            dragged = Main.alreadyGrabbingSunOrMoon;
            draggedDay = Main.dayTime;
            draggedTime = Main.time;
        }
    }
}
