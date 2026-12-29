// Block light: the light on the blocks of the world, for SolidTiles.cs and
// PlainBlocks.cs, which draw a block in one piece.
//
// Before the game draws the blocks, this works out the light of the whole
// screen. With SmoothBlockLight = true that is done by CornerLight.cs, and the
// graphics card blends it between the corners of each block. Otherwise
// SteppedLight.cs lights the blocks in the game's own steps.
//
// Shiny blocks (ice, snow, ebonstone, pearlstone, ores, gemspark) reflect some
// colors more than others. The game's own numbers for that are used here too.
// Near shimmer, all blocks do that.

using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.Graphics;
using Terraria.ID;

namespace FpsUnlocker
{
    static class BlockLight
    {
        public static bool Ready;

        static readonly SteppedLight steps = new SteppedLight(2, 30, 256, 1f);
        static readonly CornerLight corners = new CornerLight();
        static int left, top; // the first tile that is lit

        // For each kind of block: how strongly it reflects red, green and blue,
        // the light it adds itself, and its color for SteppedLight.
        static readonly Vector3[] shine = new Vector3[TileID.Count];
        static readonly float[] glow = new float[TileID.Count];
        static readonly Color[] marks = new Color[TileID.Count];

        // The colors to draw the block at this tile with. potion is the number
        // from PotionLight.cs if a potion lights it up.
        public static VertexColors Get(int tileX, int tileY, int type, byte potion = PotionLight.None)
        {
            if (!Config.SmoothBlockLight) return new VertexColors(SteppedLight.Mark(marks[type], potion));

            VertexColors light = corners.Get(tileX, tileY);
            if (potion != PotionLight.None)
            {
                // Like in the game, half is the light of the block itself.
                Color own = PotionLight.LightUp(Lighting.GetColor(tileX, tileY), potion);
                light.TopLeftColor = Color.Lerp(light.TopLeftColor, own, 0.5f);
                light.TopRightColor = Color.Lerp(light.TopRightColor, own, 0.5f);
                light.BottomLeftColor = Color.Lerp(light.BottomLeftColor, own, 0.5f);
                light.BottomRightColor = Color.Lerp(light.BottomRightColor, own, 0.5f);
            }
            if (IsShiny(type))
            {
                Shine(ref light.TopLeftColor, ref shine[type], glow[type]);
                Shine(ref light.TopRightColor, ref shine[type], glow[type]);
                Shine(ref light.BottomLeftColor, ref shine[type], glow[type]);
                Shine(ref light.BottomRightColor, ref shine[type], glow[type]);
            }
            return light;
        }

        static bool IsShiny(int type)
        {
            return Main.tileShine2[type] || Main.shimmerAlpha > 0f;
        }

        // Near shimmer, the glow of gemspark blocks has another strength for each
        // color, which Get can't do. Those are left to the game.
        public static bool CanLight(int type)
        {
            return Main.shimmerAlpha == 0f || glow[type] == 0f;
        }

        static void Shine(ref Color light, ref Vector3 shine, float glow)
        {
            int red = (int)(light.R * shine.X + glow * 255f);
            int green = (int)(light.G * shine.Y + glow * 255f);
            int blue = (int)(light.B * shine.Z + glow * 255f);
            light.R = (byte)(red > 255 ? 255 : red);
            light.G = (byte)(green > 255 ? 255 : green);
            light.B = (byte)(blue > 255 ? 255 : blue);
        }

        // Crimtane and chlorophyte pulse, so this is done for each redraw.
        static void PrepareShine()
        {
            const float test = 0.1f; // near shimmer, a brighter light would come out cut off
            for (int type = 0; type < shine.Length; type++)
            {
                Vector3 dark = Vector3.Zero, lit = new Vector3(test);
                if (IsShiny(type))
                {
                    Main.shine(ref dark, type);
                    Main.shine(ref lit, type);
                }
                shine[type] = (lit - dark) / test;
                glow[type] = dark.X;
                marks[type] = SteppedLight.Mark(shine[type], dark.X > 0f);
            }
        }

        [HarmonyPatch(typeof(TileDrawing), "Draw")]
        static class Prepare
        {
            [HarmonyPriority(Priority.First)]
            static void Prefix(bool intoRenderTargets)
            {
                Ready = FpsManager.Unlocked && (Config.FastSolidTiles || Config.FastPlainBlocks) && Lighting.NotRetro;
                // The steps only line up with the blocks when they are drawn
                // without zoom, which leaves out the in-game camera.
                if (!intoRenderTargets && !Config.SmoothBlockLight) Ready = false;
                if (!Ready) return;
                PrepareShine();

                Vector2 offset;
                int firstX, lastX, firstY, lastY;
                TileDrawing.GetScreenDrawArea(!Main.drawToScreen, out offset, out firstX, out lastX, out firstY, out lastY);
                left = firstX - 2; // the game draws a few tiles more than that area
                top = firstY;
                int width = lastX + 2 - left, height = lastY + 4 - top;
                if (!Config.SmoothBlockLight)
                {
                    steps.Prepare(left - 1, top - 1, width + 2, height + 2);
                    return;
                }

                corners.Prepare(left, top, width, height);
            }
        }

        // The part of the game that sends all blocks to the graphics card.
        [HarmonyPatch(typeof(TileDrawingBase), "RestartLayeredBatch")]
        static class UseSteps
        {
            static void Prefix(TileDrawingBase __instance)
            {
                if (!Ready || Config.SmoothBlockLight || !(__instance is TileDrawing)) return;
                int x = (left - 1) * 16 - (int)Main.screenPosition.X, y = (top - 1) * 16 - (int)Main.screenPosition.Y;
                steps.Use(new Vector2(x + Main.offScreenRange, y + Main.offScreenRange));
            }
        }
    }
}
