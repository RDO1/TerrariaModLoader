// Crafting scroll speed: the column of recipes in the inventory sliding to the
// one you picked, and the column of banners that works the same way. The game
// moves them one step per drawn frame, so at 240 FPS they slid four times too
// fast.
//
// This keeps one step per 60 Hz tick.

using HarmonyLib;
using Terraria;
using Terraria.UI;

namespace FpsUnlocker
{
    // The recipes.
    [HarmonyPatch(typeof(CraftingUI), "DrawRecipes_AdjustRecipeOffsetSnappy")]
    static class CraftingScrollSpeed
    {
        const int RowHeight = 65; // same as in the game

        public static bool Hold { get { return FpsManager.ExtraFrame && Config.FixCraftingScroll; } }

        // Returning false skips the game's step.
        static bool Prefix()
        {
            // PipsFastScroll means the game jumps straight to the recipe.
            if (!Hold || Main.PipsFastScroll) return true;

            // The list can change on any frame, so still line up the other
            // recipes with the picked one, without moving it.
            float[] y = CraftingUI.availableRecipeY;
            float picked = y[Main.focusRecipe];
            for (int i = 0; i < Main.numAvailableRecipes; i++)
                y[i] = picked + (i - Main.focusRecipe) * RowHeight;
            return false;
        }
    }

    // The banners.
    [HarmonyPatch(typeof(BannerClaimingUI), "DrawBannersList_Move")]
    static class BannerScrollSpeed
    {
        static bool Prefix() { return !CraftingScrollSpeed.Hold; }
    }
}
