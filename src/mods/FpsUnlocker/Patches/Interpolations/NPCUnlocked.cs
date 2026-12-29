// NPCs: draws bosses, enemies, critters and town NPCs between their last two
// 60 Hz positions.
//
// They are moved only while something that shows them is being drawn, and put
// back right after, so gameplay and mouse hovering see the real positions.

using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;

namespace FpsUnlocker
{
    // Once per frame: work out how far to move each NPC.
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class SmoothNPCPositions
    {
        // An NPC that moves more pixels than this in one tick has teleported.
        const float SnapDistance = 160f;

        // The NPC last seen in each slot, or null if there is nothing to smooth.
        public static readonly NPC[] Npcs = new NPC[Main.maxNPCs];
        public static readonly Vector2[] Offsets = new Vector2[Main.maxNPCs];

        static readonly Vector2[] previous = new Vector2[Main.maxNPCs];
        static readonly Vector2[] current = new Vector2[Main.maxNPCs];

        static void Prefix()
        {
            bool on = FpsManager.Unlocked && Config.SmoothNPCs && !Main.gameMenu;

            for (int i = 0; i < Npcs.Length; i++)
            {
                NPC npc = Main.npc[i];
                if (!on || !npc.active)
                {
                    Npcs[i] = null;
                    continue;
                }

                // Where the NPC appears: the game adds these two when drawing,
                // to soften network corrections and steps up or down blocks.
                Vector2 position = npc.Bottom + npc.netOffset + new Vector2(0f, npc.gfxOffY);
                if (npc != Npcs[i])
                {
                    Npcs[i] = npc;
                    previous[i] = current[i] = position;
                }
                else if (!FpsManager.ExtraFrame)
                {
                    previous[i] = current[i];
                    current[i] = position;
                }

                bool teleported = Vector2.Distance(previous[i], current[i]) > SnapDistance;
                Offsets[i] = teleported ? Vector2.Zero
                    : Vector2.Lerp(previous[i], current[i], FpsManager.TickProgress) - current[i];
            }
        }
    }

    // Around each method that draws NPCs, or something attached to them.
    [HarmonyPatch]
    static class NPCUnlocked
    {
        static readonly Vector2[] real = new Vector2[Main.maxNPCs];

        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Main), "DrawNPCs");
            yield return AccessTools.Method(typeof(Main), "DrawCachedNPCs");                             // special layers, like Moon Lord
            yield return AccessTools.Method(typeof(Main), "DrawWoF");                                    // Wall of Flesh
            yield return AccessTools.Method(typeof(Main), "DrawInterface_14_EntityHealthBars");
            yield return AccessTools.Method(typeof(Main), "DrawInterface_1_1_DrawEmoteBubblesInWorld");  // emotes, chat bubble
            yield return AccessTools.Method(typeof(Main), "DrawInterface_1_2_DrawEntityMarkersInWorld"); // summon target
            yield return AccessTools.Method(typeof(LockOnHelper), "Draw");                               // gamepad lock-on
        }

        static void Prefix()
        {
            for (int i = 0; i < real.Length; i++)
            {
                NPC npc = SmoothNPCPositions.Npcs[i];
                if (npc == null) continue;
                real[i] = npc.position;
                npc.position += SmoothNPCPositions.Offsets[i];
            }
        }

        // A finalizer runs even if drawing throws.
        static void Finalizer()
        {
            for (int i = 0; i < real.Length; i++)
            {
                NPC npc = SmoothNPCPositions.Npcs[i];
                if (npc != null) npc.position = real[i];
            }
        }
    }
}
