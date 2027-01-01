# Adventure models: the agreement every part keeps

Goal of stage 1: one spot of 100 m that looks far better than today: a lake, tall forest, high grass, a modern cabin with one room, a deer, a campfire, and the player's own hands and body.

## The look, in words
- Clear, sharp, jagged outlines. A viewer must know every object from its black silhouette alone.
- Large flat areas of colour with small steps of shade, no photo textures, no noise. Detail comes from shape: bent twigs, chipped edges, uneven planks.
- The foreground is nearly black-blue, the distance is glowing fog in 3 or 4 layers. Two strong colours per scene (evening: deep blue against warm orange).
- Nothing perfectly straight, round or repeated. Nothing built of visible balls, tubes or boxes.

## Never
No file, picture, trace or measurement from another game. In particular never open `game_assests`, `Menu UI Assets` or the workspace `upgraded-assets`. Everything is made by our own scripts, or comes from a CC0 source written down in `docs/credits/<part>.md` (link, author, licence, read on its own page).

## Files
- Each part has `tools/models/<part>/build.py` (Blender 5.3, Python). Run it with `tools/models/mac.sh <part>`: Blender runs on the Mac, never on this PC. A round takes seconds, so look at your pictures often. Shared helpers of your part live in your own folder.
- Results land in `Assets/Wildbrush/Features/Scenery/Models/Resources/Models/`. Commit the .fbx and .png there, not the previews. No Unity `.meta` files by hand.
- Render `preview-*.png` (EEVEE, about 1280x720) into the output folder, with a foggy evening light: near, from 15 m, and as a black silhouette on pale fog. Open them with the Read tool and judge them hard before you report.

## Format of a model
- One FBX for each model, named in CamelCase. 1 unit = 1 metre, Y up and Z forward in Unity, origin on the ground in the middle. Apply all transforms.
- Meshes in it are named `<Name>_LOD0`, `<Name>_LOD1`, ... Animated models have one armature and named actions.
- **Vertex colour** layer `Col`, linear: RGB is the base colour, A is how far the wind moves this point (0 = stands still, 1 = grass tip). It must reach the FBX file; check by importing it again.
- **UV and material:** material `Solid` has no picture. Material `Leaf` is cut out by the alpha of `<Part>Leaves.png` (at most 1024x1024, RGB is multiplied with the vertex colour, both sides are seen). Material `Glow` shines by itself. Material `Glass` is see-through. No other materials.
- Smooth or hard normals chosen on purpose. No hidden faces inside, no loose parts, no part floating.
- Whole stage 1 download budget: 6 MB for all models together.

## Checks without Blender
- `python3 tools/models/doubles.py [file.fbx ...]` lists faces of different colours lying in one plane less than 2 mm apart (they flicker or show through). Reads the FBX itself, takes minutes for all models. Exit 1 when it finds any; `--gap` and `--colour` change the limits.
- `python3 tools/shaders/check.py -I <folder with Packages/> ...` compiles the shaders' HLSL with `glslangValidator` (no Unity). With no shader names it checks all of `Assets/Wildbrush`. It stops with "glslangValidator missing" when glslang is not installed.

## Felled trees
`<Name>Felled` is the living tree `<Name>` as it lies: the same shapes and seed, from the cut up, no roots, a pale round cut face; same origin, direction and height as the standing one, so the game tips it over. There are `PineTallA/B/C`, `PineThin`, `PineYoungA/B`, `Birch` and `Larch`; `PineFelled` is the dead pine's.
- Cut at 1 m (`DeadTree.CutHeight`), except **`PineYoungB` at 0.5 m**: at 1 m of its 2.4 m there is hardly a trunk.
- LOD0 has at most 60% of the standing tree's triangles (fewer branches and dry sticks); LOD3 is the standing tree's far picture from the cut up.
- Bark widths at the cut, for the notch: `DeadCut.Barks`, printed by `tools/models/trees/build.py`.
