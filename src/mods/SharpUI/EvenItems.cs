// Draws the items in the slots at a size that keeps their pixels even.
//
// The game shrinks every item over 32 pixels, which is most weapons, to fit in its slot.
// That gives sizes like 57%, where the 2x2 squares of the picture are 2.3 pixels on the
// screen. This rounds the size, so that they are exactly 2, 3 or 4 pixels.
//
// Only for a UI Scale of 200%. At a smaller scale, rounding would change the size of the
// items too much: at 100% some would be twice as large as others. There they keep their
// size and SharpPixels.hlsl blends the edges.

using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.UI;

namespace SharpUI
{
    [HarmonyPatch(typeof(ItemSlot), "DrawItem_GetColorAndScale")]
    static class EvenItems
    {
        const float SlotLimit = 32f; // items on weapon racks and plates have another limit

        public static float Round(float scale)
        {
            // UIScale is what the game really uses, which is less if 200% doesn't fit.
            if (Main.UIScaleWanted != 2f || Main.UIScale < 2f) return scale;

            // The item you hold with the mouse grows and shrinks all the time.
            if (Main.DoGlowingMouseItemDraw) return scale;

            float square = 2f * scale * Main.UIScale; // pixels on the screen
            return Math.Max(1f, (float)Math.Round(square)) / (2f * Main.UIScale);
        }

        static void Postfix(float scale, float sizeLimit, Rectangle frame, ref float finalDrawScale)
        {
            if (sizeLimit != SlotLimit) return;

            float size = scale * Math.Min(1f, sizeLimit / Math.Max(frame.Width, frame.Height));
            finalDrawScale *= Round(size) / size;
        }
    }

    // Coins are drawn by a method of their own.
    [HarmonyPatch(typeof(CoinSlot), "DrawItemCoin")]
    static class EvenCoins
    {
        static void Prefix(ref float scale)
        {
            scale = EvenItems.Round(scale);
        }
    }
}
