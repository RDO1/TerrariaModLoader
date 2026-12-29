// Draws an enlarged interface sharp instead of blurry, on the title screen as well.
//
// When a picture is drawn larger, the graphics card has to fill in extra pixels. The
// game lets it blend the colors next to each other, which looks blurry. The small
// program in SharpPixels.hlsl, which runs on the graphics card, does it differently:
//   - Pictures: every pixel becomes a sharp square.
//   - Letters: these stay smooth, but their edges are sharpened.
//
// Almost all of the game's pictures are made of 2x2 squares. Those become exactly 3x3
// at a UI Scale of 150% and 4x4 at 200%.

using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using TerrariaModLoader;

namespace SharpUI
{
    // The game starts every group of pictures with SpriteBatch.Begin, and tells it how
    // much to enlarge them. There are several versions of Begin, and all of them end up
    // in this one, so it is the only one to patch.
    [HarmonyPatch(typeof(SpriteBatch), "Begin", typeof(SpriteSortMode), typeof(BlendState), typeof(SamplerState),
        typeof(DepthStencilState), typeof(RasterizerState), typeof(Effect), typeof(Matrix))]
    static class InterfaceStart
    {
        // At 150%, the middle of a screen pixel is often exactly on the edge between two
        // pixels of a picture, and rounding picks either one. Moving everything by 1/64
        // of a pixel, too little to see, makes it always the same one. It also marks the
        // group as part of the interface, for the patch below.
        public const float Nudge = 1f / 64f;

        static void Prefix(ref Matrix transformMatrix)
        {
            // Only the interface is drawn with this matrix. The world has its own zoom.
            if (Main.UIScale <= 1f || transformMatrix != Main.UIScaleMatrix) return;

            transformMatrix.M41 = Nudge; // to the right
            transformMatrix.M42 = Nudge; // down
        }
    }

    // The game collects the pictures of a group, and this sends all the ones that use
    // the same file to the graphics card at once.
    [HarmonyPatch(typeof(SpriteBatch), "DrawPrimitives")]
    static class SharpPixels
    {
        static Effect effect;

        static void Prefix(Texture texture, SpriteSortMode ___sortMode, ref Matrix ___transformMatrix)
        {
            if (___transformMatrix.M41 != InterfaceStart.Nudge) return;

            GraphicsDevice device = texture.GraphicsDevice;
            bool text = texture.Format == SurfaceFormat.Dxt3; // only the fonts are stored like this

            // In this mode the game may use a graphics card program of its own, such as
            // for dyes. Keep that one, and only choose how to enlarge: nearest neighbour
            // (point) copies the closest pixel, linear blends.
            if (___sortMode == SpriteSortMode.Immediate)
            {
                device.SamplerStates[0] = text ? SamplerState.LinearClamp : SamplerState.PointClamp;
                return;
            }

            if (effect == null) effect = new Effect(device, Loader.Embedded("SharpPixels.fxb"));
            var picture = (Texture2D)texture;
            effect.Parameters["Size"].SetValue(new Vector2(picture.Width, picture.Height));
            effect.Parameters["Text"].SetValue(text ? 1f : 0f);
            effect.CurrentTechnique.Passes[0].Apply();
            device.SamplerStates[0] = SamplerState.LinearClamp;
        }
    }
}
