# How the light works

How the ray-traced light is made: what the normal game does, what the mod does instead, and which
names to search for in the code. What it looks like and the settings are in the
[main README](../../../README.md#raytracedlight).

[How the rendering patches work](../FpsUnlocker/Patches/Rendering/README.md#the-basics) explains
ticks, frames, how the game redraws the world, and words like `Prefix` and `Postfix`.

**Contents**

- [The idea](#the-idea): the light of the normal game, rays, and which file does what
- [What the rays need to know](#what-the-rays-need-to-know): [tiles](#tiles), [shared brightness](#shared-brightness),
  [moving lights](#moving-lights), [room](#room)
- [Following the rays](#following-the-rays): [levels](#levels), [from tile to tile](#from-tile-to-tile),
  [bouncing](#bouncing), [the finished picture](#the-finished-picture)
- [Daylight and the sun](#daylight-and-the-sun): [daylight](#daylight), [the sun](#the-sun), [shade](#shade)
- [Putting the light on the world](#putting-the-light-on-the-world): [even light](#even-light), [the world in its own picture](#the-world-in-its-own-picture)

## The idea

**Normal game:** every tile has a light level. A torch makes its own tile bright, and each tile
passes a bit less on to the tiles next to it, left, right, up and down. That gives a diamond, and
light creeps around every corner. The game then draws each block in the brightness of its tile.

**With the mod:** the game draws the walls and blocks fully lit. Next to that, the graphics card makes
a second picture that has only light in it. It looks from thousands of points in all directions,
to see what light can be seen from there. That gives round light and real shadows. In the end, the two
pictures are multiplied with each other.

```mermaid
flowchart TD
    game["The game: what each tile is,<br>and how much light it gives"] --> tiles["TileLights.cs, Crowd.cs, Room.cs"]
    game --> day["Daylight.cs"]
    things["Players, enemies, projectiles, sparks"] --> exact["ExactLights.cs in the loader:<br>where their light really is"]
    exact --> moving["MovingLights.cs"]
    trees["Trees and blocks"] --> shade["Shade.cs"]
    tiles --> traced["TracedLight.cs runs Rays.hlsl:<br>the picture of the light"]
    moving --> traced
    shade --> traced
    even["EvenLight.cs: the game draws<br>the world fully lit"] --> relight["WorldPicture.cs runs Relight.hlsl:<br>puts the light on the world"]
    traced --> relight
    day --> relight
    sun["Sunlight.cs: colors of the sun"] --> relight
```

| When | What happens |
| --- | --- |
| When the game lights the world, 15 to 30 times a second | `TileLights.cs` notes what every tile does with light. `Daylight.cs` and `Shade.cs` work in the background. |
| 60 times a second, in every tick | `ExactLights.cs` remembers the lights that move, and `MovingLights.cs` gets them ready |
| On every frame | `TracedLight.cs` makes the picture of the light, and `WorldPicture.cs` puts it on the world |

## What the rays need to know

### Tiles

[`TileLights.cs`](TileLights.cs)

**Normal game:** `LightingEngine` works in steps. In the first, `ProcessScan`, it goes through all
tiles around the screen, and notes how much light each one gives. In the next, `ProcessBlur`, it
spreads that light.

**With the mod:** right after `ProcessScan`, this turns the same notes into three numbers for each
tile: how bright it is, how much light is lost in it, and what color of light bounces off. After
`ProcessBlur`, it takes the spread light of the normal game, which `MinimumLight` needs.

| Name | What it is |
| --- | --- |
| `Glow` | The brightness of each tile, and as the 4th number how much light is lost in it |
| `Bounce` | The color of the light that bounces off it |
| `Least` | The least light it gets: what it gives itself, and a part of the normal game's light |
| `LeastInFront` | The same for the liquids in front. Next to lava and shimmer, blocks count as lava and shimmer in it, so that those don't get darker there. |
| `Day` | The daylight on it |
| `Air`, `Water`, `Solid`, ... | How much is lost in one tile. `0.58` leaves 56%, as in the normal game. |
| `OwnLight` | What potions, glowing paint and shimmer light up. That stays visible in the dark. |

> **C#:** `Task.Run` starts a job on another CPU core and goes on at once. `background.Wait()` waits
> until it is done. The game takes a few frames between the two steps, so mostly it is done already.

### Shared brightness

[`Crowd.cs`](Crowd.cs)

**Normal game:** where lights overlap, only the brightest counts. A chandelier of 9 tiles is
as bright as one of them.

**With the mod:** light from all sides adds up, so that chandelier would be 9 times too bright. This
counts how much light there is around each tile, and gives each its share.

| Name | What it is |
| --- | --- |
| `Torch` | How much brighter than its tile a single torch is, so that it can light a cave |
| `sums` | For each tile, all light above and to the left of it. With that, the light in any square takes 4 numbers. |
| `Boost` | How much brighter a light has to be |

### Moving lights

[`ExactLights.cs`](../../loader/ExactLights.cs) in the loader, and [`MovingLights.cs`](MovingLights.cs)

**Normal game:** gives the light of a held torch to the tile it is in, so it jumps from tile to tile.

**With the mod:** `Lighting.AddLight` still gets the exact place in pixels. `ExactLights.cs` remembers it, along
with the player, enemy, projectile or item it belongs to, and follows that one on every frame.
`MovingLights.cs` then shares the light between the 4 nearest tiles.

FpsUnlocker uses the same places for the light of the normal game, when this mod is off. Its setting
`SmoothLight` turns them on and off for both.

When you turn around, a held torch goes to your other hand at once, 3 tiles away. Its light would
flicker, most of all with a sandstorm jump, which turns you every 4 ticks. So after a jump like that, the
light glides to its new place in about a third of a second.

| Name in `ExactLights.cs` | What it is |
| --- | --- |
| `Things` | Notes who is updating now, so who the next lights belong to |
| `Keep` | Remembers one light |
| `Lines` | Light that comes as a line of tiles, like that of lasers and light pets |
| `GlideFrom` | Lets a light glide after a jump |

| Name in `MovingLights.cs` | What it is |
| --- | --- |
| `Collect` | Once per tick: gets the new lights ready. The old ones fade into them. |
| `AddTo` | Once per frame: adds all lights to the tiles |
| `AddSparks` | Sparks only give a little light, and fade in and out. One spark could light up a whole cave otherwise. |

> **C#:** a `ConditionalWeakTable` is a list that forgets by itself what the game doesn't use
> anymore, like enemies that are gone.

### Room

[`Room.cs`](Room.cs)

A ray goes from tile to tile. Above the ocean, that is 100 times the same: air. So for each tile, this
finds out how large the square around it is in which everything is the same. A ray crosses that in one
step, which makes the rays much faster and doesn't change the light.

| Name | What it is |
| --- | --- |
| `Find` | Works out the room for all tiles, by going over them twice |
| `Fill` | Makes the room smaller around a light that moved in |

## Following the rays

[`TracedLight.cs`](TracedLight.cs) runs the programs in [`Rays.hlsl`](Rays.hlsl) on the graphics card.
Such a program (a shader) runs once for every pixel of a picture, for thousands of pixels
at the same time.

| Step | Program | What it makes |
| --- | --- | --- |
| 1 | `Bounce` | What each tile gives off: its own light, and what bounces off it |
| 2 | `Sun` | For each point, how much of the sun gets there |
| 3 | `Rays` | For each point, how much light comes from each direction |
| 4 | `Average` | The finished picture |
| 5 | `Edges` | A finer picture of the sun, so that its shadows have clean edges |

With `RelightEvery = 2` or `4` in `FpsUnlocker.cfg`, each frame does a part of steps 2 and 3. How long each step takes
depends on where you are: the sun takes no time in a cave. So `MoveBorders` looks at how long the graphics card worked
on each part, and makes the longer ones a little smaller every time, until all of them take equally long.

### Levels

At 270p there is a point every 4 pixels of the world. Hundreds of rays from every point would take
far too long. But a torch right next to you looks different from each point, while one far away looks
almost the same from the points around you. So there are 5 levels, and each has fewer points, more
directions and longer rays:

| Level | Points | Directions | The rays go from ... to (tiles) |
| --- | --- | --- | --- |
| 0 | All | 4 | 0 to 0.25 |
| 1 | A quarter | 16 | 0.25 to 1.25 |
| 2 | A 16th | 64 | 1.25 to 5.25 |
| 3 | A 64th | 256 | 5.25 to 21.25 |
| 4 | A 256th | 1024 | 21.25 to 85.25 |

At 135p, the points are twice as far apart, and every ray is twice as long. At 68p, there is only one point for
each block, but the rays stay as long as at 135p. With longer ones, a torch could get lost in a gap between them.

At 540p and 1080p, the points are closer together, and the rays start out shorter with them. So there
are 6 levels, to get at least as far. With longer rays, there would be gaps between them at the end of a
level. A torch in such a gap gets missed, which shows as a strip of light that flickers when you jump.

The farthest level goes first. If a ray of level 3 gets to its end without hitting a block, it takes
over what level 4 has found there. This method is called *radiance cascades*.

The level above has no point exactly where a ray ends. So on levels 0 to 2, each ray is followed 4
times, to the 4 points closest to its end. From level 3 on, that would take the longest by far, so those rays are
followed only once, and take the average of those 4 points.

But then a ray doesn't end exactly where the next ones start. A torch right there gets missed by some rays and
found twice by others. If all rays had the same length, that would show as a ring around the torch. So from level 3
on, rays next to each other have different lengths, and the ring becomes a few rings that are too faint to see. At
540p there are 4 lengths: the rays of level 3 end after 9.1, 10.1, 11.1 or 12.1 tiles.

| Name | What it is |
| --- | --- |
| `spacing` | How far the points are apart, in tiles |
| `Points` | How many points a level has. When you zoom in, less of the world is on the screen, so there are fewer. |
| `StartRound` | Places the points. They stay in place in the world, or the light would flicker when you walk. |
| `Beyond` | Reads the level above |
| `Later` | How much later or earlier than usual a ray ends |
| `Lengths` | How many different lengths there are, about as many as there are rays that hit a torch at the end of a level |

### From tile to tile

`Follow` takes one ray through the tiles. In each, a part of the light is lost, and the light of that
tile is added:

```hlsl
float through = exp(-here.a * (to - ray.at)); // the part that gets through this tile
light += left * here.rgb * (1 - through);     // the light of this tile
left *= through;                              // what is left for the tiles behind it
```

| Name | What it is |
| --- | --- |
| `StartRay` | Works out how far it is to the next tile, sideways and down |
| `NextTile` | Goes on to the closer one of those two. With [room](#room), it skips the tiles in between. |

### Bouncing

`Bounce` reads the finished picture of the last time. A wall that got light there gives a part of it
back, in its own color. So with every frame, the light gets around one more corner. In
bright daylight, it leaves out the light of torches, as you can't see it there.

### The finished picture

`Average` takes the 4 directions of level 0 together. The sun goes along in the 4th number of the
picture, next to red, green and blue. Numbers in this picture can be higher than 1, as a torch is much
brighter than a white pixel.

## Daylight and the sun

### Daylight

[`Daylight.cs`](Daylight.cs)

**Normal game:** the sky lights the tiles that are open to it, and that light spreads like any other. It
sinks a few blocks into the ground and creeps into caves.

**With the mod:** rays stop at the first block, so with those the ground would be black. Daylight
therefore still spreads with the game's own code, in a map of its own without any torches. Only the
ground works in another way: each block looks at the open tiles nearby along the edge of the
ground. The normal game copies every step of the edge there, and stops at 2%, which shows as a line.

| Name | What it is |
| --- | --- |
| `Find` | The light of the sky on one tile |
| `Spread` | Runs the game's `LightMap.Blur`, and then lights the ground |
| `FindEdges`, `LightGround` | Find the open tiles that touch the ground, and light the blocks around them |
| `shares` | How much such a tile counts, by how far away it is |

### The sun

[`Sunlight.cs`](Sunlight.cs)

**Normal game:** daylight is the same everywhere outside. The sun is only a picture in the background.

**With the mod:** rays go toward the sun, where you see it on the screen. There are 8 of them, a third of
a degree apart, so shadows get softer further away from what throws them. The rays end at the sun, and things
close to it throw less of a shadow, because the sun shines around them.

At 270p, there is only one point for every 4 pixels of the world, which would turn the edge of a shadow into a
blurry staircase. Following 8 rays for every pixel would take too long. So this goes in two steps:

1. `Sun` follows every 2nd ray, for each point.
2. `Edges` goes over all pixels. If the 4 points around a pixel got about the same, it blends those. If not, there
   is an edge, and it follows all 8 rays for that pixel.

Outside, light comes from everywhere, not only from the sun. So in the shade, `InShade` leaves about 90% of the
daylight of the normal game.

| Name | What it is |
| --- | --- |
| `Place` | Where the sun is, in tiles |
| `low` | 0 at noon and 1 close to the horizon. Sunlight gets more orange with it. |
| `InSun`, `InShade` | The color of daylight there |
| `HidesTorches` | How much of a torch's light you can't see in the shade, because of the daylight there |
| `finer` | How many pixels `Edges` makes for each point, across and down |
| `Beams`, `Shadows` | Light in the air, and the darker parts in between |
| `Bleeding` | Light around the edges of things that are in front of the sun |
| `InView` | How much of the sun isn't behind a mountain or a cloud. The game measures that itself. |

### Shade

[`Shade.cs`](Shade.cs) says how much of the sun each tile stops: a block all of it, a trunk about half, water a
little.

| Problem | What it does |
| --- | --- |
| The ground is made of steps. With a low sun, each one throws a small dark square behind it. | Takes the outermost layer off the ground, only for these shadows. They end up inside the ground, where nobody sees them. |
| Without that layer, the sun shines through thin roofs | Keeps tiles that hold two parts together |
| Without that layer, the shadow of a hill above a cave starts a block too far to the side | Keeps the tip of the hill, which has nothing below it |
| Without that layer, the sunlight in the ground has the shape of a staircase | `FollowSun` still knows where the layer was, and lets the sun one block deep into the ground from its real surface |
| At its tip, a hill is thin, and thin things let some of the sun through. That makes the edge of its shadow blurry. | Even a thin piece of the ground stops the sun |
| Slopes are only half solid | Gives them a number of their own, and `FollowSun` works out which half the ray crosses |
| Treetops are large pictures, not tiles | Counts how many pixels of each tile have leaves |
| A cactus is narrower than its tiles | Says which piece of a cactus it is, and `FollowSun` knows how wide and high that piece is |
| When you walk into a cave, the place of the sun on the screen can be in there too | Notes which tiles are under the ground. The sun fades out while its place goes in there. |

| Name | What it is |
| --- | --- |
| `ShadeOf` | How much one tile stops |
| `CactusShape` | Which piece of a cactus is in a tile: the trunk or an arm, and whether it is the top |
| `TakeOffLayer` | Takes the layer off one side of the ground |
| `AddLeaves` | Finds the picture of a treetop or branch, and where it goes |
| `GetPictures` | Gets those pictures back from the graphics card when you enter a world, because that is slow |

## Putting the light on the world

### Even light

[`EvenLight.cs`](EvenLight.cs)

**Normal game:** mixes its own light into the walls and blocks while it draws them.

**With the mod:** that would give two kinds of light on top of each other. So while the game draws walls
and blocks, its map of the light is swapped for one that is the same everywhere. Everything else still
gets the real one, also enemies that only spawn in the dark.

| Name | What it is |
| --- | --- |
| `Map` | The even light |
| `Start`, `Stop` | Swap the two maps |
| `Lowest` | How bright it is: `0.625`. The game draws ores up to 1.6 times as bright, so at 1 they would lose their shine. |
| `FindReach` | The game skips tiles that are pitch black. This finds the ones that the rays can still get to. |

> **C#:** a `Finalizer` puts the real map back even if the game crashes while it draws. Otherwise the
> world would stay fully lit.

### The world in its own picture

[`WorldPicture.cs`](WorldPicture.cs) and [`Relight.hlsl`](Relight.hlsl)

**Normal game:** draws everything on top of each other in one picture, from the sky to the interface.

**With the mod:** walls and blocks go into a picture of their own first. If they didn't, a torch would also
light up the mountains far behind them. `Relight.hlsl` then puts everything together for each pixel:

1. the light of the rays, but never more than 1, or a torch would be one white spot
2. the daylight, if that is brighter, with the color of the sun or the shade
3. the light around edges, the sky behind it, and the sunbeams on top
4. a fine pattern, half a step brighter or darker, before the color gets rounded to one of the 256 steps of a
   screen. In the dark, only a few steps are left, and each one would show as a ring around a light.

The water in front comes much later, on top of enemies and players. It gets the same light in `DrawWater`.

| Name | What it is |
| --- | --- |
| `WorldStarts`, `WorldEnds` | The moments in the game's code between which walls and blocks are drawn |
| `Finish` | Puts the light on them |
| `CanCapture` | The game only draws in a picture when an effect needs it. This makes it always do that. |

### Behind blocks

[`BehindBlocks.cs`](BehindBlocks.cs)

**Normal game:** next to a liquid, it also draws a piece of that liquid behind each block. That fills up the open half
of a sloped block, and the small gaps in the outline of others. These pieces are drawn together with the blocks.

**With the mod:** then they would get the light of a block, which made them darker than the lava around them. So the
pieces of lava and shimmer are drawn together with the liquids in front instead. There they would cover the edge of
the block, so its shape is cut out of them again, with the picture that the game keeps of all blocks.

| Name | What it is |
| --- | --- |
| `Places` | The blocks next to lava or shimmer. `TileLights.cs` finds them in the background. |
| `Piece` | Skips these pieces while the blocks are drawn, and all others while the liquids in front are drawn |
| `cut` | Tells the graphics card to take away what is there already, instead of drawing on top of it |

## How long it takes

[`Timing.cs`](Timing.cs) shows it when you press F7, with [`CardClock.cs`](../../loader/CardClock.cs) and
[`CardChart.cs`](../../loader/CardChart.cs) from the loader.

**Normal game:** each bar of the chart is one frame of the processor, from bottom to top: green is drawing, and
pink (Present) is mostly waiting for the graphics card or the monitor.

**With the mod:** the graphics card draws while the processor is busy with other things. So its time is a light
blue bar that starts at the bottom too, behind the green one, and the part of it for the light is red-orange. At a low
`Resolution`, the green often hides the red-orange. The pink or grey part above them is waiting. The last 3 bars have
none of these yet, because the times of the card are only read 3 frames later. The game keeps the times of the last
300 frames while the chart is closed too, and so does the mod, so all bars are there as soon as you open it.

The card is one picture behind: it draws one while the processor makes the next. That's why its time doesn't come on
top of the green part. With `SeparateDrawChart = true` in `FpsUnlocker.cfg`, its bars get their own chart above the
game's, where you always see all of them. FpsUnlocker times the blue part, so with that mod off there is only red-orange.

| Part | What it means |
| --- | --- |
| Orange, green | The processor is busy: the game's own rules (Update), and the list of what to draw (CPU Draw, only "Draw" in the normal game) |
| Light blue | The graphics card is busy with the frame (GPU Draw). When it has little to do, it slows down to save power, and this gets higher. |
| Red-orange | The part of that for the light (Ray Tracing) |
| Pink | The game waits before it shows the frame (Present): for the graphics card, the monitor, or with `BalanceFrames` until the slowest frame of the last second would be ready too |
| Grey | The game waits for the FPS cap (Idle) |

| Name | What it is |
| --- | --- |
| `Start`, `Stop` | Around everything the mod does for the light |
| `Mark` | Has the card write down the time when it gets there |
| `NextFrame` | Reads those times 3 frames later, so that the game never waits for them |
| `Find` | Finds the list of commands for the card in the memory of the game's engine, which has no function for this |

In the table (F7 again), the four lighting passes are still there. The rays need them, and so does the game itself:

| Pass | What the game does in it |
| --- | --- |
| `#0` | Puts the light on the map |
| `#1` | Counts the tiles around you, to know which biome you are in |
| `#2` | Finds how much light each tile gives. The rays start with that. |
| `#3` | Spreads it from tile to tile, for characters, enemies, the map and the darkest shadows |

What this mod does during passes 2 and 3 counts as `Ray Tracing (processor)`, and not as part of them.

## The other files

| File | What it does |
| --- | --- |
| [`Config.cs`](Config.cs) | The settings |
| [`Shaders.cs`](Shaders.cs) | Loads the programs for the graphics card, and runs them |
| `Rays.fxb`, `Relight.fxb` | The two `.hlsl` files, compiled by [`compile_shaders.py`](../../../compile_shaders.py). They go inside the DLL. |
