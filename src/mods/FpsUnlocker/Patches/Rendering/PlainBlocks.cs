// Plain blocks: a shortcut for ordinary blocks like dirt, stone, wood, ice and ores.
//
// For every block, the game goes through a long list of things only a few blocks
// have: animations, glow, slopes, doors, water behind it. That takes longer than drawing it, and nearly all blocks underground have
// none of them.
//
// This first finds those plain blocks, on all CPU threads. The game then sees
// their tiles as empty and skips them, and BlockBatch.cs draws them in one piece,
// with the light from BlockLight.cs. Everything else is left to the game. It looks at
// all blocks again for each redraw, so changes to the world show up as usual.

using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.ID;

namespace FpsUnlocker
{
    static class PlainBlocks
    {
        // What to do with a tile. Draw and higher: draw it here, plus the number
        // from PotionLight.cs if a potion lights it up.
        const byte LeaveToGame = 0, DrawBlack = 1, Draw = 2;

        // Solid blocks with their own code in the game: animated, cracked, or
        // with water inside.
        static readonly ushort[] special =
        {
            TileID.Cog, TileID.Waterfall, TileID.Lavafall, TileID.Honeyfall, TileID.SandFallBlock, TileID.SnowFallBlock,
            TileID.Confetti, TileID.ConfettiBlack, TileID.GoldStarryGlassBlock, TileID.BlueStarryGlassBlock,
            TileID.Bubble, TileID.WaterBlock, TileID.JellyfishBlock, TileID.RainbowCloud, TileID.EchoBlock, TileID.Grate,
            TileID.ConveyorBeltLeft, TileID.ConveyorBeltRight,
            TileID.CrackedBlueDungeonBrick, TileID.CrackedGreenDungeonBrick, TileID.CrackedPinkDungeonBrick,
        };

        static readonly bool[] plain = new bool[TileID.Count]; // for each kind of block
        static readonly Tile empty = new Tile();
        static byte[,] plan = new byte[0, 0];
        static int[] kinds = new int[0], places = new int[0]; // for BlockBatch.cs, one column after another
        static bool active, particles;
        static int left, top; // the tile the first place in plan belongs to
        static Vector2 start; // where on screen the world starts
        static DrawBlackHelper black;
        static TileDrawing drawing;

        static readonly Action<TileDrawing, int, int, Tile, ushort, short, short, Color> emitParticles =
            AccessTools.MethodDelegate<Action<TileDrawing, int, int, Tile, ushort, short, short, Color>>(
                AccessTools.Method(typeof(TileDrawing), "DrawTiles_EmitParticles"));

        [HarmonyPatch(typeof(TileDrawing), "Draw")]
        static class FindPlainBlocks
        {
            static void Prefix(TileDrawing __instance, bool solidLayer)
            {
                active = solidLayer && BlockLight.Ready && Config.FastPlainBlocks;
                if (!active) return;

                for (int type = 0; type < plain.Length; type++)
                    plain[type] = Main.tileSolid[type] && !Main.tileFrameImportant[type]
                        && TileID.Sets.DrawTileInSolidLayer[type] != false && !TileID.Sets.DontDrawTileSliced[type]
                        && Main.tileGlowMask[type] == -1 && !Main.tileFlame[type] && BlockLight.CanLight(type);
                foreach (ushort type in special) plain[type] = false;

                Vector2 offset, camera = Main.Camera.UnscaledPosition;
                int firstX, lastX, firstY, lastY;
                TileDrawing.GetScreenDrawArea(!Main.drawToScreen, out offset, out firstX, out lastX, out firstY, out lastY);
                left = firstX - 2; // the game draws a few tiles more than that area
                top = firstY;
                int width = lastX + 2 - left, height = lastY + 4 - top;
                start = offset - new Vector2((int)camera.X, (int)camera.Y);
                black = new DrawBlackHelper(TileDrawing.Layer_Tiles, offset);
                drawing = __instance;
                particles = FocusHelper.AllowTileDrawingToEmitEffects;

                if (plan.GetLength(0) < width || plan.GetLength(1) < height) plan = new byte[width, height];
                if (kinds.Length < width * height)
                {
                    kinds = new int[width * height];
                    places = new int[width * height];
                }
                Player player = Main.SceneMetrics.PerspectivePlayer;
                Parallel.For(0, width, x =>
                {
                    for (int y = 0; y < height; y++)
                    {
                        plan[x, y] = Decide(player, left + x, top + y);
                        kinds[x * height + y] = plan[x, y] >= Draw ? BlockBatch.Kind(Main.tile[left + x, top + y]) : 0;
                    }
                });
                BlockBatch.Sort(kinds, width * height, places, drawing);
                Parallel.For(0, width, x =>
                {
                    for (int y = 0; y < height; y++)
                        if (plan[x, y] >= Draw) Place(x * height + y, left + x, top + y, (byte)(plan[x, y] - Draw));
                });
            }
        }

