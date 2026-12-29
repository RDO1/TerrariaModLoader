// Draws the hotbar exactly where the top row of the inventory is, at the same size.
//
// While the inventory is closed, the game draws the slot you picked at 100% and the others
// at 75%. FullSizeSlots.cs enlarges the hotbar together with the inventory, and this gives
// all of its slots the size they have in the inventory. The slot you picked is still
// yellow, but not larger than the others: there is no space for that.

using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Terraria;

namespace SharpUI
{
    [HarmonyPatch(typeof(Main), "GUIHotbarDrawInner")]
    static class FullSizeHotbar
    {
        const float Size = Enlarged.SlotSize;

        static void Prefix()
        {
            if (!Enlarged.Now) return;
            for (int i = 0; i < Main.hotbarScale.Length; i++) Main.hotbarScale[i] = Size;
        }

        // The game's method gets other numbers while the hotbar is enlarged.
        static float Number(float number)
        {
            if (!Enlarged.Now) return number;
            if (number == 1f) return Size;       // size of the slot you picked, and of the item's name
            if (number == 236f) return 256f;     // the middle of the hotbar, where the name is
            if (number == 2f) return 2f / Size;  // the name starts half its width before that
            return number;
        }

        // Slots larger than this shrink. Now none of them do.
        static double SmallestSize(double size) { return Enlarged.Now ? 1.0 : size; }

        // The game adds up whole numbers to find the next slot, which ends up 4 pixels too
        // far. This moves it to where the inventory has that slot.
        static int NextSlot(int x)
        {
            if (!Enlarged.Now) return x;
            int slot = (int)Math.Round((x - 20) / (56 * Size));
            return (int)(20f + slot * 56 * Size);
        }

        // Pass the numbers in the game's method through the methods above.
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            bool nextSlot = false;
            foreach (CodeInstruction line in code)
            {
                if (nextSlot && line.IsStloc())
                {
                    yield return CodeInstruction.Call(typeof(FullSizeHotbar), "NextSlot");
                    nextSlot = false;
                }
                yield return line;

                if (line.opcode == OpCodes.Ldc_R4) yield return CodeInstruction.Call(typeof(FullSizeHotbar), "Number");
                if (line.opcode == OpCodes.Ldc_R8) yield return CodeInstruction.Call(typeof(FullSizeHotbar), "SmallestSize");
                if (line.opcode == OpCodes.Ldc_I4_4) nextSlot = true; // the space between two slots
            }
        }
    }

    // The buffs start right below the hotbar. This moves them down to keep some space.
    [HarmonyPatch(typeof(Main), "DrawBuffIcon")]
    static class BuffPlace
    {
        static void Prefix(ref int y)
        {
            if (!Main.playerInventory && Enlarged.Fits) y += 4;
        }
    }
}
