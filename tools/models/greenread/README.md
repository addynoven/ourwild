# Greenhouse and reading room

    python3 -B tools/models/greenread/walk.py   # writes PlanGreenhouse.json, PlanReading.json and walks all steps (no Blender)
    tools/models/mac.sh greenread               # FBX files, checks, previews (Blender on the Mac)

`GREENREAD_ONLY="15m read-inside"` in the Blender run picks which previews are rendered.

| File | What it holds |
|---|---|
| `green.py` | `GreenhouseShell`, `Greenhouse1..3`, its plan |
| `reading.py` | `ReadingShell`, `Reading1..3`, its plan |
| `kit.py` | colours and small props of both |
| `geo.py`, `cabin_bg.py` | copies of the cabin's `geo.py` and `shell.py`; the house is only a background in previews |

## For the game code

- Both rooms use the cabin's origin. Plan entries with `step` count only at that step.
- Greenhouse: stations `bed_1`.. (2, 4, 6) carry `pots`, eight places on the soil of each bed. The beds are empty.
- The greenhouse is open towards x = -4: the kitchen's wall and opening close it. The plan carries that wall so the room walks on its own.
- Reading: the side at x = -4.03 is the main house itself, so from inside one sees the house's outside boards there.
- The window hood and flower box of the reading room stick out to x = -8.36, past the room's outer box.
