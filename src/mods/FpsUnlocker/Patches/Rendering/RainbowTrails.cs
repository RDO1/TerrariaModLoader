// Rainbow trails: draws the long trails of the Empress of Light's attacks with
// less work.
//
// Such a trail is up to 79 copies of the same picture. For each copy, the game
// goes through a list of checks for all projectiles that have a trail, and works
// out the color again, which is the same for the whole trail. This works out the
// color once, and draws the copies in a short loop.

using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Main), "DrawProjDirect")]
    static class RainbowTrails
    {
        static readonly Vector2[] noTrail = new Vector2[0];
        static readonly System.Array pictures = Textures.List("Projectile");

        // Draws the trail, then hides it from the game, which draws the rest. This
        // comes after ProjectileUnlocked.cs, which moves the trail.
        [HarmonyPriority(Priority.Low)]
        static void Prefix(Main __instance, Projectile proj, out Vector2[] __state)
        {
            __state = null;
            if (!FpsManager.Unlocked || !Config.FastRainbowTrails) return;

            // The game's own numbers: how many copies, and the size of the last one.
            int copies;
            float endScale = 1f, scaleSteps;
            Color color;
            float fade = Utils.GetLerpValue(0f, 20f, proj.timeLeft, true);
            switch (proj.type)
            {
                case ProjectileID.HallowBossLastingRainbow:
                    copies = 79;
                    scaleSteps = 10f;
                    color = proj.AI_173_GetColor() * 0.4f;
                    color.A = (byte)(color.A * 0.6f);
                    break;
                case ProjectileID.HallowBossRainbowStreak:
                    copies = 39;
                    scaleSteps = 40f;
                    endScale = 1.4f;
                    color = proj.AI_171_GetColor();
                    color.A /= 2;
                    color *= fade;
                    break;
                case ProjectileID.FairyQueenMagicItemShot: // Nightglow
                    copies = 19;
                    scaleSteps = 20f;
                    endScale = 0.7f;
                    color = proj.GetFairyQueenWeaponsColor(0.5f) * fade;
                    break;
                default:
                    return;
            }
            if (proj.isAPreviewDisplayDoll || Main.player[proj.owner].isDisplayDollOrInanimate) return;

            __instance.PrepareDrawnProjectileDrawing(proj);
            __instance.LoadProjectile(proj.type);
            Texture2D texture = Textures.Get(pictures, proj.type);
            int height = texture.Height / Main.projFrames[proj.type];
            var source = new Rectangle(0, height * proj.frame, texture.Width, height);
            if (proj.type == ProjectileID.HallowBossLastingRainbow)
            {
                // The trail is the right half of the picture.
                source.Width /= 2;
                source.X = source.Width;
            }

            Vector2 origin = new Vector2(source.Width, source.Height) / 2f;
            Vector2 offset = proj.Size / 2f - Main.screenPosition + new Vector2(0f, proj.gfxOffY);
            float length = ProjectileID.Sets.TrailCacheLength[proj.type] * 1.5f;

            for (int i = System.Math.Min(copies, proj.oldPos.Length) - 1; i > 0; i--)
            {
                if (proj.oldPos[i] == Vector2.Zero) continue;
                bool flip = (proj.spriteDirection == -1) != (proj.oldSpriteDirection[i] == -1);
                Main.EntitySpriteDraw(texture, proj.oldPos[i] + offset, source, color * ((copies - i) / length), proj.oldRot[i], origin,
                    MathHelper.Lerp(proj.scale, endScale, i / scaleSteps), flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
            }

            __state = proj.oldPos;
            proj.oldPos = noTrail;
        }

        // A finalizer runs even if drawing throws.
        [HarmonyPriority(Priority.High)]
        static void Finalizer(Projectile proj, Vector2[] __state)
        {
            if (__state != null) proj.oldPos = __state;
        }
    }
}
