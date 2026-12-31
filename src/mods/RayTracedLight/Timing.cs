// Timing: shows how long the light takes, in the game's draw chart (F7) and its table (F7 again).
// The chart shows it as a part of all the work of the graphics card, see CardChart.cs in the loader.
//
// The times are kept while the chart is closed too, like the game's own, so all bars are there when it opens.
// TracedLight.cs uses them to give each frame an equal part of the work.

using System.Collections.Generic;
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
        static readonly TimeLogger.TimeLogData cardLine = NewLine("Ray Tracing (graphics card)"), processorLine = NewLine("Ray Tracing (processor)");
        static CardClock clock; // from the loader
        static long started;

        public static int Part = -1; // which part of the light this frame does, see TracedLight.cs
        static readonly Queue<int> parts = new Queue<int>(); // the same for the last frames

        static TimeLogger.TimeLogData NewLine(string name)
        {
            return (TimeLogger.TimeLogData)AccessTools.Method(typeof(TimeLogger), "NewEntry").Invoke(null, new object[] { name, null });
        }

        // Around everything that this mod does in a frame.
        public static void Start()
        {
            if (clock == null) return;
            clock.Mark();
            started = Stopwatch.GetTimestamp();
        }

        // pass: the step of the game's own light that this was in. It gets taken off there.
        public static void Stop(TimeLogger.TimeLogData pass = null)
        {
            if (clock == null) return;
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
                if (clock == null) clock = new CardClock(Main.instance.GraphicsDevice);
                parts.Enqueue(Part);
                Part = -1;
                float time = clock.NextFrame();
                if (parts.Count == CardClock.Late) TracedLight.Took(parts.Dequeue(), time);
                if (time > 0f) cardLine.Add((int)(time / 1000f * Stopwatch.Frequency));
            }
        }

        [HarmonyPatch(typeof(DetailedFPS), "Draw")]
        static class Chart
        {
            static void Postfix()
            {
                if (clock != null) CardChart.Draw(clock, "Ray Tracing", Color.OrangeRed, Config.SeparateDrawChart);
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
