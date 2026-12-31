# How the rendering patches work

What each script in this folder changes: how the normal game does it, what the mod does
instead, and which names to search for in the code. The settings themselves are in the
[main README](../../../../../README.md#settings).

The normal game's side comes from reading a decompiled copy of Terraria 1.4.6.2. Names like
`Main.renderCount` are the game's own. This page describes the game's code, but doesn't
copy it.

**Contents**

- [The basics](#the-basics): ticks and frames, how the world is redrawn, how a mod changes the game
- [Steadier frame rate](#steadier-frame-rate): [`RedrawRate`](#redrawrate), [`SplitRedraw`](#splitredraw), [`BalanceFrames`](#balanceframes),
  [`PrepareNewAreas`](#preparenewareas), [`EarlyCleanup`](#earlycleanup), [`PreloadPictures`](#preloadpictures),
  [`PreloadBackgrounds`](#preloadbackgrounds)
- [Faster drawing](#faster-drawing): [`FastCaveBackground`](#fastcavebackground), [`FastSolidTiles`](#fastsolidtiles), [`FastPlainBlocks`](#fastplainblocks),
  [`SmoothBlockLight`](#smoothblocklight), [`FastLiquids`](#fastliquids), [`FastWaterfalls`](#fastwaterfalls), [`FastVines`](#fastvines), [`FastPlantSunlight`](#fastplantsunlight),
  [`FastStars`](#faststars), [`FastRainbowTrails`](#fastrainbowtrails), [`FastInventory`](#fastinventory), [`FastTimingTable`](#fasttimingtable)

## The basics

### Ticks and frames

- A **tick** is one step of gameplay. There are always 60 per second.
- A **frame** is one drawn picture. At 240 FPS there are 4 frames for every tick.

Many slow spots in the game come from mixing these up: work that is done on every frame,
although the result only changes once per tick.

| Name | What it is |
| --- | --- |
| `Main.DoDraw` | Draws one frame |
| `Main.EndDraw` | Shows the finished frame |
| `Main.GameUpdateCount` | Goes up by one every tick |
| `Main.TARGET_FRAME_TIME` | How long a tick lasts, in seconds |
| `Main.UpdateTimeAccumulator` | The time saved up for the next tick |

### How the world is redrawn

The game doesn't draw all walls and blocks on every frame. It draws them into large pictures
in memory (render targets), and each frame shows those pictures. Refreshing them is split
into 4 steps, one per frame. Each step does a part of the lighting and sets
`Main.renderCount`. On the next frame, `Main.RenderToTargets` reads that number:

| `renderCount` | Lighting step (`LightingEngine.ProcessArea`) | Drawn on the next frame |
| --- | --- | --- |
| `3` | Update the map | Walls (`wallTarget`), solid blocks (`tileTarget`), furniture and plants (`tile2Target`) |
| `0` | Count the blocks around you, for the biome | Nothing |
| `1` | Find everything that gives light | Water (`waterTarget`) |
| `2` | Spread the light | Background (`backgroundTargetSwap`) and the water behind blocks (`backWaterTarget`) |

The frame that draws the walls and blocks is by far the heaviest. An uneven frame like that is
what you see as stutter.

### What makes drawing slow

The processor (CPU) decides what to draw, and the graphics card draws it. Everything is made
of rectangles cut from a picture. Two things cost time: the number of rectangles, and how
often the card has to switch to another picture. The mod uses the same few tricks again and
again:

| Trick | Used by |
| --- | --- |
| Do it less often | `RedrawRate`, `FastVines`, `FastWaterfalls`, `FastInventory`, `FastTimingTable` |
| Draw fewer, larger pieces | `FastCaveBackground`, `FastSolidTiles`, `FastPlainBlocks` |
| Sort by picture, so the card switches less | `FastPlainBlocks`, `FastVines`, `FastStars` |
| Skip what can't be seen or isn't there | `FastLiquids`, `FastStars`, `FastPlantSunlight` |
| Use all CPU threads | `FastCaveBackground`, `FastPlainBlocks`, `SmoothBlockLight` |
| Move work to a quieter moment | `SplitRedraw`, `PrepareNewAreas`, `EarlyCleanup`, `PreloadPictures`, `PreloadBackgrounds` |

### How a mod changes the game

[Harmony](https://github.com/pardeike/Harmony) changes the game's methods while it runs, so
no game file is edited. This is a shortened version of `Stars.cs`:

```csharp
[HarmonyPatch(typeof(Main), "DrawStarsInBackground")] // which method of the game to change
static class Stars
{
    static bool Prefix()                // runs before the game's method
    {
        if (InsideCave()) return false; // skip the game's method
        return true;                    // let the game draw the stars
    }
}
```

| Word in the code | What it does |
| --- | --- |
| `Prefix` | Runs before the game's method. Returning `false` skips that method. |
| `Postfix` | Runs after it |
| `Finalizer` | Runs after it too, even if the method crashed |
| `Transpiler` | Edits the method itself. Most here use `MethodReplacer`, which swaps one call for another. |
| `__instance`, `__result` | The object the method belongs to, and what the method returns |
| `____waveMask` | Three underscores and a name give a private field of the game, here `_waveMask` |
| `AccessTools` | Finds private methods and fields by name |

## Steadier frame rate

### RedrawRate

[`RedrawRate.cs`](RedrawRate.cs)

**Normal game:** does one of the 4 steps on every frame. At 60 FPS that is 15 full redraws a
second. At 280 FPS it is 70, although the world hardly changes in between.

**With the mod:** the steps go by the clock. `stepsDue` grows with the time that passes, and
a step only runs when it reaches 1, or a bit later if the next frame also has a tick. On the
other frames, `renderCount` is set to `99`, which
means there is nothing to redraw, and the last pictures are shown again.

| Name | What it is |
| --- | --- |
| `Lighting.LightTiles` | The game's method that does the next step |
| `RedrawRate.LightTiles` | What `Main.DoDraw` calls instead |
| `IsStepDue` | Adds up the time, and decides |
| `Main.renderNow` | The game needs a new picture at once, such as after a teleport. The mod then never waits. |

> **C#:** `Stopwatch` measures time far more precisely than `DateTime.Now`. Multiplying by the
> time since the last frame makes something run at the same speed at any FPS.

### SplitRedraw

[`SplitRedraw.cs`](SplitRedraw.cs)

**Normal game:** when `renderCount` is `3`, it draws the solid blocks, the walls, and
everything that isn't solid in one frame. The frame after that has almost nothing to do.

**With the mod:** one frame draws the solid blocks into a `spare` picture. The next frame draws
the rest, and then swaps the spare picture in, so everything changes at the same moment. Both
frames have to be in the same tick. If a block changed in between, the walls and blocks
wouldn't fit together.

| Name | What it is |
| --- | --- |
| `RenderTiles`, `RenderWallsAndBlacks`, `RenderTiles2` | The game's methods for the three pictures |
| `next` | What to draw next: `Part.None`, `Part.Blocks` or `Part.Rest` |
| `IsGoodMoment` | Looks for a frame that ends well before the next tick |
| `DrawAllAtOnce` | Lets the game do it the normal way, if there is no such frame |

> **C#:** an `enum` is a list of named choices. `next = Part.Blocks` is easier to read than
> `next = 1`.

### BalanceFrames

[`FrameBalancer.cs`](FrameBalancer.cs), and `FpsCap` in [`FpsManager.cs`](../../FpsManager.cs)

**Normal game:** shows each frame as soon as it is ready. Quick and slow frames then appear at
uneven moments.

**With the mod:** remembers how long the frames of the last second took, ignores the slowest one in
32, and gives every frame as much time as the slowest one left. A frame that is ready early waits.

Every frame is made in two steps: the processor writes down what to draw, and the graphics card draws it.
Both work at the same time, on different frames, so the slower one decides. In the F7 chart, this wait is
pink (Present), like waiting for the card. Only the wait for `FpsCap` is grey (Idle).

The two ways of working, for frames 1 to 3:

| `OneFrameAtATime` | Processor | Graphics card |
| --- | --- | --- |
| `false` | draws 2, waits, draws 3, waits | works on 1, works on 2 |
| `true` | draws 1, waits for the card, waits until it's time to show 1 | waits, works on 1, waits |

With `false`, both are busy most of the time, so there are more frames. But a frame is shown when the card is done
with it, and that isn't always after the same time. With `true`, the frame is finished before it has to be shown.

| Name | What it is |
| --- | --- |
| `processor`, `card` | How long the two took for the recent frames |
| `CardTime.Newest` | How long the graphics card took, from [`CardTime.cs`](CardTime.cs). [`CardClock.cs`](../../../../loader/CardClock.cs) explains how it's timed. The F7 chart shows it as "GPU Draw". |
| `FrameTime` | Works out how long each frame should last |
| `WaitForCard` | For `OneFrameAtATime`: hands the frame to the card, and waits until it's done |
| `Longest` | The limit: never slower than 60 FPS because of this |
| `due` | When the next frame should be shown |

> **C#:** `next = (next + 1) % length` goes 0, 1, 2 and so on, and back to 0 at the end. That way
> an array always holds the newest values, without moving anything (a ring buffer).

### PrepareNewAreas

[`NewAreas.cs`](NewAreas.cs)

**Normal game:** the picture of a block depends on its neighbors, so that edges and corners
look right. The world is divided into areas of 200x150 blocks. The first time one comes near
the screen, the game works out all 30,000 blocks of it in a single frame. It also loads the
picture of each kind of block and wall from disk when it draws the first one, which takes
1 to 4 ms.

**With the mod:** starts when an area is still up to 150 blocks away, and does a few columns per
frame. The pictures are loaded one per frame, when a new kind is less than 100 blocks away.

| Name | What it is |
| --- | --- |
| `WorldGen.SectionTileFrame` | The game's method for a whole area |
| `WorldGen.Reframe` | Works out the picture of one block |
| `Main.sectionManager` | Knows which areas are done |
| `DoShapes`, `LoadPictures` | The two parts of this: the blocks, and the pictures from disk |
| `FindNearest`, `DoColumn` | Pick the closest area, and do one column of it |
| `ShareOfFrame` | How much of a frame this may take: `0.08` is 8% |
| `Main.LoadTiles`, `Main.LoadWall` | The game's methods that load a picture if it isn't there yet |
| `LoadNew` | Looks for a kind of block or wall in one column that hasn't been loaded yet |

> **C#:** `do DoColumn(); while (...)` runs at least once and then checks. A normal `while` checks
> first.

### EarlyCleanup

[`MemoryCleanup.cs`](MemoryCleanup.cs)

**Normal game:** makes many small objects that are only needed for a moment. When they fill a
certain amount of memory (about 16 MB), the whole game stops while they are cleaned up.
That can happen in the middle of a heavy frame.

**With the mod:** cleans up a bit earlier, right after a light frame. There is usually time left
then, before that frame has to be shown.

| Name | What it is |
| --- | --- |
| `made` | How many bytes of objects were made since the last cleanup |
| `limit` | Clean up from this many bytes. It gets lower when the runtime was first after all. |
| `FpsManager.BusyFrame` | Whether this frame redraws a part of the world |

> **C#:** this cleanup is the garbage collector. `GC.Collect(0)` only checks the newest objects,
> which is much faster than checking all memory.

### PreloadPictures

[`PreloadPictures.cs`](PreloadPictures.cs)

**Normal game:** loads a picture from disk the first time it has to be drawn. A boss picture can
take 5 to 20 ms, and a frame at 60 FPS only lasts 16.7 ms.

**With the mod:** loads the pictures you are likely to need at the end of the loading screen: the
items you carry, wear or have stored, the items in the world's chests, and the large bosses that
can appear in this world so far. The rest is left to the game, to save video memory.

[`PictureFiles.cs`](PictureFiles.cs) reads the files of all pictures once, in the background. An SSD
goes to sleep when it has nothing to do, and can need 6 ms to wake up, so every new enemy, item or
block gave a late frame. Linux keeps files it has read in free memory, so then there is no wait.

It also writes one message to a chat that is never shown (`RemadeChatMonitor`), because the first
message takes about 2 ms longer than the next ones. The same goes for the first bird or balloon that
flies by in the sky (`AmbienceServer`), which takes about 6 ms, so it lets the game pick one early.
It can only pick the bats of the underworld, so nothing appears on the surface.

| Name | What it is |
| --- | --- |
| `Main.LoadItem`, `Main.LoadNPC` | The game's methods that load a picture if it isn't there yet |
| `Player.Hooks.EnterWorld` | Runs when you enter a world. The mod does its work right after it. |
| `LoadPlayer` | Your items, also in the piggy bank, safe and other storage |
| `Main.chest` | All chests in the world |
| `Bosses` | The large bosses, by when they can first appear |
| `NPC.downedGolemBoss` | Whether Golem has been beaten. There is one like it for most bosses. |

> **C#:** `yield return` hands out one value at a time. That way `foreach` can go through `Bosses()`
> like a list, without making a list first.

### PreloadBackgrounds

In [`PreloadPictures.cs`](PreloadPictures.cs)

**Normal game:** each biome has 2 or 3 large pictures behind the world. They are loaded in the
middle of a frame, the first time you get there. That takes about 3 to 6 ms each, some take 20.
The underworld has 5, and they are all loaded in the same frame, which takes about 25 ms.

**With the mod:** loads them all at the end of the loading screen. Every world has its own set of
backgrounds, about 40 to 50 pictures, so only those are loaded. That takes 0.1 to 0.2 seconds.
Some pictures are the same in every world: the mountains far behind the desert, the evil biomes and
the Hallow, the rainbows of the Hallow, and the clouds that cover the sky on some days.

| Name | What it is |
| --- | --- |
| `Backgrounds` | The pictures of this world |
| `Main.LoadBackground` | The game's method that loads a background if it isn't there yet |
| `Main.underworldBG`, `LoadUnderworld` | The numbers of the 5 pictures of the underworld, and the method that loads one |
| `Main.jungleBG`, `snowBG`, ... | The numbers of the pictures for a biome in this world, `-1` for none |
| `WorldGen.crimson`, `Main.hardMode` | Whether the world has crimson or corruption, and whether it can have hallow |

## Faster drawing

### FastCaveBackground

[`CaveBackground.cs`](CaveBackground.cs)

**Normal game:** goes through the background in squares of 16x16 pixels. To make the light look
smooth, it cuts each lit square into 4 or 9 pieces with their own color. A bright cave can need
100,000 pieces, all prepared on one CPU thread.

**With the mod:** one piece per square, prepared on all threads. With `SmoothBlockLight = false`
it even draws the whole background picture as one piece, and the graphics card adds the light.

The layer just below the surface is an exception. The game already draws that one with one piece
per square, so there the mod only adds the extra threads.

When you walk into another kind of cave, the old background fades out on top of the new one. The
mod draws both. Only the fade into shimmer is left to the game.

| Name | What it is |
| --- | --- |
| `DrawBackground_DrawRockLayer`, `DrawBackground_DrawMagmaLayer`, `DrawBackground_DirtBackground` | The game's methods for the three layers |
| `Lighting.GetColor9Slice` | The game's 9 colors for one square |
| `bgLoops` | How often the picture repeats next to itself. The game's loop runs until it reaches this. |
| `DrawAll` | Takes the place of `bgLoops`. It draws everything, then returns `0`, so the game's loop ends at once. |
| `DrawOld` | The same for the background that is fading out |
| `Main.ugBackTransition` | How much is left of the old background: `1` is all of it, `0` is gone |
| `corners` | Position, color and place in the picture, for the 4 corners of each piece |

> **C#:** `Parallel.For` splits a loop over all CPU threads. It is safe here because every column
> writes to its own part of `corners`.

### FastSolidTiles

[`SolidTiles.cs`](SolidTiles.cs)

**Normal game:** cuts blocks into pieces in the same way. At the highest quality, a block gets 9
pieces if its light is above 30 (of 255), and 4 if it is above 2.

**With the mod:** each block is one piece. [`SmoothBlockLight`](#smoothblocklight) decides how the
light on it looks.

| Name | What it is |
| --- | --- |
| `TileDrawing.DrawSingleTile_SlicedBlock` | The game's method that cuts a block into pieces |
| `_highQualityLightingRequirement`, `_mediumQualityLightingRequirement` | The light needed for 9 and for 4 pieces |
| `DrawInOnePiece` | Draws the block instead, or leaves special ones to the game |
| `ShareInfo` | Uses one `TileDrawInfo` object again and again. The game makes a new one for every block. |

> **C#:** every `new` of a class uses memory that has to be cleaned up later. In code that runs
> thousands of times per frame, reusing one object helps a lot.

### FastPlainBlocks

[`PlainBlocks.cs`](PlainBlocks.cs), [`BlockBatch.cs`](BlockBatch.cs), [`PotionLight.cs`](PotionLight.cs)

**Normal game:** for each block, goes through a long list of things only a few blocks have:
animations, glow, slopes, doors, water behind it. Then it hands the blocks to the graphics card in
portions of up to 2048 pieces.

**With the mod:** first finds the ordinary blocks, on all CPU threads. The game gets to see an
empty tile in their place, so it skips them. They are then sorted by picture and sent to the
graphics card in one go.

| Name | What it is |
| --- | --- |
| `TileDrawing.Draw` | The game's loop over all tiles on screen |
| `Decide` | Chooses `LeaveToGame`, `DrawBlack` or `Draw` for a tile |
| `plan` | The choice for every tile on screen |
| `HidePlainBlocks.Next` | Gives the game's loop its next tile, or `empty` |
| `BlockBatch.Sort` | Gives each block its place in one long list, grouped by picture |
| `AddMarker` | Adds an invisible picture, which marks the moment the list has to be drawn |
| `PotionLight.Find` | Whether a Dangersense, Spelunker or Biome Sight Potion lights a block up |

> **C#:** `BlockBatch.Sort` first counts how many blocks each picture has. Then every block's place
> is known, and all threads can fill in the list at the same time without waiting for each other.

### SmoothBlockLight

[`BlockLight.cs`](BlockLight.cs), [`CornerLight.cs`](CornerLight.cs), [`SteppedLight.cs`](SteppedLight.cs)

This is the light for the three settings above.

**Normal game:** the light changes in steps of 4 and 8 pixels, because of the pieces.

**With the mod, `true`:** the light is blended smoothly. Four squares meet at each corner, so
`CornerLight` works out every corner once, instead of four times.

**With the mod, `false`:** looks like the normal game. `SteppedLight` sends the light of the tiles
to the graphics card as a small picture, one pixel per tile. A small program on the card (a shader)
works out the steps.

| Name | What it is |
| --- | --- |
| `Lighting.GetCornerColors` | The game's light at the 4 corners of a tile |
| `BlockLight.Get` | The colors to draw one block with |
| `SteppedLight.Mark` | A special color that tells the shader to add the light |
| `PrepareShine` | How shiny each kind of block is, such as ice and ores |
| [`SteppedLight.hlsl`](SteppedLight.hlsl) | The shader |

> **C#:** `Color[,]` is a two-dimensional array: `corners[x, y]` is the light at one corner of the
> grid.

### FastLiquids

[`Liquids.cs`](Liquids.cs)

**Normal game:** to find the shape of the water, it goes over every tile on screen about eight
times, even if there is only one puddle.

**With the mod:** first looks for places with liquid and puts a box around each. The game's own code
then only works on those boxes.

| Name | What it is |
| --- | --- |
| `LiquidRenderer.InternalPrepareDraw` | The game's method with the eight rounds |
| `Tile.liquid` | How full a tile is, from 0 to 255 |
| `FindBoxes` | Searches squares of 16x16 tiles for liquid |
| `boxes`, `renderers` | The boxes, and a `LiquidRenderer` for each |
| `SkipDryTiles` | Skips tiles with no liquid next to them, when the game draws the water behind blocks |

> **C#:** `Rectangle.Intersects` and `Rectangle.Union` check whether two boxes overlap, and make one
> box around both.

### FastWaterfalls

[`Waterfalls.cs`](Waterfalls.cs)

**Normal game:** looks for waterfalls every 30 frames, on screen and up to 100 tiles around it. That
is 2 times a second at 60 FPS, but 9 times at 280 FPS.

**With the mod:** 2 times a second at any FPS, on a frame that doesn't redraw a part of the world.

| Name | What it is |
| --- | --- |
| `WaterfallManager.FindWaterfalls` | The game's search |
| `findWaterfallCount` | The game's count of 30 frames |
| `SearchEvery` | `0.5` seconds |
| `forced` | Tells the game to search now, without its own count |

> **C#:** `ref bool forced` means the method can change the caller's value. That is how the mod sets
> it to `true` before the game's method reads it.

### FastVines

[`Vines.cs`](Vines.cs)

**Normal game:** works out on every frame how each piece of every vine hangs in the wind and how light
it is. A jungle can have over a thousand pieces on screen.

**With the mod:** the wind only changes once per tick, so the pieces are remembered and stay on the
graphics card. The frames in between only move them along with the screen.

| Name | What it is |
| --- | --- |
| `TileDrawing.DrawVines` | The game's method for all vines |
| `DrawVineStrip` | The game's method for one vine |
| `pieces`, `glows` | The remembered pieces, and the glow of vines in the underworld |
| `NeedNew` | Whether they have to be worked out again |
| `Moved` | How far the screen has moved since then |

> **C#:** `Piece` is a `struct`. A list of structs keeps all values next to each other in memory,
> without a separate object for each one.

### FastPlantSunlight

[`PlantSunlight.cs`](PlantSunlight.cs)

**Normal game:** around sunrise and sunset, a shader lights up the side of each plant that faces the
sun. The game draws them one at a time and sets up the shader again for each.

**With the mod:** the corners of each plant carry everything the shader needs. All plants in a row with
the same picture are then drawn together. Underground, where the sun can't be seen, the sunlight is
skipped.

| Name | What it is |
| --- | --- |
| `NextNatureRenderer.DrawWithLitNatureShader` | The game's method that draws plants in sunlight |
| `MiscShaderData.Apply`, `SpriteDrawBuffer.DrawSingle` | What the game calls for each plant |
| `Corner` | One corner of a plant, with the extra values in `Middle` and `Sides` |
| `Add`, `DrawAll` | Collect a plant, and draw all of them at the end |
| [`PlantSunlight.hlsl`](PlantSunlight.hlsl) | The shader |

> **C#:** `VertexDeclaration` tells the graphics card what the bytes of `Corner` mean: which are the
> position, which are the color, and so on.

### FastStars

[`Stars.cs`](Stars.cs)

**Normal game:** draws all 200 to 400 stars on every frame, also when you are in a cave and a black
background covers them. There are four star pictures in a random order, so the graphics card keeps
switching between them.

**With the mod:** no stars inside caves. Elsewhere they are sorted by picture.

| Name | What it is |
| --- | --- |
| `Main.star`, `Main.numStars` | The stars, and how many there are |
| `Star.type` | Which of the four pictures a star uses |
| `Main.DrawBackgroundBlackFill` | The game's black background in caves |
| `InsideCave` | Whether that background fills the whole screen |
| `Sorted` | Checks if the stars are still in order, which is quicker than sorting again |

> **C#:** `IComparer` tells `Array.Sort` how to order things. `ByPicture.Compare` only looks at
> `type`.

### FastRainbowTrails

[`RainbowTrails.cs`](RainbowTrails.cs)

**Normal game:** a trail of the Empress of Light is up to 79 copies of one picture. For every copy, the
game goes through a list of checks for all projectiles with a trail, and works out the same color again.

**With the mod:** works out the color once, and draws the copies in a short loop.

| Name | What it is |
| --- | --- |
| `Main.DrawProjDirect` | The game's method that draws a projectile |
| `Projectile.oldPos` | Where the projectile was before. Each place gets a copy. |
| `HallowBossLastingRainbow`, `HallowBossRainbowStreak`, `FairyQueenMagicItemShot` | The three projectiles this is for. The last one is from the Nightglow, a weapon the Empress drops. |
| `noTrail` | An empty list the game gets to see instead, so it doesn't draw the trail again |

> **C#:** the `Finalizer` puts the real `oldPos` back even if drawing fails. `finally` does the same in
> normal C# code.

### FastInventory

[`Inventory.cs`](Inventory.cs)

**Normal game:** while the inventory is open, it checks on every frame which of its thousands of recipes
you can craft. It also builds the whole Journey mode menu the first time, even if your character can't
use it.

**With the mod:** checks the recipes once per tick, or when you click. The Journey mode menu is skipped for
other characters. For Journey characters it's built on the loading screen, because it takes about 20 ms.

| Name | What it is |
| --- | --- |
| `Recipe.UpdateRecipeList` | The game's method that checks all recipes |
| `DetailedFPS.NonRepeatedFrameCount` | Goes up by one every tick |
| `lastTick` | The tick of the last check |
| `CreativeUI.Draw` | Draws the Journey mode menu, and builds it first if needed |
| `CreativeUI.Initialize` | Builds the menu. The mod calls it when you enter a world. |

> **C#:** `return !sameTick || Main.mouseLeft || ...` stops at the first part that is `true`. The rest
> isn't even looked at.

### FastTimingTable

[`TimingTable.cs`](TimingTable.cs)

**Normal game:** measures about 90 parts of itself, for the table you get by pressing F7 twice. After every
frame it sorts the last 300 results of each part, also when the table is closed.

**With the mod:** only sorts while the table is open, 10 times a second. The frames in between show a picture
of the table.

| Name | What it is |
| --- | --- |
| `TimeLogger.DataSeries` | The results of one part, with `median` and `p90` |
| `StartNextFrame` | The game's method that sorts them |
| `TimeLogger.DrawTimes` | Draws the table |
| `Interval` | `0.1` seconds |
| `picture` | The picture of the table |

> **C#:** the median is the middle value after sorting. A few very slow frames change an average, but
> hardly change the median.
