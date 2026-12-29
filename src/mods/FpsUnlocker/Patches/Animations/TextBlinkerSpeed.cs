// Text blinker speed: the blinking "|" in text boxes. The game counts drawn
// frames and switches the "|" on or off about every 20, so at 240 FPS it
// blinked four times too fast.
//
// The game has three separate counters, so there are three patches. All do the
// same: on extra frames within a 60 Hz tick, take one off the counter before
// the game adds one, so it only moves on once per tick.

using HarmonyLib;
using Terraria;
using Terraria.GameContent.UI;

namespace FpsUnlocker
{
    // Chat, chest names, and the server IP, port and password.
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class TextBlinkerSpeed
    {
        static void Prefix(Main __instance, out int __state)
        {
            __state = __instance.textBlinkerCount;
            if (FpsManager.HoldAnimations) __instance.textBlinkerCount--;
        }

        // Also puts the counter back if no text box was open.
        static void Postfix(Main __instance, int __state)
        {
            if (FpsManager.HoldAnimations) __instance.textBlinkerCount = __state;
        }
    }

    // Signs.
    [HarmonyPatch(typeof(NPCChatPanel), "DrawText")]
    static class SignBlinkerSpeed
    {
        static void Prefix(ref int ___textBlinkerCount, out int __state)
        {
            __state = ___textBlinkerCount;
            if (FpsManager.HoldAnimations) ___textBlinkerCount--;
        }

        static void Postfix(ref int ___textBlinkerCount, int __state)
        {
            if (FpsManager.HoldAnimations) ___textBlinkerCount = __state;
        }
    }

    // Character and world creation, and search bars (crafting, duplication,
    // bestiary). The class is internal to the game, so it is named by text.
    [HarmonyPatch("Terraria.GameContent.UI.Elements.UITextBox", "DrawSelf")]
    static class TextBoxBlinkerSpeed
    {
        static void Prefix(ref int ____frameCount, out int __state)
        {
            __state = ____frameCount;
            if (FpsManager.HoldAnimations) ____frameCount--;
        }

        static void Postfix(ref int ____frameCount, int __state)
        {
            if (FpsManager.HoldAnimations) ____frameCount = __state;
        }
    }
}
