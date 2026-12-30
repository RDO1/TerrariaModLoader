// Moving lights: a torch in your hand, projectiles, glowing enemies, sparks.
//
// ExactLights.cs in the loader remembers where each of them is, and FpsUnlocker decides with SmoothLight
// whether they move smoothly. This gets them ready for the rays. It shares the light between
// the 4 nearest tiles: the closer to one, the more it gets. The light, and the shadows with
// it, then moves smoothly.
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
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Terraria;
using TerrariaModLoader;

namespace RayTracedLight
{
    static class MovingLights
    {
        struct Light
        {
            public ExactLights.Light Exact;
            public Vector3 Color; // what is left of its color, as lights close together share their brightness
        }

        const float Few = 2f; // this many lights close together all keep their full brightness

        static List<Light> last = new List<Light>(), now = new List<Light>();

        // The light of the sparks in each tile: of this tick, and as it is now.
        static readonly Dictionary<Point, Vector3> newSparks = new Dictionary<Point, Vector3>(), sparks = new Dictionary<Point, Vector3>();

        // Once per frame. After a tick of the game, there are new lights.
        public static void Collect()
        {
            if (!ExactLights.Collect()) return;
            Rectangle area = TileLights.Glow.Area;
            Utils.Swap(ref last, ref now);
            now.Clear();
            foreach (IGrouping<ExactLights.Thing, ExactLights.Light> lights in ExactLights.Lights.GroupBy(light => light.Thing))
            {
                foreach (ExactLights.Light light in lights)
                    if (area.Contains(TileAt(light.At(1f)))) now.Add(new Light { Exact = light, Color = light.Color * Share(light, lights) });
            }

            // Lights close together share their brightness, see Crowd.cs.
            Count(now, area);
            for (int i = 0; i < now.Count; i++)
            {
                Light light = now[i];
                light.Color *= crowd.Boost(light.Exact.At(1f) - area.TopLeft(), TileLights.Strength(light.Exact.Color), Few);
                now[i] = light;
            }
            AddSparks(area);
        }

        static Point TileAt(Vector2 place)
        {
            return new Point((int)place.X, (int)place.Y);
        }

        // Lights of the same thing with the same color are parts of one light, when they are close together.
        // The game gives some as a line of tiles.
        static float Share(ExactLights.Light light, IEnumerable<ExactLights.Light> lights)
        {
            if (light.Thing == ExactLights.World) return 1f;
            return 1f / lights.Where(other => other.Color == light.Color)
                .Sum(other => MathHelper.Clamp(1.5f - Vector2.Distance(light.Place, other.Place) / 3.5f, 0f, 1f));
        }

        // Each tick, the light of the sparks in a tile gets 15% closer to what it should be.
        static void AddSparks(Rectangle area)
        {
            foreach (ExactLights.Light spark in ExactLights.Sparks)
            {
                Vector3 other;
                newSparks.TryGetValue(TileAt(spark.Place), out other);
                newSparks[TileAt(spark.Place)] = Vector3.Max(spark.Color, other); // the brightest in each tile counts
            }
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
            var lights = sparks.Select(s => new Light
            {
                Exact = new ExactLights.Light { Place = new Vector2(s.Key.X + 0.5f, s.Key.Y + 0.5f), Thing = ExactLights.World },
                Color = s.Value,
            }).ToList();
            Count(lights, area);
            foreach (Light light in lights)
            {
                float around = crowd.Around(light.Exact.Place - area.TopLeft(), 3.5f);
                now.Add(new Light { Exact = light.Exact, Color = light.Color * Crowd.Torch / (8f + around) });
            }
        }

        static readonly Crowd crowd = new Crowd();

        static void Count(List<Light> lights, Rectangle area)
        {
            float[] strengths = crowd.Clear(area);
            foreach (Light light in lights)
            {
                int first = Divide(light.Exact.At(1f), area);
                for (int i = 0; i < 4 && first >= 0; i++) strengths[Tile(first, i, area)] += TileLights.Strength(light.Color) * shares[i];
            }
            crowd.Count();
        }

        // Adds the lights to the tiles.
        public static void AddTo(TileMap<HalfVector4> glow)
        {
            float progress = ExactLights.Progress;
            foreach (Light light in last) Add(glow, light.Exact.At(progress), light.Color * (1f - progress));
            foreach (Light light in now) Add(glow, light.Exact.At(progress), light.Color * progress);
        }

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
