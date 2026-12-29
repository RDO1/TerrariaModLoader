// Hover speed: things that grow when you point at them or pick them, and shrink
// back after: the title screen menus (which also turn from white to yellow),
// the Settings button and the settings window, the chest buttons and
// the hotbar slots. Two others change their brightness: buff icons light up, and
// the word "Crafting" in the inventory fades out. The game does this one step per
// drawn frame, so at 240 FPS it was four times too fast.
//
// This keeps one step per 60 Hz tick: on the other frames the step is 0.

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Terraria;
using Terraria.UI;

namespace FpsUnlocker
{
    [HarmonyPatch]
    static class HoverSpeed
    {
        // The game's methods that do this, and the steps each one uses.
        static readonly Dictionary<MethodBase, float[]> steps = new Dictionary<MethodBase, float[]>
        {
            { AccessTools.Method(typeof(Main), "DrawMenu"), new[] { 0.02f } },             // title screen
            { AccessTools.Method(typeof(Main), "DrawSettingButton"), new[] { 0.02f } },
            { AccessTools.Method(typeof(IngameOptions), "Draw"), new[] { 0.01f } },        // settings window
            { AccessTools.Method(typeof(ChestUI), "UpdateHover"), new[] { 0.05f } },       // Loot All, Deposit All...
            { AccessTools.Method(typeof(Main), "GUIHotbarDrawInner"), new[] { 0.05f } },   // hotbar slots
            { AccessTools.Method(typeof(Main), "DrawBuffIcon"), new[] { 0.1f, 0.05f } },   // buff icons, in and out
            { AccessTools.Method(typeof(Main), "DrawInventory"), new[] { 0.1f, 0.025f } }, // the word "Crafting", out and in
        };

        static IEnumerable<MethodBase> TargetMethods() { return steps.Keys; }

        static float FixStep(float step) { return FpsManager.HoldAnimations ? 0f : step; }

        // Wherever the method uses one of its steps, pass it through FixStep first.
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, MethodBase original)
        {
            foreach (CodeInstruction line in code)
            {
                yield return line;
                if (line.opcode == OpCodes.Ldc_R4 && steps[original].Contains((float)line.operand))
                    yield return CodeInstruction.Call(typeof(HoverSpeed), "FixStep");
            }
        }
    }
}
