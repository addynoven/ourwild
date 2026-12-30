# Workshop

The room behind the house, east of the Kitchen (`docs/adventure-parts.md`, chapter 1).

    python3 -B tools/models/workshop/workshop.py   # writes and walks PlanWorkshop.json (no Blender)
    tools/models/mac.sh workshop                   # FBX files and previews

| Model | What stands in it |
| --- | --- |
| `WorkshopShell` | walls, floor, flat roof, two windows, plinth, lamp outside |
| `Workshop1` | rough bench, chopping block, tools in a box, boards, a crate, a bare bulb |
| `Workshop2` | solid bench with a vice, tools on the wall, shelves with planks and rope, chopping block, lamp |
| `Workshop3` | all of 2, with drawers, a forge with hood and coals, anvil, side bench, a half built boat, more lamps |

All use the cabin's origin. The side towards the Kitchen (x = 1) is open; the Kitchen builds that wall.
The stations are the same in every step: `craft` at the bench, `store` by the shelves (the tool box in step 1).

`geo.py` is a copy of the cabin's, `house.py` a copy of its `shell.py` (board walls and frames, and the
house behind the previews).
