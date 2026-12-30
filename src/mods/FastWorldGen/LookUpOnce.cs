// The game looks up the block at one place again for each thing it wants to know about it: is there one,
// which one is it, does it have a wall. Some methods do that 100 times for the same place, and for all 20
// million places of a Large world.
//
// This keeps the block that was looked up until the method goes on to another place.

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Terraria;

namespace FastWorldGen
{
    [HarmonyPatch]
    static class LookUpOnce
    {
        static readonly FieldInfo world = AccessTools.Field(typeof(Main), "tile");

        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "NotTheBees", "FinishNotTheBees", "FinishRemixWorld", "PlacePot", "PlantAlch", "nextCount" })
                yield return AccessTools.Method(typeof(WorldGen), name);
            yield return AccessTools.Method(typeof(WorldGen), "SolidTile", new[] { typeof(int), typeof(int), typeof(bool) });
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, ILGenerator generator)
        {
            List<CodeInstruction> lines = code.ToList();
            var kept = new Dictionary<string, LocalBuilder>(); // the variable with the block for each pair of x and y
            var result = new List<CodeInstruction>();
            for (int i = 0; i < lines.Count; i++)
            {
                // Main.tile[x, y] is four instructions: the world, x, y, and a call that gets the block.
                string x = i + 3 < lines.Count ? Variable(lines[i + 1], "ld") : null, y = x == null ? null : Variable(lines[i + 2], "ld");
                if (y != null && lines[i].LoadsField(world) && lines[i + 3].operand is MethodInfo && ((MethodInfo)lines[i + 3].operand).Name == "Get"
                    && !lines.Skip(i + 1).Take(3).Any(line => line.labels.Count > 0 || line.blocks.Count > 0))
                {
                    LocalBuilder block;
                    if (!kept.TryGetValue(x + " " + y, out block)) kept[x + " " + y] = block = generator.DeclareLocal(typeof(Tile));

                    // block ?? (block = Main.tile[x, y])
                    Label known = generator.DefineLabel();
                    result.Add(new CodeInstruction(OpCodes.Ldloc, block).MoveLabelsFrom(lines[i]).MoveBlocksFrom(lines[i]));
                    result.Add(new CodeInstruction(OpCodes.Dup));
                    result.Add(new CodeInstruction(OpCodes.Brtrue, known));
                    result.Add(new CodeInstruction(OpCodes.Pop));
                    result.AddRange(lines.Skip(i).Take(4));
                    result.Add(new CodeInstruction(OpCodes.Dup));
                    result.Add(new CodeInstruction(OpCodes.Stloc, block));
                    lines[i + 4].labels.Add(known);
                    i += 3;
                }
                else result.Add(lines[i]);
            }

            // A new x or y: forget the block.
            for (int i = result.Count - 1; i >= 0; i--)
            {
                string changed = Variable(result[i], "st");
                if (changed == null) continue;
                foreach (string place in kept.Keys)
                    if (place.Split(' ').Contains(changed))
                        result.InsertRange(i + 1, new[] { new CodeInstruction(OpCodes.Ldnull), new CodeInstruction(OpCodes.Stloc, kept[place]) });
            }
            return result;
        }

        // "loc3" if this instruction loads (ld) or stores (st) the fourth variable, "arg0" for the first parameter.
        static string Variable(CodeInstruction line, string what)
        {
            string name = line.opcode.Name;
            if (!name.StartsWith(what + "loc") && !name.StartsWith(what + "arg") || name.Contains("a.s") || name.EndsWith("a")) return null;
            string number = name.Split('.').Last();
            var local = line.operand as LocalBuilder;
            return name.Substring(2, 3) + (local != null ? local.LocalIndex.ToString() : number == "s" || number == name ? line.operand.ToString() : number);
        }
    }
}
