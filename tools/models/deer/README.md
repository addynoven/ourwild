# Deer and stag

`tools/models/mac.sh deer` builds `Deer.fbx` and `Stag.fbx` and their previews.

## What is in each FBX
- `<Name>_LOD0` (about 7,000 triangles), `_LOD1` (about 2,000), `_LOD2` (about 500); one closed surface each.
- Armature `<Name>Rig`, 36 bones, at most 4 influences a vertex. `Root` stays on the ground.
- Vertex colour `Col` (linear, alpha 0: no wind). One material, `Solid`.
- Clips at 30 frames a second, named `<Name>Rig|<Action>`: `Idle`, `Look`, `Graze`, `Walk`, `Trot`, `Run`,
  `LieDown`. `LieDown` ends lying (hold the last frame); all others end where they begin.

## Speeds
The gaits run on the spot. Move the model forward at exactly this speed and the planted feet stay put
(largest miss in the build: 1.3 mm; `SLIDE` in the build log).

| Clip | Speed | Cycle |
|---|---|---|
| `Walk` | 0.9 m/s | 34 frames; feet in the order left hind, left fore, right hind, right fore |
| `Trot` | 2.6 m/s | 19 frames; diagonal pairs |
| `Run` | 6.5 m/s | 15 frames; bounding: both hinds, a leap, both fores |

The stag uses the same skeleton, size and speeds; it differs in neck, chest, colours and antlers.

## A new four-legged animal (bear)
The shared code is in `tools/models/common/` and knows nothing about any species:

| File | Gives |
|---|---|
| `animal_build.py` | `run(species, specs, lods)`: surface, levels of detail, paint, weights, FBX, previews, checks |
| `animal_shape.py` | `loft`, `surface`, `decimate`, `refine`, `carve`, `hollow`, `paint`, `Labels` |
| `animal_rig.py` | skeleton from a spec and smoothed distance weights |
| `animal_motion.py` | `Pose`, leg inverse kinematics, gaits, `tail`, actions |
| `animal_acts.py` | eyes and mouth, breathing, ears, folded legs, gait and clip helpers |
| `animal_view.py` | previews and 8-frame sheets |

`fox/fox.py` and `rabbit/rabbit.py` are the smaller examples. A species file in your part folder gives `tubes`,
`labels_extra`, `shape_up`, `refine`, `spare`, `dress`, `actions`, `GAITS` and `SHEETS`; `build.py` is four lines.
`spec["scale"]` is the size against the deer.

## Fox and rabbit

| Animal | Walk | Trot | Run | Own clips |
|---|---|---|---|---|
| `Fox` | 0.55 m/s | 1.5 m/s | 3.6 m/s | `Sit` (ends sitting), `Beg` (starts and ends sitting), `Curl` (asleep, loops), `Play` |
| `Rabbit` | 0.22 m/s (hops) | none | 2.2 m/s | `Look` sits up |

The species file, in order:

1. A spec like `DOE`: joint points `(forward, up)` for spine (5), neck (4), nose, jaw, tail (3), ear, front leg
   (7: blade, shoulder, elbow, wrist, fetlock, coronet, toe) and hind leg (6), plus how far apart the legs are.
2. `tubes(spec)`: rows `(forward, up, left, half width, half height)`. Tube names decide the weights and
   colours: `torso`, `neck`, `head`, `tail`, `ear.L`, `front.L`, `hind.L` (and `.R`). Keep tubes that must
   stay apart more than 1.5 cm apart, and nothing thinner than that; change `VOXEL` for a small animal.
3. `painter`, and for extras `additions` (eyes).
4. `GAITS`: speed, frames, share of the cycle on the ground (`duty`), foot `lift`, `fold`, and each foot's
   `offset`. Lower `duty` or speed if `SLIDE` shows more than a few millimetres: the leg cannot reach.

The leg chain names and bend directions are those of a hoofed animal. A paw uses the same bones (hoof = toes)
with other angles in `gait` and `LIE_FRONT` / `LIE_HIND`; a rabbit hop is a gait with both hinds together.

## Proportions, against photographs, in words
A standing roe or red hind is about as long in the body as it is tall at the shoulder or a little longer,
with legs that make up well over half that height; the belly line climbs from a deep chest to a tucked flank;
the hind leg zigzags with the hock clearly pointing back; the head is a narrow wedge about as long as half the
neck or more, with ears nearly as long as the head is deep. The model follows this. It is stylised: the neck
is smoother and thinner than a winter coat makes it, and the joints are less knobbly.
