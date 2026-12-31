# Adventure: the code all parts plug into

Read this and `adventure-parts.md` (rooms, caves, model names, item ids) before writing a part. Many people write parts at the same time: **stay in your own folder**, and reach others only through what is written here.

## 1. Where things are
| Folder | What | May use |
|---|---|---|
| `Features/World` | the land and its file. `Spots.cs`: named places of a map. `WorldData.Blocks`: what a game keeps in the save | no Unity scene |
| `Features/Adventure` | the rules without a picture: `Items`, `Bag`, `Recipe`, `UpgradeCard`, `Book`, `AdventureState`, `AdventureMaker` | World only, no UnityEngine |
| `Features/Adventure/Play/<Part>/` | one part of the game on foot | everything |
| `Features/Studio/StudioScreen.Adventure.cs` | how the screen runs an adventure (walking, boat, sleep, weather, map, photos stay its job) | do not edit |

## 2. A part
```csharp
public sealed class Fishing : Part
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Join() => Parts.Add("fishing", 50, () => new Fishing());
    public override void Begin() { }                      // once; everything in the scene under Play.Root
    public override void Tick(float step) { }             // every frame on foot; not under a page, not asleep
    public override bool Offers(out Offer offer) { ... }  // what E would do here: At, Words ("cast"), Do, Far = Play.Aim(at)
    public override void Heard(in Happening what) { }     // anything any part told
    public override void Draw() { }                       // OnGUI, only through Studio/Ui
    public override void Write(BinaryWriter to) { }       // only what is not in Play.State; block "part.fishing"
    public override void Read(BinaryReader from) { }      // begin with a version byte
    public override void End() { }                        // free what is not under Play.Root
}
```
A part that throws is written to the log and left out; the others go on. So never hide an error, and test without the others: every `Play.Get<...>()` can be null.

What is `internal` in Studio, Land, Scenery, Explore, Wildlife, Sound and World is open to parts (`OpenToParts.cs`), so `Ui`, `RippleField` and the like can be used as they are.

`Play` (AdventurePlay) gives: `State`, `Me` (the player: `Bag`, `Held`), `World`, `Land` (WorldView), `Walker` (Explorer: `Position`, `Eye`, `Yaw`, `Add(Building)`, `Rooted` = stands still, `SitAt`), `Camera`, `Kit`, `Root`, `Props` (still models drawn in one go: `Play.Props.Add(Models.Get("Crate"), at, yaw, scale, reach)`; to take single ones away use an `Instances` of your own), `Hour`, `Night`, `Random`, `Keys`, `Mouse`, `Aim(at, within)`, `Say(words)`, `Gain(item, count, at)`, `Open(page, about)`, `Tell(...)`, `Get<T>()`.

`IHands.Do(deed, at, touch, done, with)`: `touch` runs at every stroke, so three times for `chop`, `mine` and `knock`; `done` runs once in every case, also when it was broken off. False while the hands are busy: then nothing runs. `with` is the item seen in the hand meanwhile, for `eat` and `drink`.

| deed | seconds | touch at | |
|---|---|---|---|
| `pickup` | 1.4 | 0.6 | anything small; also for an unknown word |
| `chop`, `mine` | 3.6 | each stroke | takes axe or pick and keeps it; one stands still; two strokes when `strong` |
| `castrod`, `reelrod` | 1.4, 0.8 | 0.75, 0.4 | with the rod; reeling again at once goes on without a seam |
| `warmhands`, `readmap` | 4 | 0.5, 0.3 | walking away or a tool's digit ends them |
| `opendoor`, `knock` | 1.4, 1.5 | 0.6; three times | nobody knocks yet |
| `drink`, `eat` | 2.5, 2.2 | at the mouth | `with: "berry_pie"` shows that meal; without it a mug, or an empty hand |
| `pet` | 2 | 0.5 | something low and warm; one stands still |
| `water` | 2.5 | 0.9 | out of the mug |

The rod in the hand bends by itself after `ILine` (Fishing), and `IHands.Tip` is its bent tip.

