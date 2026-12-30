// Settings, read once at startup from RayTracedLight.cfg next to the mod DLL (the game's
// Mods folder). src/loader/Settings.cs reads and writes that file.

using System;
using System.Linq;
using TerrariaModLoader;

namespace RayTracedLight
{
    static class Config
    {
        public static int Resolution, RelightEvery, MinimumLight, Brightness, Sunlight, Sunbeams, LightBleeding, SmoothFading, SmoothWaves;

        const string Text =
@"# RayTracedLight settings. Restart the game after editing.
# To turn the whole mod off, use TerrariaModLoader.cfg.

# How fine the light is: 135, 270, 540 or 1080 points from top to bottom.
# Higher gives sharper shadows, but takes longer. 135 is the fastest.
Resolution = 270

# Redo the light on every frame (1), every 2nd frame (2) or every 4th (4).
# The work is spread evenly over those frames, so 4 costs about a quarter
# per frame. The light then follows a moving torch a little later.
RelightEvery = 1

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

# Smooths the movement in water that nobody touches (1), instead of
# showing it in blocks like the normal game (0).
SmoothWaves = 1
";

        static Config()
        {
            Settings.Read(typeof(Config), Text);
            Resolution = Nearest(Resolution, 135, 270, 540, 1080);
            RelightEvery = Nearest(RelightEvery, 1, 2, 4);
            MinimumLight = Limit(MinimumLight, 0, 100);
            Brightness = Limit(Brightness, 10, 300);
            Sunlight = Limit(Sunlight, 0, 200);
            Sunbeams = Limit(Sunbeams, 0, 300);
            LightBleeding = Limit(LightBleeding, 0, 200);
            SmoothFading = Limit(SmoothFading, 0, 2);
            SmoothWaves = Limit(SmoothWaves, 0, 1);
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
