// Redraw rate: how often the game relights and redraws the walls, tiles and
// water around you. It splits this work into 4 steps and does one on every
// drawn frame, so at 280 FPS it redid everything 70 times a second. One of the
// 4 frames is much heavier than the others, which made the frame rate uneven.
//
// This runs the steps by the clock instead: Config.RedrawRate full redraws a
// second. The frames in between reuse the last picture, and still move smoothly.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class RedrawRate
    {
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static double lastTime;
        static double stepsDue;

        static readonly Action resetBrightness = AccessTools.MethodDelegate<Action>(
            AccessTools.Method(typeof(Lighting), "UpdateGlobalBrightness"));

        // Everywhere DoDraw asks for the next step, it asks this instead.
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            return code.MethodReplacer(
                AccessTools.Method(typeof(Lighting), "LightTiles"),
                AccessTools.Method(typeof(RedrawRate), "LightTiles"));
        }

        static void LightTiles(Rectangle area)
        {
            // Always run the step when the game needs a new picture at once
            // (renderNow, after a teleport). The older lighting modes count
            // their steps in another way, so those are left alone.
            bool limited = FpsManager.Unlocked && Config.RedrawRate > 0
                && Lighting.UsingNewLighting && !Main.renderNow;

            if (!limited || IsStepDue(clock.Elapsed.TotalSeconds))
            {
                Lighting.LightTiles(area);
                return;
            }
            Main.renderCount = 99; // tells the next frame there is nothing to redraw
            // Drawing the cave background turns the brightness of everything
            // down, and LightTiles turns it back up. Without this, NPCs, vines
            // and treetops flicker.
            resetBrightness();
        }

        static bool IsStepDue(double now)
        {
            double frame = now - lastTime;
            lastTime = now;
            // After a hitch, catch up by a few steps at most.
            stepsDue = Math.Min(stepsDue + frame * Config.RedrawRate * 4, 3);

            // A step's redraw comes one frame later. If that frame will also run
            // a game tick, hold the step back, unless we are falling behind.
            bool tickNext = Main.UpdateTimeAccumulator + frame >= Main.TARGET_FRAME_TIME;
            if (stepsDue < (tickNext ? 2 : 1)) return false;
            stepsDue--;
            return true;
        }
    }
}
