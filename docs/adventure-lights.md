# The five lights

Fog has closed the valley because five lamps went out. Ida, who wrote the letters, is on the far side and speaks by
radio. Danger without dying, no quest arrows, short sentences. Whoever never answers the radio plays as before.

Code: `Features/Adventure/Play/Story/Lights/`. One class for each chapter, the list in `Chapters.cs`.

## How every chapter goes

The radio on the cabin table crackles (words on screen, the sound made in code). One answers. She names the way by
compass and by what stands there; the fog is thick while one goes wrong and thinner while one gets nearer. At the
lamp there are a few small things to do. It burns, and the fog of its part stays thinner for ever.

The first call comes after three minutes of a new adventure (an older save: the next morning). Each later chapter
calls the day after the one before it.

## The chapters

| | Lamp | What to do | With a friend | Fog |
|---|---|---|---|---|
| 1 | Lighthouse (or an old lamp) | carry oil up, clean the lens, light it | nothing special | whole valley |
| 2 | Ferry Light on a post in the water | wind the chain at the landing, light it from the boat | one winds, one waits in the boat | around the post |
| 3 | Deep in the nearest cave within 900 m (or a ruin) | rope at the mouth, wipe two mirrors, light it holding the lantern | hold the rope; a mirror each | around the mouth |
| 4 | Bell tower of the sunken village | come at low water, light it from the boat | one rings the bell | around the tower |
| 5 | All four, then the cabin | a night of storm: trim the lamp she names; then light your own | split the walking | all of it |

Low water: 5:00 to 10:00; on a coast or islands also 17:00 to 19:30. In the long night the village stands clear all
night, and the clock waits at 4:30 till all four are tended. Sleeping through it loses nothing.

## What is kept

Flags in `AdventureState.Known`, `lights_<chapter>_<what>`. They only ever grow and are shared by friends as they
are. In `Numbers`: `story.lights.from`, `story.lights.<n>.from` (the first day she may call) and
`story.lights.5.day` (the day Ida stands at the door).

## Adding to it

A new chapter derives from `WayChapter`: where the lamp is (`Find`, by the plan of the map, never fixed
coordinates, the same for every friend), her words, the deeds there (`Deeds`), the fog it lifts (`Lift`) and what
burns afterwards (`Burn`). An offer that must work from a boat sets `Offer.Afloat`; all others are not offered
while one rows. Words name no keys.
