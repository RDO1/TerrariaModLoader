# Terraria FPS mod for Linux

Runs the normal Steam version of Terraria (1.4.6.2) above 60 FPS on Linux, with less stutter
and optional ray-traced light. It adds no items or other content, and changes none of the game's files.

> **Made with AI.** Claude, an AI model, wrote the code and these texts. RDO1 decided what the mod
> should do, and tested it in the game.

It is six small mods, and the loader that starts the game with them:

- [FpsUnlocker](#fpsunlocker) runs the game above 60 FPS with less stutter.
- [RayTracedLight](#raytracedlight) lights the world with ray tracing.
- [SharpUI](#sharpui) makes an enlarged interface sharp instead of blurry.
- [FastWorldGen](#fastworldgen) creates new worlds faster.
- [TreetopFix](#treetopfix) fixes a small drawing bug of the normal game.
- [LoadingScreenFix](#loadingscreenfix) fixes how the first loading screen of the normal game fades in.

**[See what the settings look like](src/examples/README.md)**, in pictures and short films.

| Good to know | |
| --- | --- |
| Linux only | There is no Windows or Mac version. |
| Tested on one PC | Arch Linux with an RTX 4060, so other PCs may have problems nobody has seen yet. |
| Not tModLoader | It doesn't run tModLoader mods. |

## Quick start

1. Install Mono (its compiler builds the project) and the .NET 10 runtime. On Arch Linux:

   ```bash
   sudo pacman -S mono dotnet-runtime-10.0
   ```

2. Download this project, then build and install it:

   ```bash
   git clone https://github.com/RDO1/TerrariaModLoader.git
   cd TerrariaModLoader
   ./build.sh && ./install.sh
   ```

3. In Steam, open Terraria > Properties > Launch Options and paste:

   ```
   "$HOME/.local/share/Steam/steamapps/common/Terraria/TerrariaModLoader" %command%
   ```

   Keep the `%command%` at the end. Without it, Steam starts the normal game.

4. Press Play, and set Frame Skip to Off in the game's video settings.

All six mods are on at first. If the game runs slowly, [turn off](#turning-mods-on-and-off)
RayTracedLight, which needs a fast graphics card.

To play the normal game again, empty the launch options.

## Other ways to start

From a terminal, while Steam is running:

```bash
~/.local/share/Steam/steamapps/common/Terraria/TerrariaModLoader
```

Or add `TerrariaModLoader` to Steam as a non-Steam game. It then gets its own entry in
your library, next to the normal Terraria.

### Why .NET 10

Terraria for Linux comes with its own Mono, from 2020. The mod loader runs the game on .NET 10
instead, because that is faster:

- In tests, .NET 10 ran the same game code 1.2 to 2 times as fast.
- On a beach at 1440p with RayTracedLight on, Mono gave 150 FPS. .NET 10 gave 280, the limit of
  that monitor.

A .NET newer than 10 doesn't work: Harmony supports .NET 11 only in the test versions of Harmony 3
so far (December 2026). The normal game, and a server you start with Host & Play, still run on Mono.

## More about installing

- `build.sh` compiles with mcs, the compiler of Mono, into `out/loader` and `out/mods`.
  `install.sh` copies the result and Harmony into the game folder.
- Both use the default Steam path. For another one, add the game folder:
  `./install.sh /path/to/Terraria`.
- `install.sh` only adds files, so the normal `Terraria` launcher still runs the unmodded
  game.
- Run `./build.sh && ./install.sh` again after a game update.
- Keep a copy of `out/` to go back to an older build later.
- To remove the loader, run `./install.sh --uninstall`. It leaves the `Mods/` folder in
  place.

### Files added to the game folder

| File | What it is |
| --- | --- |
| `TerrariaModLoader` | Starts the game with mods on .NET 10 |
| `TerrariaModLoader.exe` | The loader |
| `TerrariaModLoader.log` | Written on each launch |
| `TerrariaModLoader.*.json` | Settings for .NET 10 |
| `net10/` | Harmony 2.4.2, and links to libraries of the game and your system |
| `Mods/` | The mods and their settings |

## Changing settings in the game

Press F6 in a world or on the title screen, or click "Mods" in the bottom right corner. In a world, that
button is next to the game's own Settings button, which shows while your inventory is open.

| | |
| --- | --- |
| Description | Point at a setting to see what it does. |
| Sliders | They stop at each possible value. For `FpsCap`, you can also click the number and type another one. |
| When it works | At once. `PreloadPictures` and `PreloadBackgrounds` work from the next time you enter a world. |
| Whole mods | The switches at the end of the list work after a restart of the game. |
| Saving | Changes go into the files in `Mods/` when you close the menu, so you can still edit those yourself. |

- In singleplayer, the game pauses while the menu is open.
- With a controller, the "Mods" buttons don't show.

## Turning mods on and off

You can do this [in the game](#changing-settings-in-the-game), or in a file.
`Mods/TerrariaModLoader.cfg` in the game folder has a line for each mod:

```
FastWorldGen = true
FpsUnlocker = true
LoadingScreenFix = true
RayTracedLight = true
SharpUI = true
TreetopFix = true
```

- Change `true` to `false` to turn a mod off, and restart the game. The game then runs as if
  the mod isn't there.
- The loader writes this file on each launch. New mods are added and start on, and the
  values you set are kept.
- Older versions had this switch for FpsUnlocker in `FpsUnlocker.cfg`, as `Enabled`. If it was
  `false` there, the mod stays off.

## FpsUnlocker

Draws the game above 60 FPS. Gameplay stays at its normal 60 ticks (steps) per second,
so nothing runs faster than it should.

- **Smooth movement:** characters, items, projectiles and more also move on the frames
  between two ticks.
- **Normal animation speed:** animations that would speed up with the frame rate keep
  their 60 FPS speed.
- **Less stutter:** the world is drawn with less work, and the work is spread more evenly.
- **Key fixes:** Enter and Escape in a text box no longer open the chat or the
  inventory too.

**To turn it on, set Frame Skip to Off** in the game's video settings. With On or Subtle,
the game stays at 60 FPS like vanilla.

### Settings

The settings are in `Mods/FpsUnlocker.cfg` in the game folder. The mod writes this file on
the first launch, and keeps the values you change. Restart the game after editing it, or
[change them in the game](#changing-settings-in-the-game) with F6.

**Want to know how it works?** [How the rendering patches work](src/mods/FpsUnlocker/Patches/Rendering/README.md)
explains each setting under *Steadier frame rate* and *Faster drawing*: what the normal game
does, what the mod does instead, and the names in the code.

#### General

| Setting | Default | What it does |
| --- | --- | --- |
| `FpsCap` | `0` | Highest FPS. `0` = no cap, but the game still stops at your monitor's refresh rate. Values from 1 to 59 count as 60. |

#### Smooth movement

These move smoothly between ticks when `true`, and at 60 FPS when `false`.

| Setting | Default | What it covers |
| --- | --- | --- |
| `SmoothMovement` | `true` | Your character, and the camera that follows it |
| `SmoothCursor` | `true` | Mouse cursor |
| `SmoothNPCs` | `true` | Bosses, enemies, critters and town NPCs |
| `SmoothItems` | `true` | Swung items (they follow your hand either way) |
| `SmoothMovingItems` | `true` | Items in the world: falling, sliding, pulled towards you |
| `SmoothProjectiles` | `true` | Arrows, spells, minions, hooks, sword slashes, whips |
| `SmoothLight` | `true` | The light of a torch in your hand, projectiles, enemies and other moving things. In the normal game it jumps from block to block ([film](src/examples/README.md#smooth-light)). With RayTracedLight on, this goes for its light and shadows too. Only for Color lighting. |
| `SmoothWaves` | `true` | Movement in water that nobody touches. In the normal game it is in blocks, and the surface jumps by whole pixels. Needs Waves Quality on in the game's video settings. |
| `SmoothDust` | `true` | Sparks, smoke, blood drops and other small particles |
| `SmoothGore` | `true` | Body chunks, falling leaves, smoke puffs |
| `SmoothCraftingScroll` | `true` | Scrolling crafting and banner lists. Needs `FixCraftingScroll`. |
| `SmoothSunMoon` | `true` | Sun and moon on the title screen, and the moon in the Zenith seed minigame |
| `SmoothLogo` | `true` | Terraria logo on the title screen |
| `SmoothStars` | `true` | Falling stars on the title screen and in the Zenith seed minigame. Needs `FixAnimationSpeed`. |

One more setting belongs to `SmoothMovement`:

| Setting | Default | What it does |
| --- | --- | --- |
| `SnapDistance` | `320` | If your character moves more than this many pixels in one tick (teleport, respawn), it jumps there instead of gliding. |

#### Animation and crafting speed

| Setting | Default | What it does |
| --- | --- | --- |
| `FixAnimationSpeed` | `true` | Keeps the animations listed below at their 60 FPS speed. |
| `FixCraftingScroll` | `true` | Does the same for the scrolling crafting and banner lists. |
| `CraftingSpeed` | `Vanilla` | How fast holding the mouse button crafts, buys, splits stacks, duplicates items (Journey mode) and claims banners. |

Values for `CraftingSpeed`:

- `Vanilla`: the normal speed.
- `2x`, `3x` or `4x`: as fast as the game would do it at 120, 180 or 240 FPS, but the
  same at any FPS.
- `Unlocked`: faster the higher your FPS is.

What `FixAnimationSpeed` covers:

- **Lights and furniture:** flames of torches, candles and lamps, the light of campfires
  and fireplaces, smoke, sparks and drips from furniture, and the sun above a Lihzahrd
  Altar.
- **Weather:** falling rain, storms building up and dying down, drifting cloud layers.
- **World:** the background changing when you walk into another biome, the lava background
  of the deepest caves, and dropped items such as coins, souls and fallen stars.
- **Characters:** the pulsing, shaking and dodge effects of armor sets, particles from
  buffs and debuffs (blood, flames, honey), and the color tint of some debuffs (Stinky,
  Withered Armor). Pets and moving equipment in the character menus, equipment on
  mannequins and hat racks, and the characters in the credits.
- **Text and menus:** the blinking cursor in text boxes, holding backspace, menu
  text, buttons and hotbar slots growing when you point at or pick them, buff icons
  lighting up, the progress bar of invasions and events, and the text to skip the wait
  after you died.
- **Title screen:** its fade after the loading screen, the background and clouds, the stars (also in the Zenith seed
  minigame), the Terraria logo, and the sun and moon sinking back after you drag them.

#### Steadier frame rate

| Setting | Default | What it does |
| --- | --- | --- |
| `RedrawRate` | `30` | How many times a second the walls, tiles and water around you are relit and redrawn. Lower is faster and steadier, but changed blocks show up a little later, and so does moving light with `SmoothLight = false`. `0` = like vanilla, values from 1 to 14 count as 15. Only for Color lighting. |
| `RelightEvery` | `1` | While RayTracedLight is on: redo its light on every frame (`1`), every 2nd (`2`) or every 4th (`4`). The work is spread over those frames. Higher is faster, but the light follows a moving torch a little later. |
| `SplitRedraw` | `true` | Spreads the heaviest step of a redraw over two frames. Only for Color lighting. |
| `BalanceFrames` | `true` | Shows the frames at even intervals, set by the slowest ones of the last second, on the processor or the graphics card. Less stutter, for a lower FPS. |
| `OneFrameAtATime` | `false` | `true` = the graphics card finishes each frame before the game starts on the next one. The frames reach the screen at more even moments and your input sooner, but the FPS gets a lot lower. Only works with `BalanceFrames`. |
| `PrepareNewAreas` | `true` | Gets the parts of the world you are heading to ready in advance, a bit per frame. Also loads the pictures of the blocks and walls there. |
| `EarlyCleanup` | `true` | Cleans up memory between frames, instead of in the middle of one. |
| `PreloadPictures` | `true` | Loads the pictures of your items, the items in the world's chests and large bosses when you enter a world, so they don't stop the game later. Uses about 20 MB of video memory early in a world, up to about 110 MB after Golem. Also reads the files of all other pictures once, so the game doesn't have to wait for a sleeping SSD the first time you see something. |
| `PreloadBackgrounds` | `true` | Loads the backgrounds of this world's biomes and underworld when you enter it, so the first visit doesn't stop the game. Uses about 120 to 215 MB of video memory. |

#### Faster drawing

| Setting | Default | What it does |
| --- | --- | --- |
| `FastCaveBackground` | `true` | Draws the background of the caves in far fewer pieces. |
| `FastSolidTiles` | `true` | Draws each solid block in one piece, instead of up to 9. |
| `FastPlainBlocks` | `true` | Skips the game's long list of checks for ordinary blocks such as dirt, stone, wood and ores. |
| `SmoothBlockLight` | `true` | The light on what the three settings above draw. `true` = blended smoothly, `false` = in steps like the normal game. Both are as fast. While RayTracedLight is on, it is always smooth. |
| `FastLiquids` | `true` | Works out the shape of water, lava, honey and shimmer only where there is some, instead of on the whole screen. |
| `FastWaterfalls` | `true` | Looks for waterfalls 2 times a second at any FPS, on a frame with little else to do. |
| `FastVines` | `true` | Works out the hanging vines once per tick, instead of on every frame. |
| `FastPlantSunlight` | `true` | Draws the light of a low sun on plants in one go, and skips it underground. |
| `FastStars` | `true` | Draws the stars at night with less work, and skips them inside caves. |
| `FastRainbowTrails` | `true` | Draws the long rainbow trails of the Empress of Light's attacks with less work. |
| `FastInventory` | `true` | Opens and draws the inventory with less work. |
| `FastTimingTable` | `true` | Makes the F7 table of timings cost less, and nothing while it's closed. |
| `SeparateDrawChart` | `false` | For the F7 chart: `true` = the time of the graphics card gets its own chart above the game's. `false` = it's in the same chart. |

#### Smooth block light

`SmoothBlockLight` blends the light on walls and blocks, which gets darker in steps in the normal game:

![A torch in a cave: on the left the light in the rock gets darker in square steps, on the right it is smooth](src/examples/smooth-block-light.webp)

### Source files

Everything is in [`src/mods/FpsUnlocker/`](src/mods/FpsUnlocker/). Click a folder to see
its files.

| File | What it does |
| --- | --- |
| `FpsManager.cs` | FPS cap and the values the patches share |
| `Config.cs` | Settings file |
| `Textures.cs` | Gets the game's pictures |

<details>
<summary><b>Patches/Interpolations/</b>: smooth movement between ticks</summary>

| File | What it moves |
| --- | --- |
| `CameraUnlocked.cs` | Camera |
| `PlayerUnlocked.cs` | Your character |
| `CursorUnlocked.cs` | Mouse cursor |
| `NPCUnlocked.cs` | Bosses, enemies, critters and town NPCs |
| `ItemUnlocked.cs` | Swung and held items |
| `MovingItemsUnlocked.cs` | Items in the world: falling, sliding, pulled towards you |
| `DustUnlocked.cs` | Dust: sparks, smoke, blood drops, digging bits |
| `GoreUnlocked.cs` | Gore: body chunks, falling leaves, smoke puffs |
| `ProjectileUnlocked.cs` | Projectiles: arrows, spells, minions, hooks, slashes, whips |
| `LightUnlocked.cs` | Light of torches in your hand, projectiles, enemies and other moving things |
| `LightOnWorld.cs`, `.hlsl` | Puts that light on the walls and blocks, without redrawing them. Not used while RayTracedLight is on. |
| `WavesUnlocked.cs` | Movement in water that nobody touches |
| `SunMoonUnlocked.cs` | Sun and moon on the title screen, also while you drag them, and the moon in the Zenith seed minigame |
| `LogoUnlocked.cs` | Terraria logo on the title screen |
| `StarUnlocked.cs` | Falling stars on the title screen and in the Zenith seed minigame |
| `CraftingScrollUnlocked.cs` | Scrolling crafting and banner lists |

</details>

<details>
<summary><b>Patches/Animations/</b>: animations kept at their 60 FPS speed</summary>

| File | What it slows down |
| --- | --- |
| `SunMoonSpeed.cs` | Sun and moon sinking back after you drag them |
| `MenuBackgroundSpeed.cs` | Title screen background and clouds. Also keeps the characters in front of it from shaking. |
| `LogoSpeed.cs` | Terraria logo on the title screen |
| `FadeSpeed.cs` | Progress bar of invasions, text to skip the wait after you died, and the title screen appearing |
| `StarSpeed.cs` | Stars on the title screen and in the Zenith seed minigame |
| `PreviewSpeed.cs` | Pets and moving equipment of the characters in the character menus, equipment on mannequins and hat racks, characters in the credits |
| `TextBlinkerSpeed.cs` | Blinking cursor in text boxes |
| `BackspaceSpeed.cs` | Holding backspace in text boxes |
| `ArmorPulseSpeed.cs` | Armor outlines, shaking and dodge images |
| `BuffParticleSpeed.cs` | Particles from buffs and debuffs (blood, flames, honey, slime). Also keeps debuff tints steady. |
| `DroppedItemSpeed.cs` | Dropped items: coins, souls, fallen stars |
| `CraftingScrollSpeed.cs` | Scrolling crafting and banner lists |
| `HoldClickSpeed.cs` | Holding the mouse button to craft, buy or split stacks (`CraftingSpeed`) |
| `HoverSpeed.cs` | Growing on hover: title and settings menus, chest buttons, hotbar. Also buff icons lighting up. |
| `TorchSpeed.cs` | Flames of torches, candles, lamps and similar |
| `FurnitureSpeed.cs` | Furniture: campfire light, smoke, sparks, drips, the sun above a Lihzahrd Altar |
| `RainSpeed.cs` | Falling rain |
| `StormSpeed.cs` | Rain storms and blizzards building up, and the cloud layer behind them |
| `BiomeBackgroundSpeed.cs` | Background fading into that of another biome |
| `LavaBackgroundSpeed.cs` | Lava background of the caves just above the underworld |

</details>

<details>
<summary><b>Patches/Rendering/</b>: less work per drawn frame, for a steadier frame rate</summary>

[How the rendering patches work](src/mods/FpsUnlocker/Patches/Rendering/README.md) explains
these one by one.

| File | What it does |
| --- | --- |
| `RedrawRate.cs` | Lighting, walls, tiles and water redrawn at a fixed rate |
| `SplitRedraw.cs` | Blocks on one frame, walls and furniture on the next |
| `FrameBalancer.cs` | How long each frame should last, for even frames (`FpsManager.cs` waits) |
| `CardTime.cs` | How long the graphics card works on each frame ("GPU Draw" in the F7 chart) |
| `NewAreas.cs` | Gets the parts of the world you are heading to ready in advance, and the pictures of their blocks and walls |
| `MemoryCleanup.cs` | Cleans up memory between frames instead of in the middle of one |
| `PictureFiles.cs` | Reads the files of all pictures once, so that Linux keeps them in free memory |
| `PreloadPictures.cs` | Loads the pictures you are likely to need when you enter a world, and the backgrounds of its biomes |
| `CaveBackground.cs` | Background of the caves drawn in far fewer pieces |
| `SolidTiles.cs` | Solid blocks drawn in far fewer pieces |
| `PlainBlocks.cs` | Shortcut for ordinary blocks such as dirt, stone, ice and ores |
| `BlockBatch.cs` | Sends those blocks to the graphics card in one go, for `PlainBlocks.cs` |
| `PotionLight.cs` | Blocks lit up by Dangersense, Spelunker or Biome Sight, for `PlainBlocks.cs` |
| `BlockLight.cs` | The light on the blocks, for `SolidTiles.cs` and `PlainBlocks.cs` |
| `CornerLight.cs` | Smooth light for 16x16 squares, for `BlockLight.cs` and `CaveBackground.cs` |
| `SteppedLight.cs`, `.hlsl` | The light steps of the normal game (`SmoothBlockLight = false`) |
| `Liquids.cs` | Skips the work on water, lava and so on where there is none |
| `Waterfalls.cs` | Looks for waterfalls on a frame with little else to do |
| `Vines.cs` | Remembers the hanging vines until the next game tick |
| `PlantSunlight.cs`, `.hlsl` | The light of a low sun on plants, drawn in one go |
| `Stars.cs` | Stars drawn with less work, and not at all inside caves |
| `RainbowTrails.cs` | Rainbow trails of the Empress of Light, drawn with less work |
| `Inventory.cs` | Crafting list once per tick, no unused Journey mode menu |
| `TimingTable.cs` | The F7 table, sorted and drawn 10 times a second |

</details>

<details>
<summary><b>Patches/Logic/</b>: fixes to how the game reacts, not to what is drawn</summary>

| File | What it fixes |
| --- | --- |
| `TextBoxKeys.cs` | Enter in chest names and search bars no longer opens the chat too, and Escape there and in signs no longer toggles the inventory too |

</details>

## RayTracedLight

> **This changes how the normal game looks**, and it needs a fast graphics card.

The normal game spreads light from tile to tile. This mod follows rays from every point on
the screen instead, for torches, lava, crystals and everything else that glows:

![Film in four parts: a character runs through a hall with a torch. Above, the normal light without shadows. Below, the ray-traced light with shadows that move. On the left, the light jumps. On the right, it glides.](src/examples/moving.webp)

**Above** is the normal light, and **below** that of this mod. On the left, the light jumps, like in the
normal game. On the right, it glides. That is up to `SmoothLight` in [FpsUnlocker](#fpsunlocker), not to
this mod.

By day, trees and hills throw shadows, with sunbeams in between. This is the `Sunbeams` setting:

![Trees and a hill by day with Sunbeams at 0, 100 and 300](src/examples/sunbeams.webp)

More pictures: [every setting](src/examples/README.md#raytracedlight), such as the resolutions.

| | Normal game | With the mod |
| --- | --- | --- |
| Shape of the light | A diamond around each torch | Round |
| Shadows | Light creeps around every corner | Real shadows behind blocks, softer further away |
| Color | Each light has one | Light also takes over the color of the blocks and walls it bounces off |
| Sunlight | The same everywhere outside | Trees and hills throw shadows that follow the sun, with sunbeams in between |
| Torches by day | Can't be seen | Can't be seen in the sun, but light up the shade of trees and hills |
| Low sun | A golden edge on leaves | Shines around the edges of everything |
| Daylight in the ground | Copies every step of the blocks, and stops before it is black | Round, and fades all the way out |

- Walls, blocks, plants, water and lava get the new light. Characters, enemies, projectiles
  and items keep that of the normal game, and so do the sky and the far background.
- Daylight and the glow of the underworld are as bright, and get as deep into the ground and
  into caves, as in the normal game. A torch in full daylight doesn't change them.
- Outside, light comes from everywhere, so trees, plants and rubble in the shade are only about a tenth
  darker than in the normal game.
- Down in a cave, the sun fades out along with the daylight. It makes the walls at the back
  brighter, but doesn't change their color.
- The sun fades out in the rain and when it leaves the screen. Nights stay as they are. Sunbeams
  and light bleeding also need the sun to be in view, not behind a mountain or a cloud.
- The shadows follow the sun as you see it on the screen, so they turn a little as you walk.
- Water takes away sunlight, so it gets darker with depth.
- It only works with Lighting set to Color in the game's video settings.
- Screenshots taken in camera mode keep the normal light.
- The light is only for show. Enemies still spawn by the light of the normal game.

### Settings

The settings are in `Mods/RayTracedLight.cfg` in the game folder. Restart the game after
editing it, or [change them in the game](#changing-settings-in-the-game) with F6. How smoothly the
light moves is up to [FpsUnlocker](#fpsunlocker), with `SmoothLight` and `RelightEvery` in
`Mods/FpsUnlocker.cfg`. Without that mod, the light glides too, 60 times a second.

| Setting | Default | What it does |
| --- | --- | --- |
| `Resolution` | `270` | How fine the light is: `68`, `135`, `270`, `540` or `1080` points from top to bottom. Higher gives sharper shadows, but takes longer. `68` is the fastest, with one point for each block and the softest shadows. |
| `MinimumLight` | `20` | How dark a shadow can get, as a percentage of the normal game's light. `0` = pitch black, `100` = never darker than normal. |
| `Brightness` | `100` | How bright the new light is, in percent. |
| `Sunlight` | `100` | Shadows of the sun, and brighter spots where it shines, in percent. `0` = off, up to `200`. |
| `Sunbeams` | `100` | Light in the air where the sun gets through, and shadows of trees and hills in between, in percent. `0` = off, up to `300`. |
| `LightBleeding` | `100` | Sun around the edges of things at sunrise and sunset, in percent. `0` = off, up to `200`. |
| `SmoothFading` | `2` | Smooths light where it fades into the dark: `2` = on walls and blocks, `1` = only on walls, `0` = off, so the last few steps to black show as rings around a light. All three are equally fast. |

With `SmoothBlockLight = false` in `FpsUnlocker.cfg`, blocks are still lit smoothly while the
ray-traced light is on, as the steps don't fit it. The setting itself stays as it is.

What it adds to each frame, in milliseconds, on an RTX 4060 at 2560x1440, in a cave with
a torch. At 240 FPS, a whole frame takes 4.2.

| `Resolution` | `RelightEvery = 1` | `2` | `4` |
| --- | --- | --- | --- |
| `68` | 0.4 | 0.3 | 0.3 |
| `135` | 0.6 | 0.4 | 0.3 |
| `270` | 1.0 | 0.6 | 0.4 |
| `540` | 2.9 | 1.6 | 0.9 |
| `1080` | 8.5 | 4.3 | 2.4 |

On the surface with the sun up, `68` adds 0.7, `135` adds 0.8 and `270` adds 1.1. Zoomed in, all of these get lower,
because less of the world is on the screen.

To see it for yourself, press F7 in the game:

| | What it shows |
| --- | --- |
| F7 once: the chart | "GPU Draw" (light blue) is how long the graphics card worked on each frame, and "Ray Tracing" (red-orange) is the part of it for the light. They start at the bottom like "CPU Draw" (green), because both work at the same time. The green one is in front. What's left at the top (pink or grey) is waiting. With `SeparateDrawChart = true` in `FpsUnlocker.cfg`, the two get their own chart above it, where you always see all of them. |
| F7 twice: the table | `Ray Tracing (graphics card)`, and `Ray Tracing (processor)` for what this mod does before that |

### Source files

[How the light works](src/mods/RayTracedLight/README.md) explains these one by one, with a
picture of how they work together.

| File in `src/mods/RayTracedLight/` | What it does |
| --- | --- |
| `TileLights.cs` | Notes how bright and how solid every tile around the screen is |
| `Crowd.cs` | Shares the brightness between lights that are close together, like the tiles of a chandelier |
| `MovingLights.cs` | Gets the light of players, enemies, projectiles and dropped items ready for the rays, and keeps sparks from flickering |
| `Room.cs` | Lets the rays cross open air, water and deep ground in large steps, which is much faster |
| `TracedLight.cs`, `Rays.hlsl` | Follow the rays, and make the picture of the light, on the graphics card |
| `Daylight.cs` | Keeps the light of the sky and the underworld as in the normal game, but round inside the ground |
| `Sunlight.cs` | The sun: its shadows, sunbeams and light bleeding |
| `Shade.cs` | What throws a shadow in the sun: blocks, trunks and leaves |
| `EvenLight.cs` | Has the game draw the world without its own shadows |
| `WorldPicture.cs`, `Relight.hlsl` | Put the light on the world |
| `BehindBlocks.cs` | Has the lava and shimmer at the edges of blocks drawn with the rest of the lake, so that they get the same light |
| `Config.cs` | Settings file |
| `Shaders.cs` | Loads and runs the two programs for the graphics card |
| `Timing.cs` | Shows in the F7 chart and table how long the light takes |

## SharpUI

Makes the enlarged interface sharp, in the game and on the title screen:

| What | How it is drawn |
| --- | --- |
| Pictures | Sharp squares instead of blended pixels |
| Letters | Still smooth, but with sharper edges |
| Inventory | Slots at full size instead of 85%, so everything around them is 18% larger |
| Hotbar | All slots at the same size and place as in the open inventory, with the buffs 4 pixels lower |
| Items in slots | At 200%, rounded to a size with even pixels |

| UI Scale in the game's settings | What you get |
| --- | --- |
| Up to 100% | Nothing is enlarged, except the inventory and the hotbar |
| 200% | Even: each 2x2 square of a picture becomes 4x4 pixels |
| 150% | The same with 3x3 pixels, except large items and food, which get slightly blended edges |
| Anything else above 100% | Sharp, with slightly blended edges so no line looks thicker |

- The frames of chest, coin and ammo slots have a size of their own, so those always get
  the slightly blended edges.
- An item you hold with the mouse grows and shrinks, like in the normal game, so its pixels
  aren't even.
- The inventory and the hotbar only grow if the inventory fits: up to 200% on a 2560x1440
  screen and up to 150% on 1920x1080. Above that they keep their normal size.
- With the minimap on, the larger equipment slots cover a bit more of it.
- There are no settings. You can [turn the mod off](#turning-mods-on-and-off).

| File in `src/mods/SharpUI/` | What it does |
| --- | --- |
| [`SharpPixels.cs`](src/mods/SharpUI/SharpPixels.cs) | Finds the interface and draws it with the program below |
| [`SharpPixels.hlsl`](src/mods/SharpUI/SharpPixels.hlsl) | The program for the graphics card, compiled with [`compile_shaders.py`](compile_shaders.py) |
| [`FullSizeSlots.cs`](src/mods/SharpUI/FullSizeSlots.cs) | Enlarges the inventory, and the places where you click |
| [`FullSizeHotbar.cs`](src/mods/SharpUI/FullSizeHotbar.cs) | Enlarges the hotbar while the inventory is closed |
| [`EvenItems.cs`](src/mods/SharpUI/EvenItems.cs) | Rounds the size of the items in the slots |

## FastWorldGen

Creates a new world in less time. The same seed still makes the same world, down to the last block.

| New world | Small | Medium | Large |
| --- | --- | --- | --- |
| Normal game | 7 s | 15 s | 32 s |
| With the mod | 6 s | 11 s | 20 s |
| Zenith seed, normal game | 15 s | 32 s | 58 s |
| Zenith seed, with the mod | 12 s | 22 s | 34 s |

- The times are from a test program that creates worlds without drawing anything, on .NET 10.
- The game did a lot of work twice or for nothing. The underground desert was the worst: it took
  9 of the 32 seconds of a Large world, and now takes less than half a second.
- 17 worlds of all sizes, with normal and special seeds, were compared with the ones of the normal game
  (1.4.6.2) after each of the 106 steps. All were the same. After a game update that changes world
  creation, a seed could give a slightly different world than without the mod.

The setting is in `Mods/FastWorldGen.cfg` in the game folder. The mod writes this file on the
first launch. Restart the game after editing it, or [change it in the game](#changing-settings-in-the-game)
with F6.

| Setting | Default | What it does |
| --- | --- | --- |
| `FairZenithGame` | `true` | For the falling star minigame while a Zenith seed world is created. `true` = faster world creation, but the same total number of stars as before: more of them fall per second, at their normal speed. `false` = fewer stars, because there is less time. |

| File in `src/mods/FastWorldGen/` | What it makes faster |
| --- | --- |
| `DesertClusters.cs` | The shape of the underground desert |
| `DesertPlace.cs` | Finding a place for the desert |
| `Water.cs` | Letting water and lava settle |
| `DesertWalls.cs` | Lava near the desert |
| `Tracks.cs` | Finding a way for minecart tracks |
| `TrapWires.cs` | Following the wires of traps |
| `TileCount.cs` | Counting how big a cave is |
| `NotTheBees.cs` | The hives and jungle of the Zenith seed |
| `LookUpOnce.cs` | Looking up the same block many times |
| `RandomNumbers.cs` | Random numbers |
| `Parts.cs` | Remembers where in the world something is, for `Tracks.cs` and `DesertWalls.cs` |
| `FairZenithGame.cs` | Not faster: the number of stars in the minigame |
| `Config.cs` | Settings file |

## TreetopFix

> **This changes how the normal game looks.** It fixes a bug of the game itself, and has
> nothing to do with FPS or the interface.

| | Around sunrise and sunset |
| --- | --- |
| Normal game | Treetops, branches and other plants are drawn half a pixel too far to the left and up. At some zoom levels, that leaves a thin gap between a treetop and its trunk. |
| With the mod | They are drawn in the right place, with the same sunlight on them. |

- [Turn it off](#turning-mods-on-and-off) if another mod changes how plants are drawn.
- It works with or without FpsUnlocker.
- It is meant to be temporary. Once the game fixes the bug, the mod changes nothing anymore. Then
  delete `src/mods/TreetopFix/`, and `TreetopFix.dll` in `out/mods/` and in the game's `Mods/`
  folder.

The code is in [`TreetopFix.cs`](src/mods/TreetopFix/TreetopFix.cs).

## LoadingScreenFix

> **This changes how the normal game looks.** It fixes a bug of the game itself, and has
> nothing to do with FPS or the interface.

| The picture on the loading screen, when the game starts | Normal game | With the mod |
| --- | --- | --- |
| The layers: background, tree and logo | Each fades by itself, so they shine through each other and the logo looks pale until the end | One finished picture that fades from black |
| The dark half of the slow fade-in | A few flat colors that jump and spill over the screen in blotches, because a screen has only a few steps that dark | A fine mix of those steps, which looks smooth |
| The music | Plays on while the game freezes for a moment to load, so the picture falls behind | The picture catches up |
| The steps of the fade | 60 a second, which don't fit evenly into a fast monitor or a video, so some stay on longer and others come two at a time | One on every frame, at the full frame rate |

- The fade is as long and as slow as in the normal game.
- It only does something on the loading screen.
- [Turn it off](#turning-mods-on-and-off) if another mod changes the loading screen.
- It is meant to be temporary. Once the game fixes this, delete `src/mods/LoadingScreenFix/`, and
  `LoadingScreenFix.dll` in `out/mods/` and in the game's `Mods/` folder.

| File in `src/mods/LoadingScreenFix/` | What it does |
| --- | --- |
| [`LoadingScreenFix.cs`](src/mods/LoadingScreenFix/LoadingScreenFix.cs) | Puts the layers together into one picture, fades it at the full frame rate, and keeps them in time with the music |
| [`SmoothFade.hlsl`](src/mods/LoadingScreenFix/SmoothFade.hlsl) | The program for the graphics card that fades it, compiled with [`compile_shaders.py`](compile_shaders.py) |

## How the loader works

1. **Starting the game.** `TerrariaModLoader` is a small script that runs
   `TerrariaModLoader.exe` with `dotnet`.
2. **Loading libraries.** The loader serves the libraries embedded in Terraria.exe
   (`Terraria.Libraries.*`: ReLogic, Newtonsoft.Json, Steamworks.NET, ...), loading each
   one only once. Then it starts Terraria's own entry point.
3. **Loading mods.** It runs Harmony `PatchAll()` on every `Mods/*.dll` that is on.

The mods are loaded before the game does anything, so they also run on the loading screen. .NET
builds small functions that are used a lot into the ones that call them, and patching those later
does nothing. Loading first means no patch is skipped.

What the game needs to run on .NET 10 is in `src/loader/Net10.cs`, `src/loader/StandIns.cs` and
`src/net10/`.

## Adding a mod

Each folder in `src/mods/` is compiled into `out/mods/<Name>.dll`. To add a mod, make a new
folder there with its `.cs` files.

The loader has a few things that mods can use:

| Name | What it does |
| --- | --- |
| `Loader.Log(...)` | Writes a line to `TerrariaModLoader.log` |
| `Settings.Read(...)`, `Settings.Write(...)` | Reads and rewrites the settings file of the mod. `src/loader/Settings.cs` explains how to use them. They then show up in the menu on F6 by themselves. |
| `Loader.Embedded(...)` | Gets a compiled shader (`.fxb`) that is inside the mod's DLL |
| `CardClock` | Times how long the graphics card works on something |
| `CardChart.Draw(...)` | Shows those times in the F7 chart |
| `ExactLights` | Where the light of a held torch, projectiles, enemies and other moving things really is, between two ticks too |

A shader is a small program for the graphics card, in an `.hlsl` file. After a change to one, run
`compile_shaders.py`. It writes the `.fxb` file next to it, which `build.sh` puts in the DLL.
Without such a change, you don't need it.

## Project layout

| Path | What it is |
| --- | --- |
| `src/loader/Loader.cs` | The loader |
| `src/loader/ModSwitches.cs` | Turns mods on and off |
| `src/loader/Settings.cs` | The settings files of the mods |
| `src/loader/SettingsMenu.cs` | The menu on F6, to change the settings in the game |
| `src/loader/CardClock.cs` | How long the graphics card works on something |
| `src/loader/CardChart.cs` | Those times in the F7 chart |
| `src/loader/ExactLights.cs` | Where moving lights really are, for FpsUnlocker and RayTracedLight |
| `src/loader/Net10.cs` | Makes the game run on .NET 10 |
| `src/loader/StandIns.cs` | Parts of .NET Framework that .NET 10 no longer has |
| `src/net10/` | Start script and settings for .NET 10 |
| `src/mods/<Name>/` | Mod source, one folder per mod |
| `src/examples/` | Pictures and films of what the settings look like |
| `deps/0Harmony.dll` | Harmony, build that mcs can compile with |
| `deps/net10/0Harmony.dll` | Harmony, build that the game runs with |
| `deps/LICENSES.txt` | Licences of Harmony and what is inside it |
| `LICENSE` | Licence of this mod |
| `out/loader/` | Built loader (`TerrariaModLoader.exe`) |
| `out/mods/` | Built mods |
| `build.sh` | Compiles into `out/` |
| `install.sh` | Copies into the game folder |
| `compile_shaders.py` | Compiles the programs for the graphics card, only needed after a change to an `.hlsl` file |

## Licence and credits

- You may use, change and share this mod, as long as you keep the name RDO1 and the
  [MIT licence](LICENSE) with it.
- [Harmony](https://github.com/pardeike/Harmony) by Andreas Pardeike changes the game's code while it
  runs. It is under the MIT licence, and so are the libraries inside it:
  [`deps/LICENSES.txt`](deps/LICENSES.txt).
- Terraria belongs to Re-Logic, who have nothing to do with this project. You need your own copy of the
  game: none of its files or code are in here.
