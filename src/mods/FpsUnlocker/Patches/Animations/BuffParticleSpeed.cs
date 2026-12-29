// Buff particle speed: the particles buffs and debuffs put on characters, such
// as blood, flames, honey drops, poison bubbles and slime. The game rolls the
// dice for new ones on every drawn frame, so at 240 FPS there were four times
// too many.
//
// This lets them appear only on the first frame of each 60 Hz tick.
//
// Stinky, Ogre Spit and Withered Armor also tint the character, but the game
// does that only on the first frame of a tick, so the tint flickered. This
// keeps it on every frame.

using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Drawing;
using Terraria.Testing;

namespace FpsUnlocker
{
    // In the methods below, every call that makes a particle, and the question
    // whether effects are allowed, goes to the member of the same name in this
    // class instead.
    [HarmonyPatch]
    static class BuffParticleSpeed
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PlayerDrawSet), "BoringSetup"); // all buffs and debuffs
            yield return AccessTools.Method(typeof(PlayerDrawLayers), "DrawPlayer_07_LeinforsHairShampoo"); // hair sparkles
        }

        static bool Active
        {
            get { return FpsManager.Unlocked && Config.FixAnimationSpeed; }
        }

        // May this frame make particles?
        static bool Allow
        {
            get { return !Active || !WorldUpdateStepper.DrawnThisUpdate; }
        }

        // The game asks this before the three tints and some of the particles.
        // Always yes: the methods below already hold back the particles.
        static bool AllowPlayerToEmitEffects
        {
            get { return Active || FocusHelper.AllowPlayerToEmitEffects; }
        }

        // The last place in Main.dust and Main.gore is a spare that is never
        // drawn. The game itself hands it out when no particle may be made.
        static int NewDust(Vector2 position, int width, int height, int type, float speedX, float speedY, int alpha, Color color, float scale)
        {
            return Allow ? Dust.NewDust(position, width, height, type, speedX, speedY, alpha, color, scale) : Main.maxDust;
        }

        static Dust NewDustDirect(Vector2 position, int width, int height, int type, float speedX, float speedY, int alpha, Color color, float scale)
        {
            return Allow ? Dust.NewDustDirect(position, width, height, type, speedX, speedY, alpha, color, scale) : Main.dust[Main.maxDust];
        }

        static int NewGore(Vector2 position, Vector2 velocity, int type, float scale)
        {
            return Allow ? Gore.NewGore(position, velocity, type, scale) : Main.maxGore;
        }

        // Small lightning bolts.
        static void RequestParticleSpawn(bool clientOnly, ParticleOrchestraType type, ParticleOrchestraSettings settings, int? player)
        {
            if (Allow) ParticleOrchestrator.RequestParticleSpawn(clientOnly, type, settings, player);
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            foreach (CodeInstruction line in code)
            {
                var called = line.operand as MethodInfo;
                if (called != null && (called.DeclaringType == typeof(Dust) || called.DeclaringType == typeof(Gore) || called.DeclaringType == typeof(ParticleOrchestrator) || called.DeclaringType == typeof(FocusHelper)))
                {
                    MethodInfo ours = AccessTools.DeclaredMethod(typeof(BuffParticleSpeed), called.Name);
                    if (ours != null) line.operand = ours;
                }
                yield return line;
            }
        }
    }
}
