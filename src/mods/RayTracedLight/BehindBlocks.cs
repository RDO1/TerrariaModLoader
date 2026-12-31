// Behind blocks: the lava and shimmer that can be seen past the edges of blocks.
//
// Next to a liquid, the game also draws a piece of it behind each block. That fills up the open half of a
// sloped block, and the small gaps in the outline of others. The game draws those pieces together with the
// blocks. Then they would get the light of a block too, and be darker than the lava around them. So this has
// the game draw them together with the liquids in front, and then cuts out the shape of the blocks.

using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.Graphics;

namespace RayTracedLight
{
    static class BehindBlocks
    {
        const int Lava = 1, Shimmer = 14; // the numbers of their pictures

        public static List<Point> Places = new List<Point>(); // the blocks next to lava or shimmer, from TileLights.cs
        static bool inFront; // whether the liquids in front are being drawn, instead of the blocks

        delegate void DrawPiece(TileDrawing drawing, bool solidLayer, int waterStyle, Vector2 screen, Vector2 offset, int x, int y, Tile tile);
        static readonly DrawPiece drawPiece = AccessTools.MethodDelegate<DrawPiece>(AccessTools.Method(typeof(TileDrawing), "DrawTile_LiquidBehindTile"));

        // For cutting out: takes away what is there already, as far as the new picture covers it.
        static readonly BlendState cut = new BlendState
        {
            ColorSourceBlend = Blend.Zero, ColorDestinationBlend = Blend.InverseSourceAlpha,
            AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.InverseSourceAlpha,
        };
        static readonly FieldInfo blocks = AccessTools.Field(typeof(Main), "tileTarget"); // the picture of the blocks
        static SpriteBatch batch;

        [HarmonyPatch(typeof(Main), "DrawLiquid")]
        static class WithTheLiquids
        {
            static void Postfix(bool bg, bool waterOnly)
            {
                if (bg || waterOnly || !EvenLight.On || Places.Count == 0) return;
                var offset = new Vector2(Main.offScreenRange);
                inFront = true;
                Main.tileBatch.Restart();
                foreach (Point place in Places)
                    drawPiece(Main.instance.TilesRenderer, true, -1, Main.screenPosition, offset, place.X, place.Y, Main.tile[place.X, place.Y]);
                Main.tileBatch.End();
                inFront = false;

                if (batch == null) batch = new SpriteBatch(Main.instance.GraphicsDevice);
                var picture = (WorldSceneLayerTarget)blocks.GetValue(null);
                batch.Begin(SpriteSortMode.Deferred, cut, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
                foreach (Point place in Places)
                {
                    Vector2 corner = new Vector2(place.X, place.Y) * 16f, from = corner - picture.Position;
                    batch.Draw(picture.Texture, corner - Main.screenPosition + offset, new Rectangle((int)from.X, (int)from.Y, 16, 16), Color.White);
                }
                batch.End();
            }
        }

        // The game calls this for each of those pieces. Returning false skips it.
        [HarmonyPatch(typeof(TileDrawing), "DrawPartialLiquid")]
        static class Piece
        {
            static bool Prefix(bool behindBlocks, int liquidType)
            {
                return behindBlocks || !EvenLight.On || inFront == (liquidType == Lava || liquidType == Shimmer);
            }
        }
    }
}
