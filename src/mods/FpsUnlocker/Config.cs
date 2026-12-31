// Settings, read once at startup from FpsUnlocker.cfg next to the mod DLL (the game's
// Mods folder). src/loader/Settings.cs reads and writes that file. What each one
// does is in the text below.

using System;
using TerrariaModLoader;

namespace FpsUnlocker
{
    static class Config
    {
#pragma warning disable 649 // the compiler can't see that Settings.Read gives these their values
        [Range(60, 500, 1, true)] public static int FpsCap;
        [Range(15, 240, 5, true)] public static int RedrawRate;
        [Choices(1, 2, 4)] public static int RelightEvery;
        [Range(16, 800, 16)] public static float SnapDistance;
        [Choices("Unlocked", "Vanilla", "2x", "3x", "4x")] public static string CraftingSpeed;
        public static bool SmoothMovement, SmoothCursor, SmoothNPCs, SmoothItems, SmoothDust, SmoothGore,
            SmoothProjectiles, SmoothLight, SmoothWaves, SmoothSunMoon, SmoothLogo, SmoothStars, SmoothMovingItems, SmoothCraftingScroll;
        public static bool FixCraftingScroll, FixAnimationSpeed;
        public static bool FastCaveBackground, FastSolidTiles, FastPlainBlocks, SmoothBlockLight,
            FastLiquids, FastVines, SplitRedraw, FastWaterfalls, BalanceFrames, OneFrameAtATime, PrepareNewAreas, FastStars,
            FastPlantSunlight, EarlyCleanup, FastRainbowTrails, PreloadPictures, FastTimingTable, SeparateDrawChart,
            FastInventory, PreloadBackgrounds;
#pragma warning restore 649

        static readonly string[] craftingSpeeds = { "Unlocked", "Vanilla", "2x", "3x", "4x" };

        // The same as a number: steps per tick, or 0 for Unlocked.
        public static int CraftingSteps { get { return Array.IndexOf(craftingSpeeds, CraftingSpeed); } }

