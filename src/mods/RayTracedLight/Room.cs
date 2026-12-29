// Room: lets the rays cross open air, water and the ground in large steps.
//
// A ray goes from tile to tile, to find out what is in each of them. In open air, like above
// the ocean, that is the same every time. So this finds out how much room there is around each
// tile: 1 is just the tile itself, 2 means that the 8 tiles around it are the same, and so on.
// A ray can cross all of that at once. See Rays.hlsl.

using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace RayTracedLight
{
    static class Room
    {
        const byte Most = 32;

        static byte[] rooms = new byte[0], kinds;

        // Room 0, 1, 2 and so on, as it is stored in a tile of the lights: in the last 16 bits, which are
        // for red. The further below 0 red is, the higher those are, and all numbers above 0 come first.
        static readonly ushort[] reds = Enumerable.Range(0, Most).Select(room => (ushort)new HalfVector4(-(float)room, 0f, 0f, 0f).PackedValue).ToArray();

        // Tiles with the same number are the same. Those with 0 are all different.
        public static byte[] Find(byte[] kindOfEach, int width)
        {
            kinds = kindOfEach;
            if (rooms.Length != kinds.Length) rooms = new byte[kinds.Length];
            for (int i = 0; i < rooms.Length; i++) rooms[i] = kinds[i] == 0 ? (byte)1 : Most;

            // A tile has 1 more than the least of the tiles around it. Going over all tiles
            // from the top left, and then back from the bottom right, is enough to find that.
            for (int i = 0; i < rooms.Length; i++) Compare(i, -1, -width);
            for (int i = rooms.Length - 1; i >= 0; i--) Compare(i, 1, width);
            return rooms;
        }

        static void Compare(int i, int side, int row)
        {
            if (rooms[i] == 1) return;
            Compare(i, i + side);
            Compare(i, i + row - 1);
            Compare(i, i + row);
            Compare(i, i + row + 1);
        }

        static void Compare(int i, int other)
        {
            if (other < 0 || other >= rooms.Length) return;
            int most = kinds[other] == kinds[i] ? rooms[other] + 1 : 1;
            if (rooms[i] > most) rooms[i] = (byte)most;
        }

        // A light has moved into a square of 4 tiles, so there is less room around those. This gets
        // the top left one, and goes around them in larger and larger squares.
        public static void Fill(TileMap<HalfVector4> lights, int first)
        {
            int width = lights.Area.Width, height = lights.Area.Height, left = first % width, top = first / width;
            bool changed = true;
            for (int far = 0; far < Most && changed; far++)
            {
                changed = false;
                for (int y = Math.Max(top - far, 0); y <= Math.Min(top + 1 + far, height - 1); y++)
                {
                    bool side = y > top - far && y < top + 1 + far; // here, only the first and last tile are new
                    for (int x = left - far; x <= left + 1 + far; x += side ? far * 2 + 1 : 1)
                    {
                        if (x < 0 || x >= width) continue;
                        ulong light = lights.Values[y * width + x].PackedValue;
                        if ((ushort)light <= reds[far]) continue;
                        lights.Values[y * width + x].PackedValue = light - (ushort)light + reds[far];
                        changed = true;
                    }
                }
            }
        }
    }
}
