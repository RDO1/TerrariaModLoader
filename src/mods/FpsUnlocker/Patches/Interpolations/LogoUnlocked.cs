// Terraria logo: draws the logo on the title screen between its last two 60 Hz
// angles and sizes.
//
// The game animates and draws the logo in the same method, so this edits that
// method: where it hands the angle and size to the drawing call, they pass
// through Smooth first. The game's own values are never changed.

using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Testing;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main), "DrawMenu")]
    static class LogoUnlocked
    {
        // One value of the logo, during the last two ticks.
        class LogoValue
        {
            float previous, current;
            uint lastTick;

            public float Smooth(float value)
            {
                uint tick = DetailedFPS.NonRepeatedFrameCount;
                if (tick > lastTick + 1) previous = current = value; // wasn't drawn last tick
                else if (tick != lastTick)
                {
                    previous = current;
                    current = value;
                }
                lastTick = tick;

                if (!FpsManager.Unlocked || !Config.SmoothLogo) return value;
                return MathHelper.Lerp(previous, current, FpsManager.TickProgress);
            }
        }

        static readonly LogoValue rotation = new LogoValue(), scale = new LogoValue();

        static float SmoothRotation(float value) { return rotation.Smooth(value); }
        static float SmoothScale(float value) { return scale.Smooth(value); }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var rotationField = AccessTools.Field(typeof(Main), "logoRotation");
            var scaleField = AccessTools.Field(typeof(Main), "logoScale");

            for (int i = 0; i < code.Count; i++)
            {
                yield return code[i];
                if (i + 1 == code.Count) break;

                // The code after a value shows if it is for drawing. Next in the
                // drawing call comes the logo texture (after the angle) or
                // SpriteEffects.None, a zero (after the size).
                OpCode next = code[i + 1].opcode;
                if (code[i].LoadsField(rotationField) && next == OpCodes.Ldsfld)
                    yield return CodeInstruction.Call(typeof(LogoUnlocked), "SmoothRotation");
                else if (code[i].LoadsField(scaleField) && next == OpCodes.Ldc_I4_0)
                    yield return CodeInstruction.Call(typeof(LogoUnlocked), "SmoothScale");
            }
        }
    }
}
