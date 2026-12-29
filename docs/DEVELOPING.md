# Developing Wildbrush

Engine: Unity 6000.7.1f1 (URP).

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
  Features/Sound/     music, wind, steps, birds and volume (shared with our town game)
  Features/Explore/   walking and flying, walls and doors, things to use
  Features/Wildlife/  the animals: where they live, what they do, their gaits
  Tests/EditMode/
```

Every plant is a hash of the seed and its spot, so the same strokes and seed give the same world,
and painting in one place changes nothing elsewhere.

## Building and checking

Build: menu `Wildbrush > Build Web` (to `Builds/web`, serve it with any web server) or `Wildbrush > Build Linux`
(to `Builds/alive`). The scene is empty on purpose; everything is made in code.

The player takes these arguments:

- `-look [-shot file.png]`: the fixed test scene, optionally saved as a picture.
- `-tour folder`: plays itself from an empty meadow, checks each control, and writes pictures and
  frame rates to the folder.
- `-world file`: use another save file.
- `-time 21.5`: start with the clock standing at this hour.
- `-stills folder`: scripted pictures of a sample world, and frame rates.
- `-film out.mp4`: records the game film with its sound (needs `/usr/bin/ffmpeg`), in its own world.

Recordings and their authors are listed in `CREDITS.md`.
