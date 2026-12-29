// Furniture speed: the light of campfires and fireplaces, the smoke, sparks and
// drips that furniture gives off, and the sun that turns above a Lihzahrd Altar.
//
// The game redraws placed tiles and their light once every 4 drawn frames, and
// each time it picks a new flicker and lets the tiles give off particles. At
// 240 FPS that is every tick instead of every 4 ticks.
//
// This does both by 60 Hz ticks instead of drawn frames. The moving pictures of
// furniture already run on ticks, and TorchSpeed.cs covers the flames.

using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Drawing;
using Terraria.Graphics.Light;
using Terraria.Testing;

namespace FpsUnlocker
{
    static class FurnitureSpeed
    {
        public static bool Active
        {
            get { return FpsManager.Unlocked && Config.FixAnimationSpeed; }
        }
    }

    // Says yes as often as the game redraws the tiles at 60 FPS.
    class RedrawTimer
    {
        uint next;

        public bool IsDue(uint tick)
        {
            // A tick early is fine: the next wait still counts from when this was due.
            if (tick + 1 < next) return false;
            // Ticks between two redraws: 4, or a little more in the older
            // lighting modes.
            uint wait = Lighting.UsingNewLighting ? 4u : (uint)LegacyLighting.RenderPhases + 1;
            next += wait;
            if (next <= tick) next = tick + wait; // fell behind: start over
            return true;
        }
    }

    // Light of campfires, fireplaces and other flickering furniture. This method
    // only picks the new flicker.
    [HarmonyPatch(typeof(TileLightScanner), "Update")]
    static class FurnitureLight
    {
        static readonly RedrawTimer timer = new RedrawTimer();

        // Returning false keeps the flicker as it is.
        static bool Prefix()
        {
            return !FurnitureSpeed.Active || timer.IsDue(DetailedFPS.NonRepeatedFrameCount);
        }
    }

    // Smoke and sparks of most furniture. Draw asks the game once whether tiles
    // may give off particles; this changes the answer.
    [HarmonyPatch(typeof(TileDrawing), "Draw")]
    static class FurnitureParticles
    {
        // Solid tiles and the rest are drawn separately, so each has a timer.
        static readonly RedrawTimer solid = new RedrawTimer();
        static readonly RedrawTimer other = new RedrawTimer();

        static bool Allow(bool gameAnswer, bool solidLayer)
        {
            // Retro and Trippy lighting can draw tiles every frame. The game
            // then handles this correctly by itself.
            if (!FurnitureSpeed.Active || Lighting.UpdateEveryFrame) return gameAnswer;
            // This count stands still while the game is paused.
            return (solidLayer ? solid : other).IsDue(Main.GameUpdateCount);
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            var question = AccessTools.PropertyGetter(typeof(FocusHelper), "AllowTileDrawingToEmitEffects");
            foreach (CodeInstruction line in code)
            {
                yield return line;
                if (line.Calls(question))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_1); // solidLayer
                    yield return CodeInstruction.Call(typeof(FurnitureParticles), "Allow");
                }
            }
        }
    }

    // Chandeliers, lanterns, pylons and other things the game draws every frame,
    // after the rest. They reuse the answer from above, but need their own: yes
    // on the first frame of each tick.
    [HarmonyPatch(typeof(TileDrawing), "PostDrawTiles")]
    static class HangingFurnitureParticles
    {
        static void Prefix(ref bool ____isActiveAndNotPaused)
        {
            if (FurnitureSpeed.Active) ____isActiveAndNotPaused = !WorldUpdateStepper.DrawnThisUpdate;
        }
    }

    // Drips from water, lava, honey and sand drip blocks. The game never asks for these.
    [HarmonyPatch(typeof(TileDrawing), "EmitLiquidDrops")]
    static class DripSpeed
    {
        static bool Prefix(bool ____isActiveAndNotPaused)
        {
            return !FurnitureSpeed.Active || ____isActiveAndNotPaused;
        }
    }

    // Sparks around the Void Vault, which the game adds on every drawn frame.
    [HarmonyPatch(typeof(VoidLensHelper), "SpawnVoidLensDust")]
    static class VoidVaultSparks
    {
        static bool Prefix()
        {
            return !FurnitureSpeed.Active || !WorldUpdateStepper.DrawnThisUpdate;
        }
    }

    // The sun above a Lihzahrd Altar, which turns a bit further on every drawn frame.
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class AltarSunSpeed
    {
        static void Prefix(out float __state) { __state = Main.sunCircle; }

        // On extra frames, turn it back.
        static void Postfix(float __state)
        {
            if (FpsManager.HoldAnimations) Main.sunCircle = __state;
        }
    }
}
