// Falling stars: draws them between 60 Hz ticks on the title screen and in the
// falling star minigame (creating a Zenith seed world).
//
// A falling star moves and spins by the same amount every tick, so its place
// between two ticks follows from its speed. It is moved only while it is being
// drawn, and put back right after.
//
// Needs FixAnimationSpeed: without it the stars move on every frame anyway.

using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Testing;

namespace FpsUnlocker
{
    [HarmonyPatch]
    static class StarUnlocked
    {
        const float SpinPerTick = 0.5f; // from Star.Update

        static uint lastTick;

        static Vector2 realPosition, drawnPosition, speed;
        static float realRotation, ticks;

        static Vector2 MovePerTick(Star star)
        {
            return star.fallSpeed * (Main.dayRate + 99) / 100f; // from Star.Update
        }

        // The game moves the stars after drawing the first frame of a tick.
        [HarmonyPatch(typeof(Star), "UpdateStars"), HarmonyPostfix]
        static void Remember()
        {
            lastTick = DetailedFPS.NonRepeatedFrameCount;
        }

        [HarmonyPatch(typeof(Main), "DrawStar"), HarmonyPrefix]
        static void Move(Star theStar, out bool __state)
        {
            __state = FpsManager.Unlocked && Config.SmoothStars && Config.FixAnimationSpeed
                && Main.gameMenu && theStar != null && theStar.falling;
            if (!__state) return;

            // How many ticks to move the star: forward if this tick hasn't moved
            // it yet, back if it has.
            ticks = FpsManager.TickProgress;
            if (lastTick == DetailedFPS.NonRepeatedFrameCount) ticks -= 1f;

            speed = MovePerTick(theStar);
            realPosition = theStar.position;
            realRotation = theStar.rotation;
            drawnPosition = realPosition + speed * ticks;
            theStar.position = drawnPosition;
            theStar.rotation += SpinPerTick * ticks;
        }

        // A finalizer runs even if drawing throws.
        [HarmonyPatch(typeof(Main), "DrawStar"), HarmonyFinalizer]
        static void PutBack(Star theStar, bool __state)
        {
            if (!__state) return;
            theStar.rotation = realRotation;

            // The game checks if you hit the star while drawing it. A hit star
            // flies off from where you saw it.
            Vector2 newSpeed = MovePerTick(theStar);
            theStar.position = newSpeed == speed ? realPosition : drawnPosition - newSpeed * ticks;
        }
    }
}
