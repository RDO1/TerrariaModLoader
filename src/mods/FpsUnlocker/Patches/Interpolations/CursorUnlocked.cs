// Cursor: draws the mouse cursor where the mouse is now, not where it was at
// the last 60 Hz tick. What hangs on the cursor (held item, item icon,
// tooltip) moves with it.
//
// Only the drawing changes. Clicks, aiming and hovering still use the
// position from the tick, as in vanilla.

using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;

namespace FpsUnlocker
{
    [HarmonyPatch]
    static class CursorUnlocked
    {
        static int frame;
        static Point mouse;

        // Everything that draws at Main.mouseX and mouseY.
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Main), "DrawCursor");
            yield return AccessTools.Method(typeof(Main), "DrawThickCursor");                    // cursor border
            yield return AccessTools.Method(typeof(Main), "DrawInterface_36_Cursor");            // special cursors
            yield return AccessTools.Method(typeof(Main), "DrawInterface_38_MouseCarriedObject"); // held item
            yield return AccessTools.Method(typeof(Main), "DrawInterface_40_InteractItemIcon");  // item icon
            yield return AccessTools.Method(typeof(Main), "MouseTextInner");                     // tooltip
            yield return AccessTools.Method(typeof(Utils), "DrawCursorSingle");                  // camera mode
        }

        static void Prefix(out Point __state)
        {
            __state = new Point(Main.mouseX, Main.mouseY);
            if (!FpsManager.Unlocked || !Config.SmoothCursor || !FocusHelper.AllowInputProcessing) return;

            // Leave the cursor alone when something else, like a gamepad, placed it.
            Point tick = ToScreen(PlayerInput.MouseInfo);
            if (tick != new Point(PlayerInput.MouseX, PlayerInput.MouseY) || WithoutZoom(tick, Main.UIScale) != __state) return;

            // Read the mouse once per frame, so all the parts stay together.
            if (frame != FpsManager.Frame)
            {
                frame = FpsManager.Frame;
                mouse = ToScreen(Mouse.GetState());
            }
            Point now = WithoutZoom(mouse, Main.UIScale);
            Main.mouseX = now.X;
            Main.mouseY = now.Y;
        }

        static void Finalizer(Point __state)
        {
            Main.mouseX = __state.X;
            Main.mouseY = __state.Y;
        }

        // The same rounding as PlayerInput.MouseInput.
        public static Point ToScreen(MouseState state)
        {
            return new Point((int)(state.X * PlayerInput.RawMouseScale.X), (int)(state.Y * PlayerInput.RawMouseScale.Y));
        }

        // The same rounding as PlayerInput.SetZoom_UI and SetZoom_Background.
        public static Point WithoutZoom(Point p, float zoom)
        {
            float scale = 1f / zoom;
            return new Point((int)(p.X * scale), (int)(p.Y * scale));
        }
    }
}
