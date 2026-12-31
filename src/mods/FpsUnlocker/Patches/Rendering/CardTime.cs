// Card time: how long the graphics card works on each frame.
//
// The F7 chart shows it as "GPU Draw", next to the game's own "Draw", which is only the processor and
// is called "CPU Draw" here. FrameBalancer.cs needs it too.

using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Testing;
using TerrariaModLoader;

namespace FpsUnlocker
{
    static class CardTime
    {
        static CardClock clock; // from the loader

        public static double Newest; // the newest one that is known, in seconds

        [HarmonyPatch(typeof(DetailedFPS), "StartNextFrame")]
        static class StartOfFrame
        {
            static void Postfix()
            {
                if (clock == null) clock = new CardClock(Main.instance.GraphicsDevice);
                Newest = clock.NextFrame() / 1000;
                clock.Mark();
            }
        }

        [HarmonyPatch(typeof(Main), "EndDraw")]
        static class EndOfFrame
        {
            [HarmonyPriority(Priority.First)] // before the waiting in FpsManager.cs
            static void Prefix()
            {
                if (clock != null) clock.Mark();
            }
        }

        [HarmonyPatch(typeof(DetailedFPS), "Draw")]
        static class Chart
        {
            [HarmonyPriority(Priority.First)] // the light is a part of it, so RayTracedLight draws that in front
            static void Postfix()
            {
                if (clock != null) CardChart.Draw(clock, "GPU Draw", Color.DeepSkyBlue, Config.SeparateDrawChart);
            }
        }

        // The names next to the chart.
        [HarmonyPatch(typeof(DetailedFPS), "DrawFPSBox")]
        static class Names
        {
            static string NameOf(ref DetailedFPS.OperationCategory category)
            {
                return category == DetailedFPS.OperationCategory.Draw ? "CPU Draw" : category.ToString();
            }

            // In the game's code, category.ToString() is two instructions.
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                bool found = false;
                foreach (CodeInstruction instruction in instructions)
                {
                    if (found) yield return CodeInstruction.Call(typeof(Names), "NameOf");
                    else if (instruction.opcode != OpCodes.Constrained) yield return instruction;
                    found = instruction.opcode == OpCodes.Constrained;
                }
            }
        }
    }
}
