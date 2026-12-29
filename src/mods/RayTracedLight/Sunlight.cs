// Sunlight: light that comes straight from the sun, with real shadows.
//
// Every point of the light looks toward the sun, where you see it on the screen. Shade.cs says
// what can be in the way, and Rays.hlsl finds out how much of it is. Relight.hlsl uses that for
// three things, each with its own setting:
//   Sunlight:      daylight gets brighter in the sun, and darker in the shade
//   Sunbeams:      the air lights up where the sun gets through, with shadows in between
//   LightBleeding: the sun shines around the edges of things at sunrise and sunset
//
// Solid blocks keep the daylight of the normal game, and walls keep their color. At night,
// in the rain, and when the sun leaves the screen, all of this fades out.

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace RayTracedLight
{
    static class Sunlight
    {
        public static float Strength; // 0 without any sun, 1 with all of it
        static float low;             // 0 at noon, 1 when the sun is close to the horizon

        // Whether the sun is up, and some of the screen is above the ground.
        public static bool CanShine
        {
            get
            {
                return Config.Sunlight + Config.Sunbeams + Config.LightBleeding > 0 && Main.dayTime && !Main.eclipse
                    && Main.ShouldDrawSurfaceBackground() && Main.screenPosition.Y / 16f < Main.worldSurface;
            }
        }

        public static void Update()
        {
            Strength = 0f;
            if (!CanShine) return;
            float place = Main.LastCelestialBodyPosition.X; // 0 is the left side of the screen, 1 the right side
            Strength = MathHelper.Clamp(Math.Min(place, 1f - place) / 0.08f, 0f, 1f) * (1f - Main.cloudAlpha);
            float height = (float)Math.Sin(Math.PI * Main.time / Main.dayLength);
            low = MathHelper.Clamp((0.6f - height) / 0.45f, 0f, 1f);
        }

        // Where the sun is in the world, in tiles.
        public static Vector2 Place
        {
            get
            {
                Vector2 onScreen = Main.ReverseGravitySupport(Main.LastCelestialBodyPosition * new Vector2(Main.ScreenSize.X, Main.ScreenSize.Y));
                return (Vector2.Transform(onScreen, Matrix.Invert(Main.Transform)) + Main.screenPosition) / 16f;
            }
        }

        // The color of daylight in the shade, compared to that of the normal game. Outside, light comes from
        // everywhere, not only from the sun, so it's just a little darker there.
        public static Vector3 InShade
        {
            get
            {
                Vector3 color = Vector3.Lerp(new Vector3(0.88f, 0.9f, 0.95f), new Vector3(0.9f, 0.93f, 1f), low);
                return Vector3.Max(Vector3.Lerp(Vector3.One, color, Config.Sunlight / 100f * Strength), Vector3.Zero);
            }
        }

        // How much of a torch's light daylight hides in the shade, 1 for all of it.
        public static float HidesTorches
        {
            get { return Math.Max(1f - MathHelper.Lerp(0.5f, 0.25f, low) * Config.Sunlight / 100f * Strength, 0f); }
        }

        // The colors for Relight.hlsl, for a picture with these corners, in pixels of the world.
        // inFront: the water in front of everything else, which gets no bleeding of its own.
        public static void SetUp(Effect shader, Vector2 topLeft, Vector2 bottomRight, bool inFront)
        {
            Vector3 sky = Main.tileColor.ToVector3();
            float sunlight = Config.Sunlight / 100f * Strength, beams = Config.Sunbeams / 100f * Strength;
            float bleeding = inFront ? 0f : Config.LightBleeding / 100f * Strength * low;
            Vector3 inSun = Vector3.Lerp(new Vector3(1.2f, 1.12f, 0.98f), new Vector3(2.4f, 1.8f, 1.35f), low);
            // Much brighter than 1, and bright things like palm trees would turn into one flat color.
            inSun /= Math.Max(TileLights.Strength(sky * inSun) / 1.2f, 1f);

            shader.Parameters["InSun"].SetValue(Vector3.Lerp(Vector3.One, inSun, sunlight));
            shader.Parameters["InShade"].SetValue(InShade);
            shader.Parameters["Straight"].SetValue(sky * inSun.Y * 0.4f * sunlight);
            shader.Parameters["Outside"].SetValue(Math.Max(TileLights.Strength(sky), 0.01f));
            shader.Parameters["Beams"].SetValue(new Vector4(Vector3.Lerp(new Vector3(1f, 0.97f, 0.85f), new Vector3(1f, 0.76f, 0.68f), low), beams * 0.24f));
            shader.Parameters["Shadows"].SetValue(Math.Min(beams * 0.4f, 0.8f));
            // The game measures there how much of the sun it can see. The beams would count as a
            // cloud, which makes the flare that it draws at sunrise and sunset weaker.
            shader.Parameters["AroundSun"].SetValue(1f - low * 1.4f);
            shader.Parameters["Bleeding"].SetValue(new Vector3(1f, 0.62f, 0.25f) * bleeding);
            shader.Parameters["SunPlace"].SetValue((Place * 16f - topLeft) / (bottomRight - topLeft));
            shader.Parameters["Size"].SetValue(new Vector2(bottomRight.X - topLeft.X, Math.Abs(bottomRight.Y - topLeft.Y)));
            shader.Parameters["Screen"].SetValue(new Vector2(Main.ScreenSize.X, Main.ScreenSize.Y) / Main.GameViewMatrix.Zoom.X);
            shader.Parameters["InFront"].SetValue(inFront ? 1f : 0f);
        }

        // How much of the sun isn't covered by the background, clouds or trees: one pixel, which
        // the game keeps for the rays that it draws itself.
        public static Texture2D InView
        {
            get { return Main.HorizonHelper.SunVisibilityEnabled ? Main.HorizonHelper.SunVisibilityPixelTexture : Shaders.White; }
        }
    }
}
