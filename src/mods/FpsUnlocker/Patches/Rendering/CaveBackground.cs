// Cave background: draws the background of the caves with far fewer pieces.
//
// The game cuts every lit 16x16 square of it into 4 or 9 pieces, each with its
// own flat color, to make the light look smooth. In a bright cave that is up to
// 100,000 pieces, all prepared on one CPU thread, and one of the two heavy
// frames is mostly spent on them.
//
// With SmoothBlockLight = false, this draws the whole background picture as one
// piece, again and again until the screen is full. SteppedLight.cs lights it in the
// game's own steps, and leaves out the squares that are behind walls.
//
// With SmoothBlockLight = true, this draws each square as one piece, prepared on
// all CPU threads, and lets the graphics card blend the light between its corners.
// The game always draws the layer just below the surface that way, so for that one
// the setting makes no difference.
//
// When you walk into another kind of cave, like a mushroom cave, the old background
// fades out on top of the new one. This draws both.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics;

namespace FpsUnlocker
{
    [HarmonyPatch]
    static class CaveBackground
    {
        const int Square = 16;             // pixels
        const int Rows = 6;                // squares in the background picture before it repeats
        const int SquaresPerDraw = 8192;   // the most one drawing call can number its corners for
        const float Dimming = 0.9f;        // the game draws the background a bit darker

        // One for each layer, because both can be on screen at the same time.
        static readonly SteppedLight caveSteps = new SteppedLight(40, 140, 230, Dimming);
        static readonly SteppedLight lavaSteps = new SteppedLight(60, 210, 230, Dimming);

