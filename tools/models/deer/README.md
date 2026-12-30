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

## A new four-legged animal (fox, rabbit, bear)
The `animal_*.py` files know nothing about deer:

| File | Gives |
|---|---|
| `animal_shape.py` | `loft` (a tube through elliptical sections), `surface` (tubes into one closed mesh), `decimate`, `close`, `paint`, `Labels` (which tube a point belongs to) |
| `animal_rig.py` | `skeleton(spec)`, `armature`, `skin` (distance weights inside allowed bones, smoothed) |
| `animal_motion.py` | `Pose`, `reach` (leg inverse kinematics), `stand`, `gait`, `write` (action) |
| `animal_view.py` | foggy evening pictures, silhouette, 8-frame sheets |

Copy the four files and `build.py` into your part's folder and write your own species file in place of `deer.py` (change its name in `build.py`):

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
