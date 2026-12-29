// Corner light: smooth light for everything that is drawn in 16x16 squares, for
// BlockLight.cs and CaveBackground.cs.
//
// The game lights a square by its four corners, and works out all four again for
// each square. But neighboring squares share their corners, so this works out
// every corner on screen just once, on all CPU threads.

using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics;

namespace FpsUnlocker
{
    class CornerLight
    {
        int left, top; // the tile the first corner belongs to
        Color[,] corners = new Color[0, 0]; // light at the top left corner of each tile

        public void Prepare(int left, int top, int width, int height, float brightness = 1f)
        {
            this.left = left;
            this.top = top;
            if (corners.GetLength(0) < width + 2 || corners.GetLength(1) < height + 2)
                corners = new Color[width + 2, height + 2];

            // Every second tile in every second column covers all corners.
            Parallel.For(0, width / 2 + 1, column =>
            {
                int x = column * 2;
                for (int y = 0; y <= height; y += 2)
                {
                    VertexColors light;
                    Lighting.GetCornerColors(left + x, top + y, out light, brightness);
                    corners[x, y] = light.TopLeftColor;
                    corners[x + 1, y] = light.TopRightColor;
                    corners[x, y + 1] = light.BottomLeftColor;
                    corners[x + 1, y + 1] = light.BottomRightColor;
                }
            });
        }

        public VertexColors Get(int tileX, int tileY)
        {
            int x = tileX - left, y = tileY - top;
            VertexColors light;
            light.TopLeftColor = corners[x, y];
            light.TopRightColor = corners[x + 1, y];
            light.BottomLeftColor = corners[x, y + 1];
            light.BottomRightColor = corners[x + 1, y + 1];
            return light;
        }
    }
}
