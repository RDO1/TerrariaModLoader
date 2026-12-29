// Timing table: makes the table of timings (press F7 twice) cost less, and
// nothing at all while it is closed.
//
// The game times about 90 parts of itself. After every frame it sorts the last
// 300 results of each of them, to show the median and the 90th percentile in the table.
// That takes half a millisecond, and it also happened while the table was closed. With the
// table open, writing out all of its text took almost another millisecond.
//
// This sorts and writes the table 10 times a second, on frames with little else
// to do. The frames in between show a picture of it.

using System;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FpsUnlocker
{
    static class TimingTable
    {
        const double Interval = 0.1; // seconds
        const int Width = 900;

        static readonly Action drawTable = AccessTools.MethodDelegate<Action>(AccessTools.Method(typeof(TimeLogger), "DrawTimes"));
        static readonly FieldInfo logging = AccessTools.Field(typeof(TimeLogger), "currentlyLogging");
        static readonly Stopwatch age = Stopwatch.StartNew();
        static RenderTarget2D picture;
        static bool sort, sorted, drawing;

        static bool Active { get { return FpsManager.Unlocked && Config.FastTimingTable; } }

        // At the start of a frame: do one of the two steps, if the table needs it.
        [HarmonyPatch(typeof(Main), "DoDraw")]
        static class Refresh
        {
            static void Prefix()
            {
                if (!Active || Main.drawDiag != 2 || FpsManager.BusyFrame) return;
                if (sorted) DrawPicture();
                else if (age.Elapsed.TotalSeconds > Interval) sort = true;
            }
        }

        static void DrawPicture()
        {
            GraphicsDevice device = Main.instance.GraphicsDevice;
            int width = (int)(Width * Main.UIScaleMatrix.M11), height = device.PresentationParameters.BackBufferHeight;
            if (picture == null || picture.Width != width || picture.Height != height)
            {
                if (picture != null) picture.Dispose();
                picture = new RenderTarget2D(device, width, height);
            }

            device.SetRenderTarget(picture);
            device.Clear(Color.Transparent);
            Main.tileBatch.Begin(null, Main.UIScaleMatrix);
            drawing = true;
            drawTable();
            drawing = false;
            Main.tileBatch.End();
            device.SetRenderTarget(null);

            sorted = false;
            age.Restart();
        }

        // Where the game draws the table.
        [HarmonyPatch(typeof(TimeLogger), "DrawTimes")]
        static class Show
        {
            static bool Prefix()
            {
                if (!Active || drawing) return true;
                if (picture == null) return false; // it's there in a few frames

                Main.tileBatch.End();
                Main.spriteBatch.Begin(SpriteSortMode.Deferred, null);
                Main.spriteBatch.Draw(picture, Vector2.Zero, Color.White);
                Main.spriteBatch.End();
                Main.tileBatch.Begin(null, Main.UIScaleMatrix);
                return false;
            }
        }

        // After a frame, once for all timings.
        [HarmonyPatch(typeof(TimeLogger), "StartNextFrame")]
        static class EndOfFrame
        {
            static void Prefix()
            {
                // The log (Alt+F7) marks new highest values, so it needs the sorting too.
                if (!Active || (bool)logging.GetValue(null)) sort = true;
            }

            static void Postfix()
            {
                sorted |= sort;
                sort = false;
            }
        }

        // After a frame, once for each of the timings.
        [HarmonyPatch(typeof(TimeLogger.DataSeries), "StartNextFrame")]
        static class Sorting
        {
            // Returning false skips the game's version. This is the same without the sorting.
            static bool Prefix(TimeLogger.DataSeries __instance, int[] ___values, bool[] ___used, ref int ___next, ref int ___count)
            {
                if (sort) return true;
                if (___used[___next]) __instance.previous = ___values[___next];
                if (___count < ___values.Length) ___count++;
                ___next = (___next + 1) % ___values.Length;
                ___values[___next] = 0;
                ___used[___next] = false;
                return false;
            }
        }
    }
}
