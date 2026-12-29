// Text box keys: pressing Enter to save a chest's name or to finish typing in a search bar
// also opened the chat, and pressing Escape to leave a search bar, a chest's name or a sign
// also opened or closed the inventory.
//
// These text boxes read the keyboard in every drawn frame, but the game checks once per
// 60 Hz tick whether a key should open something. Above 60 FPS the text box often closes
// first. The next tick then sees the key held down with no text box open, and takes it
// for a new press.
//
// So when a text box closes, this makes the game wait until the key is let go.

using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;

namespace FpsUnlocker
{
    [HarmonyPatch]
    static class TextBoxKeys
    {
        // Where the text boxes close.
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(UISearchBar), "ToggleTakingText"); // crafting, duplication, bestiary
            yield return AccessTools.Method(typeof(ChestUI), "RenameChestSubmit");
            yield return AccessTools.Method(typeof(ChestUI), "RenameChestCancel");
            yield return AccessTools.Method(typeof(Main), "InputTextSignCancel");
        }

        static void Postfix()
        {
            if (!FpsManager.Unlocked) return;

            // Means "Enter was let go, so the next press may open the chat". If Enter
            // isn't held, the next tick sets it back.
            Main.chatRelease = false;

            // The game ignores blockKey until it is let go. It forgets that if the key wasn't
            // held yet in the last tick, so keyState (the keys held in that tick) has to be
            // brought up to date too.
            KeyboardState keys = Keyboard.GetState();
            if (!keys.IsKeyDown(Keys.Escape)) return;
            Main.keyState = keys;
            Main.blockKey = Keys.Escape.ToString();
        }
    }
}
