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

## Brushes are recipes

Forest, flowers and rocks are data (`Features/World/BrushRecipe.cs`); hills, water, cabin and erase are tools.
A world file carries the recipe of every brush painted in it. A recipe can also be a small JSON file,
read by `BrushFile.Read`, which names each mistake. `BrushFile.Write` shows one of the built-in ones.

| Field | Meaning |
|---|---|
| `version`, `id`, `name`, `maker`, `icon` | version is 1; icon is `tree`, `flower` or `stones` |
| `ground` | `look`: none, woods, meadow, stones; `cover` 0 to 1 |
| `note` | `voice`: piano, chime, plop, bell; `step` in the scale; `volume` |
| `woods`, `attracts` | gives cover to shy animals; which animals come |
| `grows` | list: `kind` (pine, bush, fern, flower, grass, rock), `density`, and optionally `spacing`, `looks`, `clump`, `size`, `height`, `slope`, `water`, `cabin` (`[least, most]`), `gold`, `big`, `taller` |

`Tests/EditMode/FrozenWorldTests.cs` holds sample worlds from before the recipes: every height, plant and rock
must stay where it was.

The brush maker (B) writes the same recipes. Three things in them are optional, and a recipe without them is
written byte for byte as before: `after` (the name of the first brush a remix came from), `tint` on a growth
(none, snow, gold, rust, rose, lavender, sky, moss, char; not on grass) and the pine `looks` 10 and 11 (birches).
An older build of the game keeps such a layer but does not draw it. The page's fonts are
`Resources.Load<Font>("Fonts/Fraunces-Light")` and `"Fonts/Figtree-Medium"`.

## The sea, cliffs and placed things

Sea and cliff are two more painted maps (`Layer.Sea`, `Layer.Cliff`). `Features/World/Coast.cs` works out how far
every spot is from the shore; depth, beach, sand, foam, sound and what grows all follow that distance. The pier,
boat and lighthouse are `WorldData.Things` (rules in `Things.cs`, shapes in `Scenery/ThingModels.cs`). A world
without sea or cliff is computed exactly as before. `Bay.cs` makes the ready-made Lighthouse Bay, which the web
page opens with `?world=lighthouse-bay` as a visit, like a shared one (below): nothing is saved unless the
player takes it with "Make it mine" or K.

## Worlds of two sizes

`WorldData.Size` is 384 (walking radius 165 m) or 1536 (741 m); everything that depended on the small circle asks
the world. Small worlds are saved as version 7, big ones as version 9 with maps tile by tile. A big world is shown
in pieces: `World/Streaming.cs` says which 128 m blocks are opened into 32 m patches around the walker or camera,
the rest stays coarse with flat trees (`Land/WorldView.Big.cs`). Building stops starting new pieces after 2 ms a
frame. Upper limits: 20 open blocks (320 patches, reused), 144 coarse tiles, shade and leaf pictures of 512x512
that follow the walker, one 1536x1536 picture each for sea and painted ground, 48 MB of undo.

### Huge worlds (not offered to players yet)

`WorldData.HugeSize` is 4096. `Land` and `Maps` are then empty; read `LandCell` and `MapCell`, or `Height` and
`Sample` as always. The cells live in chunks of 128 m (`World/Chunks.cs`), laid from an `IWorldPlan` when first
asked for, ahead of the walker a few rows a frame, and let go again when far off and unchanged.
`world.Afar()` reads the coarse plan and lays nothing: the far land, the shade and the sea pictures use it.

- **Paint.** A chunk brings the plan's paint with it (`LandChunk.Paint`). The world's `PaintLayer`s read it through;
  a tile that a player changes becomes the layer's own, whole, and only those go into the file.
- **Shore.** `Coast` works it out a 128 m block at a time, from the far view, so it does not depend on where one
  walks. `CoastView` shows 1 km round the walker at 2 m a texel.
- **Writing.** Change cells with `Chunks.SetLand` and `SetMap`, paint with `PaintLayer.Set`. `Beside()` copies the
  changed chunks, so a saving thread shares none with the game, which lays and lets go meanwhile.
