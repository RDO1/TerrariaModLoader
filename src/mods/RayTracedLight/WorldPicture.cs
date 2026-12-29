// World picture: puts the ray-traced light on the walls and blocks.
//
// The game draws everything on top of each other into one picture, from back to front.
// By the time the blocks are done, nobody can tell anymore which pixel is a wall and
// which is a mountain far away, and the mountain shouldn't get any light from a torch.
//
// So this has the game draw the walls, plants and blocks into a picture of their own.
// Then Relight.hlsl puts the light on it, and lays it on top of the background.
// After that the game goes on with enemies, players and so on, with its own light. The
// water in front of them gets the ray-traced light again.

using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;

namespace RayTracedLight
{
    static class WorldPicture
    {
        static RenderTarget2D world;
        static bool drawing;

        // The game only draws into a picture, instead of straight to the screen, when there is an
        // effect to put on it afterwards. This mod always needs that.
        [HarmonyPatch(typeof(Main), "DoDraw")]
        static class AlwaysUsePicture
        {
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                return code.MethodReplacer(
                    AccessTools.Method(typeof(FilterManager), "CanCapture"),
                    AccessTools.Method(typeof(AlwaysUsePicture), "CanCapture"));
            }

            static bool CanCapture(FilterManager effects)
            {
                return TracedLight.Ready || effects.CanCapture();
            }
        }

        // From here on, the game draws walls, plants and blocks.
        [HarmonyPatch(typeof(Main), "DoDraw_WallsTilesNPCs")]
        static class WorldStarts
        {
            static void Prefix()
            {
                GraphicsDevice card = Main.instance.GraphicsDevice;
                RenderTargetBinding[] targets = card.GetRenderTargets();
                if (!TracedLight.Ready || targets.Length == 0 || targets[0].RenderTarget != Main.screenTarget) return;

                Texture2D screen = Main.screenTarget;
                if (world == null || world.Bounds != screen.Bounds)
                {
                    if (world != null) world.Dispose();
                    world = new RenderTarget2D(card, screen.Width, screen.Height, false, screen.Format, DepthFormat.None);
                }
                card.SetRenderTarget(world);
                card.Clear(Color.Transparent);
                drawing = EvenLight.Start();
            }

            // Only needed if the game ran into an error before it got to the blocks.
            static void Finalizer()
            {
                if (drawing) Finish();
            }
        }

        // The solid blocks come last.
        [HarmonyPatch(typeof(Main), "DoDraw_Tiles_Solid")]
        static class WorldEnds
        {
            static void Postfix()
            {
                if (drawing) Finish();
            }
        }

        // The water comes much later, on top of enemies and players.
        [HarmonyPatch(typeof(Main), "DoDraw")]
        static class WaterInFront
        {
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                FieldInfo water = AccessTools.Field(typeof(Main), "waterTarget"), back = AccessTools.Field(typeof(Main), "backWaterTarget");
                MethodInfo draw = AccessTools.Method(typeof(SpriteBatch), "Draw", new[] { typeof(Texture2D), typeof(Vector2), typeof(Color) });
                bool found = false;
                foreach (CodeInstruction instruction in code)
                {
                    if (instruction.LoadsField(water)) found = true;
                    if (instruction.LoadsField(back)) found = false; // that one gets its light along with the walls
                    if (found && instruction.Calls(draw))
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = AccessTools.Method(typeof(WaterInFront), "DrawWater");
                        found = false;
                    }
                    yield return instruction;
                }
            }

            static void DrawWater(SpriteBatch batch, Texture2D water, Vector2 place, Color color)
            {
                if (!TracedLight.Ready)
                {
                    batch.Draw(water, place, color);
                    return;
                }
                batch.End();
                TracedLight.DrawWater(water, place);
                batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
            }
        }

        static void Finish()
        {
            drawing = false;
            EvenLight.Stop();

            // The game has a second picture as large as the screen, for its effects. The world
            // and the background go in there together, and then the two trade places.
            TracedLight.Relight(Main.screenTargetSwap, world, Main.screenTarget);
            Utils.Swap(ref Main.screenTarget, ref Main.screenTargetSwap);
        }
    }
}
