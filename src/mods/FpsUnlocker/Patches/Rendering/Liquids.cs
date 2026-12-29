// Liquids: water, lava, honey and shimmer, without the work for empty places.
//
// To find the shape of the liquids, the game goes over every tile on screen
// eight times, even when there is only a small puddle. This first looks for the
// places with liquid, puts a box around each, and lets the game's own code work
// on those boxes only. Every box gets its own LiquidRenderer, the part of the
// game that does this.
//
// The game also checks every tile on screen for liquid to draw behind it. Tiles
// with no liquid in or next to them are skipped here.

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.GameContent.Liquid;

namespace FpsUnlocker
{
    static class Liquids
    {
        const int Part = 16; // tiles, the size of the squares that are searched for liquid

        static bool active; // the boxes are in use, instead of the whole screen
        static readonly List<Rectangle> boxes = new List<Rectangle>();
        static readonly List<LiquidRenderer> renderers = new List<LiquidRenderer>(); // one for each box

        static readonly FieldInfo workTable = AccessTools.Field(typeof(LiquidRenderer), "_cache");
        static readonly FieldInfo waveMask = AccessTools.Field(typeof(LiquidRenderer), "_waveMask");
        static readonly FieldInfo[] shared =
        {
            AccessTools.Field(typeof(LiquidRenderer), "_liquidTextures"),
            AccessTools.Field(typeof(LiquidRenderer), "_animationFrame"),
            AccessTools.Field(typeof(LiquidRenderer), "_waterfallAnimationFrame"),
        };

        // Works out the shape of the liquids.
        [HarmonyPatch(typeof(LiquidRenderer), "InternalPrepareDraw")]
        static class PrepareBoxes
        {
            static bool Prefix(LiquidRenderer __instance, Rectangle drawArea, ref Rectangle ____drawArea, ref Color[] ____waveMask)
            {
                if (__instance != LiquidRenderer.Instance) return true; // one of the boxes
                active = FpsManager.Unlocked && Config.FastLiquids;
                if (!active) return true;

                FindBoxes(drawArea);
                while (renderers.Count < boxes.Count) renderers.Add(new LiquidRenderer());

                // The waves on the water need one picture of the whole screen
                // that says where the thick liquids are.
                ____drawArea = drawArea;
                int size = drawArea.Width * drawArea.Height;
                if (____waveMask.Length < size) ____waveMask = new Color[size];
                Array.Clear(____waveMask, 0, size);

                for (int i = 0; i < boxes.Count; i++)
                {
                    Rectangle box = boxes[i];
                    // The game now and then reads what an earlier redraw left in
                    // its table. The boxes move around, so start with a clean one.
                    var table = (Array)workTable.GetValue(renderers[i]);
                    Array.Clear(table, 0, Math.Min(table.Length, (box.Width + 4) * (box.Height + 4) + 1));
                    renderers[i].PrepareDraw(box);
                    var mask = (Color[])waveMask.GetValue(renderers[i]);
                    for (int x = 0; x < box.Width; x++)
                        Array.Copy(mask, x * box.Height, ____waveMask,
                            (box.X - drawArea.X + x) * drawArea.Height + box.Y - drawArea.Y, box.Height);
                }
                return false;
            }
        }

        static void FindBoxes(Rectangle area)
        {
            boxes.Clear();
            // The game also looks at the two tiles around the area.
            for (int left = area.X - 2; left < area.Right + 2; left += Part)
                for (int top = area.Y - 2; top < area.Bottom + 2; top += Part)
                {
                    int right = Math.Min(left + Part, area.Right + 2), bottom = Math.Min(top + Part, area.Bottom + 2);
                    int minX = int.MaxValue, minY = int.MaxValue, maxX = 0, maxY = 0;
                    for (int x = left; x < right; x++)
                        for (int y = top; y < bottom; y++)
                        {
                            if (!IsWet(Main.tile[x, y])) continue;
                            minX = Math.Min(minX, x);
                            minY = Math.Min(minY, y);
                            maxX = Math.Max(maxX, x);
                            maxY = Math.Max(maxY, y);
                        }
                    // Liquid changes how the tiles next to it look, and falls
                    // up to 10 tiles down.
                    if (maxX > 0) Add(Rectangle.Intersect(area, new Rectangle(minX - 4, minY - 4, maxX - minX + 9, maxY - minY + 19)));
                }
            // Largest first, so each renderer keeps getting boxes of about the
            // same size and rarely needs more memory.
            boxes.Sort((a, b) => (b.Width * b.Height).CompareTo(a.Width * a.Height));
        }

