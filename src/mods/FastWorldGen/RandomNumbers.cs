// World creation asks for hundreds of millions of random numbers. For each one, the game calls a method
// that calls another one that calls a third. This puts the three into one. The numbers stay the same.

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Terraria.Utilities;

namespace FastWorldGen
{
    [HarmonyPatch]
    static class RandomNumbers
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(UnifiedRandom), "Next", new[] { typeof(int) });
            yield return AccessTools.Method(typeof(UnifiedRandom), "Next", new[] { typeof(int), typeof(int) });
            yield return AccessTools.Method(typeof(UnifiedRandom), "NextDouble");
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, ILGenerator generator)
        {
            foreach (CodeInstruction line in code)
            {
                var method = line.operand as MethodInfo;
                if (method == null || method.Name != "Sample" && method.Name != "InternalSample")
                {
                    yield return line;
                    continue;
                }

                // The code of that method instead of the call. Both work on the same object, so the one that
                // was passed on isn't needed. Its first four variables have short instructions, which would
                // mean the ones of the method around it.
                yield return new CodeInstruction(OpCodes.Pop).MoveLabelsFrom(line);
                Label end = generator.DefineLabel();
                LocalBuilder[] variables = method.GetMethodBody().LocalVariables.Select(variable => generator.DeclareLocal(variable.LocalType)).ToArray();
                foreach (CodeInstruction inner in Transpiler(PatchProcessor.GetOriginalInstructions(method, generator), generator))
                {
                    int load = inner.opcode.Value - OpCodes.Ldloc_0.Value, store = inner.opcode.Value - OpCodes.Stloc_0.Value;
                    if (load >= 0 && load < 4) yield return new CodeInstruction(OpCodes.Ldloc, variables[load]).MoveLabelsFrom(inner);
                    else if (store >= 0 && store < 4) yield return new CodeInstruction(OpCodes.Stloc, variables[store]).MoveLabelsFrom(inner);
                    else if (inner.opcode == OpCodes.Ret) yield return new CodeInstruction(OpCodes.Br, end).MoveLabelsFrom(inner);
                    else yield return inner;
                }
                yield return new CodeInstruction(OpCodes.Nop) { labels = { end } };
            }
        }
    }
}