**What a part must ask others for** is in `Between.cs`: `IHands` (10, Hands), `ICabin` (20, Cabin), `ICaves` (25, Caves), `IPlants` (30, Gathering), `IAnimals` (40, Animals). The weather (15, `Weather/`) is `IRain` (in `Sounds.cs`): `Play.Get<IRain>()?.Rain`, 0 to 1; shaders read the global `_Rain`. When it rains is `WeatherPlan.At(seed, day, hour)`, from the seed and the day alone; a rainy day writes `State.Numbers["rain"]`. Look at it with `-weather rain`, `after`, `mist` or `wind`.

**Words of `Tell(what, which, amount, at)`.** Only these; whoever does it tells it, once:

| what | which | told by |
|---|---|---|
| `began` | code of the map | host |
| `gained` | item id | `Play.Gain` (never tell it yourself) |
| `caught` | fish id, amount = kg | Fishing |
| `crafted` `cooked` | recipe id | Craft |
| `planted` `harvested` | seed id, crop id | Craft |
| `built` | card id | Cabin, after State.Build |
| `found` | place type (`Cave`, `Ruin` ...) or find id, the first time | Places, Caves, Journal |
| `entered` `left` | `cabin`, `cave` | Cabin, Caves |
| `morning` | amount = day; at 6:00, also for whoever sat up | host |
| `slept` | amount = day; a night in a bed is over | host |
| `met` | animal, the first time that day | Animals |
| `fed` | animal | Animals |
| `tool` | tool id now in the hand | Hands |
| `noise` | `chop`, `mine`; amount = how loud 0 to 1 | Hands |
| `opened` | page | host |
| `goal` | goal id now done | host |
| `lit` | `campfire`, `stove` | Craft, Cabin |
| `make` `eat` | recipe id, meal id: please do it | Screens (Craft answers) |
| `refused` | why `make` cannot be done now, in words; nothing was paid | Craft (Screens says it) |

**Pages.** `Pages.Add("bag", Key.I, (play, about) => new BagPage(play))`, an `IStudioPage` drawn with `Ui`. `about` of `craft` is a `Station`. Taken on foot: W A S D, arrows, Space, Shift, C, Ctrl, F, E, H, J, K, M, O, P, Q, R, Esc. Digits 1 to 5 are the tools in the hand (Hands).

| Page | Key | Part |
|---|---|---|
| `bag` | I | Screens |
| `craft` | none | Screens |
| `store` | none | Screens |
| `build` | U | Screens |
| `book` | L | Journal |
| `letter` | none | Journal |

