# Cabin

A warm, modern holiday cabin for one to four players.

    python3 -B tools/models/cabin/walk.py   # writes plan.json and walks it (no Blender)
    tools/models/mac.sh cabin               # FBX files, mesh checks, previews (Blender on the Mac)

Run `walk.py` after every change and commit `plan.json` with it.

## Models

| Model | What | Origin |
| --- | --- | --- |
| `CabinShell` | walls, roof, floor, loft floor, windows, chimney, foundation | cabin |
| `CabinRoom` | stairs, stove, sofa, table, desk, two chairs, kitchen, alcoves, lamps, pictures | cabin |
| `CabinDeck` | deck over the water, steps, railing, bench, lantern | cabin |
| `CabinDoor` | the door leaf | its hinge |
| `CabinBed`, `CabinNookReading`, `CabinNookPlants`, `CabinNookStore` | what stands in a sleeping place | floor, middle of the place |
| `CabinStool` | stool | floor, middle |

The three "cabin" models share one origin (on the ground, middle of the house): put them at the same spot.
+z is the lake. Materials are `Solid`, `Glow` and `Glass`; there is no texture file.

## Sleeping places

Four places: two on the loft, two downstairs in alcoves with curtains. `plan.json` → `places` gives each
one's position, turn (degrees about y), box, where one lies down and its lamp. All four place models have
the same outer size (2.0 x 1.0 x 0.9 m), so any of them fits any place: put `CabinBed` where someone
sleeps and one of the three others where nobody does. A model's length is along its x (head at -x) and
its open side is +z. The head end of a turned place therefore differs from place to place.

## Growing the cabin

- **Back wall:** x from -3 to 0, z = -3, up to 2.1 m over the floor. No window, no post. Only two pictures
  and a plant stand against it.
- **Left wall:** z from -2.5 to 0.5, x = -4. No window or post in the wall itself, but the left alcove
  (and part of the firewood) stands in front of it. Joining a room here means moving that alcove into the
  new room.

In `shell.py` both walls are built from boards, so a doorway is one more entry in the wall's list of openings.
`plan.json` → `growBays` repeats the two places.

## Walking rules in plan.json

Ground is y = 0. `floors` are flat rectangles one can stand on, `walls` and `furniture` are boxes.
A floor or box that is more than `maxStep` above the feet and lower than the eye blocks. The door is not in
the boxes: use `door.closedBox` while it is shut. Under the low sides of the loft roof, `loft_low_left` and
`loft_low_right` keep walkers' heads out of the ceiling.

Two walkers can pass each other downstairs and on the loft, but not on the stairs (0.8 m wide) or in the
doorway (0.95 m).
