# The friends

## Source

| What | Link | Author | Licence |
|---|---|---|---|
| "Hiker": mesh, picture, skeleton, walk and run | https://grab3d.com/models/characters/hiker/ | none named; published by Grab3D | CC0 1.0 |

Read on 2026-12-31. The model's page says "Free under CC0 for personal and commercial use, no attribution." and
"CC0 1.0 · public domain". The site's licence page, https://grab3d.com/license/, says the models are "dedicated to
the public domain under CC0 1.0 Universal", that "Only our rights are waived", that this "can't waive rights that
other people might hold in something a model depicts", and that there is no warranty.

Worth knowing: the site says many of its models, this kind among them, start as an AI-generated draft (Meshy) that
is corrected in Blender.

## What we changed

`tools/models/people/build.py` (run by `run.sh`, on the Mac):
- 300,000 triangles to about 9,100 near and 2,000 far, most of them on the face, hands and backpack.
- The game's look, not the source's: no picture. His picture is only read to choose each facet's colour from our
  palette (vertex colours, material `Solid`); eyes and brows are flat shapes of our own. `STYLE=real` keeps his
  picture instead.
- Two finger joints in each hand, and Unity's names for the bones.
- Cuffs cut straight; eyes, brows, moustache and mouth are flat shapes. Jacket and hair are marked in the UVs, so
  that each seat has its colours.
- Walk and run are the source's own. All other movements are our own; the chop takes its keys and timing from the
  first-person chop (`tools/models/hands/motion.py`).

`hiker.glb` (15 MB) is not in the repo: download the rigged GLB from the page above.

Kimodo (model SOMA RP v1.1, NVIDIA Open Model License, commercial use allowed) can give further movements; none
of its takes is in the game yet. Its chops were tried and not used.