## 3. State and rules
- `State` is what is saved: `Day`, `Played`, `Players`, `Store` (at the cabin), `Built` (cards), `Known` (blueprints, learned things), `Found` (sketchbook), `Numbers` (anything small: `State.Numbers["fox"]`).
- Pay with `State.Pay(Me, needs, shared: true)`; costs are already shared out for 1 to 4 players. A card is built with `State.Build(Me, card)`, then `Tell("built", card.Id)`.
- **Taken from the land or the water:** `Play.Gather(item, count, at)`: better tools, basket and bait bring more by themselves. Everything else (made, bought, found once): `Play.Gain`.
- **Making:** list `Book.Recipes` with `State.CanMake(Me, recipe, station)`, pay with `State.Pay(Me, recipe.Needs, false)`, when done `Play.Gain(recipe.Gives, recipe.Count)` (`Gives` may be null: it only teaches) and always `State.Made(recipe)`.
- **Meals:** `State.Eat(Me, meal, Play.Hour)` gives a `Kindness` with the words to say. Ask with `Play.Kind("walk"|"eyes"|"bite"|"hands"|"strong"|"night"|"quiet")`: 0, or a share like .1.
- **Plans:** who finds one at a place takes `Blueprints.Next(State, place.Type)`, adds its `Id` to `State.Known` and opens page `letter` with that id. Null when all are known.
- **Goals:** the host hears and tells `goal`. `Goals.Now(State)` is the quiet line of now, `Goals.Open(State)` all that could be done.
- **Radio tower:** `State.MendTower(Me)` takes 3 `radio_part`, then `Known` has "tower".
- What a card opens, in words: `Book.Opened(id)`. Ids that a part has to bring to life: `rested`, `sleep_any` (Cabin), `grow_warm` (Craft), `map_wide` (Journal), `radio` (Sounds), `telescope` (Cabin), `bait_minnow`, `bait_feather`, `bait_glow` (Fishing).
- Unknown ids never throw: `Items.Of(id)`.
- No hunger, no dying, no timer that punishes. A bear sends you home to bed, nothing is lost.
- A day is 40 minutes: 28 light, 12 dark (6 to 20 o'clock).

## 4. The map
`World.Spots` lists its places (`MapPlace`: `Type`, `X`, `Z`, `Yaw`, `Radius`, `Look`); y is `World.Height(x, z)`. Always one `Cabin` and one `Start`. `Look`: for `Cave` 0 small, 1 water, 2 deep; for `Ruin` 0 chapel, 1 house, 2 wall, 3 arch, 4 stone circle, 5 well. Yaw: the way the front looks, 0 is +z. The world is 1536 m wide, the middle is 0, 0. `Spots.First/Nearest/Free/Of` help. One version of the game makes the same map from the same code on every machine: random numbers of the map come from the seed, never from `UnityEngine.Random`. After an update a code typed anew may give another land; saved adventures and shared valleys hold the land itself and stay as they are.

## 5. Models, plans, buildings
- `Models.Get("Fox")` never throws, but it is **null while the file is missing** (one line in the log): check for it and leave that thing out. `Models.Spawn(null, parent)` gives an empty object. So write against the names of `adventure-parts.md` now. `Models.Spawn(model, parent)` for things that move; actions are in `model.Actions`, driven by an `Animation` or `PlayableGraph` as `App/ProofSpot.cs` does it.
- `Plan.Load("PlanKitchen")` reads a plan; `PlanBuilding` makes one or more plans walkable at any place and turn: `Set(room, plan, step)`, `Gone.Add("plug or door")`, `Each(p => p.Stations)`. Add it with `Play.Walker.Add(building)`.
- Materials, light and fog come from the shaders by themselves. Real lights are few: say each frame `Play.Lamps.Shine(at, colour, reach, strength, fire)`; the nearest four become real lights and the nearest eight light our own shaders. `fire: true` reaches at least 8 m and glows in the fog. Their strength is scaled by `look.json` (`lamps.fire`, `lamps.lamp`), which the game reads beside itself while it runs; `-writelook` writes the built-in one. A lamp reaches at least 6 m and is 2 to 3 times as strong from dusk on: pass `strength` 1 for a normal lamp.
- **Rooms.** Whoever owns a building with a roof says each frame `Play.Lamps.Room(building, plan, warmth)` (one box over the plan's roofed floors) or `Play.Lamps.Room(centre, size, yaw, warmth)` with the inner box, to the faces of walls, floor and ceiling. `warmth` is 0 with lamps and stove off, 1 with them on; it glides by itself. Everything in the box then gets the daylight of its windows and the warm fill of its lamps, loses the forest's dark front and fog, and its glass glows from outside. The nearest four rooms count; without the call a room stays as dark as the forest.

## 6. Speed
The frame is 16 ms on a middling laptop, 1.5 ms of it for all parts together. No work per frame for what is further than 120 m; no `Find`, no `new` in Tick; still things through `Instances`; ask for the nearest thing five times a second, not sixty.

## 7. Check
`tools/check.sh --no-tests` compiles everything (about 13 s, two at a time on this machine). `tools/check.sh --only MyTests` runs one test class or method by its bare name (`FishingTests`, no namespace); a wrong name fails. Tests outside Unity cannot call the engine (`Quaternion`, `GameObject`): keep the rules in plain classes and test those. Start the game straight into an adventure: `-adventure 77`, `-players 2`, `-time 21`, `-without caves,animals`, `-continue file`.