        // Boxes that overlap become one, so nothing is drawn twice.
        static void Add(Rectangle box)
        {
            if (box.Width == 0 || box.Height == 0) return;
            for (int i = boxes.Count - 1; i >= 0; i--)
            {
                if (!boxes[i].Intersects(box)) continue;
                box = Rectangle.Union(boxes[i], box);
                boxes.RemoveAt(i);
                i = boxes.Count; // the larger box may overlap others now
            }
            boxes.Add(box);
        }

        static bool IsWet(Tile tile)
        {
            return tile != null && tile.liquid > 0;
        }

        [HarmonyPatch(typeof(LiquidRenderer), "DrawNormalLiquids")]
        static class DrawBoxes
        {
            static bool Prefix(LiquidRenderer __instance, SpriteBatch spriteBatch, Vector2 drawOffset, int waterStyle, float globalAlpha, bool isBackgroundDraw, bool waterOnly)
            {
                if (!active || __instance != LiquidRenderer.Instance) return true;
                for (int i = 0; i < boxes.Count; i++)
                {
                    foreach (FieldInfo field in shared) field.SetValue(renderers[i], field.GetValue(__instance));
                    renderers[i].DrawNormalLiquids(spriteBatch, drawOffset, waterStyle, globalAlpha, isBackgroundDraw, waterOnly);
                }
                return false;
            }
        }

        [HarmonyPatch(typeof(LiquidRenderer), "DrawShimmer")]
        static class DrawShimmerBoxes
        {
            static bool Prefix(LiquidRenderer __instance, SpriteBatch spriteBatch, Vector2 drawOffset, bool isBackgroundDraw)
            {
                if (!active || __instance != LiquidRenderer.Instance) return true;
                for (int i = 0; i < boxes.Count; i++) renderers[i].DrawShimmer(spriteBatch, drawOffset, isBackgroundDraw);
                return false;
            }
        }

        // The game asks this to find out what is hidden behind water.
        [HarmonyPatch(typeof(LiquidRenderer), "HasFullWater")]
        static class LookInBoxes
        {
            static bool Prefix(LiquidRenderer __instance, int x, int y, ref bool __result)
            {
                if (!active || __instance != LiquidRenderer.Instance) return true;
                __result = false;
                for (int i = 0; i < boxes.Count; i++)
                    if (boxes[i].Contains(x, y)) __result = renderers[i].HasFullWater(x, y);
                return false;
            }
        }

        // The game's loop over all tiles with liquid behind them. It skips null.
        [HarmonyPatch(typeof(TileDrawing), "DrawLiquidBehindTiles")]
        static class SkipDryTiles
        {
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                return code.MethodReplacer(AccessTools.Method(typeof(Tile[,]), "Get"), AccessTools.Method(typeof(SkipDryTiles), "Next"));
            }

            static Tile Next(Tile[,] tiles, int x, int y)
            {
                Tile tile = tiles[x, y];
                if (!FpsManager.Unlocked || !Config.FastLiquids) return tile;
                if (tile == null || !tile.active()) return null;
                return IsWet(tile) || IsWet(tiles[x - 1, y]) || IsWet(tiles[x + 1, y])
                    || IsWet(tiles[x, y - 1]) || IsWet(tiles[x, y + 1]) ? tile : null;
            }
        }
    }
}
