// Block batch: sends thousands of blocks to the graphics card at once, for
// PlainBlocks.cs. Vines.cs shares its Order.
//
// The game collects everything it draws one by one, on one CPU thread, and then
// copies it to the graphics card in small portions. Here the blocks are first
// sorted by picture, so that each knows its own place in one long list. All CPU
// threads can then fill in that list together, and it is sent in one go.

using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.Graphics;
using Terraria.ID;

namespace FpsUnlocker
{
    static class BlockBatch
    {
        // All blocks with the same picture, which are next to each other in the list.
        public class Group
        {
            public int Type, Paint, First, Count;
            public Texture2D Picture;
        }

        const int Paints = 32;       // how many colors of paint there are at most
        public const int MostAtOnce = 8192; // blocks for each command to the graphics card

        static readonly List<Group> groups = new List<Group>();
        static readonly Group[] groupOf = new Group[TileID.Count * Paints + 1];
        static VertexPositionColorTexture[] corners = new VertexPositionColorTexture[0]; // 4 for each block
        static int count;

        static DynamicVertexBuffer buffer;
        static IndexBuffer order;
        static Texture2D marker;

        // The number of a kind of block. 0 is used for no block.
        public static int Kind(Tile tile)
        {
            return tile.type * Paints + tile.color() + 1;
        }

        public static Group GroupOf(int kind)
        {
            return groupOf[kind];
        }

        // Gives each block in kinds its place in the list.
        public static void Sort(int[] kinds, int length, int[] places, TileDrawing drawing)
        {
            foreach (Group group in groups) groupOf[(group.Type * Paints) + group.Paint + 1] = null;
            groups.Clear();

            for (int i = 0; i < length; i++)
            {
                int kind = kinds[i];
                if (kind == 0) continue;
                Group group = groupOf[kind];
                if (group == null)
                {
                    group = groupOf[kind] = new Group { Type = (kind - 1) / Paints, Paint = (kind - 1) % Paints };
                    group.Picture = drawing.GetTileDrawTexture(group.Type, group.Paint);
                    groups.Add(group);
                }
                places[i] = group.Count++;
            }

            count = 0;
            foreach (Group group in groups)
            {
                group.First = count;
                count += group.Count;
            }
            if (corners.Length < count * 4) corners = new VertexPositionColorTexture[count * 4 + 4096];
        }

        // Fills in one 16x16 block. Safe to use from all threads at once.
        public static void Set(Group group, int place, Vector2 position, int pictureX, int pictureY, VertexColors light)
        {
            float width = 1f / group.Picture.Width, height = 1f / group.Picture.Height;
            float left = pictureX * width, right = (pictureX + 16) * width;
            float top = pictureY * height, bottom = (pictureY + 16) * height;
            int i = (group.First + place) * 4;
            Set(ref corners[i], position.X, position.Y, light.TopLeftColor, left, top);
            Set(ref corners[i + 1], position.X + 16f, position.Y, light.TopRightColor, right, top);
            Set(ref corners[i + 2], position.X + 16f, position.Y + 16f, light.BottomRightColor, right, bottom);
            Set(ref corners[i + 3], position.X, position.Y + 16f, light.BottomLeftColor, left, bottom);
        }

        static void Set(ref VertexPositionColorTexture corner, float x, float y, Color light, float pictureX, float pictureY)
        {
            corner.Position.X = x;
            corner.Position.Y = y;
            corner.Color = light;
            corner.TextureCoordinate.X = pictureX;
            corner.TextureCoordinate.Y = pictureY;
        }

        // Has the blocks drawn right after the game's own blocks, but below what
        // goes on top of blocks. The game sorts what it draws by layer, and then by
        // which picture came first. So this adds an invisible marker as the last
        // picture of the layer with the blocks. DrawAtMarker waits for it.
        public static void AddMarker()
        {
            if (count == 0) return;
            if (marker == null) marker = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
            Main.tileBatch.SetLayer(TileDrawing.Layer_Tiles, 0);
            Main.tileBatch.Draw(marker, Vector2.Zero, new VertexColors(Color.Transparent));
        }

        [HarmonyPatch(typeof(TileBatch), "FlushLayered")]
        static class DrawAtMarker
        {
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                return code.MethodReplacer(
                    AccessTools.Method(typeof(GraphicsDevice), "DrawIndexedPrimitives"),
                    AccessTools.Method(typeof(DrawAtMarker), "Draw"));
            }

            static void Draw(GraphicsDevice card, PrimitiveType type, int firstCorner, int lowest, int corners, int start, int triangles)
            {
                if (marker != null && card.Textures[0] == marker) DrawBlocks(card);
                else card.DrawIndexedPrimitives(type, firstCorner, lowest, corners, start, triangles);
            }
        }

        static void DrawBlocks(GraphicsDevice card)
        {
            VertexBufferBinding[] gameBuffer = card.GetVertexBuffers();
            IndexBuffer gameOrder = card.Indices;

            if (buffer == null || buffer.VertexCount < corners.Length)
            {
                if (buffer != null) buffer.Dispose();
                buffer = new DynamicVertexBuffer(card, typeof(VertexPositionColorTexture), corners.Length, BufferUsage.WriteOnly);
            }
            buffer.SetData(corners, 0, count * 4, SetDataOptions.Discard);
            card.SetVertexBuffer(buffer);
            card.Indices = Order;

            foreach (Group group in groups)
            {
                card.Textures[0] = group.Picture;
                for (int done = 0; done < group.Count; done += MostAtOnce)
                {
                    int now = System.Math.Min(group.Count - done, MostAtOnce);
                    card.DrawIndexedPrimitives(PrimitiveType.TriangleList, (group.First + done) * 4, 0, now * 4, 0, now * 2);
                }
            }

            card.SetVertexBuffers(gameBuffer);
            card.Indices = gameOrder;
            count = 0;
        }

        // The graphics card draws triangles, so each block is made of two.
        public static IndexBuffer Order
        {
            get { return order ?? (order = MakeOrder(Main.instance.GraphicsDevice)); }
        }

        static IndexBuffer MakeOrder(GraphicsDevice card)
        {
            var numbers = new short[MostAtOnce * 6];
            for (int i = 0; i < MostAtOnce; i++)
            {
                numbers[i * 6] = numbers[i * 6 + 3] = (short)(i * 4);
                numbers[i * 6 + 1] = (short)(i * 4 + 1);
                numbers[i * 6 + 2] = numbers[i * 6 + 4] = (short)(i * 4 + 2);
                numbers[i * 6 + 5] = (short)(i * 4 + 3);
            }
            var made = new IndexBuffer(card, IndexElementSize.SixteenBits, numbers.Length, BufferUsage.WriteOnly);
            made.SetData(numbers);
            return made;
        }
    }
}
