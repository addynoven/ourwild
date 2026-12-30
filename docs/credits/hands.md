# Player's hands and body

## Source

| What | Link | Author | Licence |
|---|---|---|---|
| Base mesh `3dobjs/base.obj`, skeleton `rigs/standard/rig.game_engine.json`, skin weights `rigs/standard/weights.game_engine.json` | https://github.com/makehumancommunity/mpfb2/tree/master/src/mpfb/data | MakeHuman team | CC0 1.0 |

The licence was read on the project's own page, section C "The license for the bundled assets":
https://github.com/makehumancommunity/mpfb2/blob/master/LICENSE.md (checked 2026-12-31). It names the base
mesh, rigs and JSON mesh data as CC0 1.0. MPFB's program code is GPL: none of it is used or copied here, and
no add-on was installed. `tools/models/hands/base.json.gz` is the body part of those three files, cut down by
`prep.py`.

Clothes, boots, nails, the extra bones (`Eye`, `lowerarm_twist_*`, `Grip*`) and every action are our own.

## For the game code

- `PlayerArms.fbx` and `PlayerBody.fbx` have the same armature. Each carries only the curves of what it shows
  (arms: no legs; body: no arms), under the same action names. An importer may show a take as `PlayerRig|Idle`.
- The camera goes at the bone `Eye` (1.65 m when standing). It carries bob and crouch, not the look direction.
- `GripR` / `GripL`: a held rod or handle lies along the bone's own length, out of the fist on the thumb side.
- Loops: `Idle`, `Walk` (1.1 s a stride pair), `Run`, `HoldRod`, `ReelRod`, `HoldLantern`, `Chop`, `HoldMug`,
  `WarmHands`, `ReadMap`. Once: `Crouch` (ends crouched), `PickUp`, `CastRod`, `OpenDoor`.