- **File** (version 10): seed, maker's number, changed chunks, changed paint tiles. A maker that lays differently
  needs a new number.

**The lands** (`WorldPlans.Lands`, `Features/World/Making/BigWide.cs`) are the adventures' five on this map. The
middle 1.3 km is planned as `BigMaker.Steps` plans the 1536 m valley, on the same 4 m squares, but without the
mountains that close it. Round it the country goes on in 16 m squares: meadow and woods, the coast line, more
islands or the river. Mountains stand at the rim, unless there is sea. Places, boats and the path to the door are
all in the middle. Out in the country (`BigOuter.cs`) every kilometre with land has a place or two, one of them a
second cabin, and old tracks run to them from the yard. `BigMaker.SetOut(seed)` makes such a world. A change of what it lays, and so of `BigMaker`'s land,
changes kept huge worlds: once players have them it needs a new number.

Walk in one with `-huge [seed]` (never saved). `World/StandInPlan.cs` is the stand-in that the chunk tests use.
Time them with `tools/check.sh --only Timing` and `--only TimingOfTheHugeLands`.

Surf is listed 240 m round the eye on a huge world, anew every 80 m.

The paper map has 4 m cells on a huge world and reads it from afar, so that it lays nothing.

Still missing: a track on islands (water lies between), and the places and tracks out there have no
huge-world tests yet. New adventure offers it as "Big country · 4 km", not on phones.

## Sharing

`server/` is a small Cloudflare Worker (see its README: limits, checks, deploy steps).
In the game, `Features/Studio/ShareBridge.cs` hands files to the page and `share.js` in the web template
does the rest: the Share box, a visit by `?w=<id>`, "Make it mine", the photo of `P`. The player's own
world is put aside as `world.before.wild` when another one takes its place.
The server's address is one constant in the template's `index.html`; a game served from localhost uses
`http://127.0.0.1:8787`.

## The shared valley

`server/valley/` is the valley's server (docs/adventure-valley.md). Two real games against it on this computer,
with a Linux build in `Builds/next`:

    (cd server/valley && npm ci && npm run dev)          # 127.0.0.1:8788, leave it running
    tools/pair.sh Builds/next /storage/tmp-wildbrush/pair
    tools/pair.sh Builds/next /storage/tmp-wildbrush/pair lead    # the leader's game is killed

`tools/valley-test.sh` needs no build: it starts the server itself, runs the games' code against it over real
sockets and HTTP, and stops it.

## Made worlds

`Features/World/Making` makes a world from a code or a sentence; `tools/make/make.sh` draws them from above without Unity.

## Building and checking

Build: menu `Wildbrush > Build Web` (to `Builds/web`, serve it with any web server) or `Wildbrush > Build Linux`
(to `Builds/alive`; `-linuxFolder` and `-webFolder` choose another folder). The scene is empty on purpose; everything is made in code.

The player takes these arguments:

- `-look [-shot file.png]`: the fixed test scene, optionally saved as a picture.
- `-tour folder`: plays itself from an empty meadow, checks each control, and writes pictures and
  frame rates to the folder.
- `-world file`: use another save file.
- `-bay`: visit Lighthouse Bay.
- `-huge [seed]`: a walk on the shore of the 4096 m stand-in world; nothing is saved.
- `-seastills folder`: scripted pictures, checks and frame rate of a painted coast (with `-bay`, of the bay).
- `-pages folder`: scripted pictures of the brush maker page and of our twelve brushes on the same land; silent.
- `-worlds folder`: scripted pictures of six made worlds, from above and from the start; silent.
- `-time 21.5`: start with the clock standing at this hour.
- `-titleviews folder -wordless`: the still pictures a browser and a phone show before their live world, two
  for each of eight hours, silent; `tools/titlestills.sh folder <8 names>` puts the chosen ones in place.
- `-stills folder`: scripted pictures of a sample world, and frame rates.
- `-film out.mp4`: records the game film with its sound (needs `/usr/bin/ffmpeg`), in its own world.
- `-bay -film out.mp4 [-filmsize 1080x1920]`: the short film of Lighthouse Bay at 30 frames a second; a tall size is framed for itself.

Recordings and their authors are listed in `CREDITS.md`.
