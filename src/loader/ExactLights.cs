// Exact lights: where the light of moving things really is. For a torch in your hand,
// projectiles, glowing enemies, sparks and so on.
//
// The game gives each of these to the tile it is in, so its light jumps from tile to
// tile. This remembers the exact place.
//
// FpsUnlocker switches this on and off with SmoothLight, and puts these lights in the light of the
// normal game. RayTracedLight follows rays from them instead. Each also works without the other.
//
// The game moves things 60 times a second, and gives their light before it moves them. So
// for the light of a player, enemy, projectile or dropped item, this remembers how far it
// is from the middle of that thing. With the FPS unlocker on, those are drawn in between
// in every frame, and their light moves along with them.
//
// The Magiluminescence, light pets and lasers don't have a place, they light up a whole line
// of tiles. That line only moves and grows by whole tiles, so its light would move in steps.
// This spreads lights over the exact line instead.
//
// When a player with a torch turns around, the torch is in the other hand at once, 3 tiles away.
// The whole cave would flicker, most of all with a sandstorm jump, which turns the player every
// 4 ticks. So after such a jump, the light glides to its new place.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Enums;
using Terraria.Graphics.Light;

namespace TerrariaModLoader
{
    public static class ExactLights
    {
        // A player, enemy, projectile or dropped item that gives light.
        public class Thing
        {
            internal Vector2 Start, End; // where its middle was before and after it moved, in tiles
            internal Vector2 Step;       // how far it moved in this tick
            internal readonly Dictionary<Vector2, Vector3> NewLights = new Dictionary<Vector2, Vector3>(); // place and color
        }

        public struct Light
        {
            public Vector2 Place; // in tiles, counted from the middle of the thing
            internal Vector2 Behind, Speed; // after a jump: how far it still is from that place, and how fast it gets there
            public Vector3 Color;
            public Thing Thing;

            // How far along the tick: 0 is before the thing moved, 1 is after it.
            public Vector2 At(float progress) { return Place + Behind + Thing.End - Thing.Step * (1f - progress); }
        }

        const float Near = 10f;     // lights that are more tiles away from a thing stay where they are
        const float Teleport = 20f; // moving more tiles than this in one tick is a jump
        const float Jump = 1.5f;    // a light that moves more tiles than this in one tick, seen from its thing, glides there
        const float Glide = 0.2f;   // how fast it glides. Higher is faster.

        // Set by FpsUnlocker. Without Smooth, all lights are in the middle of a tile, like in the normal game.
        public static bool Smooth = true, FpsUnlocked;

        // The lights of this tick, and those of sparks, which come and go all the time.
        public static List<Light> Lights = new List<Light>(), Sparks = new List<Light>();
        static List<Light> last = new List<Light>(), newSparks = new List<Light>();
        public static readonly Thing World = new Thing(); // has all the lights that stay where they are

        static readonly ConditionalWeakTable<Entity, Thing> things = new ConditionalWeakTable<Entity, Thing>(); // forgets those that are gone
        static readonly List<Thing> glowing = new List<Thing>(); // everything with new lights
        static uint tick;
        static bool started;

        // What the game is updating now, where that was before, and its light if it gave any.
        static Entity updating;
        static Vector2 start;
        static Thing thing;
        static bool updatingSparks, addingLine;
        static Vector2 exact; // the place of the light that the game is adding now, if it said so

        // A mod that uses these lights calls this once.
        public static void Start()
        {
            if (!started) new Harmony("terrariamodloader.lights").PatchAll(typeof(ExactLights).Assembly);
            started = true;
        }

        // How far this frame is into the tick, 0 to 1. Without the FPS unlocker, there is one frame per tick.
        public static float Progress
        {
            get
            {
                if (!Smooth || !FpsUnlocked || Main.FrameSkipMode != FrameSkipMode.Off) return 1f;
                return MathHelper.Clamp((float)(Main.UpdateTimeAccumulator / Main.TARGET_FRAME_TIME), 0f, 1f);
            }
        }

        [HarmonyPatch(typeof(Dust), "UpdateDust")]
        static class InSparks
        {
            static void Prefix() { updatingSparks = true; }
            static void Finalizer() { updatingSparks = false; }
        }

