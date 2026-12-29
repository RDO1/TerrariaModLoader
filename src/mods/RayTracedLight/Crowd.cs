// Crowd: how much brighter a light has to be than its tile, for the rays.
//
// A single torch has to light up a whole cave, so it needs to be a lot brighter than one
// tile on the screen can be. In the normal game only the brightest light counts, so 9 of
// them next to each other are no brighter than 1. For the rays they add up. So the light
// is shared between those: each of the 9 tiles of a chandelier gets a 9th.
//
// To find out quickly how much light there is around a place, this makes a table with the
// sum of everything above and to the left of each tile. The sum of any rectangle then takes
// just 4 numbers from the table, one for each corner.

using System;
using Microsoft.Xna.Framework;

namespace RayTracedLight
{
    class Crowd
    {
        public const float Torch = 30f;

        float[] strengths = new float[0]; // of the light in each tile, row after row
        double[] sums;
        int width, height;

        // Starts again without any light. Fill in the numbers this returns, and then use Count.
        public float[] Clear(Rectangle area)
        {
            width = area.Width;
            height = area.Height;
            if (strengths.Length != width * height)
            {
                strengths = new float[width * height];
                sums = new double[(width + 1) * (height + 1)];
            }
            Array.Clear(strengths, 0, strengths.Length);
            return strengths;
        }

        public void Count()
        {
            for (int y = 0; y < height; y++)
            {
                double row = 0;
                int above = y * (width + 1), below = above + width + 1;
                for (int x = 0; x < width; x++)
                {
                    row += strengths[y * width + x];
                    sums[below + x + 1] = sums[above + x + 1] + row;
                }
            }
        }

        // The place doesn't have to be the middle of a tile, so this changes smoothly when a light moves.
        public float Boost(Vector2 place, float strength, float few = 1f)
        {
            float near = Math.Max(Around(place, 3.5f) / strength / few, 1f);
            float far = Math.Max(Around(place, 8.5f) / strength / few - near, 0f) / 20f;
            // Weak lights get less, as close by they would look as bright as a torch.
            return Math.Max(Torch * Math.Min(strength, 1f) / (near * (1f + far * far)), 0.25f);
        }

        // All the light in a square around a place.
        public float Around(Vector2 place, float distance)
        {
            float left = place.X - distance, right = place.X + distance;
            float top = place.Y - distance, bottom = place.Y + distance;
            return (float)(Sum(right, bottom) - Sum(left, bottom) - Sum(right, top) + Sum(left, top));
        }

        double Sum(float x, float y)
        {
            x = MathHelper.Clamp(x, 0f, width);
            y = MathHelper.Clamp(y, 0f, height);
            int left = Math.Min((int)x, width - 1), top = Math.Min((int)y, height - 1);
            int i = top * (width + 1) + left, below = i + width + 1;
            x -= left;
            y -= top;
            return (sums[i] * (1f - x) + sums[i + 1] * x) * (1f - y) + (sums[below] * (1f - x) + sums[below + 1] * x) * y;
        }
    }
}
