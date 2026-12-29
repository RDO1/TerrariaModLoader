// Terraria logo speed: the logo on the title screen sways, grows and shrinks,
// and fades between its day and night look, one step per drawn frame.
//
// This keeps one step per 60 Hz tick: on the other frames, the step the game
// takes is undone.

using System;
using System.Reflection;
using HarmonyLib;
using Terraria;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main), "DrawMenu")]
    static class LogoSpeed
    {
        // Everything the game changes to animate the logo.
        static readonly FieldInfo[] fields = Array.ConvertAll(new[]
        {
            "logoRotation", "logoRotationDirection", "logoRotationSpeed",
            "logoScale", "logoScaleDirection", "logoScaleSpeed",
            "LogoA", "LogoB", // day and night look
        }, name => AccessTools.Field(typeof(Main), name));

        static readonly object[] saved = new object[fields.Length];

        static void Prefix(Main __instance, out bool __state)
        {
            __state = FpsManager.HoldAnimations;
            if (!__state) return;
            for (int i = 0; i < fields.Length; i++) saved[i] = fields[i].GetValue(__instance);
        }

        static void Postfix(Main __instance, bool __state)
        {
            if (!__state) return;
            for (int i = 0; i < fields.Length; i++) fields[i].SetValue(__instance, saved[i]);
        }
    }
}
