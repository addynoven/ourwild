# Adventure: rooms, caves, names

Fixed measures: many workers build on them at the same time, so keep to them exactly. Metres, Unity axes (x right, y up, z forward). The look and the file format are in `adventure-models.md`; its 6 MB budget is lifted, a single file stays under 500 kB (animals and arms under 2 MB).

## 1. The cabin and its rooms
Origin on the ground in the middle of the house, +z to the lake. **Every room model uses this same origin.** Main house: x -4..4, z -3..3, floor y 0.6, loft floor y 2.9, ceiling above the loft y = 4.95 - 0.30*|x| (ridge along z). Deck: x -4.2..5.4, z 3.03..6.8, y 0.56.

| Room | Outer box | Floor y | Roof | Needs | Opening to it |
|---|---|---|---|---|---|
| Kitchen | x -4..1, z -7..-3.03 | 0.6 | flat, top at most 2.85 | | main back wall: x -1.95..-1.0, y 0.6..2.7 |
| Workshop | x 1..5.5, z -7..-3.03 | 0.6 | flat, top at most 2.85 | Kitchen | wall x = 1: z -5.5..-4.55, y 0.6..2.7 |
| Greenhouse | x -8..-4, z -7..-3.03 | 0.6 | glass gable, up to 3.6 | Kitchen | wall x = -4: z -5.5..-4.55, y 0.6..2.7 |
| Reading | x -8..-4.03, z -2.95..1.2 | 0.6 | low slope, top at most 3.4 | | main left wall: z -0.55..0.40, y 0.6..2.7 |
| Bedroom | x -3..3, z -7..-3.03 | 2.9 | carries the main roof on | Kitchen, Workshop | main back gable: x -0.45..0.45, y 2.9..4.75 |
| Pier | x -3..3.2, z 6.8..14 | 0.56 | open air | | front edge of the deck, x -1..1.2 |

- Walls 0.15 to 0.2 thick, inside the outer box. A room builds all its own walls, but none where it leans on the main house. The Kitchen owns the walls x = 1 and x = -4 with their openings; Workshop and Greenhouse are open on that side. The Workshop has its own front wall for x 4.03..5.5.
- Plugs close an opening while the next room is not there and look like the wall from both sides: `CabinPlugBack`, `CabinPlugLeft`, `CabinPlugLoft` (cabin part), `KitchenPlugLeft`, `KitchenPlugRight` (kitchen part).
- Models of a room R: `<R>Shell` (walls, floor, roof, windows, door frame; at most 10,000 triangles, LOD1 1,000) and `<R>1`, `<R>2`, `<R>3`: all that stands in it at that step, each complete, the game shows exactly one (at most 16,000 triangles, LOD1 5,000). Step 1 simple and second-hand, step 2 well made, step 3 rich and finished, the picture people take a photo of. The Pier has no shell: `Pier1..3` are each complete.
- Same hand as the cabin: copy `tools/models/cabin/geo.py` and what you need of `build.py` (export, checks, previews) and use the colours of `shell.py` and `room.py`. For previews with the house around it build `shell.py` as a background. Warm lamps, big windows, dark timber outside, light wood inside.
- `Resources/Models/Plan<R>.json`: the format of `tools/models/cabin/plan.json` (`floors`, `walls`, `furniture`, `lamps`, `sit`), plus `openings`, `plugs` (boxes) and `stations`. Entries that belong to one step carry `"step": 1`, `2` or `3`; entries without it always count. Test it with your own copy of `walk.py`: radius 0.3, step 0.42, eye 1.65.
- `stations`: `{"name","kind","x","y","z","yaw","step"}`, where one stands and which way one looks. Kinds: `cook`, `craft`, `plant`, `read`, `sleep`, `store`, `fish`. Greenhouse beds are `bed_1`.. (2, 4, 6 of them in steps 1, 2, 3), each with `"pots": [[x,y,z], ...]` where plants stand.

## 2. Caves
Three designs: `CaveSmall` (short, one chamber), `CaveWater` (a big hall with a lake), `CaveDeep` (two halls, long way). Origin on the ground at the threshold, +z leads out into the open, the cave runs to -z and **down**: it must fit under any gentle slope, so from 8 m behind the threshold the ceiling stays below y = -1.5. Steepest floor 0.4 m over 0.5 m.
- `<C>Mouth`: a rock mound with ferns and roots, seen from outside, that covers the hole and the ramp from every side. `<C>Inside1`, `<C>Inside2`, ...: tunnels and halls, faces looking inward, split so that far parts need not be drawn. `<C>Water` flat, material `Glass`.
- Single props with the origin on the floor: `CaveMushroomGlow`, `CaveCrystal`, `CaveIron`, `CaveStalagmite`, `CaveStalactite` (origin at the ceiling), `CaveBones`.
- `Resources/Models/Plan<C>.json`: `hole` {x0,x1,z0,z1} (there the ground is cut out), `grid` {x0,z0,step:0.5,nx,nz,floor:[...],ceiling:[...]} row by row in z then x with null where rock is, `water` {y, x0,x1,z0,z1}, `glows` [{x,y,z,r,g,b,radius}], `spots` [{kind,x,y,z,yaw}] with kinds `glow`, `crystal`, `iron`, `find`, `rest`.

