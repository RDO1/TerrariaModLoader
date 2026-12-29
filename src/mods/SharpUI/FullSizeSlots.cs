// Draws the slots of the inventory at their full size.
//
// The game draws them at 85%. At a UI Scale of 200% that makes 3.4 pixels of each 2x2
// square, so some lines are 3 pixels thick and others 4. This enlarges the whole
// inventory by 100/85, so that the slots end up at exactly 200%. All of it grows, because
// the game has fixed places for everything around the slots.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Terraria;
using Terraria.GameContent.Creative;
using Terraria.GameContent.UI;
using Terraria.GameInput;
using Terraria.UI;

namespace SharpUI
{
    static class Enlarged
    {
        public const float SlotSize = 0.85f;
        public static bool Now;

        // The UI Scale from the settings, which the game writes to its settings file.
        static readonly FieldInfo Setting = AccessTools.Field(typeof(Main), "_uiScaleWanted");

        // The game has a limit for the UI Scale, so that everything fits on the screen.
        // Above it the slots stay at 85%.
        public static bool Fits
        {
            get { return Main.UIScale / SlotSize <= Main.instance.UIScaleMax; }
        }

        public static void Start()
        {
            if (Main.gameMenu || Now || !Fits) return;

            float setting = Main.UIScaleWanted;
            Main.UIScale /= SlotSize; // changes the setting as well
            Setting.SetValue(null, setting);
            Now = true;
        }

        public static void Stop()
        {
            if (!Now) return;
            Main.FixUIScale(); // back to the scale from the settings
            Now = false;
        }
    }

    // The interface is drawn in layers. These are the ones with something that has its
    // place next to the inventory.
    [HarmonyPatch(typeof(GameInterfaceLayer), "Draw")]
    static class FullSizeSlots
    {
        static readonly string[] Layers =
        {
            "Vanilla: Inventory", "Vanilla: Info Accessories Bar", "Vanilla: Settings Button",
            "Vanilla: Builder Accessories Bar"
        };

        static void Prefix(GameInterfaceLayer __instance)
        {
            // While the inventory is closed that is only the hotbar, see FullSizeHotbar.cs.
            string name = __instance.Name;
            if (Main.playerInventory ? Layers.Contains(name) : name == "Vanilla: Hotbar") Enlarged.Start();
        }

        // Unlike a Postfix, a Finalizer also runs after an error.
        static void Finalizer()
        {
            Enlarged.Stop();
        }
    }

    // The equipment moves down when the minimap is on. mH says how far, but in the scale
    // of the minimap, which isn't enlarged.
    [HarmonyPatch(typeof(Main), "DrawInventory")]
    static class EquipmentPlace
    {
        static void Prefix(ref int ___mH)
        {
            if (!Enlarged.Now) return;
            int lowest = Main.screenHeight - Main.instance.RecommendedEquipmentAreaPushUp;
            ___mH = Math.Min((int)(___mH * Enlarged.SlotSize), lowest);
        }
    }

    // Clicks are mostly handled while drawing, but the Journey menu and the crafting
    // window do it here. SetZoom_UI converts the place of the mouse to the UI Scale.
    [HarmonyPatch]
    static class WindowClicks
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CreativeUI), "Update");
            yield return AccessTools.Method(typeof(NewCraftingUI), "UpdateUI");
        }

        static void Prefix()
        {
            Enlarged.Start();
            PlayerInput.SetZoom_UI();
        }

        static void Finalizer()
        {
            Enlarged.Stop();
            PlayerInput.SetZoom_UI();
        }
    }

    // Scrolling through a chest or the crafting grid. This calls SetZoom_UI itself.
    [HarmonyPatch(typeof(Main), "DoScrollingInInventory")]
    static class Scrolling
    {
        static void Prefix()
        {
            Enlarged.Start();
        }

        static void Finalizer()
        {
            Enlarged.Stop();
        }
    }
}
