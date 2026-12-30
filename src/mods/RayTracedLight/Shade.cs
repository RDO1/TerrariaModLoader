// Shade: everything that throws a shadow in the light of the sun.
//
// The ground is made of steps, also where slopes make it look smooth. When the sun is low, each
// step throws a small shadow right next to it, which shows as a dark, blurry square behind it.
// So for shadows, this takes the outermost layer of tiles off the ground. Those small shadows then end
// up inside the ground, where nobody sees them. Large shadows, like that of a hill, stay.
//
// Treetops and branches aren't tiles. The game draws them as big pictures on top of the tile they
// grow from, with empty space around the leaves. So this looks at the pictures themselves, and
// counts how much of each tile the leaves cover.
//
// The pictures are on the graphics card. Getting one back takes long in the middle of the
// game, because the card first finishes everything it still has to draw. So this gets all of
// them at once, when you enter a world.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Drawing;
using Terraria.ID;

namespace RayTracedLight
{
    static class Shade
    {
        // How much sun a tile stops: 0 is nothing, 255 all of it. A tile of 48 takes away half.
        // Slopes and half blocks are 250 to 254, and cacti 238 to 249, which tells Rays.hlsl what shape they have.
        const byte Solid = 255, Cactus = 249, Trunk = 48, Leaves = 22, Twig = 16, Glass = 11, Water = 6;

        // The result for Rays.hlsl: how much sun each tile stops, from 0 to 1, the room around it, see Room.cs,
        // 0 for ground and everything below it, or 1, and the shade of the ground that was taken off.
        public static readonly TileMap<HalfVector4> Result = new TileMap<HalfVector4>();
        public static int Version; // goes up by one when it is new

        static readonly TileMap<byte> tiles = new TileMap<byte>();
        static byte[] before = new byte[0], all, kinds = new byte[0];
        static bool[] underGround; // also the ground itself

        // This runs in the background, see TileLights.cs.
        public static void Find(Rectangle area)
        {
            tiles.Cover(area);
            Result.Cover(area);
            if (kinds.Length != tiles.Values.Length)
            {
                before = new byte[tiles.Values.Length];
                all = new byte[tiles.Values.Length];
                kinds = new byte[tiles.Values.Length];
                underGround = new bool[tiles.Values.Length];
            }
            Parallel.For(0, area.Height, y =>
            {
                for (int x = 0; x < area.Width; x++) tiles.Values[y * area.Width + x] = ShadeOf(area.X + x, area.Y + y);
            });

            int width = area.Width;
            Array.Copy(tiles.Values, all, all.Length);
            TakeOffLayer(Top);
            TakeOffLayer(Right);
            TakeOffLayer(Left);

            for (int i = 0; i < tiles.Values.Length; i++)
            {
                byte shade = tiles.Values[i];
                if (shade == Trunk || shade == Twig) AddLeaves(area.X + i % width, area.Y + i / width);
            }
            for (int i = 0; i < kinds.Length; i++)
            {
                byte shade = tiles.Values[i];
                if (IsSolid(shade) || !IsSolid(all[i])) all[i] = 0; // leaves only what was taken off
                kinds[i] = shade == Solid ? Solid : IsSolid(shade) || all[i] > 0 ? (byte)0 : (byte)(shade + 1); // slopes are all different
                underGround[i] = IsSolid(shade) || i >= width && underGround[i - width];
            }
            byte[] room = Room.Find(kinds, width);
            Parallel.For(0, room.Length, i => Result.Values[i] = new HalfVector4(tiles.Values[i] / 255f, room[i], underGround[i] ? 0f : 1f, all[i] / 255f));
            Version++;
        }

        static byte ShadeOf(int x, int y)
        {
            if (!WorldGen.InWorld(x, y, 1) || Main.tile[x, y] == null) return 0;
            Tile tile = Main.tile[x, y];
            byte water = tile.liquid > 0 ? Water : (byte)0;
            if (!tile.active()) return water;
            int type = tile.type;
            if (type == TileID.Cactus) return CactusShape(tile);
            if (TileID.Sets.IsATreeTrunk[type] || type == TileID.PalmTree)
                return Continues(x, y - 1, type) || Continues(x, y + 1, type) ? Trunk : Twig; // a branch only touches the trunk next to it
            if (!Main.tileSolid[type]) return water;
            return Main.tileBlockLight[type] && !Main.tileSolidTop[type] ? (byte)(Solid - tile.blockType()) : Glass;
        }

