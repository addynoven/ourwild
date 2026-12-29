# Wildbrush

Paint a forest world from above, then step into it. No score, no timers, no enemies.
Engine: Unity 6000.7.1f1 (URP). The look to match is `Reference/approved-look.jpg`.

Play: `Builds/alive/Wildbrush.x86_64` (double-click). The world is saved on this PC by itself and comes
back the next time.

| Painting | |
|---|---|
| drag | paint with the chosen tool |
| 1 – 6 | hills, river or lake, forest, meadow and flowers, rocks, cabin (one click, one cabin) |
| E | smooth or erase |
| `[` `]` | brush size |
| right-drag / wheel | turn / zoom |
| middle-drag or WASD | slide |
| Ctrl+Z / Ctrl+Y | undo / redo |
| R | new seed |
| Space or Enter | step in: the first time where the ring is, later back where you left (same spot, same view, in the air if you were flying) |
| Shift+Space or Shift+Enter | step in where the ring is |
| H | hide the help line |

| Walking | |
|---|---|
| WASD or arrows, mouse | walk, look |
| Shift | run |
| Space / Shift+Space | jump / high jump |
| Space again in the air, or F | fly: Space rises, C or Ctrl sinks, F lands |
| Tab | back to painting |

## The forest and the cabin

Every cabin opens. The door swings open when you come near (E shuts or opens it), and inside is one
warm room with a loft. E also sits you in the armchair or on the bed (any move key gets up), turns a
lamp off and on, and adds a log to the fire.

Animals live where the painting suits them: deer and rabbits in clearings and meadow, ducks on the
water, birds, a fox, squirrels and an owl near the woods, butterflies and fireflies. They are shy and
move off when you come close.

## Code

```
Assets/Wildbrush/
  App/                start-up and the scripted play-through
  Core/               hash, noise, what gets placed (no Unity)
  Features/World/     the world as data, brush, undo, save, where things grow (no Unity)
  Features/Scenery/   textures painted in code, meshes, shaders, sky, painted filter
  Features/Showcase/  the fixed test scene for the look
  Features/Land/      the painted world turned into what is on screen
  Features/Studio/    painting screen, camera, brush ring, toolbar
  Features/Explore/   walking and flying, walls and doors, things to use
  Features/Wildlife/  the animals: where they live, what they do, their gaits
  Tests/EditMode/
```

Every plant is a hash of the seed and its spot, so the same strokes and seed give the same world,
and painting in one place changes nothing elsewhere.

## Building and checking

Build: menu `Wildbrush > Build Linux`. The scene is empty on purpose; everything is made in code.

The player takes these arguments:

- `-look [-shot file.png]`: the fixed test scene, optionally saved as a picture.
- `-tour folder`: plays itself from an empty meadow, checks each control, and writes pictures and
  frame rates to the folder.
- `-world file`: use another save file.