        static bool dirt, lava; // the layer being drawn: just below the surface, the deepest caves, or neither
        static bool stepped; // draw whole pictures with SteppedLight.cs, instead of single squares
        static int pictureColumns; // squares next to each other before the picture repeats
        static readonly CornerLight cornerLight = new CornerLight();
        static Vector2 drawOffset;
        static VertexPositionColorTexture[] corners = new VertexPositionColorTexture[0];
        static readonly short[] triangles = MakeTriangles();

        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Main), "DrawBackground_DirtBackground"); // just below the surface
            yield return AccessTools.Method(typeof(Main), "DrawBackground_DrawRockLayer");
            yield return AccessTools.Method(typeof(Main), "DrawBackground_DrawMagmaLayer"); // the deepest caves
        }

        static void Prefix(MethodBase __originalMethod, ref Vector2 drawOffset)
        {
            dirt = __originalMethod.Name == "DrawBackground_DirtBackground";
            lava = __originalMethod.Name == "DrawBackground_DrawMagmaLayer";
            CaveBackground.drawOffset = drawOffset;
        }

        // The game first works out where the background starts and how often it
        // repeats, then loops over the squares while loop < bgLoops. This takes
        // the place of that bgLoops: it draws all squares and ends the loop. The layer
        // just below the surface has a second loop like that, for the old background.
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, MethodBase original)
        {
            int loop = 0, loops = original.Name == "DrawBackground_DirtBackground" ? 2 : 1;
            foreach (CodeInstruction line in code)
            {
                if (loop < loops && line.LoadsField(AccessTools.Field(typeof(Main), "bgLoops")))
                {
                    yield return CodeInstruction.Call(typeof(CaveBackground), loop == 0 ? "DrawAll" : "DrawOld").MoveLabelsFrom(line);
                    loop++;
                }
                else yield return line;
            }
        }

        static readonly FieldInfo startX = AccessTools.Field(typeof(Main), "bgStartX");
        static readonly FieldInfo startY = AccessTools.Field(typeof(Main), "bgStartY");
        static readonly FieldInfo loopsX = AccessTools.Field(typeof(Main), "bgLoops");
        static readonly FieldInfo loopsY = AccessTools.Field(typeof(Main), "bgLoopsY");
        static readonly FieldInfo pictures = AccessTools.Field(typeof(Main), "_drawBackground_backTexture");
        static readonly FieldInfo oldPictures = AccessTools.Field(typeof(Main), "_drawBackground_oldBackTexture");
        static readonly Array backgrounds = Textures.List("Background");

        // Shimmer is left to the game.
        static bool Active
        {
            get { return FpsManager.Unlocked && Config.FastCaveBackground && !Main.drawToScreen && Lighting.NotRetro && Main.shimmerAlpha == 0f; }
        }

        static int DrawAll(Main main)
        {
            stepped = !Config.SmoothBlockLight && !dirt;
            if (!Active || !Draw(main, pictures, 1f)) return (int)loopsX.GetValue(main);
            if (!dirt && !lava) DrawOld(main); // the lava doesn't fade
            return 0;
        }

        static int DrawOld(Main main)
        {
            stepped = false;
            if (Main.ugBackTransition == 0f) return 0;
            return Active && Draw(main, oldPictures, Main.ugBackTransition) ? 0 : (int)loopsX.GetValue(main);
        }

        // Returns false for a picture that this can't draw. Strength is 1 for a solid background, and less for one that fades.
        static bool Draw(Main main, FieldInfo pictures, float strength)
        {
            Texture2D texture = Textures.Get(backgrounds, ((int[])pictures.GetValue(main))[dirt ? 1 : lava ? 5 : 3]);
            pictureColumns = dirt ? texture.Width / Square - 2 : 8; // like the game
            if (!lava && texture.Height != Rows * Square) return false; // a picture of another size
            int columns = (int)loopsX.GetValue(main) * pictureColumns, rows = (int)loopsY.GetValue(main) * Rows;
            if (columns <= 0 || rows <= 0) return true;
            int left = (int)startX.GetValue(main), top = (int)startY.GetValue(main);

            // The picture moves slower than the world, but its squares are
            // shifted to line up with the tiles, so each gets the light of one.
            int shift = (int)Math.Round(-(float)Math.IEEERemainder(left + Main.screenPosition.X, Square));
            if (shift == -8) shift = 8;

            int tileX = TileX(left, 0), tileY = TileY(top, 0);
            if (stepped) (lava ? lavaSteps : caveSteps).Prepare(tileX - 1, tileY - 1, columns + 2, rows + 2, GetAlpha);
            else cornerLight.Prepare(tileX, tileY, columns, rows, dirt ? 1f : Dimming);

            // From here on, count in pieces.
            columns /= PieceColumns;
            rows /= PieceRows;
            if (corners.Length < columns * rows * 4) corners = new VertexPositionColorTexture[columns * rows * 4];
            Parallel.For(0, columns, column => PrepareColumn(column, rows, left, top, shift, texture, strength));

            // Draw what the game has waiting first, so it stays behind this.
            // tileBatch.Begin also prepares the graphics card for these squares.
            Main.tileBatch.End();
            Main.spriteBatch.End();
            Main.spriteBatch.Begin();
            Main.tileBatch.Begin();
            if (stepped) (lava ? lavaSteps : caveSteps).Use(new Vector2(left + shift - Square, top - Square) + drawOffset);
            GraphicsDevice card = main.GraphicsDevice;
            card.Textures[0] = texture;
            card.SamplerStates[0] = SamplerState.PointClamp;
            for (int first = 0; first < columns * rows; first += SquaresPerDraw)
            {
                int count = Math.Min(SquaresPerDraw, columns * rows - first);
                card.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, corners, first * 4, count * 4, triangles, 0, count * 2);
            }
            Main.tileBatch.Begin(); // back to the normal shader
            return true;
        }

        // How many squares are drawn as one piece.
        static int PieceColumns { get { return stepped ? pictureColumns : 1; } }
        static int PieceRows { get { return stepped ? Rows : 1; } }

        static int TileX(int left, int column)
        {
            return (int)((left + column * Square + 8 + Main.screenPosition.X) / Square);
        }

        static int TileY(int top, int row)
        {
            return (int)((top + row * Square + 8 + Main.screenPosition.Y) / Square);
        }

        // Works out the four corners of each piece in one column.
        static void PrepareColumn(int column, int rows, int left, int top, int shift, Texture2D texture, float strength)
        {
            int tileX = TileX(left, column);
            int width = PieceColumns * Square, height = PieceRows * Square;
            float pixelX = 1f / texture.Width, pixelY = 1f / texture.Height;

            for (int row = 0; row < rows; row++)
            {
                int tileY = TileY(top, row);
                int i = (column * rows + row) * 4;
                if (!stepped && !IsVisible(tileX, tileY, Lighting.GetColor(tileX, tileY)))
                {
                    // Four corners in the same place draw nothing.
                    corners[i] = corners[i + 1] = corners[i + 2] = corners[i + 3] = default(VertexPositionColorTexture);
                    continue;
                }

                VertexColors light = new VertexColors(SteppedLight.Mark(Vector3.One, false));
                if (dirt) light = GetDirtLight(tileX, tileY);
                else if (!stepped) light = cornerLight.Get(tileX, tileY);
                float x = left + column * width + shift + drawOffset.X, y = top + row * height + drawOffset.Y;
                float u = column * width % (pictureColumns * Square) + shift + Square, v = row * height % (Rows * Square);
                if (lava) v += Main.magmaBGFrame * Rows * Square; // the lava is animated
                float pictureLeft = u * pixelX, pictureRight = (u + width) * pixelX, pictureTop = v * pixelY, pictureBottom = (v + height) * pixelY;
                Set(ref corners[i], x, y, light.TopLeftColor * strength, pictureLeft, pictureTop);
                Set(ref corners[i + 1], x + width, y, light.TopRightColor * strength, pictureRight, pictureTop);
                Set(ref corners[i + 2], x + width, y + height, light.BottomRightColor * strength, pictureRight, pictureBottom);
                Set(ref corners[i + 3], x, y + height, light.BottomLeftColor * strength, pictureLeft, pictureBottom);
            }
        }

        // The game dims only the bottom of these squares, and keeps dark ones black.
        static VertexColors GetDirtLight(int x, int y)
        {
            if (IsDark(Lighting.GetColor(x, y))) return new VertexColors(Color.Black);
            VertexColors light = cornerLight.Get(x, y);
            Dim(ref light.BottomLeftColor);
            Dim(ref light.BottomRightColor);
            return light;
        }

        static void Dim(ref Color light)
        {
            light.R = (byte)(light.R / 255f * Dimming * 255f);
            light.G = (byte)(light.G / 255f * Dimming * 255f);
            light.B = (byte)(light.B / 255f * Dimming * 255f);
        }

        static bool IsDark(Color light)
        {
            return light.R == 0 && light.G == 0 && light.B == 0;
        }

        static void Set(ref VertexPositionColorTexture corner, float x, float y, Color light, float pictureX, float pictureY)
        {
            corner.Position.X = x;
            corner.Position.Y = y;
            corner.Color = light;
            corner.TextureCoordinate.X = pictureX;
            corner.TextureCoordinate.Y = pictureY;
        }

        // The game's own rules: skip squares behind walls, and those in the dark
        // except near the underworld. The layer below the surface has no such rules.
        static bool IsVisible(int x, int y, Color light)
        {
            if (dirt) return WorldGen.InWorld(x, y);
            if (!WorldGen.InWorld(x, y, 1)) return false;
            if (IsDark(light)) return lava && y > Main.maxTilesY - 300;
            if (Main.caveParallax == 0f) return IsOpen(x, y);
            return IsOpen(x, y) || IsOpen(x - 1, y) || IsOpen(x + 1, y);
        }

        static byte GetAlpha(int x, int y, Color light)
        {
            return SteppedLight.Alpha(IsBlock(x, y), !IsVisible(x, y, light));
        }

        static bool IsBlock(int x, int y)
        {
            return WorldGen.InWorld(x, y) && Main.tile[x, y] != null && Main.tile[x, y].active();
        }

        static bool IsOpen(int x, int y)
        {
            return Main.tile[x, y] != null && Main.WallLightAt(x, y);
        }

        // Two triangles for each square, by the numbers of its corners.
        static short[] MakeTriangles()
        {
            var list = new short[SquaresPerDraw * 6];
            int[] order = { 0, 1, 2, 0, 2, 3 };
            for (int i = 0; i < list.Length; i++) list[i] = (short)(i / 6 * 4 + order[i % 6]);
            return list;
        }
    }
}
