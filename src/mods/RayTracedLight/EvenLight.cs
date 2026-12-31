// Even light: has the game draw the walls and blocks as if everything is fully lit.
//
// The game mixes its light into the picture of the world while it draws it. The
// ray-traced light has to replace that, not come on top of it. So while the game draws
// the walls and blocks, it finds the same light everywhere. Only daylight makes it
// brighter, and tiles that no light can reach stay black, because the game skips those
// to save time.
//
// Everything else still asks for the real light: players, enemies, dropped items, and
// enemies that only spawn in the dark.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.Graphics;
using Terraria.Graphics.Light;

namespace RayTracedLight
{
    static class EvenLight
    {
        // Not all the way to 1, as the game makes some blocks brighter than the light: ore
        // and gems shine up to 1.6 times as bright. Relight.hlsl makes up for it.
        public const float Lowest = 0.625f;

        public static readonly LightMap Map = new LightMap();
        public static bool Ready; // whether TileLights.cs has filled it
        public static bool InUse; // whether the game draws with it now
        public static bool Screenshot; // whether camera mode is taking one. Those keep the game's light

        public static readonly object Engine = AccessTools.Field(typeof(Lighting), "NewEngine").GetValue(null);
        static readonly FieldInfo mapInUse = AccessTools.Field(typeof(LightingEngine), "_activeLightMap");
        static readonly FieldInfo areaInUse = AccessTools.Field(typeof(LightingEngine), "_activeProcessedArea");
        static LightMap real; // the game's own light, while it is swapped out
        static Rectangle area; // the tiles it covers
        static float[] reach = new float[0];

        // With SmoothBlockLight = false, the FPS unlocker draws light in the steps of the normal
        // game. Those don't fit the smooth light of the rays, so this turns it on.
        static EvenLight()
        {
            Type unlocker = AccessTools.TypeByName("FpsUnlocker.Config");
            if (unlocker != null) AccessTools.Field(unlocker, "SmoothBlockLight").SetValue(null, true);
        }

        // The game doesn't draw tiles that are pitch black. The rays can get further than its own
        // light, for example through plants, so this finds the tiles around that light too, and marks them
        // in the map. It starts at 1, and goes down by what the rays lose in each tile.
        public static void FindReach(LightMap light, TileMap<float> losses)
        {
            int width = losses.Area.Width, height = losses.Area.Height;
            Map.SetSize(width, height);
            if (reach.Length != losses.Values.Length) reach = new float[losses.Values.Length];
            Parallel.For(0, height, y =>
            {
                for (int x = 0; x < width; x++) reach[y * width + x] = light[x, y] == Vector3.Zero ? 0f : 1f;
                Reach(losses, y * width, 1, width);
                Reach(losses, y * width + width - 1, -1, width);
            });
            Parallel.For(0, width, x =>
            {
                Reach(losses, x, width, height);
                Reach(losses, (height - 1) * width + x, -width, height);
                for (int y = 0; y < height; y++) Map[x, y] = new Vector3(reach[y * width + x]);
            });
        }

        // Goes through one row or column.
        static void Reach(TileMap<float> losses, int i, int step, int count)
        {
            float left = 0f;
            for (; count > 0; count--, i += step)
            {
                left = Math.Max(left - losses.Values[i], reach[i]);
                reach[i] = left;
            }
        }

        // Decides once per frame, as a picture that is half done can't change its light anymore.
        [HarmonyPatch(typeof(Main), "DoDraw")]
        static class EveryFrame
        {
            static void Prefix()
            {
                // On the title screen, forget the light of the last world.
                if (Main.gameMenu) Ready = TileLights.Scanned = false;
                InUse = Ready && Lighting.UsingNewLighting && !Main.drawToScreen; // needs the "Color" lighting mode
            }
        }

        [HarmonyPatch(typeof(Main), "DrawCapture")]
        static class Screenshots
        {
            static void Prefix() { Screenshot = true; }
            static void Finalizer() { Screenshot = false; }
        }

        public static bool On { get { return real != null; } }

        // Returns false if it was already on.
        public static bool Start()
        {
            if (real != null) return false;
            real = (LightMap)mapInUse.GetValue(Engine);
            area = (Rectangle)areaInUse.GetValue(Engine);
            mapInUse.SetValue(Engine, Map);
            return true;
        }

        public static void Stop()
        {
            mapInUse.SetValue(Engine, real);
            real = null;
        }

        // The more light, the more sparkles the game adds to ore and life crystals. That needs its own light.
        [HarmonyPatch(typeof(TileDrawing), "DrawTiles_EmitParticles")]
        static class Sparkles
        {
            static void Prefix(int i, int j, ref Color tileLight)
            {
                if (real != null && area.Contains(i, j)) tileLight = new Color(real[i - area.X, j - area.Y] * Lighting.GlobalBrightness);
            }
        }

        // The pictures of the world that the game keeps and moves along with the screen.
        [HarmonyPatch]
        static class KeptPictures
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (string name in new[] { "RenderWallsAndBlacks", "RenderTiles", "RenderTiles2", "RenderBackground", "RenderBackgroundWater", "RenderWater" })
                    yield return AccessTools.Method(typeof(Main), name);
            }

            static void Prefix(MethodBase __originalMethod, out bool __state)
            {
                // Near shimmer, the water at the back is drawn before the part that gets the
                // ray-traced light, so it needs the game's light.
                bool ownLight = __originalMethod.Name == "RenderBackgroundWater" && Main.shimmerAlpha > 0f;
                __state = InUse && !Screenshot && !ownLight && Start();
            }

            // A finalizer runs even if the game's code runs into an error.
            static void Finalizer(bool __state)
            {
                if (__state) Stop();
            }
        }

        // When the even light goes on or off, all of those pictures have to be redrawn at once.
        // The game does that by itself for pictures that are in the wrong place.
        [HarmonyPatch(typeof(Main), "RenderToTargets")]
        static class RedrawAll
        {
            static readonly string[] pictures = { "waterTarget", "backWaterTarget", "backgroundTarget", "backgroundTargetSwap", "wallTarget", "tileTarget", "tile2Target" };
            static readonly FieldInfo place = AccessTools.Field(typeof(WorldSceneLayerTarget), "_position");
            static bool even; // how they were drawn last

            [HarmonyPriority(Priority.Last)]
            static void Prefix()
            {
                if (even == InUse || !Main.render) return;
                even = InUse;
                foreach (string name in pictures) place.SetValue(AccessTools.Field(typeof(Main), name).GetValue(null), Vector2.Zero);
            }
        }
    }
}
