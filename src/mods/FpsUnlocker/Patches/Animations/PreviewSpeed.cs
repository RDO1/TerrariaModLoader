// Preview speed: characters the game shows without playing them. That is the pet and
// the moving equipment (flames, glows, some wings) of the characters in the character
// menus, the equipment on mannequins and hat racks, and the characters in the credits.
// The game moves these one step per drawn frame, so at 240 FPS they were four times
// too fast.
//
// This keeps one step per 60 Hz tick.

using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Animations;
using Terraria.GameContent.UI.Elements;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(SettingsForCharacterPreview.SelectionBasedSettings), "ApplyTo")]
    static class PreviewPetSpeed
    {
        // The game is about to add 1 to this. On extra frames, take it off first.
        static void Prefix(Projectile proj)
        {
            if (FpsManager.HoldAnimations) proj.frameCounter--;
        }
    }

    [HarmonyPatch]
    static class PreviewSpeed
    {
        // The game's methods that take a step while they draw.
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(UICharacter), "DrawSelf");        // character menus
            yield return AccessTools.Method(typeof(UICharacter), "UpdateAnim");      // their wings
            yield return AccessTools.Method(typeof(Player), "DisplayDollUpdate");    // mannequins, hat racks
            yield return AccessTools.Method(typeof(Segments.PlayerSegment), "Draw"); // credits
            yield return AccessTools.Method(typeof(Segments.NPCSegment), "Draw");
        }

        // The steps, but not on extra frames.
        static void UpdateMiscCounter(Player player) { if (!FpsManager.HoldAnimations) player.UpdateMiscCounter(); }
        static void WingFrame(Player player, bool flap) { if (!FpsManager.HoldAnimations) player.WingFrame(flap); }
        static void FindFrame(NPC npc) { if (!FpsManager.HoldAnimations) npc.FindFrame(); }

        // Make those methods call the ones above instead of the game's own.
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            return code
                .MethodReplacer(AccessTools.Method(typeof(Player), "UpdateMiscCounter"), AccessTools.Method(typeof(PreviewSpeed), "UpdateMiscCounter"))
                .MethodReplacer(AccessTools.Method(typeof(Player), "WingFrame"), AccessTools.Method(typeof(PreviewSpeed), "WingFrame"))
                .MethodReplacer(AccessTools.Method(typeof(NPC), "FindFrame"), AccessTools.Method(typeof(PreviewSpeed), "FindFrame"));
        }
    }
}
