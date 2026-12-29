// Stars: draws the stars at night faster, and not at all inside caves.
//
// The game draws all 200 to 400 stars on every frame, also when you are in a
// cave and a black background covers all of them.
//
// There are four star pictures. The game goes through the stars in a random
// order, so the graphics card has to switch to another picture for almost every
// star. This sorts them by picture, so that only a few switches are left.

using System.Collections.Generic;
using HarmonyLib;
using Terraria;
using Terraria.GameInput;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main), "DrawStarsInBackground")]
    static class Stars
    {
        class ByPicture : IComparer<Star>
        {
            public int Compare(Star a, Star b) { return a.type.CompareTo(b.type); }
        }

        static readonly ByPicture byPicture = new ByPicture();

        // Returning false skips the stars.
        static bool Prefix()
        {
            // In the shimmer, the color of a star depends on its place in the list.
            if (!FpsManager.Unlocked || !Config.FastStars || Main.shimmerAlpha > 0f) return true;
            if (InsideCave()) return false;
            if (!Sorted()) System.Array.Sort(Main.star, 0, Main.numStars, byPicture);
            return true;
        }

        // True if the whole screen is in the area that Main.DrawBackgroundBlackFill
        // makes black. In the underworld you can see the sky in some places.
        static bool InsideCave()
        {
            if (Main.gameMenu) return false;
            // The game moves screenPosition while it draws the background.
            float top = Main.screenPosition.Y - Main.BackgroundViewMatrix.Translation.Y;
            float bottom = top + PlayerInput.RealScreenHeight;
            return top >= (Main.worldSurface + 2) * 16 && bottom <= (Main.UnderworldLayer - 2) * 16;
        }

        // False after the game has made new stars.
        static bool Sorted()
        {
            for (int i = 1; i < Main.numStars; i++)
                if (Main.star[i - 1].type > Main.star[i].type) return false;
            return true;
        }
    }
}
