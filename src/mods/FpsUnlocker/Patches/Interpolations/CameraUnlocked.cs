// Camera: follows your character between its last two 60 Hz positions, which
// puts the view up to one tick (16.7 ms) behind.
//
// The game works out the camera from the player's position, so that position
// is moved just for the calculation, and put back right after.

using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main))]
    static class CameraUnlocked
    {
        static Vector2 previous, current;
        static int lastPlayer = -1;

        // How far to move the player. Zero except while the camera is updated.
        static Vector2 offset;

        [HarmonyPatch("DoDraw_UpdateCameraPosition"), HarmonyPrefix]
        static void Begin()
        {
            if (!FpsManager.Unlocked || !Config.SmoothMovement || Main.gameMenu)
            {
                lastPlayer = -1;
                return;
            }

            // Where your character appears: the game adds gfxOffY when drawing,
            // to soften steps up or down blocks.
            Player player = Main.LocalPlayer;
            Vector2 position = player.Bottom + new Vector2(0f, player.gfxOffY);

            if (Main.myPlayer != lastPlayer) previous = current = position;
            else if (!FpsManager.ExtraFrame)
            {
                previous = current;
                current = position;
            }
            lastPlayer = Main.myPlayer;

            // Teleports, respawns and the like: jump, don't glide.
            if (Vector2.Distance(previous, current) <= Config.SnapDistance)
                offset = Vector2.Lerp(previous, current, FpsManager.TickProgress) - current;
        }

        [HarmonyPatch("DoDraw_UpdateCameraPosition"), HarmonyFinalizer]
        static void End()
        {
            offset = Vector2.Zero;
        }

        [HarmonyPatch("PlayerFocusedScreenPosition"), HarmonyPrefix]
        static void Move(out Vector2 __state)
        {
            __state = Main.LocalPlayer.position;
            Main.LocalPlayer.position += offset;
        }

        [HarmonyPatch("PlayerFocusedScreenPosition"), HarmonyFinalizer]
        static void PutBack(Vector2 __state)
        {
            Main.LocalPlayer.position = __state;
        }
    }
}
