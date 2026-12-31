# Bear

`tools/models/mac.sh bear` builds `Bear.fbx` and its previews. A brown bear, 1.15 m at the shoulder hump,
2.1 m from nose to rump (2.24 m with the tail and the claws).

## What is in the FBX
- `Bear_LOD0` (about 7,950 triangles), `_LOD1` (about 2,400), `_LOD2` (about 600); one closed surface each.
- Armature `BearRig`, 36 bones with the names of the deer (hoof bones are the paws), at most 4 influences a vertex.
  `Root` stays on the ground.
- Vertex colour `Col` (linear, alpha 0: no wind). One material, `Solid`.
- Clips at 30 frames a second, named `BearRig|<Action>`, keyed every second frame. All end where they begin.

| Clip | Frames | What happens |
|---|---|---|
| `Idle` | 100 | breathes, the head sways slowly, an ear flicks |
| `Look` | 100 | lifts the head, looks left, then right |
| `Walk` | 36 | **0.9 m/s**; left hind, left fore, right hind, right fore; head sways, shoulders roll |
| `Run` | 16 | **7.0 m/s**; heavy gallop: both hinds, in the air, both fores |
| `StandUp` | 160 | rears up (head at 2.0 m), looks left and right, comes down on the front paws |
| `Growl` | 76 | head low and forward, mouth wide, ears back |
| `Eat` | 120 | three pulls at a bush in front of it at nose height (0.75 m), chewing between |
| `Sleep` | 120 | a loop: lies curled to its left, one slow breath. Cross-fade into it and out of it |
| `Swim` | 40 | paddles on the spot, about **1.2 m/s**; put the water line at y = 0.95 m of the model |

The gaits run on the spot. Move the model forward at exactly the speed above and the planted paws stay put
(largest miss in the build: 1.1 mm, `SLIDE` in the build log).

## How it is made
`bear.py` is the species file for the `animal_*.py` helpers copied from `tools/models/deer` (see its README).
What differs from the deer:
- The lower jaw is its own tube, so there is a real mouth. It is modelled a little open and closed by a turn of
  the `Jaw` bone (`SHUT`) in every clip but `Growl`, `Eat` and `StandUp`.
- Fur is shape: flat pointed locks (`TUFTS`) at chest, belly, elbows, thighs, throat and cheeks, joined into
  the body before it is reduced.
- Ears are scooped out, the nose is its own rounded shape with two nostrils, each eye sits in a dark rim and
  has one flat light point, each paw has five claws (three wide ones on LOD1, none on LOD2).
- `animal_motion.write` adds 0.04 degrees of movement to every joint. With that the exporter can leave out the
  channels that never move (scale, place) and still keeps every turn: the file went from 2.4 MB to 1.6 MB.
  The build prints `WANT` (before export) and `GOT` (after import) lines to prove it. Blender's importer
  starts clips one frame late, so only the slow clips agree to the last digit.
- The shoulders roll in `Walk` (`roll` / `unroll`): the chest tips, the legs are set upright again.

## Still weak
- `Run`: the body stretches too much between the shoulders and the legs smear when they reach far forward.
- `Sleep` is a lying bear with the head turned to its flank rather than a tight curl, and the fore legs lie
  straight forward.
- Standing up, the trunk is a long column; a real bear's belly sags forward.
- The mouth line is drawn by whole triangles and is a little ragged from near.
- LOD2 keeps eyes and nose but no claws and no ear hollow.
