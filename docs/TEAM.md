# Working on Wildbrush together

One project, several workers at once. Each has an own worktree and branch from `round0`; the builder joins the
branches into `next` in the main folder. **Only the builder opens Unity and changes shared files.** Need
something in a shared file? Ask for it.

## Who owns which files

Paths are under `Assets/Wildbrush/`; `F/` is `Features/`. Shadeland (MIT, credit it) is in
`../wildbrush-refs/shadeland/src`.

| Part | Files (all exist unless marked new) | Shadeland source |
|---|---|---|
| Water | `F/Scenery/Resources/Sea/{Shore,Foam,Caustics,Ripples,Swash}.hlsl`, `F/Land/CoastView.cs`, new `F/Land/RippleField.cs`; round 2 new `F/Land/Spray.cs` | `water/*.js` |
| Cliffs, rocks | `F/Scenery/Resources/Rock.hlsl`, `F/World/Cliffs.cs`, `F/Land/RockLook.cs`, new `F/Scenery/RockShapes.cs` | `props/rock-shapes.js`, `props/rocks.js`, `props/stone.js`, `world/cliffs.js`, rock part of `render/terrain.js` |
| Land brushes | `F/World/Shaping.cs`, `F/Scenery/Resources/Sand.hlsl`, their tests | `world/terrain.js`, `ui/editor.js` |
| Lighthouse | `F/Explore/ExplorerLighthouse.cs`, `F/Land/LighthouseView.cs`, new `F/World/LighthousePlan.cs`, new `F/Scenery/Lighthouse/` | none; pattern: `CabinPlan.cs`, `RoomMesh.cs`, `RoomPaint.cs`, `ExplorerCabins.cs` |
| Beach finds | `F/World/BeachFinds.cs`, `F/Land/BeachLook.cs`, new `F/Scenery/BeachModels.cs` | `props/beach.js` |
| Fish, gulls | new `F/Wildlife/Fish.cs`, `F/Wildlife/Gulls.cs` | `props/fish.js` |
| Small things | new `F/Studio/Web/WorldFile.*`, icons in `F/Studio/Toolbar.cs`, `CREDITS.md`, `README.md` | `ui/panel.js`, `world/history.js` |
| Single plants (round 2) | `F/World/Planting.cs`, `F/Land/PlantLook.cs` | `props/trees.js`, `props/grass.js` |

Everything else is shared and the builder's.

## Where things plug in

- **A tool:** one `Brush` class per `ToolKind` (`World/Brushes.cs` explains `Dab`). Set `Ready` to true and it
  appears in its toolbar group (shape, ground, place). Unready things never show.
- **A placed thing:** a `ThingRule` (where it may stand, ring, what it clears) and a `ThingLook` (what it looks
  like). `Thing` has `Size`, `Yaw` and `Seed`. A world holds 4096.
- **Land:** `WorldData.Land`, sixteenths of a metre, up and down. **Ground paint:** `Layer.Ground`,
  `GroundPaint.Pack(kind, strength)`; in shaders `GroundPainted(world)`.
- **A building to walk into:** return a `Building` from `ExplorerLighthouse.Of` (floors, walls, ceiling, what E
  does, `SitAt` for bed and chair). While it is null the tower is solid.
- **Shore:** C# `world.Shore`, `world.Coast.Seaward`, `world.Coast.Openness`; shaders `Shore`, `Seaward`,
  `Openness`.
- **Slow machines:** `Scenery.Quality.Step` (3 all, 0 plainest), `_Quality` in shaders.
- The shader hooks in the include files return the colour unchanged; write inside them.

## Pages

- **UI** is IMGUI: `OnGUI`, `GUI.DrawTexture`, `GUI.Label`, sizes from `Screen.height`. The game has no font files:
  words are in Unity's built-in font (Fraunces is only on the web page; a font in the game is a builder request).
- **A CPU picture:** `new Texture2D(w, h, TextureFormat.RGBA32, false)`, `SetPixels32`, `Apply`, then
  `GUI.DrawTexture(rect, texture)`. The project is in gamma space: colours show as written. Row 0 is the bottom, so
  `pixel[z * w + x]` is north up, like `WorldData.Cell`. Make textures once and `Destroy` them in `Close`.
  GUI and `Rect` have y from the top; the pointer has it from the bottom.
- **A page:** implement `IStudioPage` (`Studio/StudioPages.cs`) in a file under `Features/Studio/` and set
  `StudioPages.Map` (key M) or `.BrushMaker` (key B) in a `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`.
  Button, key, Esc, pointer and the darkened world behind are done for you. M opens the map, so mute is N.
- **What a page may use** of `studio`: `World`, `Brush` (the one `Painting`: `Begin`, `Extend`, `End`), then
  `Painted(area)`; `Undo`, `Redo`; `Edited()` after names or season; `Replace(world)`; `Walker`, `Visiting` (change
  nothing then).
- **New world:** set `StudioPages.NewWorld` (a `Func<WorldData>`, null = cancel); one undo takes it back.
- **Season:** shaders read `_Season` (`Air.hlsl`), 0 to 4: summer, autumn, winter, spring, blended. Nothing uses it yet.

## Check

    tools/check.sh            # compile all, run the tests that need no Unity (about 17 s)
    tools/check.sh --web      # also compile as the browser build does (7 s); do both before you hand in
    tools/check.sh --only Name

It cannot check shaders, and counts tests that need the engine as "need Unity"; the builder runs those.
`FrozenWorldTests` must stay untouched and green, here and in the editor. A change of the save format also changes
`server/src/world.ts` (`cd server && npm test`).

## Look

    tools/look/look.sh shore.html /tmp/shore.jpg     # a shader page, seconds; see tools/look/README.md
    tools/shots.sh Builds/next /tmp/shots            # the builder: twelve fixed pictures of a build

## Rules for joining

1. Stay in your own files; small commits on your own branch; do not merge the main branch or each other's.
2. Hand in when both `check.sh` runs pass: say the commit, what is done, what you did not check.
3. New `.cs` and shader files: Unity makes their `.meta` when the builder first opens them.
4. Silent tests, private headless browsers only. No Unity, no Gradle, no push, no release.
5. Nothing people already made may look different, except sea and cliffs looking better.
6. Sound only from CC0 recordings, listed in `CREDITS.md`.
