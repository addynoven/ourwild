# Caves

No outside model, picture, texture or measurement is used. The three caves, their mouths, the props, their colours
and the walking plans are made by the scripts in `tools/models/cave/`:

- `shape.py`: what is air and what is rock, one function for the mesh and for the plan.
- `plan.py`: writes `Plan<Cave>.json` and walks it (`python3 -B tools/models/cave/plan.py -v CaveSmall`), no Blender.
- `kit.py`: rock, crystal, mushroom, root, fern and bone.
- `build.py`: meshes, colours, checks and previews (`tools/models/mac.sh cave`).

For the game: `CaveWaterShaft` is the light that falls from the crack. It is a model of its own with the origin of the
cave, because the material `Glow` is not see-through: draw it blended and faint, or leave it out.
Spots of the kind `crystal`, `iron`, `glow` and `find` are empty floor, the props belong there.
