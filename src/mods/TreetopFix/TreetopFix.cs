// Fixes a bug of the normal game: a thin gap between treetops and their trunks.
//
// THIS CHANGES HOW THE NORMAL GAME LOOKS. It has nothing to do with FPS or the interface,
// so it is a mod of its own. Turn it off with "TreetopFix = false" in
// Mods/TerrariaModLoader.cfg, for example if another mod changes how plants are drawn.
//
// Around sunrise and sunset, the game draws treetops, branches and other plants with a
// special program for the graphics card, which adds the light of the low sun. The numbers
// that say where on the screen they go are half a pixel too far to the left and up. The
// trunks are drawn without that program, so they stay in place, and at some zoom levels
// the sky shows through in between.
//
// This works out those numbers without the half pixel. Once the game does that itself,
// this changes nothing anymore and can be removed.

using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Shaders;

namespace TreetopFix
{
    [HarmonyPatch(typeof(MiscShaderData), "UseSpriteTransformMatrix")]
    static class TreetopFix
    {
        static void Postfix(MiscShaderData __instance, Matrix? transform, ref Matrix? ____transformMatrix)
        {
            // Only plants. The game uses the same method for the sky and a menu.
            MiscShaderData plants;
            if (transform == null || !GameShaders.Misc.TryGetValue("LitNature", out plants) || __instance != plants) return;

            // From a place in the world to a place on the screen, and from there to the
            // -1 to 1 that the graphics card wants.
            Viewport screen = Main.graphics.GraphicsDevice.Viewport;
            ____transformMatrix = transform.Value * Matrix.CreateOrthographicOffCenter(0, screen.Width, screen.Height, 0, 0, 1);
        }
    }
}
