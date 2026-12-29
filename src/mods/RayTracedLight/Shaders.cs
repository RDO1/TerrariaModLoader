// Shaders: the small programs for the graphics card, from Rays.hlsl and Relight.hlsl.

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using TerrariaModLoader;

namespace RayTracedLight
{
    static class Shaders
    {
        public static readonly Effect Rays, Relight;
        public static readonly Texture2D White, Empty; // one pixel, for when there is nothing to read
        static readonly SpriteBatch batch;

        // Runs when one of those is first needed. While the game loads, that would be too early.
        static Shaders()
        {
            Rays = Load("Rays.fxb");
            Relight = Load("Relight.fxb");
            White = Pixel(Color.White);
            Empty = Pixel(Color.Transparent);
            batch = new SpriteBatch(Card);
        }

        static GraphicsDevice Card { get { return Main.instance.GraphicsDevice; } }

        // The game has this too, but that would need one more of its libraries to compile.
        public static Vector2 Size(this Rectangle area)
        {
            return new Vector2(area.Width, area.Height);
        }

        static Effect Load(string name)
        {
            return new Effect(Card, Loader.Embedded(name));
        }

        static Texture2D Pixel(Color color)
        {
            var picture = new Texture2D(Card, 1, 1);
            picture.SetData(new[] { color });
            return picture;
        }

        // Runs a shader for every one of these pixels of a picture. from: the pictures it reads.
        public static void Run(Effect shader, RenderTarget2D picture, Rectangle pixels, params Texture2D[] from)
        {
            Card.SetRenderTarget(picture);
            Draw(shader, BlendState.Opaque, Matrix.Identity, pixels, from);
        }

        // The same for the picture that the game is drawing in now, on top of what is there.
        public static void Draw(Effect shader, BlendState blend, Matrix zoom, Rectangle pixels, params Texture2D[] from)
        {
            batch.Begin(SpriteSortMode.Deferred, blend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, shader, zoom);
            batch.Draw(from[0], pixels, Color.White);
            for (int i = 1; i < from.Length; i++)
            {
                Card.Textures[i] = from[i];
                Card.SamplerStates[i] = SamplerState.LinearClamp; // blend between pixels
            }
            batch.End(); // this is when it runs
            for (int i = 1; i < from.Length; i++) Card.Textures[i] = null;
        }
    }
}
