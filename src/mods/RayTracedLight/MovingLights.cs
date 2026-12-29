// Moving lights: a torch in your hand, projectiles, glowing enemies, sparks.
//
// The game gives each of these to the tile it is in, so its light jumps from tile to
// tile. This remembers the exact place, and shares the light between the 4 nearest
// tiles: the closer to one, the more it gets. The light, and the shadows with it,
// then moves smoothly.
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
//
// Every tick has new lights, and there can be more or fewer of them than before. So the lights
// of the last tick always fade into those of this one, or the light would flicker.
//
// Sparks are different. Flames, life crystals and fast boots throw off lots of them, and
// each one gives light for a moment. For the rays, a single spark could light up a whole
// cave, which then flickers. So the light of sparks is weak, and slowly fades in and out.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Terraria;
using Terraria.Enums;
using Terraria.Graphics.Light;

namespace RayTracedLight
{
    static class MovingLights
    {
        // A player, enemy, projectile or dropped item that gives light.
        class Thing
        {
            public Vector2 Start, End; // where its middle was before and after it moved, in tiles
            public Vector2 Step;       // how far it moved in this tick
            public readonly Dictionary<Vector2, Vector3> NewLights = new Dictionary<Vector2, Vector3>(); // place and color
        }

        struct Light
        {
            public Vector2 Place; // in tiles, counted from the middle of the thing
            public Vector2 Behind, Speed; // after a jump: how far it still is from that place, and how fast it gets there
            public Vector3 Color, Given;  // now, and as the game gave it
            public float Share; // the game gives some lights as a line of tiles, which share the light of one
            public Thing Thing;

            // How far along the tick: 0 is before the thing moved, 1 is after it.
            public Vector2 At(float progress) { return Place + Behind + Thing.End - Thing.Step * (1f - progress); }
        }

        const float Few = 2f;       // this many lights close together all keep their full brightness
        const float Near = 10f;     // lights that are more tiles away from a thing stay where they are
        const float Teleport = 20f; // moving more tiles than this in one tick is a jump
        const float Jump = 1.5f;    // a light that moves more tiles than this in one tick, seen from its thing, glides there
        const float Glide = 0.2f;   // how fast it glides. Higher is faster.

        static readonly ConditionalWeakTable<Entity, Thing> things = new ConditionalWeakTable<Entity, Thing>(); // forgets those that are gone
        static readonly Thing world = new Thing(); // has all the lights that stay where they are
        static readonly List<Thing> glowing = new List<Thing>(); // everything with new lights
        static List<Light> last = new List<Light>(), now = new List<Light>();
        static uint tick;

        // The light of the sparks in each tile: of this tick, and as it is now.
        static readonly Dictionary<Point, Vector3> newSparks = new Dictionary<Point, Vector3>(), sparks = new Dictionary<Point, Vector3>();

        // What the game is updating now, where that was before, and its light if it gave any.
        static Entity updating;
        static Vector2 start;
        static Thing thing;
        static bool updatingSparks, addingLine;
        static Vector2 exact; // the place of the light that the game is adding now, if it said so

        [HarmonyPatch(typeof(Dust), "UpdateDust")]
        static class Sparks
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

        // Lines of tiles. The game still lights the tiles as well, but those don't count for the rays.
        [HarmonyPatch(typeof(Utils), "PlotTileLine", typeof(Vector2), typeof(Vector2), typeof(float), typeof(Utils.TileActionAttempt))]
        static class Lines
        {
            static void Prefix(Vector2 start, Vector2 end, Utils.TileActionAttempt plot)
            {
                if (plot.Method.Name != "CastLight" && plot.Method.Name != "CastLightOpen") return;
                addingLine = true;

                // One line goes from the middle of the player to where they will be a bit later. It would
                // jump with every landing, and rays get there anyway. So that is one light in the middle.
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
                bool known = (int)exact.X == x && (int)exact.Y == y;
                Vector2 place = known ? exact : new Vector2(x + 0.5f, y + 0.5f);
                exact = -Vector2.One;
                // Some only give a tile close to their middle, like a Mining Helmet.
                if (!known && updating != null && Vector2.Distance(place, updating.Center / 16f) < 2.5f) place = updating.Center / 16f;
                Keep(place, color);
            }
        }

