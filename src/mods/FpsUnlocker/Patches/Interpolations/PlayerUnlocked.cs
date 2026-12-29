// Player: draws your character between its last two 60 Hz positions.
//
// The character is moved once the camera is set, and put back when the frame
// is drawn, so gameplay never sees the smooth position.

using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main))]
    static class PlayerUnlocked
    {
        static Vector2 previous, current;
        static int lastPlayer = -1;

        static bool moved;
        static Vector2 real, drawn;

        [HarmonyPatch("DoDraw_UpdateCameraPosition"), HarmonyPostfix]
        static void Move()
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
            if (Vector2.Distance(previous, current) > Config.SnapDistance) return;

            real = player.position;
            player.position += Vector2.Lerp(previous, current, FpsManager.TickProgress) - current;
            drawn = player.position;
            moved = true;
        }

        // A finalizer runs even if drawing throws.
        [HarmonyPatch("DoDraw"), HarmonyFinalizer]
        static void PutBack()
        {
            if (!moved) return;
            moved = false;
            // A click on the map can teleport you while drawing: keep that.
            if (Main.LocalPlayer.position == drawn) Main.LocalPlayer.position = real;
        }
    }
}
