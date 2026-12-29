// Crafting scroll: draws the sliding recipe column in the inventory, and the
// banner column that works the same way, between their last two 60 Hz positions.
//
// The game moves a column and draws it in the same method. So right after it
// has moved, the column is shifted back by the part of the step that isn't due
// yet, and once it is drawn it gets its real position back.
//
// Needs FixCraftingScroll: without it the columns move on every frame anyway.

using HarmonyLib;
using Terraria;
using Terraria.Testing;
using Terraria.UI;

namespace FpsUnlocker
{
    // How far a column moved in this tick.
    class ScrollStep
    {
        float step;
        uint lastTick;

        // Call after the column has moved. Returns how much to shift it for drawing.
        public float GetShift(float before, float after, bool jumped)
        {
            uint tick = DetailedFPS.NonRepeatedFrameCount;
            if (jumped) step = 0f; // the game went straight to the item: don't glide
            else if (tick != lastTick) step = after - before;
            lastTick = tick;

            if (!FpsManager.Unlocked || !Config.SmoothCraftingScroll || !Config.FixCraftingScroll) return 0f;
            return -step * (1f - FpsManager.TickProgress);
        }
    }

    // The recipes: shift them after the game's step.
    [HarmonyPatch(typeof(CraftingUI), "DrawRecipes_AdjustRecipeOffsetSnappy")]
    static class CraftingScrollUnlocked
    {
        static readonly ScrollStep step = new ScrollStep();
        static float before, shift;
        static bool jumped;

        static void Prefix()
        {
            before = CraftingUI.availableRecipeY[Main.focusRecipe];
            jumped = Main.PipsFastScroll;
        }

        static void Postfix()
        {
            shift = step.GetShift(before, CraftingUI.availableRecipeY[Main.focusRecipe], jumped);
            MoveAll(shift);
        }

        public static void Restore()
        {
            MoveAll(-shift);
            shift = 0f;
        }

        static void MoveAll(float distance)
        {
            if (distance == 0f) return;
            float[] y = CraftingUI.availableRecipeY;
            for (int i = 0; i < y.Length; i++) y[i] += distance;
        }
    }

    // The recipes are drawn: put them back.
    [HarmonyPatch(typeof(CraftingUI), "DrawRecipesList")]
    static class CraftingScrollRestore
    {
        // A finalizer runs even if drawing throws.
        static void Finalizer() { CraftingScrollUnlocked.Restore(); }
    }

    // The banners: shift them after the game's step.
    [HarmonyPatch(typeof(BannerClaimingUI), "DrawBannersList_Move")]
    static class BannerScrollUnlocked
    {
        static readonly ScrollStep step = new ScrollStep();
        static float before;
        public static float Real;
        public static bool Moved;

        static void Prefix(float ____currentElementOffset) { before = ____currentElementOffset; }

        static void Postfix(ref float ____currentElementOffset)
        {
            float shift = step.GetShift(before, ____currentElementOffset, Main.PipsFastScroll);
            if (shift == 0f) return;
            Real = ____currentElementOffset;
            ____currentElementOffset += shift;
            Moved = true;
        }
    }

    // The banners are drawn: put them back.
    [HarmonyPatch(typeof(BannerClaimingUI), "DrawBannersList")]
    static class BannerScrollRestore
    {
        static void Finalizer(ref float ____currentElementOffset)
        {
            if (BannerScrollUnlocked.Moved) ____currentElementOffset = BannerScrollUnlocked.Real;
            BannerScrollUnlocked.Moved = false;
        }
    }
}