        static void Place(int i, int x, int y, byte potion)
        {
            Tile tile = Main.tile[x, y];
            BlockBatch.Set(BlockBatch.GroupOf(kinds[i]), places[i], start + new Vector2(x * 16, y * 16),
                tile.frameX, tile.frameY + Main.tileFrame[tile.type] * 38, BlockLight.Get(x, y, tile.type, potion));
        }

        static byte Decide(Player player, int x, int y)
        {
            Tile tile = Main.tile[x, y];
            if (tile == null || !tile.active() || !plain[tile.type]) return LeaveToGame;

            // Slopes and half blocks, actuators, and glowing or invisible paint.
            if (tile.blockType() != 0 || tile.inActive() || tile.fullbrightBlock() || tile.invisibleBlock()) return LeaveToGame;

            // Next to a half block or water.
            Tile up = Main.tile[x, y - 1], down = Main.tile[x, y + 1], before = Main.tile[x - 1, y], after = Main.tile[x + 1, y];
            if (up == null || down == null || before == null || after == null || before.halfBrick() || after.halfBrick()
                || up.liquid > 0 || down.liquid > 0 || before.liquid > 0 || after.liquid > 0) return LeaveToGame;

            byte potion = PotionLight.Find(player, x, y, tile);
            if (potion == PotionLight.Mixed) return LeaveToGame;
            if (potion != PotionLight.None) return (byte)(Draw + potion);

            Color light = Lighting.GetColor(x, y);
            if (light.R > 0 || light.G > 0 || light.B > 0) return Draw;
            return tile.wall == WallID.EchoWall || tile.fullbrightWall() ? LeaveToGame : DrawBlack;
        }

        // Where the game's loop over all tiles on screen takes the next one.
        [HarmonyPatch(typeof(TileDrawing), "Draw")]
        static class HidePlainBlocks
        {
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                return code.MethodReplacer(AccessTools.Method(typeof(Tile[,]), "Get"), AccessTools.Method(typeof(HidePlainBlocks), "Next"));
            }

            static Tile Next(Tile[,] tiles, int x, int y)
            {
                Tile tile = tiles[x, y];
                byte todo = active ? plan[x - left, y - top] : LeaveToGame;
                if (todo == LeaveToGame) return tile;
                byte potion = todo > Draw ? (byte)(todo - Draw) : PotionLight.None;

                if (particles)
                {
                    if (potion != PotionLight.None) PotionLight.Sparkle(x, y, potion);
                    // Ores and gems sparkle more in bright light, and so do all blocks near
                    // shimmer. Other blocks don't use it.
                    Color light = Main.tileShine[tile.type] > 0 || Main.shimmerAlpha > 0f ? PotionLight.LightUp(Lighting.GetColor(x, y), potion) : Color.White;
                    emitParticles(drawing, y, x, tile, tile.type, tile.frameX, tile.frameY, light);
                }
                if (todo == DrawBlack && TileDrawingBase.DrawOwnBlacks) black.DrawBlack(x, y);
                return empty;
            }
        }

        // Dark blocks are drawn as black strips. This adds the last one, and then
        // the plain blocks.
        [HarmonyPatch(typeof(TileDrawingBase), "RestartLayeredBatch")]
        static class Finish
        {
            static void Prefix(TileDrawingBase __instance)
            {
                if (!active || !(__instance is TileDrawing)) return;
                black.EndStrip();
                BlockBatch.AddMarker();
            }
        }
    }
}
