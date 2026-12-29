// Timing: shows how long the light takes, in the game's draw chart (F7) and its table (F7 again).
//
// A bar of the chart is what the processor did for one frame, from bottom to top. The pink part, Present, is
// mostly waiting: until the graphics card is done with an older frame, or the monitor can show a new one.
//
// The card works on the light during all of that, also while the bar is green. So its time isn't another part of
// the bar. It is a light blue line across the bars, as high as a bar of that length would be. When it gets close to
// the top of the bars, the light is what the game waits for.

using System;
using System.Diagnostics;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Testing;

namespace RayTracedLight
{
    static class Timing
    {
        static readonly int Frames = DetailedFPS.FrameCount;    // in the chart
        static readonly float[] onCard = new float[Frames];     // milliseconds for each frame, 0 if not known
        static readonly TimeLogger.TimeLogData cardLine = NewLine("Ray Tracing (graphics card)"), processorLine = NewLine("Ray Tracing (processor)");
        static int frame = Frames;
        static bool open; // whether the chart is
        static long started;

        static TimeLogger.TimeLogData NewLine(string name)
        {
            return (TimeLogger.TimeLogData)AccessTools.Method(typeof(TimeLogger), "NewEntry").Invoke(null, new object[] { name, null });
        }

        // Around everything that this mod does in a frame.
        public static void Start()
        {
            if (!open) return;
            CardClock.Mark();
            started = Stopwatch.GetTimestamp();
        }

        // pass: the step of the game's own light that this was in. It gets taken off there.
        public static void Stop(TimeLogger.TimeLogData pass = null)
        {
            if (!open) return;
            int time = (int)(Stopwatch.GetTimestamp() - started);
            CardClock.Mark();
            processorLine.Add(time);
            if (pass == null) return;
            pass.Add(-time);
            TimeLogger.Lighting.Add(-time);
        }

        [HarmonyPatch(typeof(DetailedFPS), "StartNextFrame")]
        static class EveryFrame
        {
            static void Postfix()
            {
                if (Main.drawDiag > 0 && !open)
                {
                    Array.Clear(onCard, 0, Frames);
                    CardClock.Open();
                }
                open = Main.drawDiag > 0;
                if (!open) return;

                float time = CardClock.NextFrame();
                onCard[++frame % Frames] = 0f;
                onCard[(frame - CardClock.Late) % Frames] = time;
                if (time > 0f) cardLine.Add((int)(time / 1000f * Stopwatch.Frequency));
            }
        }

        [HarmonyPatch(typeof(DetailedFPS), "Draw")]
        static class Chart
        {
            // The game draws a bar 2 pixels wide for each frame, and 6 pixels high for each millisecond.
            static void Postfix()
            {
                int right = Main.screenWidth / 2 + Frames;
                bool any = false;
                for (int i = CardClock.Late; i < Frames; i++)
                {
                    float time = onCard[(frame - i) % Frames];
                    if (time > 0f) Draw(right - i * 2, (int)(time * 6f) + 1, 2, 3);
                    any |= time > 0f;
                }
                if (!any) return;
                Draw(right + 8, 112, 8, 8);
                Utils.DrawBorderString(Main.spriteBatch, "Ray Tracing (graphics card, at the same time)", new Vector2(right + 20, Main.screenHeight - 120), Color.White);
            }

            static void Draw(int x, int height, int width, int thickness)
            {
                Main.spriteBatch.Draw(Shaders.White, new Rectangle(x, Main.screenHeight - height, width, thickness), Color.DeepSkyBlue);
            }
        }

        // The table: puts the two lines between the game's own light and the updates.
        [HarmonyPatch(typeof(TimeLogger), "DrawEntry")]
        static class Table
        {
            delegate void DrawLine(TimeLogger.TimeLogData line, ref int y, int indent);
            static readonly DrawLine drawLine = AccessTools.MethodDelegate<DrawLine>(AccessTools.Method(typeof(TimeLogger), "DrawEntry"));

            static void Prefix(TimeLogger.TimeLogData e, ref int y)
            {
                if (e != TimeLogger.TotalUpdate || !cardLine.pendingDisplay && !processorLine.pendingDisplay) return;
                if (cardLine.pendingDisplay) drawLine(cardLine, ref y, 0);
                if (processorLine.pendingDisplay) drawLine(processorLine, ref y, 0);
                y += 12;
            }
        }
    }
}
