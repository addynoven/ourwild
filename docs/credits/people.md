# The friends

## Source

| What | Link | Author | Licence |
|---|---|---|---|
| "Hiker": mesh, picture, skeleton, walk and run | https://grab3d.com/models/characters/hiker/ | none named; published by Grab3D | CC0 1.0 |
| "Fisherman": the same | https://grab3d.com/models/characters/fisherman/ | none named; published by Grab3D | CC0 1.0 |
| "Jungle Explorer" (the game's Explorer): the same | https://grab3d.com/models/characters/jungle-explorer/ | none named; published by Grab3D | CC0 1.0 |
| "Female Pilot" (the game's Pilot): the same | https://grab3d.com/models/characters/female-pilot/ | none named; published by Grab3D | CC0 1.0 |

All four pages read on 2026-12-31, downloaded without account or payment. Each model's page says "Free under CC0
for personal and commercial use, no attribution." and
"CC0 1.0 · public domain". The site's licence page, https://grab3d.com/license/, says the models are "dedicated to
the public domain under CC0 1.0 Universal", that "Only our rights are waived", that this "can't waive rights that
other people might hold in something a model depicts", and that there is no warranty.

Worth knowing: the site says many of its models, this kind among them, start as an AI-generated draft (Meshy) that
is corrected in Blender.

## What we changed

`tools/models/people/build.py`, with what differs per person in `folk.py` (run by `run.sh`, on the Mac):
- 300,000 to 740,000 triangles to about 9,200–9,600 near and 2,000 far.
- The game's look, not the source's: no picture. The picture is only read to choose each facet's colour from our
  palette, by where on the body it is (vertex colours, material `Solid`). `STYLE=real` keeps the picture instead
  (tried with the hiker only).
- Each is built with the eyes at the hiker's height, so one set of movements fits all; the game scales each back.
- Two finger joints in each hand, and Unity's names for the bones.
- Cuffs, hems and waists cut straight; eyes, brows, moustache and mouth are flat shapes of our own. Jacket or shirt
  is marked in the UVs, so that the second of two like friends can have another colour.
- The pilot: the jacket is teal (dark brown leather in the source), the hair golden, with a bob to the jaw that we
  built (the source's hair is short).
- Walk and run are each source's own. All other movements are our own; the chop takes its keys and timing from the
  first-person chop (`tools/models/hands/motion.py`).

The source GLB files (about 15 MB each) are not in the repo: download the rigged GLB from the pages above.

Kimodo (model SOMA RP v1.1, NVIDIA Open Model License, commercial use allowed) can give further movements; none
of its takes is in the game yet. Its chops were tried and not used.
