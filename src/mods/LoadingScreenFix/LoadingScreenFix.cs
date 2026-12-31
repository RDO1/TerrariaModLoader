// Fixes a bug of the normal game: the picture on the loading screen fades in with blotches.
//
// THIS CHANGES HOW THE NORMAL GAME LOOKS. It has nothing to do with FPS or the interface,
// so it is a mod of its own. Turn it off with "LoadingScreenFix = false" in
// Mods/TerrariaModLoader.cfg, for example if another mod changes the loading screen.
//
// The fade is still as long and as slow as in the normal game. This fixes four things:
//
//   1. The layers. The picture is made of three layers, and the game fades each one by itself.
//      Until the end they shine through each other, so the logo changes in another way than what
//      is behind it. This first puts the layers together into one finished picture, and then
//      fades that from black.
//   2. Blotches. A screen has 256 steps from black to full brightness, and the first half
//      of the fade only uses the 16 darkest ones. Each part of the picture is then rounded
//      to one of a few flat colors, and seems to spill over the screen when it jumps to the
//      next one. This lets a small program on the graphics card (SmoothFade.hlsl) fade the
//      picture with a fine mix of steps instead.
//   3. The music. The game counts drawn frames to know how far the fade is, but it freezes
//      for about a second while loading. The music plays on, so the picture falls behind.
//      This goes by the time instead, and lets the picture catch up.
//   4. The steps. The loading screen runs at 60 FPS, and gets a bit brighter on each frame. That
//      doesn't fit evenly into the 280 Hz of a fast monitor, or into a video of the screen: some
//      steps stay on longer, and others come two at a time. This runs it at the full frame rate,
//      and works out how bright the picture is at the exact moment of each frame.
//
// The game only uses DrawSplash on the loading screen, so this doesn't draw anything after that.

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
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static double last;            // when the last frame was drawn. All times here are in ticks, 60 a second
        static double place;           // how far the loading screen is
        static double musicStart;      // how far it was when the music started
        static float exact;            // how bright the picture is, from 0 to 1
        static int frame;
        static RenderTarget2D picture; // the three layers together, before the fade
        static Effect effect;

        static void Prefix(ref int ___splashCounter, Stopwatch ___splashTimer, bool ___quickSplash)
        {
            exact = 0;
            Main.instance.IsFixedTimeStep = !Main.instance.IsActive; // no more than 60 FPS behind another window

            // At most one tick per frame, and up to 3 extra to catch up, so the picture doesn't jump.
            // The game starts this timer together with the music. A quick loading screen has no music.
            double now = Now, passed = Math.Min(now - last, 1);
            last = now;
            place += passed;
            if (!___splashTimer.IsRunning) musicStart = place;
            else if (!___quickSplash)
            {
                double behind = musicStart + ___splashTimer.Elapsed.TotalSeconds * 60 - place;
                place += Math.Max(0, Math.Min(behind, passed * 3));
            }
            ___splashCounter = (int)place - 1; // the game adds 1
        }

        public static double Now
        {
            get { return clock.Elapsed.TotalSeconds * 60; }
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            var counter = AccessTools.Field(typeof(Main), "splashCounter");
            var newColor = AccessTools.Constructor(typeof(Color), new[] { typeof(int), typeof(int), typeof(int), typeof(int) });
            bool counted = false;
            string add = "AddPart";
            foreach (CodeInstruction line in code)
            {
                // Both fades end with "x 255", which is then rounded down to a whole number.
                if (line.LoadsConstant(255f)) yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(LoadingScreenFix), "Remember"));

                // The color that the three layers are drawn with, just before they are drawn.
                if (Equals(line.operand, newColor)) line.operand = AccessTools.Method(typeof(LoadingScreenFix), "StartPicture");

                yield return line;

                // How far each fade is, first the one in and then the one out, which counts down.
                if (line.LoadsField(counter)) counted = true;
                if (!counted || line.opcode != OpCodes.Conv_R4) continue;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(LoadingScreenFix), add));
                add = "TakePart";
                counted = false;
            }
        }

        // The game counts in whole ticks. This is the part of a tick that comes on top.
        static float AddPart(float ticks) { return ticks + (float)(place - (int)place); }
        static float TakePart(float ticks) { return ticks - (float)(place - (int)place); }

        static float Remember(float fade)
        {
            return exact = Math.Max(0, Math.Min(fade, 1));
        }

        // During a fade, draws the finished layers into one picture instead of on the screen.
        static void StartPicture(ref Color color, int red, int green, int blue, int solid)
        {
            color = new Color(red, green, blue, solid);
            if (exact <= 0 || exact >= 1) return;

            color = Color.White; // full brightness, and nothing shines through
            GraphicsDevice device = Main.spriteBatch.GraphicsDevice;
            int width = device.PresentationParameters.BackBufferWidth, height = device.PresentationParameters.BackBufferHeight;
            if (picture == null || picture.Width != width || picture.Height != height) picture = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None);
            device.SetRenderTarget(picture);
            device.Clear(Color.Black);
        }

        // Puts that picture on the screen, as bright as it should be.
        static void Postfix()
        {
            if (exact > 0 && exact < 1)
            {
                GraphicsDevice device = Main.spriteBatch.GraphicsDevice;
                device.SetRenderTarget(null);
                if (effect == null) effect = new Effect(device, Loader.Embedded("SmoothFade.fxb"));
                effect.Parameters["Brightness"].SetValue(exact);
                effect.Parameters["Frame"].SetValue(frame++ % 64);
                Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, null, null, effect);
                Main.spriteBatch.Draw(picture, Vector2.Zero, Color.White);
                Main.spriteBatch.End();
            }

            if (Main.showSplash) return;
            if (picture != null) picture.Dispose();
            if (effect != null) effect.Dispose();
        }
    }

    // The game now updates on every frame too. On the loading screen that is only
    // the volume of the music and the lights of the keyboard, so keep it at 60 a second.
    [HarmonyPatch(typeof(Main), "DoUpdate")]
    static class UpdateSpeed
    {
        static double next;

        static bool Prefix()
        {
            if (!Main.showSplash) return true;
            double now = LoadingScreenFix.Now;
            if (now < next) return false;
            next = Math.Max(next + 1, now);
            return true;
        }
    }
}
