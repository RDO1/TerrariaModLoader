// Waves: smooths the movement in water that nobody touches.
//
// The game bends water back and forth, and makes it a bit brighter in some places. It gets
// both from a small picture of random spots, which slowly slides over the water. Stretched
// that far, the spots show up as blocks.
//
// So this makes a copy of that picture once, 4 times as large and with round spots. It also
// lets the surface move by parts of a pixel, instead of jumping from one to the next.

using System;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Shaders;

namespace FpsUnlocker
{
    static class WavesUnlocked
    {
        const int Larger = 4;        // times
        const float Round = 1.6f;    // how far each spot is spread out, in pixels of the small picture
        const int Reach = 5;         // how many of those pixels count, to each side
        const float Stronger = 1.6f; // spreading makes the spots weaker, so this makes up for it

        static Texture2D smooth;

        // The game has just set up its program for the waves, and is about to draw with it.
        [HarmonyPatch(typeof(WaterShaderData), "Apply")]
        static class UseSmoothSpots
        {
            static void Postfix(bool ____usingRenderTargets)
            {
                if (!Config.SmoothWaves || !FpsManager.Unlocked || !____usingRenderTargets) return; // false: the waves are off
                GraphicsDevice card = Main.instance.GraphicsDevice;
                if (smooth == null) smooth = Smooth((Texture2D)card.Textures[1]);
                card.Textures[1] = smooth;
                card.SamplerStates[0] = SamplerState.LinearClamp; // blend between the pixels of the screen
            }
        }

        static Texture2D Smooth(Texture2D spots)
        {
            var pixels = new Color[spots.Width * spots.Height];
            spots.GetData(pixels);
            // Red moves the water sideways, and green up and down. The other two aren't used.
            Vector2[] values = Array.ConvertAll(pixels, p => new Vector2(p.R, p.G) / 255f - new Vector2(0.25f));
            values = Spread(Spread(values, spots.Width), spots.Height);

            var picture = new Texture2D(Main.instance.GraphicsDevice, spots.Width * Larger, spots.Height * Larger);
            picture.SetData(Array.ConvertAll(values, v => new Color(new Vector3(v * Stronger + new Vector2(0.5f), 0f))));
            return picture;
        }

        // Makes each row longer. In the result, the columns are rows, so the second time does the other direction.
        static Vector2[] Spread(Vector2[] values, int width)
        {
            int height = values.Length / width;
            var result = new Vector2[values.Length * Larger];
            Parallel.For(0, width * Larger, x =>
            {
                float place = (x + 0.5f) / Larger - 0.5f, all = 0f;
                int first = (int)Math.Floor(place) - Reach + 1;
                for (int i = first; i < first + Reach * 2; i++)
                {
                    float share = (float)Math.Exp(-(i - place) * (i - place) / (2f * Round * Round));
                    all += share;
                    int column = (i + width) % width; // the picture repeats
                    for (int y = 0; y < height; y++) result[x * height + y] += values[y * width + column] * share;
                }
                for (int y = 0; y < height; y++) result[x * height + y] /= all;
            });
            return result;
        }
    }
}
