// Split redraw: spreads the heaviest step of a redraw over two frames.
//
// The game redraws its pictures of the world in steps, one step per frame. One
// step does three pictures at once: the solid blocks, the walls, and everything
// that isn't solid (furniture, plants). The frame after it has almost nothing
// to do.
//
// This draws the solid blocks on one frame, into a spare picture, and the rest
// on the next one. Then all of it is shown together, so nothing is out of step.
//
// The world must not change in between: the game draws no wall behind a solid
// block, so a block placed at that moment would leave a hole. That is why this
// picks two frames without a game tick between them. If the frame rate is too
// low for that, the game draws all of it at once, as usual.
//
// A tick is a lot of work too, so if it can, this also picks a frame without one
// for the blocks. Otherwise both together would make the slowest frame of all.

using System;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main), "RenderToTargets")]
    static class SplitRedraw
    {
        const int NoStep = 99; // the game's own number for nothing to redraw

        enum Part { None, Blocks, Rest }

        static Part next;
        static int waited; // frames
        static uint tick; // the game tick the blocks were drawn in
        static uint lastTick;
        static bool unfinished;
        static WorldSceneLayerTarget spare;

        static readonly FieldInfo blocks = AccessTools.Field(typeof(Main), "tileTarget");
        static readonly FieldInfo notSolid = AccessTools.Field(typeof(Main), "tile2Target");
        static readonly FieldInfo walls = AccessTools.Field(typeof(Main), "wallTarget");

        static void Prefix(Main __instance, out int __state)
        {
            __state = Main.renderCount;
            unfinished = next != Part.None;
            double framesPerTick = Main.TARGET_FRAME_TIME / FpsManager.LastFrame;
            bool tickNow = lastTick != Main.GameUpdateCount;
            lastTick = Main.GameUpdateCount;

            // renderNow: the game needs a new picture at once, after a teleport.
            if (!FpsManager.Unlocked || !Config.SplitRedraw || !Lighting.UsingNewLighting || !Main.render || Main.renderNow)
            {
                next = Part.None;
                return;
            }
            if (Main.renderCount == FpsManager.TilesStep)
            {
                next = Part.Blocks;
                waited = 0;
                Main.renderCount = NoStep; // the game skips it
            }

            // A tick came in between after all, so the blocks have to be drawn again.
            if (next == Part.Rest && tick != Main.GameUpdateCount) next = Part.Blocks;

            if (next == Part.Blocks)
            {
                if (IsGoodMoment(framesPerTick, tickNow))
                {
                    DrawBlocks(__instance);
                    next = Part.Rest;
                }
                // Try again on the next frames, for two ticks at most.
                else if (++waited > framesPerTick * 2) DrawAllAtOnce();
            }
            else if (next == Part.Rest)
            {
                if (!SpareFits())
                {
                    DrawAllAtOnce(); // the window size just changed
                    return;
                }
                Get(walls).UpdateContent(Drawing(__instance, "RenderWallsAndBlacks"));
                Get(notSolid).UpdateContent(Drawing(__instance, "RenderTiles2"));
                WorldSceneLayerTarget old = Get(blocks);
                blocks.SetValue(null, spare);
                spare = old;
                next = Part.None;
            }
        }

        static void Postfix(int __state)
        {
            Main.renderCount = __state;
            FpsManager.TilesUnfinished = unfinished || next != Part.None;
        }

        // Best is a frame without a tick, that ends well before the next one:
        // drawing the blocks can make it a bit longer than the last frame. At a
        // low FPS there is none, so there any frame that ends before the next tick
        // will do. The same goes after waiting for a while.
        static bool IsGoodMoment(double framesPerTick, bool tickNow)
        {
            double untilTick = Main.TARGET_FRAME_TIME - Main.UpdateTimeAccumulator;
            if (framesPerTick < 3 || waited > framesPerTick) return untilTick > FpsManager.LastFrame;
            return !tickNow && untilTick > FpsManager.LastFrame * 1.2;
        }

        static void DrawAllAtOnce()
        {
            next = Part.None;
            Main.renderCount = FpsManager.TilesStep;
        }

        static void DrawBlocks(Main main)
        {
            if (!SpareFits())
            {
                if (spare != null) spare.Dispose();
                Texture2D picture = Get(blocks).Texture;
                spare = new WorldSceneLayerTarget(main.GraphicsDevice, picture.Width, picture.Height);
            }
            spare.UpdateContent(Drawing(main, "RenderTiles"));
            tick = Main.GameUpdateCount;
        }

        static bool SpareFits()
        {
            Texture2D picture = Get(blocks).Texture;
            return spare != null && !spare.IsContentLost
                && spare.Texture.Width == picture.Width && spare.Texture.Height == picture.Height;
        }

        static WorldSceneLayerTarget Get(FieldInfo picture)
        {
            return (WorldSceneLayerTarget)picture.GetValue(null);
        }

        static Action Drawing(Main main, string method)
        {
            return AccessTools.MethodDelegate<Action>(AccessTools.Method(typeof(Main), method), main);
        }
    }
}
