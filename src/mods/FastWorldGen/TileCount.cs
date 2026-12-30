// To find out how big a cave is, the game counts its tiles one by one, and keeps a list of the ones it
// had already. It looks them up by a number made from x and y, but the way FNA makes that number,
// hundreds of tiles next to each other share the same one, and the game then compares them all.
//
// This gives the list a better number for each tile. The count stays the same.

using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;

namespace FastWorldGen
{
    [HarmonyPatch(typeof(WorldGen), "GenerateWorld")]
    static class TileCount
    {
        static void Prefix()
        {
            WorldGen.CountedTiles = new Dictionary<Point, bool>(WorldGen.maxTileCount, new PerTile());
        }
    }

    class PerTile : IEqualityComparer<Point>
    {
        public bool Equals(Point a, Point b) { return a.X == b.X && a.Y == b.Y; }
        public int GetHashCode(Point tile) { return tile.X << 16 ^ tile.Y; }
    }
}