        const string Text =
@"# FpsUnlocker settings. Restart the game after editing, or press F6 in the game.
# The unlock only applies with the in-game Frame Skip option set to Off.
# To turn the whole mod off, use TerrariaModLoader.cfg.

# Highest frames per second. 0 = no cap (the game still stops at your
# monitor's refresh rate). Values from 1 to 59 are raised to 60, because
# gameplay would slow down below 60.
FpsCap = 0

# Move your character, and the camera with it, smoothly between the game's
# 60 Hz ticks.
SmoothMovement = true

# If your character moves more than this many pixels in one tick (teleport,
# respawn), it jumps instead of gliding.
SnapDistance = 320

# Draw the mouse cursor at the full frame rate.
SmoothCursor = true

# Move bosses, enemies and town NPCs smoothly between ticks.
SmoothNPCs = true

# Turn swung items smoothly between ticks. false = swings stay at 60 Hz, but
# the item still follows your hand.
SmoothItems = true

# Move dust (sparks, smoke, blood drops and other small particles) smoothly
# between ticks.
SmoothDust = true

# Move gore (body chunks, falling leaves, smoke puffs) smoothly between ticks.
SmoothGore = true

# Move projectiles (arrows, spells, minions, hooks, sword slashes, whips)
# smoothly between ticks.
SmoothProjectiles = true

# Move the light of torches in your hand, projectiles, enemies and other moving
# things smoothly, instead of from block to block. Also for the shadows of
# RayTracedLight. Only for Color lighting.
SmoothLight = true

# Smooth the movement in water that nobody touches, instead of showing it in
# blocks. Needs Waves Quality on in the game's video settings.
SmoothWaves = true

# Move the sun and moon on the title screen smoothly between ticks, also while
# you drag them or steer the moon in the Zenith seed minigame.
SmoothSunMoon = true

# Sway the Terraria logo on the title screen smoothly between ticks.
SmoothLogo = true

# Move falling stars smoothly between ticks, on the title screen and in the
# falling star minigame while a Zenith seed world is created.
# Needs FixAnimationSpeed.
SmoothStars = true

# Move items lying in the world (falling, sliding or pulled towards you)
# smoothly between ticks.
SmoothMovingItems = true

# Slide the crafting and banner lists in the inventory smoothly between ticks.
# Needs FixCraftingScroll.
SmoothCraftingScroll = true

# Scroll the crafting and banner lists at their 60 FPS speed. false = they
# scroll faster the higher your FPS is.
FixCraftingScroll = true

# How fast holding the mouse button crafts, buys from shops, splits stacks,
# duplicates items (Journey mode) and claims banners.
#
#   Vanilla       the normal speed
#   2x, 3x, 4x    as fast as the game would do it at 120, 180 or 240 FPS, but
#                 the same at any FPS
#   Unlocked      faster the higher your FPS is
CraftingSpeed = Vanilla

# Keep animations that speed up with the frame rate at their 60 FPS speed.
#
# So far: the flames of torches and of furniture such as candles and lamps,
# the light of campfires and fireplaces, smoke, sparks and drips from furniture,
# the sun above a Lihzahrd Altar,
# falling rain, storms building up and dying down, drifting cloud layers,
# the background changing in another biome, the lava background of the deepest caves,
# dropped items (coins, souls, fallen stars), the pulsing, shaking and dodge
# effects of armor sets, particles from buffs and debuffs (blood, flames, honey)
# and the color tint of some debuffs (Stinky, Withered Armor),
# pets and moving equipment in the character menus, equipment on mannequins
# and hat racks, the characters in the credits,
# the progress bar of invasions, the text to skip the wait after you died,
# the blinking cursor in text boxes, holding backspace
# to delete text, menu text, buttons and hotbar slots growing when you point at
# or pick them, buff icons lighting up, and on the title screen its fade after
# the loading screen, the background and clouds, the stars
# (also in the Zenith seed minigame), the Terraria logo, and the sun and moon
# sinking back after you drag them.
FixAnimationSpeed = true

# How many times a second the game relights and redraws the walls, tiles and
# water around you. Fewer redraws mean a higher and steadier frame rate, but
# blocks you place or break show up a little later.
#
# Moving light does so too with SmoothLight = false. The game itself does 15 at
# 60 FPS. Values from 1 to 14 are raised to 15. 0 = once every 4 drawn frames,
# like vanilla. Only for Color lighting.
RedrawRate = 30

# While RayTracedLight is on: redo its light on every frame (1), every 2nd
# frame (2) or every 4th (4). The work is spread evenly over those frames, so 4
# costs about a quarter per frame. The light then follows a moving torch a
# little later.
RelightEvery = 1

# Draw the background of the caves in a few large pieces, instead of up to 9 for
# each 16x16 square.
FastCaveBackground = true

# Draw each solid block in one piece too, instead of up to 9.
FastSolidTiles = true

# Skip the game's long list of checks for ordinary blocks (dirt, stone, wood, ice, ores
# and so on), and draw them in one piece.
FastPlainBlocks = true

# The light on what those three settings draw. true = blended smoothly.
# false = in steps of 4 and 8 pixels, like the normal game. Both are as fast.
SmoothBlockLight = true

# Work out the shape of water, lava, honey and shimmer only where there is some,
# instead of on the whole screen.
FastLiquids = true

# Work out the hanging vines once per game tick instead of on every frame.
FastVines = true

# Spread the heaviest step of a redraw (blocks, walls, furniture and plants) over two frames.
SplitRedraw = true

# Look for waterfalls 2 times a second at any FPS, on a frame with little else to do.
FastWaterfalls = true

# Show the frames at even intervals: a frame that is ready early waits as long as the
# slowest ones of the last second needed, on the processor or the graphics card. Less
# stutter, for a lower FPS. false = show each frame as soon as it is ready.
BalanceFrames = true

# Have the graphics card finish each frame before the game starts on the next one, instead
# of working on both at the same time. The frames reach the screen at more even moments
# and your input sooner, but the FPS gets a lot lower. Only works with BalanceFrames.
OneFrameAtATime = false

# Get the parts of the world you are heading to ready in advance, a bit per frame,
# instead of all at once when they come near the screen.
PrepareNewAreas = true

# Draw the stars at night with less work, and skip them inside caves.
FastStars = true

# Around sunrise and sunset, draw the sunlight on plants in one go, and skip it
# when you're underground.
FastPlantSunlight = true

# Clean up memory between frames, before .NET stops the game for it in the middle of one.
EarlyCleanup = true

# Draw the long rainbow trails of the Empress of Light's attacks with less work.
FastRainbowTrails = true

# Loads the pictures of your items, of the items in the world's chests and of large bosses
# when you enter a world, instead of when the game first draws them. Uses about 20 MB
# of video memory early in a world, and up to about 110 MB after Golem. Also has Linux keep the
# files of all other pictures in free memory, so that the game doesn't wait for a sleeping SSD.
PreloadPictures = true

# Only sort the timings of the F7 table while it's open, and update it 10 times a second.
FastTimingTable = true

# The F7 chart: true = the bars of the graphics card get their own chart above
# the game's, false = they are in the same chart.
SeparateDrawChart = false

# Work out what you can craft once per game tick instead of on every frame, and open
# the inventory without setting up the Journey mode menu first.
FastInventory = true

# Loads the background pictures of this world's biomes and underworld when you enter it, instead
# of when you first get there. Uses about 120 to 215 MB of video memory.
PreloadBackgrounds = true
";

        static Config()
        {
            Settings.Read(typeof(Config), Text);
            FpsCap = AtLeast(60, FpsCap);
            RedrawRate = AtLeast(15, RedrawRate);
            RelightEvery = RelightEvery >= 4 ? 4 : RelightEvery >= 2 ? 2 : 1;
            CraftingSpeed = Array.Find(craftingSpeeds, name => name.Equals(CraftingSpeed, StringComparison.OrdinalIgnoreCase)) ?? "Vanilla";
            Settings.Write(typeof(Config), Text);
        }

        // 0 stays 0, which turns these off.
        static int AtLeast(int least, int number)
        {
            return number <= 0 ? 0 : Math.Max(least, number);
        }
    }
}