        static void Keep(Vector2 place, Vector3 color)
        {
            // Nobody collects lights on the title screen, or when the light isn't traced.
            if (Main.gameMenu || Main.GameUpdateCount - tick > 8 || TileLights.Strength(color) <= 0f) return;
            if (updatingSparks)
            {
                AddBrightest(newSparks, TileAt(place), color);
                return;
            }
            Thing owner = world;
            if (updating != null && Vector2.Distance(place, updating.Center / 16f) < Near)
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
            AddBrightest(owner.NewLights, place, color);
        }

        static Point TileAt(Vector2 place)
        {
            return new Point((int)place.X, (int)place.Y);
        }

        // The same light can come many times. That should count once.
        static void AddBrightest<T>(Dictionary<T, Vector3> lights, T place, Vector3 color)
        {
            Vector3 before;
            lights.TryGetValue(place, out before);
            lights[place] = Vector3.Max(before, color);
        }

        // Once per frame. After a tick of the game, there are new lights.
        public static void Collect()
        {
            if (tick == Main.GameUpdateCount) return;
            tick = Main.GameUpdateCount;
            Rectangle area = TileLights.Glow.Area;
            Utils.Swap(ref last, ref now);
            now.Clear();

            ILookup<Thing, Light> before = last.ToLookup(light => light.Thing);
            foreach (Light light in last) light.Thing.Step = Vector2.Zero;
            foreach (Thing thing in glowing)
            {
                thing.Step = thing.End - thing.Start;
                if (thing.Step.Length() > Teleport) thing.Step = Vector2.Zero;
                foreach (KeyValuePair<Vector2, Vector3> light in thing.NewLights)
                    now.Add(GlideFrom(before[thing], new Light { Place = light.Key, Color = light.Value, Given = light.Value, Share = Share(light, thing), Thing = thing }));
                thing.NewLights.Clear();
            }
            glowing.Clear();
            now.RemoveAll(light => !area.Contains(TileAt(light.At(1f))));

            // Lights close together share their brightness, see Crowd.cs.
            Count(now, area);
            for (int i = 0; i < now.Count; i++)
            {
                Light light = now[i];
                light.Color *= light.Share * crowd.Boost(light.At(1f) - area.TopLeft(), TileLights.Strength(light.Color), Few);
                now[i] = light;
            }
            AddSparks(area);
        }

        // Finds the same light in the last tick, and if it has jumped since then, lets it glide from there.
        // If a thing has several lights of that color, like a laser, there is no telling which is which.
        static Light GlideFrom(IEnumerable<Light> last, Light light)
        {
            if (light.Thing == world) return light;
            Light[] same = last.Where(other => Vector3.Distance(other.Given, light.Given) < 0.1f).Take(2).ToArray();
            if (same.Length != 1) return light;
            Light before = same[0];

            // Like a spring that pulls it to its place, just strong enough to stop there.
            light.Speed = before.Speed * (1f - 2f * Glide) - before.Behind * Glide * Glide;
            light.Behind = before.Behind + light.Speed;
            Vector2 moved = light.Place - before.Place;
            if (moved.Length() > Jump) light.Behind -= moved;
            return light;
        }

        // Lights of the same thing with the same color are parts of one light, when they are close together.
        static float Share(KeyValuePair<Vector2, Vector3> light, Thing thing)
        {
            if (thing == world) return 1f;
            return 1f / thing.NewLights.Where(other => other.Value == light.Value)
                .Sum(other => MathHelper.Clamp(1.5f - Vector2.Distance(light.Key, other.Key) / 3.5f, 0f, 1f));
        }

