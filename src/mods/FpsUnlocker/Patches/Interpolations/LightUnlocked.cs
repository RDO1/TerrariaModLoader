// Light: moves the light of torches in your hand, projectiles, enemies and so on smoothly.
//
// The game gives such a light to the tile it is in, spreads it from tile to tile, and mixes it
// into its pictures of the walls and blocks. It only does that when it redraws those, about 15
// times a second (see RedrawRate.cs). So moving light jumps from tile to tile, a few times
// a second.
//
// ExactLights.cs in the loader remembers where each light really is. There are two ways to use that:
//
//   - RayTracedLight follows rays from those places. Then this only switches them on.
//   - Otherwise, this keeps the light that moves apart from the light of the world, which hardly
//     changes. Once per tick, it spreads the moving light again, with the game's own code, but from
//     the exact place. LightOnWorld.cs then puts it on the finished pictures, on every frame.
//     Redrawing the walls and blocks for it isn't needed.

using System;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.Capture;
using Terraria.Graphics.Light;
using TerrariaModLoader;

namespace FpsUnlocker
{
    static class LightUnlocked
    {
        const float Fade = 0.9f;       // how much of a light is left in the tick after it went out
        const float Darkest = 0.0185f; // the game doesn't spread light that is weaker than this

        public static bool On;  // whether this puts the light on the world
        public static bool Lit; // whether there is any moving light

        static LightMap still;                                      // the light of the world
        static LightMap moving = new LightMap(), before = new LightMap(); // the light that moves, now and in the last tick
        static LightMap all = new LightMap();                       // both together, which the game uses for everything
        static Rectangle area, beforeArea;                          // the tiles they cover
        static bool changed;                                        // whether they have to be put together again
        static LightMaskMode[] kinds = new LightMaskMode[0];        // what each tile is made of

        static readonly object engine = AccessTools.Field(typeof(Lighting), "NewEngine").GetValue(null);
        static readonly FieldInfo mapInUse = AccessTools.Field(typeof(LightingEngine), "_activeLightMap");
        static readonly FieldInfo areaInUse = AccessTools.Field(typeof(LightingEngine), "_activeProcessedArea");
        static readonly FieldInfo colors = AccessTools.Field(typeof(LightMap), "_colors");
        static readonly FieldInfo masks = AccessTools.Field(typeof(LightMap), "_mask");

        [HarmonyPatch(typeof(Main), "DoDraw")]
        static class EveryFrame
        {
            static readonly bool rayTraced = AccessTools.TypeByName("RayTracedLight.TracedLight") != null;

            // Harmony calls this when it loads the mod.
            static bool Prepare()
            {
                ExactLights.FpsUnlocked = true;
                ExactLights.Smooth = Config.SmoothLight;
                if (Config.SmoothLight) ExactLights.Start();
                return true;
            }

            static void Prefix()
            {
                On = Config.SmoothLight && !rayTraced && FpsManager.Unlocked && Lighting.UsingNewLighting
                    && !Main.drawToScreen && !Main.gameMenu && !CaptureManager.Instance.IsCapturing;
                if (On || still == null) return;
                // From here on, the game does it the normal way, for example for a picture of the in-game camera.
                ExactLights.Collect();
                foreach (ExactLights.Light light in ExactLights.Lights) Lighting.AddLight(light.At(1f) * 16f, light.Color);
                still = null;
                Lit = false;
            }
        }

        // The game's own list of moving lights stays empty.
        [HarmonyPatch(typeof(LightingEngine), "AddLight")]
        static class KeepApart
        {
            static bool Prefix() { return !On; }
        }

        // The game has worked out the light of the world. Normally, that is what it uses from now on.
        [HarmonyPatch(typeof(LightingEngine), "Present")]
        static class NewLight
        {
            static bool Prefix(ref LightMap ____activeLightMap, ref LightMap ____workingLightMap, Rectangle ____workingProcessedArea)
            {
                if (!On)
                {
                    if (____activeLightMap == all) ____activeLightMap = new LightMap(); // or the game would write in it
                    return true;
                }
                if (still == null) still = new LightMap();
                Utils.Swap(ref still, ref ____workingLightMap);
                area = ____workingProcessedArea;
                FindKinds();
                changed = true;
                LightOnWorld.OwnFound = false;
                return false;
            }
        }

        // Before the game redraws any walls and blocks, which needs the newest light.
        [HarmonyPatch(typeof(Main), "RenderToTargets")]
        static class EveryTick
        {
            [HarmonyPriority(Priority.First)]
            static void Prefix()
            {
                if (!On) return;
                bool newLights = ExactLights.Collect();
                if (still == null) return;
                if (!FpsManager.ExtraFrame) LightOnWorld.NextTick();
                if (newLights)
                {
                    Utils.Swap(ref moving, ref before);
                    beforeArea = (Rectangle)areaInUse.GetValue(engine);
                    if (ExactLights.Lights.Count + ExactLights.Sparks.Count > 0 || Lit) changed = true;
                }
                if (!changed) return;
                changed = false;
                Spread();
            }
        }

