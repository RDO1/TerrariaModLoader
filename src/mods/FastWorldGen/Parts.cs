// Remembers for each part of the world, 64 x 64 blocks, if there is something in it. That makes it quick
// to find out that something isn't near a place, which is almost always the answer.

using System;
using System.Collections.Generic;
using Terraria;

namespace FastWorldGen
{
    class Parts
    {
        const int Size = 64;
        readonly Dictionary<int, bool> known = new Dictionary<int, bool>();
        readonly Func<Tile, bool> wanted;

        public Parts(Func<Tile, bool> wanted) { this.wanted = wanted; }

        public void Forget() { known.Clear(); }

        // False if none of the parts within this distance has it. True means that it has to be looked for.
        public bool MayBeNear(int x, int y, int distance)
        {
            for (int i = Math.Max(0, x - distance) / Size; i <= Math.Min(Main.maxTilesX - 1, x + distance) / Size; i++)
                for (int j = Math.Max(0, y - distance) / Size; j <= Math.Min(Main.maxTilesY - 1, y + distance) / Size; j++)
                {
                    bool has;
                    if (!known.TryGetValue(i << 16 | j, out has)) known[i << 16 | j] = has = Has(i * Size, j * Size);
                    if (has) return true;
                }
            return false;
        }

        bool Has(int left, int top)
        {
            for (int x = left; x < left + Size && x < Main.maxTilesX; x++)
                for (int y = top; y < top + Size && y < Main.maxTilesY; y++)
                    if (wanted(Main.tile[x, y])) return true;
            return false;
        }
    }
}
