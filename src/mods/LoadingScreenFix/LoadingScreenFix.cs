// Fixes a bug of the normal game: the picture on the loading screen fades in with blotches.
//
// THIS CHANGES HOW THE NORMAL GAME LOOKS. It has nothing to do with FPS or the interface,
// so it is a mod of its own. Turn it off with "LoadingScreenFix = false" in
// Mods/TerrariaModLoader.cfg, for example if another mod changes the loading screen.
//
// The slow fade itself stays as it is, also that the logo looks pale until the end, because the
// layers shine through each other. This fixes two things:
//
//   1. Blotches. A screen has 256 steps from black to full brightness, and the first half
//      of the fade only uses the 16 darkest ones. Each part of the picture is then rounded
//      to one of a few flat colors, and seems to spill over the screen when it jumps to the
//      next one. This draws the three layers of the picture together at full brightness, and
//      lets a small program on the graphics card (SmoothFade.hlsl) fade them with a fine mix
//      of steps instead.
//   2. The music. The game counts drawn frames to know how far the fade is, but it freezes
//      for about a second while loading. The music plays on, so the picture falls behind.
//      This lets the picture catch up.
//
// The game only uses DrawSplash on the loading screen, so this never runs after that.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using TerrariaModLoader;

namespace LoadingScreenFix
{
    [HarmonyPatch(typeof(Main), "DrawSplash")]
    static class LoadingScreenFix
    {
        static int musicStart;         // the frame on which the music started
        static float exact;            // how bright the picture is, from 0 to 1
        static RenderTarget2D picture; // the three layers together, before the fade
        static Effect effect;

        static void Prefix(ref int ___splashCounter, Stopwatch ___splashTimer, bool ___quickSplash)
        {
            exact = 0;

            // The game starts this timer together with the music. Up to 3 frames extra at a
            // time, so the picture doesn't jump. A quick loading screen has no music.
            if (!___splashTimer.IsRunning) musicStart = ___splashCounter;
            else if (!___quickSplash)
            {
                int behind = musicStart + (int)(___splashTimer.Elapsed.TotalSeconds * 60) - ___splashCounter;
                ___splashCounter += Math.Max(0, Math.Min(behind, 3));
            }
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            var newColor = AccessTools.Constructor(typeof(Color), new[] { typeof(int), typeof(int), typeof(int), typeof(int) });
            foreach (CodeInstruction line in code)
            {
                // Both fades end with "x 255", which is then rounded down to a whole number.
                if (line.LoadsConstant(255f)) yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(LoadingScreenFix), "Remember"));

                // The color that the three layers are drawn with, just before they are drawn.
                if (Equals(line.operand, newColor)) line.operand = AccessTools.Method(typeof(LoadingScreenFix), "StartPicture");

                yield return line;
            }
        }

        static float Remember(float fade)
        {
            exact = fade;
            return fade;
        }

        // During a fade, draws the layers at full brightness into a picture instead of on the screen.
        static void StartPicture(ref Color color, int red, int green, int blue, int solid)
        {
            color = new Color(red, green, blue, solid);
            if (exact <= 0 || exact >= 1) return;

            // The last number is how much a layer covers the ones behind it, as in the normal game. Where
            // they shine through, the colors add up to more than 1, so the picture has to have room for that.
            color = new Color(255, 255, 255, (int)(exact * 255 + 0.5f));
            GraphicsDevice device = Main.spriteBatch.GraphicsDevice;
            int width = device.PresentationParameters.BackBufferWidth, height = device.PresentationParameters.BackBufferHeight;
            if (picture == null || picture.Width != width || picture.Height != height) picture = new RenderTarget2D(device, width, height, false, SurfaceFormat.HalfVector4, DepthFormat.None);
            device.SetRenderTarget(picture);
            device.Clear(Color.Black);
        }

        // Puts that picture on the screen, as bright as it should be.
        static void Postfix(int ___splashCounter)
        {
            if (exact > 0 && exact < 1)
            {
                GraphicsDevice device = Main.spriteBatch.GraphicsDevice;
                device.SetRenderTarget(null);
                if (effect == null) effect = new Effect(device, Loader.Embedded("SmoothFade.fxb"));
                effect.Parameters["Brightness"].SetValue(exact);
                effect.Parameters["Frame"].SetValue(___splashCounter % 64);
                Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, null, null, effect);
                Main.spriteBatch.Draw(picture, Vector2.Zero, Color.White);
                Main.spriteBatch.End();
            }

            if (Main.showSplash) return;
            if (picture != null) picture.Dispose();
            if (effect != null) effect.Dispose();
        }
    }
}