        // A cactus is narrower than its tiles: 12 pixels in the middle, and 8 for an arm, on the side of
        // the trunk. This goes by the piece of the picture that the game draws in this tile.
        static byte CactusShape(Tile tile)
        {
            bool stub = tile.frameX == 108; // an arm of only one tile
            bool right = tile.frameX == 36 || stub && tile.frameY == 18, left = tile.frameX == 54 || stub && !right;
            int side = right ? 1 : left ? 2 : 0;
            int top = stub ? 2 : tile.frameY > 0 ? 0 : side == 0 ? 1 : 3; // starts 0, 2, 6 or 10 pixels down
            return (byte)(Cactus - side * 4 - top);
        }

        static bool Continues(int x, int y, int type)
        {
            return Main.tile[x, y] != null && Main.tile[x, y].active() && Main.tile[x, y].type == type;
        }

        static bool IsSolid(byte shade)
        {
            return shade >= Solid - 5; // also slopes and half blocks
        }

        const int Right = 0, Top = 2, Left = 4;

        // Takes away the solid tiles that are open on this side. Thin things like roofs and walls keep all
        // of their tiles, or the sun would shine through. The tip of a hill above a cave also stays, because
        // its large shadow should start right there.
        static void TakeOffLayer(int side)
        {
            int width = tiles.Area.Width;
            int[] around = { 1, 1 - width, -width, -width - 1, -1, width - 1, width, width + 1 }; // from the right, over the top
            Array.Copy(tiles.Values, before, before.Length);

            Parallel.For(1, tiles.Area.Height - 1, y =>
            {
                for (int i = y * width + 1; i < (y + 1) * width - 1; i++)
                {
                    if (!IsSolid(before[i]) || IsSolid(before[i + around[side]])) continue;
                    if (side != Top && !IsSolid(before[i + width])) continue; // the tip of a hill

                    // Counts the solid tiles around this one, and in how many separate parts they are.
                    // With 2 parts, this tile holds them together, so it's a piece of a thin wall or roof.
                    int solid = 0, parts = 0;
                    for (int k = 0; k < 8; k++)
                    {
                        if (!IsSolid(before[i + around[k]])) continue;
                        solid++;
                        if (k % 2 == 0 && !(IsSolid(before[i + around[k + 1]]) && IsSolid(before[i + around[(k + 2) % 8]]))) parts++;
                    }
                    // With only 1 or 2 around it, it's the end of something thin. Under water, it becomes water.
                    if (solid > 2 && parts == 1) tiles.Values[i] = Math.Min(before[i + around[side]], Water);
                }
            });
        }

        // Which pixels of a picture have leaves.
        static readonly Dictionary<Texture2D, bool[]> pictures = new Dictionary<Texture2D, bool[]>();

        // How much of each tile a picture covers, 0 to 1. The numbers are where it starts within a tile.
        static readonly Dictionary<Tuple<Texture2D, Rectangle, int, int>, float[]> known = new Dictionary<Tuple<Texture2D, Rectangle, int, int>, float[]>();
        static readonly MethodInfo palmBiome = AccessTools.Method(typeof(TileDrawing), "GetPalmTreeBiome");

        [HarmonyPatch(typeof(Player.Hooks), "EnterWorld")]
        static class GetPictures
        {
            static void Postfix()
            {
                pictures.Clear();
                known.Clear();
                for (int i = 0; i < 32; i++) // all kinds of trees that the game has pictures of
                {
                    Get(Picture("TreeTop", i));
                    Get(Picture("TreeBranch", i));
                }
                Get(Picture("ShroomCap", 0));
            }
        }

        static void Get(Texture2D picture)
        {
            if (picture == null) return;
            var pixels = new Color[picture.Width * picture.Height];
            picture.GetData(pixels);
            pictures[picture] = Array.ConvertAll(pixels, pixel => pixel.A > 127);
        }