        // Each tick, the light of the sparks in a tile gets 15% closer to what it should be.
        static void AddSparks(Rectangle area)
        {
            foreach (Point tile in sparks.Keys.Union(newSparks.Keys).ToArray())
            {
                Vector3 before, after;
                sparks.TryGetValue(tile, out before);
                newSparks.TryGetValue(tile, out after);
                Vector3 color = Vector3.Lerp(before, after, 0.15f);
                if (area.Contains(tile) && TileLights.Strength(color) > 0.01f) sparks[tile] = color;
                else sparks.Remove(tile);
            }
            newSparks.Clear();

            // A few sparks hardly give light. Many of them, like a trail of flames, get close to a torch.
            var lights = sparks.Select(s => new Light { Place = new Vector2(s.Key.X + 0.5f, s.Key.Y + 0.5f), Color = s.Value, Share = 1f, Thing = world }).ToList();
            Count(lights, area);
            foreach (Light light in lights)
            {
                Vector3 color = light.Color * Crowd.Torch / (8f + crowd.Around(light.Place - area.TopLeft(), 3.5f));
                now.Add(new Light { Place = light.Place, Color = color, Thing = world });
            }
        }

        static readonly Crowd crowd = new Crowd();

        static void Count(List<Light> lights, Rectangle area)
        {
            float[] strengths = crowd.Clear(area);
            foreach (Light light in lights)
            {
                int first = Divide(light.At(1f), area);
                for (int i = 0; i < 4 && first >= 0; i++) strengths[Tile(first, i, area)] += TileLights.Strength(light.Color) * light.Share * shares[i];
            }
            crowd.Count();
        }

        // Adds the lights to the tiles.
        public static void AddTo(TileMap<HalfVector4> glow)
        {
            // How far this frame is into the tick, 0 to 1. Without the FPS unlocker, there is one frame per tick.
            float progress = 1f;
            if (unlocker && Main.FrameSkipMode == FrameSkipMode.Off)
                progress = MathHelper.Clamp((float)(Main.UpdateTimeAccumulator / Main.TARGET_FRAME_TIME), 0f, 1f);

            foreach (Light light in last) Add(glow, light.At(progress), light.Color * (1f - progress));
            foreach (Light light in now) Add(glow, light.At(progress), light.Color * progress);
        }

        static readonly bool unlocker = AccessTools.TypeByName("FpsUnlocker.Config") != null;

        static void Add(TileMap<HalfVector4> glow, Vector2 place, Vector3 color)
        {
            int first = Divide(place, glow.Area);
            if (first < 0) return;

            // Blocks get no share, or a torch next to a wall would light it up from the inside. The
            // other tiles get that instead, until the light is so deep in the blocks that it fades out.
            float all = 0f;
            for (int i = 0; i < 4; i++)
            {
                if (glow.Values[Tile(first, i, glow.Area)].ToVector4().W > 0.5f) shares[i] = 0f;
                all += shares[i];
            }
            if (all < 0.001f) return;
            Room.Fill(glow, first);
            color *= Math.Min(all * 2f, 1f) / all;
            for (int i = 0; i < 4; i++)
            {
                if (shares[i] == 0f) continue;
                int index = Tile(first, i, glow.Area);
                Vector4 tile = glow.Values[index].ToVector4();
                Vector3 light = TileLights.Spread(color * shares[i], tile.W);
                glow.Values[index] = new HalfVector4(tile + new Vector4(light, 0f));
            }
        }

        // Divides a light between the 4 nearest tiles. Returns the first of them, or -1 outside the area.
        static int Divide(Vector2 place, Rectangle area)
        {
            float left = (float)Math.Floor(place.X - 0.5f), top = (float)Math.Floor(place.Y - 0.5f);
            float right = place.X - 0.5f - left, down = place.Y - 0.5f - top;
            int x = (int)left - area.X, y = (int)top - area.Y;
            if (x < 0 || y < 0 || x + 1 >= area.Width || y + 1 >= area.Height) return -1;

            shares[0] = (1f - right) * (1f - down);
            shares[1] = right * (1f - down);
            shares[2] = (1f - right) * down;
            shares[3] = right * down;
            return y * area.Width + x;
        }

        static readonly float[] shares = new float[4]; // of the 4 tiles: top left, top right, bottom left, bottom right

        static int Tile(int first, int i, Rectangle area)
        {
            return first + i % 2 + i / 2 * area.Width;
        }
    }
}
