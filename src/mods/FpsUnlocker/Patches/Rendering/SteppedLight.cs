// Stepped light: the light steps of the normal game, for BlockLight.cs and
// CaveBackground.cs when SmoothBlockLight = false.
//
// The game makes these steps by cutting each 16x16 square into 4 or 9 pieces,
// which is what makes it slow. This gives the graphics card the light of every
// tile on screen as a small picture, with one pixel for each tile. A small
// program on the graphics card (a shader) then works out the steps while it
// draws the square in one piece.

using System;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using TerrariaModLoader;

namespace FpsUnlocker
{
    class SteppedLight
    {
        const int Size = 512; // tiles, the same number as in SteppedLight.hlsl

        // Squares drawn in this color get the stepped light. Shiny blocks reflect
        // some colors more than others, and gemspark blocks glow a little. The
        // game itself never uses such a low alpha with these colors.
        public static Color Mark(Vector3 shine, bool glow)
        {
            return new Color((int)(shine.X * 100f + 0.5f), (int)(shine.Y * 100f + 0.5f), (int)(shine.Z * 100f + 0.5f), glow ? 2 : 1);
        }

        // The same for a block that a potion lights up.
        public static Color Mark(Color mark, byte potion)
        {
            mark.A += (byte)(potion * 2);
            return mark;
        }

        readonly Vector4 limits;
        readonly float brightness;
        Texture2D picture;
        Effect shader;
        Color[] lights = new Color[0];

        // The first three are the game's own limits: a tile with more light than
        // cutIn4 or cutIn9 is cut into that many pieces, and one with at least
        // the light of whole is not cut.
        public SteppedLight(int cutIn4, int cutIn9, int whole, float brightness)
        {
            limits = new Vector4(cutIn4, cutIn9, whole, 0f);
            this.brightness = brightness;
        }

        // What the caves need to know about a tile besides its light. Blocks don't
        // spread their light into the 9 pieces of the tiles around them, and
        // nothing is drawn on a hidden tile. It is sent along as the alpha.
        public static byte Alpha(bool block, bool hidden)
        {
            return (byte)(block ? hidden ? 64 : 0 : hidden ? 192 : 255);
        }

        // Works out the light of all tiles in this area, on all CPU threads.
        // getAlpha is for the caves, see above.
        public void Prepare(int left, int top, int width, int height, Func<int, int, Color, byte> getAlpha = null)
        {
            width = Math.Min(width, Size);
            height = Math.Min(height, Size - 1); // the last row has the potion colors
            if (lights.Length < width * height) lights = new Color[width * height];
            Parallel.For(0, height, y =>
            {
                for (int x = 0; x < width; x++)
                {
                    Color light = Lighting.GetColor(left + x, top + y);
                    if (getAlpha != null) light.A = getAlpha(left + x, top + y, light);
                    lights[y * width + x] = light;
                }
            });

            if (picture == null)
            {
                picture = new Texture2D(Main.instance.GraphicsDevice, Size, Size);
                shader = new Effect(Main.instance.GraphicsDevice, Loader.Embedded("SteppedLight.fxb"));
                picture.SetData(0, new Rectangle(0, Size - 1, PotionLight.Colors.Length, 1), PotionLight.Colors, 0, PotionLight.Colors.Length);
            }
            picture.SetData(0, new Rectangle(0, 0, width, height), lights, 0, width * height);
        }

        // Uses the shader for what is drawn next. start is the place on screen
        // of the first tile given to Prepare.
        public void Use(Vector2 start)
        {
            shader.Parameters["Start"].SetValue(start);
            shader.Parameters["Limits"].SetValue(limits);
            shader.Parameters["Brightness"].SetValue(brightness);
            shader.CurrentTechnique.Passes[0].Apply();
            Main.instance.GraphicsDevice.Textures[1] = picture;
        }
    }
}
