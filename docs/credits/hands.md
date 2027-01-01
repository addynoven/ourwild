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
- `GripR` / `GripL`: the middle of a held handle; the bone's own length lies along it, out of the fist on the
  thumb side. The bone moves with each grip, so attach the thing to it with its handle at the origin.
  Finger poses are fitted to these sizes (diameter): rod 3 cm, axe and pick 3.5 cm, oar 3.6 cm, lantern ring
  0.8 cm, mug handle 1.4 cm, rolled map 4 cm, watering can handle 2.2 cm.
- Empty hands (`Idle`, `Walk`) rest below the picture.
- Loops: `Idle`, `Walk` (1.1 s a stride pair), `Run`, `HoldRod`, `ReelRod`, `HoldLantern`, `Chop`, `Mine`,
  `HoldMug`, `WarmHands`, `ReadMap`, `HoldMap` (the same as `ReadMap`; a 40 x 30 cm sheet between the grips),
  `Row`, `Eat`, `Pet`. Once: `Crouch` (ends crouched), `PickUp`, `CastRod`, `OpenDoor`, `Water`, `Knock`.