        // Adds the shade of the leaves that grow from this tile, if any. The pictures and
        // their places are the same as in the game's own code, in TileDrawing.DrawTrees.
        static void AddLeaves(int x, int y)
        {
            Tile tile = Main.tile[x, y];
            int left = x * 16, top = y * 16, width, height;
            if (tile.type == TileID.PalmTree)
            {
                if (tile.frameX < 88 || tile.frameX > 132) return;
                int frame = (tile.frameX - 88) / 22, biome = (int)palmBiome.Invoke(Main.instance.TilesRenderer, new object[] { x, y });
                left += tile.frameY;
                if (biome < 4) Add(Picture("TreeTop", 15), new Rectangle(frame * 82, biome * 82, 80, 80), left - 32, top - 64);
                else Add(Picture("TreeTop", 21), new Rectangle(frame * 116, (biome - 4) * 98, 114, 98), left - 48, top - 80);
            }
            else if (tile.type == TileID.MushroomTrees)
            {
                if (tile.frameX >= 36) Add(Picture("ShroomCap", 0), new Rectangle(tile.frameY / 18 * 62, 0, 60, 42), left - 22, top - 26);
            }
            else if (tile.frameY >= 198 && tile.frameX >= 22)
            {
                WorldGen.GetTreeFoliageDataMethod find = WorldGen.GetCommonTreeFoliageData;
                if (tile.type >= TileID.TreeTopaz && tile.type <= TileID.TreeAmber) find = WorldGen.GetGemTreeFoliageData;
                if (tile.type == TileID.VanityTreeSakura || tile.type == TileID.VanityTreeYellowWillow) find = WorldGen.GetVanityTreeFoliageData;
                if (tile.type == TileID.TreeAsh) find = WorldGen.GetAshTreeFoliageData;

                // The trunk is to the right of a branch on the left, and the other way around.
                int trunk = tile.frameX == 44 ? 1 : tile.frameX == 66 ? -1 : 0;
                int frame = WorldGen.GetTreeFrame(tile), style = 0, ground;
                if (!find(x, y, trunk, ref frame, ref style, out ground, out width, out height)) return;
                if (trunk == 0) Add(Picture("TreeTop", style), new Rectangle(frame * (width + 2), 0, width, height), left + 8 - width / 2, top + 16 - height);
                if (trunk == 1) Add(Picture("TreeBranch", style), new Rectangle(0, frame * 42, 40, 40), left - 24, top - 12);
                if (trunk == -1) Add(Picture("TreeBranch", style), new Rectangle(42, frame * 42, 40, 40), left, top - 12);
            }
        }

        // Adds the shade of this part of a picture, with its top left corner at this pixel of the world.
        static void Add(Texture2D picture, Rectangle part, int left, int top)
        {
            // A palm tree that just lost its ground is of kind -1, which isn't in the picture.
            bool[] leaves;
            if (picture == null || !pictures.TryGetValue(picture, out leaves) || !picture.Bounds.Contains(part)) return;

            int right = left % 16, down = top % 16;
            int width = (right + part.Width + 15) / 16, height = (down + part.Height + 15) / 16;
            var key = Tuple.Create(picture, part, right, down);
            float[] covered;
            if (!known.TryGetValue(key, out covered))
            {
                known[key] = covered = new float[width * height];
                for (int y = 0; y < part.Height; y++)
                    for (int x = 0; x < part.Width; x++)
                        if (leaves[(part.Y + y) * picture.Width + part.X + x]) covered[(down + y) / 16 * width + (right + x) / 16] += 1f / 256f;
            }

            for (int i = 0; i < covered.Length; i++)
            {
                int x = left / 16 + i % width - tiles.Area.X, y = top / 16 + i / width - tiles.Area.Y;
                if (x < 0 || y < 0 || x >= tiles.Area.Width || y >= tiles.Area.Height) continue;
                int tile = y * tiles.Area.Width + x;
                tiles.Values[tile] = Math.Max(tiles.Values[tile], (byte)(covered[i] * Leaves));
            }
        }

        // The same as TextureAssets.TreeTop[number].Value, which would need one more of the game's libraries to compile.
        static Texture2D Picture(string name, int number)
        {
            object asset = AccessTools.Field(typeof(TextureAssets), name).GetValue(null);
            if (asset is Array) asset = ((Array)asset).GetValue(number);
            return asset == null ? null : (Texture2D)AccessTools.Property(asset.GetType(), "Value").GetValue(asset, null);
        }
    }
}