        [HarmonyPatch]
        static class Things
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Player), "Update");
                yield return AccessTools.Method(typeof(NPC), "UpdateNPC");
                yield return AccessTools.Method(typeof(Projectile), "Update");
                yield return AccessTools.Method(typeof(WorldItem), "UpdateItem");
            }

            static void Prefix(Entity __instance)
            {
                updating = __instance;
                start = Middle(__instance);
                thing = null;
            }

            static void Finalizer(Entity __instance)
            {
                if (thing != null) thing.End = Middle(__instance);
                updating = null;
                thing = null;
            }

            // Where the middle of it is drawn. gfxOffY softens steps up and down blocks.
            static Vector2 Middle(Entity entity)
            {
                float soft = entity is Player ? ((Player)entity).gfxOffY : entity is NPC ? ((NPC)entity).gfxOffY
                    : entity is Projectile ? ((Projectile)entity).gfxOffY : 0f;
                return (entity.Center + new Vector2(0f, soft)) / 16f;
            }
        }

        // Things that move say where they are in pixels. The game rounds that to a tile,
        // and passes it on to its light engine, which has the last patch here.
        [HarmonyPatch]
        static class InPixels
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return typeof(Lighting).GetMethods().Where(m => m.Name == "AddLight" && m.GetParameters()[0].ParameterType == typeof(Vector2));
            }

            static void Prefix(Vector2 position) { exact = position / 16f; }
        }

        // Lines of tiles. The game still lights the tiles as well, but those don't count here.
        [HarmonyPatch(typeof(Utils), "PlotTileLine", typeof(Vector2), typeof(Vector2), typeof(float), typeof(Utils.TileActionAttempt))]
        static class Lines
        {
            static void Prefix(Vector2 start, Vector2 end, Utils.TileActionAttempt plot)
            {
                if (!Smooth || plot.Method.Name != "CastLight" && plot.Method.Name != "CastLightOpen") return;
                addingLine = true;

                // One line goes from the middle of the player to where they will be a bit later. It would
                // jump with every landing, and the light gets there anyway. So that is one light in the middle.
                var projectile = updating as Projectile; // a pet can light up its player too
                Player player = projectile == null ? updating as Player : Main.player[projectile.owner];
                if (player != null && start == player.Center && plot.Method.Name == "CastLightOpen") end = start;

                int steps = (int)(Vector2.Distance(start, end) / 16f) + 1; // at most a tile apart
                for (int i = 0; i <= steps; i++) Keep(Vector2.Lerp(start, end, i / (float)steps) / 16f, DelegateMethods.v3_1);
            }

            static void Finalizer() { addingLine = false; }
        }

        // Every light ends up here.
        [HarmonyPatch(typeof(LightingEngine), "AddLight")]
        static class Remember
        {
            static void Prefix(int x, int y, Vector3 color)
            {
                if (addingLine) return;
                bool known = Smooth && (int)exact.X == x && (int)exact.Y == y;
                Vector2 place = known ? exact : new Vector2(x + 0.5f, y + 0.5f);
                exact = -Vector2.One;
                // Some only give a tile close to their middle, like a Mining Helmet.
                if (Smooth && !known && updating != null && Vector2.Distance(place, updating.Center / 16f) < 2.5f) place = updating.Center / 16f;
                Keep(place, color);
            }
        }

        static void Keep(Vector2 place, Vector3 color)
        {
            // Nobody collects lights on the title screen, or when the game does without them now.
            if (Main.gameMenu || Main.GameUpdateCount - tick > 8 || Math.Max(color.X, Math.Max(color.Y, color.Z)) <= 0f) return;
            if (updatingSparks)
            {
                newSparks.Add(new Light { Place = place, Color = color, Thing = World });
                return;
            }
            Thing owner = World;
            if (Smooth && updating != null && Vector2.Distance(place, updating.Center / 16f) < Near)
            {
                if (thing == null) thing = things.GetOrCreateValue(updating);
                thing.Start = start;
                place -= updating.Center / 16f;
                // Fast projectiles move several times per tick, and give light each time.
                var projectile = updating as Projectile;
                if (projectile != null) place -= projectile.velocity / 16f * (projectile.numUpdates + 1);
                owner = thing;
            }
            if (owner.NewLights.Count == 0) glowing.Add(owner);
            // The same light can come many times. That should count once.
            Vector3 before;
            owner.NewLights.TryGetValue(place, out before);
            owner.NewLights[place] = Vector3.Max(before, color);
        }

        // Once per frame. After a tick of the game, there are new lights, and this returns true.
        public static bool Collect()
        {
            if (tick == Main.GameUpdateCount) return false;
            tick = Main.GameUpdateCount;
            Utils.Swap(ref last, ref Lights);
            Lights.Clear();
            Utils.Swap(ref newSparks, ref Sparks);
            newSparks.Clear();

            ILookup<Thing, Light> before = last.ToLookup(light => light.Thing);
            foreach (Light light in last) light.Thing.Step = Vector2.Zero;
            foreach (Thing thing in glowing)
            {
                thing.Step = thing.End - thing.Start;
                if (thing.Step.Length() > Teleport) thing.Step = Vector2.Zero;
                foreach (KeyValuePair<Vector2, Vector3> light in thing.NewLights)
                    Lights.Add(GlideFrom(before[thing], new Light { Place = light.Key, Color = light.Value, Thing = thing }));
                thing.NewLights.Clear();
            }
            glowing.Clear();
            return true;
        }

        // Finds the same light in the last tick, and if it has jumped since then, lets it glide from there.
        // If a thing has several lights of that color, like a laser, there is no telling which is which.
        static Light GlideFrom(IEnumerable<Light> last, Light light)
        {
            if (light.Thing == World) return light;
            Light[] same = last.Where(other => Vector3.Distance(other.Color, light.Color) < 0.1f).Take(2).ToArray();
            if (same.Length != 1) return light;
            Light before = same[0];

            // Like a spring that pulls it to its place, just strong enough to stop there.
            light.Speed = before.Speed * (1f - 2f * Glide) - before.Behind * Glide * Glide;
            light.Behind = before.Behind + light.Speed;
            Vector2 moved = light.Place - before.Place;
            if (moved.Length() > Jump) light.Behind -= moved;
            return light;
        }
    }
}
