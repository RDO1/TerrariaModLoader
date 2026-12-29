// Sun and moon speed: when you drag the sun or moon on the title screen and
// let go, it sinks back to its normal path. The game moves it one step per
// drawn frame, so at 240 FPS it fell four times too fast.
//
// This keeps only one step per 60 Hz tick, as in vanilla at 60 FPS.

using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main), "DrawSunAndMoon")]
    static class SunMoonSpeed
    {
        // How far the sun and moon are from their normal height.
        static void Prefix(out Point __state)
        {
            __state = new Point(Main.sunModY, Main.moonModY);
        }

        static void Postfix(Point __state)
        {
            // While you drag, the height comes from the mouse: keep that.
            if (!FpsManager.HoldAnimations || Main.alreadyGrabbingSunOrMoon) return;
            Main.sunModY = (short)__state.X;
            Main.moonModY = (short)__state.Y;
        }
    }
}
