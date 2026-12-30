// Timing: shows how long the light takes, in the game's draw chart (F7) and its table (F7 again).
//
// A bar of the chart is what the processor did for one frame, from bottom to top. The pink part, Present, is
// mostly waiting: until the graphics card is done with an older frame, or the monitor can show a new one.
//
// The graphics card works on the light during all of that, but on the picture before this one. So its time doesn't
// come on top of the green part (Draw). It's a light blue bar that starts at the bottom too, behind the green one. So
// you only see it if the light took longer than the drawing. With SeparateDrawChart, the blue bars get their own chart
// above it, where you always see them.

using System;
using System.Diagnostics;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Testing;
using TerrariaModLoader;

namespace RayTracedLight
{
    static class Timing
    {
        static readonly int Frames = DetailedFPS.FrameCount;    // in the chart
        static readonly float[] onCard = new float[Frames];     // milliseconds for each frame, 0 if not known
        static readonly TimeLogger.TimeLogData cardLine = NewLine("Ray Tracing (graphics card)"), processorLine = NewLine("Ray Tracing (processor)");
        static CardClock clock; // from the loader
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
            clock.Mark();
            started = Stopwatch.GetTimestamp();
        }

        // pass: the step of the game's own light that this was in. It gets taken off there.
        public static void Stop(TimeLogger.TimeLogData pass = null)
        {
            if (!open) return;
            int time = (int)(Stopwatch.GetTimestamp() - started);
            clock.Mark();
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
                    if (clock == null) clock = new CardClock(Main.instance.GraphicsDevice);
                    clock.Clear();
                }
                open = Main.drawDiag > 0;
                if (!open) return;

                float time = clock.NextFrame();
                onCard[++frame % Frames] = 0f;
                onCard[(frame - CardClock.Late) % Frames] = time;
                if (time > 0f) cardLine.Add((int)(time / 1000f * Stopwatch.Frequency));
            }
        }

        // Notes where the green part of each bar ends, while the game draws it.
        [HarmonyPatch(typeof(DetailedFPS), "DrawRect")]
        static class Green
        {
            public static readonly int[] Top = new int[Frames + 1]; // from right to left, 0 if there is none

            static void Postfix(Rectangle r, Color c)
            {
                if (c == Color.Green && r.Width == 2) Top[(Right - r.X) / 2] = r.Y;
            }
        }

        // The right side of the chart.
        static int Right
        {
            get { return Main.screenWidth / 2 + Frames; }
        }

        // Draws the bars of the light. The game's bars are 2 pixels wide, and 6 pixels high for each millisecond.
        [HarmonyPatch(typeof(DetailedFPS), "Draw")]
        static class Chart
        {
            const int Above = 121; // how much higher the separate chart is, so that the game's "G0" fits below it

            static void Prefix()
            {
                Array.Clear(Green.Top, 0, Green.Top.Length);
            }

            static void Postfix()
            {
                bool separate = Config.SeparateDrawChart, any = false;
                int floor = Main.screenHeight - (separate ? Above : 0);
                for (int i = CardClock.Late; i < Frames; i++)
                {
                    float time = onCard[(frame - i) % Frames];
                    if (time <= 0f) continue;
                    any = true;
                    int top = floor - (int)(time * 6f) - 1;
                    int bottom = separate ? floor : Green.Top[i]; // the green part is in front of it
                    if (bottom > top) Draw(Right - i * 2, top, 2, bottom - top, Color.DeepSkyBlue);
                }
                if (!any) return;
                if (separate) Draw(Right - Frames * 2, floor, Frames * 2 + 2, 1, Color.White);
                int name = floor - (separate ? 16 : 120);
                Draw(Right + 8, name + 8, 8, 8, Color.DeepSkyBlue);
                Utils.DrawBorderString(Main.spriteBatch, "Ray Tracing (graphics card, at the same time)", new Vector2(Right + 20, name), Color.White);
            }

            static void Draw(int x, int y, int width, int height, Color color)
            {
                Main.spriteBatch.Draw(Shaders.White, new Rectangle(x, y, width, height), color);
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