## 3. Model names by part
| Part | Models |
|---|---|
| there already | trees, `GrassTallA..C`, `GrassShort`, `Reeds`, `FernA/B`, `BushLeafy`, `BushBerry`, `FlowerTall/Small`, `Ivy`, `Rock*`, `LogLying`, `BranchesFallen`, `RootArch`, `Campfire`, `Tent`, `Crate`, `Lantern`, `Axe`, `FishingRod`, `Mug`, `Basket`, `Cabin*`, `Deer`, `Stag`, `PlayerArms`, `PlayerBody` |
| animals | `Fox`, `Rabbit`, `Bear`, `Duck`, `Owl`, `Songbird`, `FishPerch`, `FishPike`, `FishTrout`, `FishChar`, `FishMinnow`, `FishEel` |
| ruins | `RuinChapel`, `RuinHouse`, `RuinWall`, `RuinArch`, `RadioTower`, `CampOld`, `Rowboat`, `Signpost`, `Well`, `BridgeSmall`, `StoneCircle`, each walkable one with `Plan<Name>.json` like a room and `spots` [{kind:"find"|"sit"|"light",x,y,z,yaw}] |
| plants | `HerbMint`, `HerbYarrow`, `FlowerBlue`, `FlowerWhite`, `BushBlueberry`, `MushroomBolete`, `MushroomFly`, `MushroomChanterelle`, `MushroomMorel`, `MushroomInk`, `MossPatch`, `ClayBank`, `FeatherLying`, `CropCarrot1..3`, `CropPotato1..3`, `CropTomato1..3`, `CropHerb1..3` (three stages of growth), `BoulderA..C` (3 to 6 m), `CliffBlockA/B`, `RockPile` |
| items | `Item<Name>` for the table below, `MapSheet`, `Compass`, `Sketchbook`, `Pick`, `Blueprint`, and all icons |

Actions of animals (30 frames a second, on the spot): four-legged as `Deer` has them; `Bear` also `StandUp`, `Growl`, `Eat`, `Sleep`; `Fox` also `Sit`, `Beg`, `Curl`, `Play`; birds `Idle`, `Hop` or `Swim`, `TakeOff`, `Fly`, `Land`; fish `Swim`, `Fight`, `Held`.

## 4. Items
The id is what code and saved games use and never changes. The model is `Item` + the id in CamelCase (`mush_bolete` -> `ItemMushBolete`), the icon `Icon` + the same (128 x 128 PNG, see-through, in `Resources/Models/`).

| Kind | Ids |
|---|---|
| found | `stick` `wood` `stone` `resin` `reed` `moss` `feather` `clay` `iron` `crystal` |
| plants | `berry_red` `berry_blue` `herb_mint` `herb_yarrow` `flower_blue` `flower_white` |
| mushrooms | `mush_bolete` `mush_fly` (not to eat, gives dye) `mush_chanterelle` `mush_morel` `mush_ink` `mush_glow` (caves) |
| fish | `fish_minnow` `fish_perch` `fish_trout` `fish_pike` `fish_char` (deep, cold) `fish_eel` (night); their models are the `Fish...` ones |
| seeds, crops | `seed_carrot` `seed_potato` `seed_tomato` `seed_herb`, `carrot` `potato` `tomato` |
| food | `grilled_fish` `berry_jam` `mushroom_soup` `fish_stew` `herb_tea` `baked_potato` `berry_pie` `salad` |
| made | `plank` `rope` `nail` `glass` `lamp_oil` `cloth` |
| tools | `axe` `rod` `lantern` `basket` `mug` `pick` `map` `compass` (models without `Item`: `Axe`, `FishingRod`, `Lantern`, `Basket`, `Mug`, `Pick`, `MapSheet`, `Compass`) |
| finds | `blueprint` `letter` `photo` `old_key` `radio_part` `carving` |

Upgrade cards of the cabin: `kitchen_1..3`, `workshop_1..3`, `greenhouse_1..3`, `reading_1..3`, `bedroom_1..3`, `pier_1..3`.
