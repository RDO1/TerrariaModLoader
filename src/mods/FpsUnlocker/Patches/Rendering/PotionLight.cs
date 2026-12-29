// Potion light: which blocks a Dangersense, Spelunker or Biome Sight Potion lights
// up, and in what color. PlainBlocks.cs uses it to draw those blocks itself.
//
// Without this, all of them would be left to the game, which is slow: some caves
// have thousands of blocks that Dangersense lights up. The colors and the
// sparkles are the game's own.

using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.ID;

namespace FpsUnlocker
{
    static class PotionLight
    {
        // What a block is lit up by. Mixed is more than one potion at once.
        public const byte None = 0, Danger = 1, Treasure = 2, Corruption = 3, Crimson = 4, Hallow = 5, Mixed = 6;

        // A block gets at least this much light, in the order above.
        public static readonly Color[] Colors =
        {
            new Color(0, 0, 0), new Color(255, 50, 50), new Color(200, 170, 0),
            new Color(200, 100, 240), new Color(255, 100, 100), new Color(255, 160, 240),
        };

        static readonly Func<Player, int, int, Tile, ushort, bool> isDangerous =
            AccessTools.MethodDelegate<Func<Player, int, int, Tile, ushort, bool>>(
                AccessTools.Method(typeof(TileDrawing), "IsTileDangerous"));

        public static byte Find(Player player, int x, int y, Tile tile)
        {
            byte found = None;
            if (player.dangerSense && isDangerous(player, x, y, tile, tile.type)) found = Danger;
            if (player.findTreasure && Main.IsTileSpelunkable(tile.type, tile.frameX, tile.frameY))
                found = found == None ? Treasure : Mixed;

            Color color = Color.White;
            if (player.biomeSight && Main.IsTileBiomeSightable(tile.type, tile.frameX, tile.frameY, ref color))
                found = found == None ? (byte)Array.IndexOf(Colors, color) : Mixed;
            return found;
        }

        public static Color LightUp(Color light, byte potion)
        {
            Color least = Colors[potion];
            return new Color(Math.Max(light.R, least.R), Math.Max(light.G, least.G), Math.Max(light.B, least.B));
        }

        // Now and then, a block that is lit up sparkles.
        public static void Sparkle(int x, int y, byte potion)
        {
            bool danger = potion == Danger, treasure = potion == Treasure;
            if (Main.rand.Next(danger ? 30 : treasure ? 60 : 480) != 0) return;

            int type = danger ? DustID.RedTorch : treasure ? 204 : DustID.RainbowMk2; // 204 is a gold sparkle
            Dust dust = Main.dust[Dust.NewDust(new Vector2(x * 16, y * 16), 16, 16, type, 0f, 0f, danger ? 100 : 150,
                danger || treasure ? default(Color) : Colors[potion], 0.3f)];
            dust.fadeIn = 1f;
            dust.velocity *= 0.1f;
            if (danger || treasure) dust.noLight = true;
            else dust.noLightEmittance = true;
            if (!treasure) dust.noGravity = true;
        }
    }
}
