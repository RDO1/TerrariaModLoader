// The underground desert is made of clusters: groups of points that push the sand away around them.
// For every block, the game goes through all clusters of the desert to find the two that are the
// closest, but only counts the ones within 10 steps. A Large world has thousands of clusters and over
// a million desert blocks, so this one loop took more than a quarter of the whole world creation.
//
// This puts the clusters on a grid first, so each block only looks at the ones around it. They are
// still compared in the same order, so the desert comes out the same down to the last block.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Terraria.GameContent.Biomes.Desert;

namespace FastWorldGen
{
    [HarmonyPatch(typeof(DesertHive), "PlaceClustersArea")]
    static class DesertClusters
    {
        const double Reach = 10; // how far a cluster counts, as in the game
        const int Edge = 16;     // the blocks around the desert are a few steps outside of the grid

        static double[][] clusters; // for each one, the x and y of all its points: x, y, x, y, ...
        static List<int>[,] near;   // for each square of the grid, the clusters that can count there

        static void Prefix(IEnumerable clusters)
        {
            DesertClusters.clusters = clusters.Cast<IEnumerable>().Select(Points).ToArray();
            int width = 2 * Edge, height = 2 * Edge;
            foreach (double[] cluster in DesertClusters.clusters)
            {
                width = Math.Max(width, (int)cluster[0] + 2 * Edge);
                height = Math.Max(height, (int)cluster[1] + 2 * Edge);
            }
            near = new List<int>[width, height];
            for (int k = 0; k < DesertClusters.clusters.Length; k++)
            {
                // The game goes by the first point of a cluster.
                double x = DesertClusters.clusters[k][0] + Edge, y = DesertClusters.clusters[k][1] + Edge;
                for (int i = Math.Max(0, (int)(x - Reach) - 1); i <= Math.Min(width - 1, (int)(x + Reach)); i++)
                    for (int j = Math.Max(0, (int)(y - Reach) - 1); j <= Math.Min(height - 1, (int)(y + Reach)); j++)
                        (near[i, j] ?? (near[i, j] = new List<int>())).Add(k);
            }
        }

        static double[] Points(IEnumerable cluster)
        {
            var points = new List<double>();
            foreach (object block in cluster)
            {
                object position = block.GetType().GetField("Position").GetValue(block);
                points.Add((double)position.GetType().GetField("X").GetValue(position));
                points.Add((double)position.GetType().GetField("Y").GetValue(position));
            }
            return points.ToArray();
        }

        // Puts a call to Closest in place of the loop over all clusters.
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, ILGenerator generator)
        {
            List<CodeInstruction> lines = code.ToList();

            // The loop ends with "k < clusters.Count" and a jump back to its start.
            int count = lines.FindIndex(line => line.operand is MethodInfo && ((MethodInfo)line.operand).Name == "get_Count");
            CodeInstruction check = lines[count - 2]; // load k
            int start = lines.FindIndex(line => line.opcode.FlowControl == FlowControl.Branch && check.labels.Contains((Label)line.operand)) - 2; // k = 0
            int after = count + 2;

            // Before it, the place of the block is worked out. After it come "closest + second" and "index % 15".
            var place = (LocalBuilder)lines[start - 1].operand;
            object sum = lines[after].operand, index = lines[lines.FindIndex(line => line.opcode == OpCodes.Rem) - 2].operand;

            Label done = generator.DefineLabel();
            lines[after].labels.Add(done);
            var call = new[]
            {
                new CodeInstruction(OpCodes.Ldloc_S, place), new CodeInstruction(OpCodes.Ldfld, place.LocalType.GetField("X")),
                new CodeInstruction(OpCodes.Ldloc_S, place), new CodeInstruction(OpCodes.Ldfld, place.LocalType.GetField("Y")),
                new CodeInstruction(OpCodes.Ldloca_S, sum), new CodeInstruction(OpCodes.Ldloca_S, index),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DesertClusters), "Closest")),
                new CodeInstruction(OpCodes.Br, done)
            };
            lines[start].MoveLabelsTo(call[0]);
            lines.InsertRange(start, call);
            return lines;
        }

        // How strongly the two closest clusters push away the sand, added up, and which one is the closest.
        static void Closest(double x, double y, ref double sum, ref int index)
        {
            List<int> around = near[(int)(x + Edge), (int)(y + Edge)];
            if (around == null) return;
            double first = 0, second = 0;
            foreach (int k in around)
            {
                double[] points = clusters[k];
                if (Math.Abs(points[0] - x) > Reach || Math.Abs(points[1] - y) > Reach) continue;
                double push = 0;
                for (int i = 0; i < points.Length; i += 2)
                {
                    double dx = points[i] - x, dy = points[i + 1] - y;
                    push += 1 / (dx * dx + dy * dy);
                }
                if (push > first)
                {
                    second = first;
                    first = push;
                    index = k;
                }
                else if (push > second) second = push;
            }
            sum = first + second;
        }
    }
}