        static void Spread()
        {
            int width = area.Width, height = area.Height;
            moving.SetSize(width, height);
            all.SetSize(width, height);
            var movingColors = (Vector3[])colors.GetValue(moving);
            Array.Clear(movingColors, 0, width * height);
            if (ExactLights.Lights.Count + ExactLights.Sparks.Count > 0)
            {
                masks.SetValue(moving, kinds);
                foreach (ExactLights.Light light in ExactLights.Lights) Add(light, movingColors);
                foreach (ExactLights.Light light in ExactLights.Sparks) Add(light, movingColors);
                moving.Blur();
            }

            // Lights that went out fade away, or those that aren't there in every tick would flicker.
            var stillColors = (Vector3[])colors.GetValue(still);
            var beforeColors = (Vector3[])colors.GetValue(before);
            var allColors = (Vector3[])colors.GetValue(all);
            bool fading = Lit, anyLit = false;
            int left = area.X - beforeArea.X, top = area.Y - beforeArea.Y;
            Parallel.For(0, width, x =>
            {
                bool columnLit = false;
                bool wasThere = fading && x + left >= 0 && x + left < before.Width;
                for (int y = 0; y < height; y++)
                {
                    int i = x * height + y; // the game keeps them column after column
                    Vector3 light = movingColors[i];
                    if (wasThere && y + top >= 0 && y + top < before.Height)
                    {
                        Vector3 old = beforeColors[(x + left) * before.Height + y + top];
                        light.X = Brightest(light.X, old.X * Fade);
                        light.Y = Brightest(light.Y, old.Y * Fade);
                        light.Z = Brightest(light.Z, old.Z * Fade);
                        movingColors[i] = light;
                    }
                    if (light.X + light.Y + light.Z > 0f) columnLit = true;

                    Vector3 world = stillColors[i];
                    if (world.X > light.X) light.X = world.X;
                    if (world.Y > light.Y) light.Y = world.Y;
                    if (world.Z > light.Z) light.Z = world.Z;
                    allColors[i] = light;
                }
                if (columnLit) anyLit = true;
            });
            Lit = anyLit;
            LightOnWorld.Take(area, allColors);
            mapInUse.SetValue(engine, all);
            areaInUse.SetValue(engine, area);
        }

        static float Brightest(float light, float old)
        {
            return old > light && old > Darkest ? old : light;
        }

        // Gives a light to the 4 tiles around its exact place, each as much as would get to its middle.
        // When the light moves, they change little by little, and so does all the light they spread.
        static void Add(ExactLights.Light light, Vector3[] tiles)
        {
            Vector2 place = light.At(1f) - new Vector2(area.X + 0.5f, area.Y + 0.5f);
            int left = (int)Math.Floor(place.X), top = (int)Math.Floor(place.Y);
            if (left < 0 || top < 0 || left + 1 >= area.Width || top + 1 >= area.Height) return;
            float right = place.X - left, down = place.Y - top;
            int row = down < 0.5f ? 0 : 1;

            for (int x = 0; x < 2; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    // The way there goes sideways first, then up or down. Each half can be in another tile.
                    Vector3 loss = Vector3.Zero;
                    for (int half = 0; half < 2; half++)
                    {
                        loss += Way(right, x, half) * losses[(int)moving.GetMask(left + half, top + row)];
                        loss += Way(down, y, half) * losses[(int)moving.GetMask(left + x, top + half)];
                    }
                    int i = (left + x) * area.Height + top + y;
                    tiles[i] = Vector3.Max(tiles[i], light.Color * new Vector3((float)Math.Exp(-loss.X), (float)Math.Exp(-loss.Y), (float)Math.Exp(-loss.Z)));
                }
            }
        }

        // From one place to another, both between 0 and 1: how much of the way is below 0.5 (half = 0) or above it.
        static float Way(float from, float to, int half)
        {
            float first = Math.Min(from, to), last = Math.Max(from, to);
            return Math.Max(0f, half == 0 ? Math.Min(last, 0.5f) - first : last - Math.Max(first, 0.5f));
        }

        // How much light is lost in one tile of each kind, in the order of LightMaskMode. Light keeps
        // exp(-loss) of its strength.
        static readonly Vector3[] losses = new Vector3[5];

        // Finds out what each tile is made of, and how much light that takes away. In every tile of water, the
        // game takes away another 1 or 2%, picked at random each time, which would flicker here. Honey
        // doesn't have that, so here water counts as honey and honey as water.
        static void FindKinds()
        {
            var real = (LightMaskMode[])masks.GetValue(still);
            if (kinds.Length != real.Length) kinds = new LightMaskMode[real.Length];
            for (int i = 0; i < area.Width * area.Height; i++)
                kinds[i] = real[i] == LightMaskMode.Water ? LightMaskMode.Honey : real[i] == LightMaskMode.Honey ? LightMaskMode.Water : real[i];

            foreach (LightMap map in new[] { moving, before })
            {
                map.NonVisiblePadding = still.NonVisiblePadding;
                map.LightDecayThroughAir = still.LightDecayThroughAir;
                map.LightDecayThroughSolid = still.LightDecayThroughSolid;
                map.LightDecayThroughCrackedBrick = still.LightDecayThroughCrackedBrick;
                map.LightDecayThroughHoney = still.LightDecayThroughWater * 0.985f;
                map.LightDecayThroughWater = still.LightDecayThroughHoney / 0.985f;
            }
            var kept = new[]
            {
                new Vector3(moving.LightDecayThroughAir), new Vector3(moving.LightDecayThroughSolid),
                moving.LightDecayThroughWater, moving.LightDecayThroughHoney, new Vector3(moving.LightDecayThroughCrackedBrick),
            };
            for (int i = 0; i < losses.Length; i++)
                losses[i] = -new Vector3((float)Math.Log(kept[i].X), (float)Math.Log(kept[i].Y), (float)Math.Log(kept[i].Z));
        }
    }
}
