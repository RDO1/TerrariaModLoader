// Armor pulse speed: the glowing outline that swells and shrinks around some
// armor sets (Solar Flare), the shaking copies of others (Chlorophyte), and the
// Hallowed armor's dodge images sliding out. The game moves all of them one
// step per drawn frame, so at 240 FPS they ran four times too fast.
//
// This keeps one step per 60 Hz tick.

using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Terraria;
using Terraria.DataStructures;
using Terraria.Graphics.Renderers;
using Terraria.Utilities;

namespace FpsUnlocker
{
    // Runs at the start of each frame, for the shaking.
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class ArmorShakeRandom
    {
        // Gives the same random numbers on every frame of a tick.
        public static readonly UnifiedRandom Random = new UnifiedRandom();
        static int seed;

        static void Prefix()
        {
            if (!FpsManager.HoldAnimations) seed = Main.rand.Next();
            Random.SetSeed(seed);
        }
    }

    // The outline and the dodge images.
    [HarmonyPatch(typeof(LegacyPlayerRenderer), "DrawPlayerFull")]
    static class ArmorPulseSpeed
    {
        static void Prefix(Player drawPlayer, out float __state)
        {
            __state = drawPlayer.ghostDir;
            if (!FpsManager.HoldAnimations) return;

            // The game adds ghostDir (1 or -1) times a step to the outline's
            // size: with 0 it stays as it is.
            drawPlayer.ghostDir = 0f;
            // The game is about to move the dodge images one step out or in:
            // take that step back first.
            drawPlayer.shadowDodgeCount += drawPlayer.shadowDodge ? -1f : 1f;
        }

        static void Postfix(Player drawPlayer, float __state)
        {
            if (FpsManager.HoldAnimations) drawPlayer.ghostDir = __state;
        }
    }

    // The shaking: the game picks a new random offset for every drawn frame.
    // In the methods that do this, swap the game's random numbers for ours.
    [HarmonyPatch]
    static class ArmorShakeSpeed
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(LegacyPlayerRenderer), "DrawPlayerFull");
            yield return AccessTools.Method(typeof(PlayerDrawLayers), "DrawCompositeArmorPiece"); // body and arms
            yield return AccessTools.Method(typeof(PlayerDrawLayers), "DrawPlayer_21_Head");
            yield return AccessTools.Method(typeof(PlayerDrawLayers), "DrawPlayer_13_Leggings");
            yield return AccessTools.Method(typeof(PlayerDrawLayers), "DrawPlayer_09_Wings");
        }

        static UnifiedRandom GetRandom()
        {
            return FpsManager.Unlocked && Config.FixAnimationSpeed ? ArmorShakeRandom.Random : Main.rand;
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            FieldInfo rand = AccessTools.Field(typeof(Main), "rand");
            foreach (CodeInstruction line in code)
            {
                if (line.LoadsField(rand))
                {
                    line.opcode = OpCodes.Call;
                    line.operand = AccessTools.Method(typeof(ArmorShakeSpeed), "GetRandom");
                }
                yield return line;
            }
        }
    }
}
