// Inventory: opens and draws the inventory with less work.
//
// Crafting list: while the inventory is open, the game goes through all of its
// 3000 recipes, and everything you carry or have in chests nearby, on every drawn
// frame. Those only change once per tick or when you click something, so this
// does it once per tick.
//
// Journey mode menu: the first time you open the inventory in a world, the game
// builds this whole menu, which takes about 20 ms. It does so for every character,
// also for those that aren't in Journey mode and never see it. This skips it for
// them, and builds it on the loading screen for Journey characters.

using HarmonyLib;
using Terraria;
using Terraria.GameContent.Creative;
using Terraria.ID;
using Terraria.Testing;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Recipe), "UpdateRecipeList")]
    static class CraftingList
    {
        static uint lastTick;

        // Returning false keeps the list of the last frame.
        static bool Prefix()
        {
            uint tick = DetailedFPS.NonRepeatedFrameCount;
            bool sameTick = tick == lastTick;
            lastTick = tick;
            return !sameTick || Main.mouseLeft || Main.mouseRight || !FpsManager.Unlocked || !Config.FastInventory;
        }
    }

    [HarmonyPatch(typeof(CreativeUI), "Draw")]
    static class JourneyMenu
    {
        static bool Prefix(CreativeUI __instance)
        {
            return Main.LocalPlayer.difficulty == PlayerDifficultyID.Creative
                || __instance.Enabled || !Config.FastInventory;
        }
    }

    [HarmonyPatch(typeof(Player.Hooks), "EnterWorld")]
    static class JourneyMenuEarly
    {
        static void Postfix(int playerIndex)
        {
            if (!Config.FastInventory || Main.dedServ || playerIndex != Main.myPlayer) return;
            if (Main.LocalPlayer.difficulty == PlayerDifficultyID.Creative) Main.CreativeMenu.Initialize();
        }
    }
}
