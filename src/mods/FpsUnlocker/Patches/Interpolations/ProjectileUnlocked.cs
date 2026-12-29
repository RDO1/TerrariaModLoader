// Projectiles: draws arrows, bullets, spells, minions, hooks and weapons that
// are projectiles (Night's Edge slash, spears, whips, Zenith) between their
// last two 60 Hz ticks.
//
// Each projectile is changed only while it is being drawn, and put back right
// after, so hits and movement are the same as in vanilla.

using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FpsUnlocker
{
    // How a projectile looks during one tick.
    class ProjectilePose
    {
        // The game's aiStyle numbers. Slash is Night's Edge and Excalibur,
        // BigSlash is True Night's Edge and the Terra Blade beam.
        const int Whip = 165, Zenith = 182, Slash = 190, BigSlash = 191;

        public Vector2 Position, Owner;
        public float Rotation, Scale, Timer;
        public Vector2[] Trail = new Vector2[0];
        public float[] TrailRotation = new float[0];

        public void Read(Projectile proj)
        {
            // Where the two appear: the game adds gfxOffY when drawing.
            Position = proj.position + new Vector2(0f, proj.gfxOffY);
            Owner = OwnerPosition(proj);
            Rotation = proj.rotation;
            Scale = proj.scale;
            float[] timer = TimerOf(proj);
            Timer = timer == null ? 0f : timer[0];

            if (Trail.Length != proj.oldPos.Length) Trail = new Vector2[proj.oldPos.Length];
            if (TrailRotation.Length != proj.oldRot.Length) TrailRotation = new float[proj.oldRot.Length];
            proj.oldPos.CopyTo(Trail, 0);
            proj.oldRot.CopyTo(TrailRotation, 0);
        }

        public static Vector2 OwnerPosition(Projectile proj)
        {
            Player owner = Main.player[proj.owner];
            return owner.Bottom + new Vector2(0f, owner.gfxOffY);
        }

        // Whips and sword slashes are drawn from a timer, the first value in
        // one of these arrays. Null for all other projectiles.
        public static float[] TimerOf(Projectile proj)
        {
            if (proj.aiStyle == Whip) return proj.ai;
            if (proj.aiStyle == Slash || proj.aiStyle == BigSlash) return proj.localAI;
            return null;
        }

        // Weapons that go where the player goes. The Terra Blade beam flies free.
        public static bool IsAttached(Projectile proj)
        {
            return Main.player[proj.owner].heldProj == proj.whoAmI
                || proj.aiStyle == Slash || proj.aiStyle == Zenith
                || (proj.aiStyle == BigSlash && proj.type != ProjectileID.TerraBlade2Shot);
        }
    }

    class ProjectileSlot
    {
        public Projectile Projectile; // null if there is nothing to smooth
        public int Key, Type;
        public ProjectilePose Previous = new ProjectilePose(), Current = new ProjectilePose();

        // The game's own values, kept here while the smooth ones are drawn.
        public ProjectilePose Real = new ProjectilePose();
        public Vector2[] SmoothTrail = new Vector2[0];
        public float[] SmoothTrailRotation = new float[0];
    }

    // Once per tick: remember how each projectile looks.
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class ProjectilePoses
    {
        public static readonly ProjectileSlot[] Slots = new ProjectileSlot[Main.maxProjectiles];

        static void Prefix()
        {
            bool on = FpsManager.Unlocked && Config.SmoothProjectiles && !Main.gameMenu;

            for (int i = 0; i < Slots.Length; i++)
            {
                Projectile proj = Main.projectile[i];
                ProjectileSlot slot = Slots[i] ?? (Slots[i] = new ProjectileSlot());
                if (!on || !proj.active)
                {
                    slot.Projectile = null;
                    continue;
                }

                // The game reuses its projectile objects. The key tells a new one apart.
                int key = (int)proj.key;
                if (proj != slot.Projectile || key != slot.Key || proj.type != slot.Type)
                {
                    slot.Projectile = proj;
                    slot.Key = key;
                    slot.Type = proj.type;
                    slot.Previous.Read(proj);
                    slot.Current.Read(proj);
                }
                else if (!FpsManager.ExtraFrame)
                {
                    ProjectilePose oldest = slot.Previous;
                    slot.Previous = slot.Current;
                    slot.Current = oldest;
                    slot.Current.Read(proj);
                }
            }
        }
    }

    // Around the drawing of each projectile.
    [HarmonyPatch(typeof(Main), "DrawProjDirect")]
    static class ProjectileUnlocked
    {
        // A projectile that moves more pixels than this in one tick has
        // teleported. Fast bullets can cover over 100.
        const float SnapDistance = 400f;

        static void Prefix(Projectile proj, out ProjectileSlot __state)
        {
            __state = null;
            int i = proj.whoAmI;
            if (i < 0 || i >= Main.maxProjectiles) return;
            ProjectileSlot slot = ProjectilePoses.Slots[i];
            if (slot == null || slot.Projectile != proj) return;
            __state = slot;

            ProjectilePose previous = slot.Previous, current = slot.Current, real = slot.Real;
            real.Position = proj.position;
            real.Rotation = proj.rotation;
            real.Scale = proj.scale;
            real.Trail = proj.oldPos;
            real.TrailRotation = proj.oldRot;

            float left = 1f - FpsManager.TickProgress;

            // Weapons in a player's hands go where that player is drawn.
            Vector2 ownerMoved = Vector2.Zero, ownerOffset = Vector2.Zero;
            if (ProjectilePose.IsAttached(proj))
            {
                ownerMoved = current.Owner - previous.Owner;
                ownerOffset = ProjectilePose.OwnerPosition(proj) - current.Owner;
            }

            proj.position += ownerOffset + Step(previous.Position + ownerMoved, current.Position, left);
            proj.rotation += Turn(previous.Rotation, current.Rotation, left);
            proj.scale += (previous.Scale - current.Scale) * left;

            float[] timer = ProjectilePose.TimerOf(proj);
            if (timer != null)
            {
                real.Timer = timer[0];
                timer[0] += (previous.Timer - current.Timer) * left;
            }

            // Mode 1 is lightning: its trail stays in place.
            if (ProjectileID.Sets.TrailingMode[proj.type] == 1) return;
            SmoothTrail(slot, ownerMoved, ownerOffset, left);
            proj.oldPos = slot.SmoothTrail;
            proj.oldRot = slot.SmoothTrailRotation;
        }

        // A finalizer runs even if drawing throws.
        static void Finalizer(Projectile proj, ProjectileSlot __state)
        {
            if (__state == null) return;
            ProjectilePose real = __state.Real;
            proj.position = real.Position;
            proj.rotation = real.Rotation;
            proj.scale = real.Scale;
            proj.oldPos = real.Trail;
            proj.oldRot = real.TrailRotation;
            float[] timer = ProjectilePose.TimerOf(proj);
            if (timer != null) timer[0] = real.Timer;
        }

        static void SmoothTrail(ProjectileSlot slot, Vector2 ownerMoved, Vector2 ownerOffset, float left)
        {
            ProjectilePose previous = slot.Previous, current = slot.Current;
            Array.Resize(ref slot.SmoothTrail, current.Trail.Length);
            Array.Resize(ref slot.SmoothTrailRotation, current.TrailRotation.Length);

            Vector2[] trail = current.Trail, oldTrail = previous.Trail, smooth = slot.SmoothTrail;
            for (int k = 0; k < trail.Length; k++)
            {
                // Zero marks a part of the trail that isn't there yet.
                Vector2 now = trail[k], old = oldTrail[k];
                if (now.X != 0f || now.Y != 0f)
                {
                    // Same as Step. Some trails have 120 parts, and in plain numbers
                    // this is much faster.
                    float x = old.X + ownerMoved.X - now.X, y = old.Y + ownerMoved.Y - now.Y;
                    bool isNew = old.X == 0f && old.Y == 0f;
                    float back = isNew || x * x + y * y > SnapDistance * SnapDistance ? 0f : left;
                    now.X += ownerOffset.X + x * back;
                    now.Y += ownerOffset.Y + y * back;
                }
                smooth[k] = now;
            }

            float[] turns = current.TrailRotation, oldTurns = previous.TrailRotation, smoothTurns = slot.SmoothTrailRotation;
            for (int k = 0; k < turns.Length; k++)
                smoothTurns[k] = turns[k] == oldTurns[k] ? turns[k] : turns[k] + Turn(oldTurns[k], turns[k], left);
        }

        // How far to move back from the current position.
        static Vector2 Step(Vector2 previous, Vector2 current, float left)
        {
            Vector2 step = previous - current;
            return step.Length() > SnapDistance ? Vector2.Zero : step * left;
        }

        // How far to turn back. More than a quarter turn in one tick is a flip.
        static float Turn(float previous, float current, float left)
        {
            float turn = previous - current;
            if (turn > MathHelper.Pi || turn < -MathHelper.Pi) turn = MathHelper.WrapAngle(turn);
            return turn > MathHelper.PiOver2 || turn < -MathHelper.PiOver2 ? 0f : turn * left;
        }
    }
}
