// Settings, read once at startup from RayTracedLight.cfg next to the mod DLL (the game's
// Mods folder). src/loader/Settings.cs reads and writes that file.

using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TerrariaModLoader;

namespace RayTracedLight
{
    static class Config
    {
        [Choices(68, 135, 270, 540, 1080)] public static int Resolution;
        [Range(0, 100, 5)] public static int MinimumLight;
        [Range(10, 300, 5)] public static int Brightness;
        [Range(0, 200, 5)] public static int Sunlight, LightBleeding;
        [Range(0, 300, 5)] public static int Sunbeams;
        [Choices(0, 1, 2)] public static int SmoothFading;

        // FpsUnlocker.cfg has the settings for what changes from frame to frame, like SmoothLight, and for the F7 chart.
        public static int RelightEvery { get { return relightEvery == null ? 1 : (int)relightEvery.GetValue(null); } }
        public static bool SeparateDrawChart { get { return separateDrawChart != null && (bool)separateDrawChart.GetValue(null); } }
        static readonly Type fpsUnlocker = AccessTools.TypeByName("FpsUnlocker.Config"); // null if that mod is off
        static readonly FieldInfo relightEvery = AccessTools.Field(fpsUnlocker, "RelightEvery"), separateDrawChart = AccessTools.Field(fpsUnlocker, "SeparateDrawChart");

        const string Text =
@"# RayTracedLight settings. Restart the game after editing, or press F6 in the game.
# To turn the whole mod off, use TerrariaModLoader.cfg.
# FpsUnlocker.cfg has the settings for how smoothly the light moves: SmoothLight
# and RelightEvery.

# How fine the light is: 68, 135, 270, 540 or 1080 points from top to bottom.
# Higher gives sharper shadows, but takes longer. 68 is the fastest.
Resolution = 270

# How dark a shadow can get, as a percentage of the normal game's light.
# 0 = pitch black where no light reaches, 100 = never darker than normal.
MinimumLight = 20

# How bright the ray-traced light is, in percent.
Brightness = 100

# How strong the light of the sun is, in percent. 0 turns it off.
# Sunlight: shadows of trees and hills, and brighter spots in the sun.
Sunlight = 100
# Sunbeams: light in the air where the sun gets through, up to 300.
Sunbeams = 100
# LightBleeding: at sunrise and sunset, the sun shines around edges.
LightBleeding = 100

# Smooths light where it fades into the dark: on walls and blocks (2), only
# on walls (1), or not at all (0). Without it, the last few steps to black
# show as rings around a light.
SmoothFading = 2
";

        static Config()
        {
            Settings.Read(typeof(Config), Text);
            Resolution = Nearest(Resolution, 68, 135, 270, 540, 1080);
            MinimumLight = Limit(MinimumLight, 0, 100);
            Brightness = Limit(Brightness, 10, 300);
            Sunlight = Limit(Sunlight, 0, 200);
            Sunbeams = Limit(Sunbeams, 0, 300);
            LightBleeding = Limit(LightBleeding, 0, 200);
            SmoothFading = Limit(SmoothFading, 0, 2);
            Settings.Write(typeof(Config), Text);
        }

        static int Nearest(int number, params int[] possible)
        {
            return possible.OrderBy(p => Math.Abs((long)p - number)).First();
        }

        static int Limit(int number, int least, int most)
        {
            return Math.Max(least, Math.Min(number, most));
        }
    }
}
