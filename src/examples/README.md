# What the settings look like

Pictures and short films of the settings, so that you can compare them without starting the game.

- [FpsUnlocker](#fpsunlocker): [smooth light](#smooth-light), [smooth block light](#smooth-block-light),
  [smooth waves](#smooth-waves), [relighting less often](#relighting-less-often)
- [RayTracedLight](#raytracedlight): [normal game or mod](#normal-game-or-mod), [resolution](#resolution),
  [sunbeams](#sunbeams), [sunlight](#sunlight), [light bleeding](#light-bleeding),
  [minimum light](#minimum-light), [smooth fading](#smooth-fading)

| Good to know | |
| --- | --- |
| How they were made | A test program drew them, with the mods and the drawing code of the game itself. They are not recordings of someone playing. |
| Settings | Only the setting in the label changes. All others are at their default. |

## FpsUnlocker

The settings are in `Mods/FpsUnlocker.cfg`, and the [main README](../../README.md#faster-drawing) explains them.

### Smooth light

`SmoothLight` is about the light of things that move, like a torch in your hand. With `false`, it jumps from block to
block. The normal game does that too, but works out its light only 15 times a second at 60 FPS, so it jumps further.
With `true`, the default, the light glides along on every frame. That goes for the normal light, and for
RayTracedLight. This film runs at 60 FPS:

![Film in four parts: a character runs through a hall with a torch. Above, the normal light without shadows. Below, the ray-traced light with shadows that move. On the left, the light jumps. On the right, it glides.](moving.webp)

### Smooth block light

`SmoothBlockLight` is about the light on walls and blocks. With `false`, it gets darker in steps like in the normal
game. With `true`, the default, it is blended. Both are as fast. RayTracedLight is off in these two pictures.

![A torch in a cave: on the left the light in the rock gets darker in square steps, on the right it is smooth](smooth-block-light.webp)

### Smooth waves

`SmoothWaves` smooths the movement in water that nobody touches. With `false`, the surface has steps like in the normal
game. `true` is the default. Both pictures are enlarged.

![The surface of the water: on the left with steps, on the right smooth](smooth-waves.webp)

### Relighting less often

`RelightEvery` is for when RayTracedLight is on. It redoes that light on every frame (`1`, the default), every 2nd (`2`)
or every 4th (`4`).

**At 60 FPS**, the light follows the torch a little later with `2`, and clearly later with `4`. Look at the shadows:

![Film at 60 FPS: with RelightEvery at 4, the shadows trail behind the torch](relight-60fps.webp)

**At 240 FPS**, there is hardly a difference. This film runs at a quarter of the real speed:

![Film at 240 FPS, slowed down 4 times: 1 and 4 look almost the same](relight-240fps.webp)

## RayTracedLight

The settings are in `Mods/RayTracedLight.cfg`, and the [main README](../../README.md#raytracedlight) explains them.

### Normal game or mod

With the mod, below, the blocks that hang from the ceiling throw shadows. How smoothly the light moves is up to
[`SmoothLight`](#smooth-light) in FpsUnlocker, so compare the two films on the left, or the two on the right.

![Film in four parts: a character runs through a hall with a torch. Above, the normal light without shadows. Below, the ray-traced light with shadows that move. On the left, the light jumps. On the right, it glides.](moving.webp)

### Resolution

Higher gives sharper shadows, but takes longer. How much longer is in a table in the
[main README](../../README.md#raytracedlight). `270` is the default. At `68`, small things hardly throw a shadow.

![The shadows of a row of small blocks above a torch, in the normal game and at 68, 135, 270, 540 and 1080](resolution.webp)

### Sunbeams

Light in the air where the sun gets through, and shadows of trees and hills in between. `0` = off, `100` is the default.

![Trees and a hill by day with Sunbeams at 0, 100 and 300](sunbeams.webp)

### Sunlight

Shadows of the sun, and brighter spots where it shines, here at sunset. `0` = off, `100` is the default.

![Palm trees at sunset with Sunlight at 0, 100 and 200](sunlight.webp)

### Light bleeding

`LightBleeding` lets the sun shine around the edges of things at sunrise and sunset. `0` = off, `100` is the default.
Look at the trunks and at the edges of the leaves on the right:

![Palm trees at sunset with LightBleeding at 0, 100 and 200](light-bleeding.webp)

### Minimum light

`MinimumLight` is how dark a shadow can get, as a percentage of the normal game's light. `20` is the default. Look at
the left side of the cave, where the light of the torch doesn't reach:

![A torch in a cave: the normal game, and MinimumLight at 0, 20 and 100](minimum-light.webp)

### Smooth fading

`SmoothFading` smooths the last few steps before the light is black. Without it, they show as rings in the dark. Both
pictures are 16 times brighter than in the game, because the rings are hard to see otherwise. `2` is the default.

![A dark wall, 16 times brighter: on the left with rings, on the right without](smooth-fading.webp)

---

Terraria and its art belong to Re-Logic, who have nothing to do with this project.
