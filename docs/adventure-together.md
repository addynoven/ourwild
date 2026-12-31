# Adventure: playing together

Up to four people in one adventure: what the games say to each other. Who leads, the server (`server/valley/`), its frames and the saving are in [adventure-valley.md](adventure-valley.md). "Host" below is whoever leads just now. What stands here is fixed; whoever needs it changed asks first.

## 1. Who decides
- **The game that leads is the true one** ("host"). The others ("guests") have a copy that follows.
- **Nothing is taken from a player because of the net.** When two take the last log at the same moment, both have one. When two build the same card, one of them gets everything back.
- Alone, nothing changes: without a valley no part of this runs, and the save is the same as before.

## 2. The server
See [adventure-valley.md](adventure-valley.md), section 2.

## 3. Between the games
The payload begins with one byte, the kind. Numbers are little-endian, text is a `BinaryWriter` string.

| kind | from | what |
|---|---|---|
| 1 `Here` | all, 10 a second, once a second when standing | position (3 floats), yaw, pitch (2 half-size shorts, degrees × 100), held item, deed now being done, flags: lantern, sitting, asleep, in the boat, inside |
| 2 `Welcome` | host to one | version of the shared things, how many bytes follow, the copy (turn, version) the lead began from, the guest's own bag |
| 3 `Piece` | host to one | a part of the packed world file, in order, up to 60 KB |
| 4 `Ready` | guest to host | the world is loaded; from here on changes are sent |
| 5 `Wish` | guest to host | a number of its own, then changes to shared things (below) |
| 6 `Now` | host to all | version + 1, whose wish and its number, the changes as they were taken, and what is given back to the one who wished |
| 7 `Clock` | host, every 2 s | day, hour, how many are asleep, how many are here |
| 8 `Told` | all through the host | a `Happening` others should hear |
| 9 `BagIs` | guest to host, after a change, at most once a second | the guest's whole bag, so that the host's save has it |
| 10 `Hello` | guest to host, when in | whether it has the world, whether it missed nothing, and which copy (turn, version) |
| 11 `Lost` | guest to host, back after a lost line | a `Now` above the copy the lead began from; the host takes each once, by the wish number in it |
| 12 `Am` | to all when in and on a change, and to who comes | one byte: which of the four people the sender is (0 to 3) |
| 32 `Things` | guest asks, host tells | land, fires, beds (section 3.1) |
| 33 `Animals` | host to all, 4 a second | the animals near any player (3.2) |
| 34 `AnimalWish` | guest to host | noise, food left, fox stroked, crouching |
| 35 `Line` | guest to host, host to the others | a float, or a catch |
| 39 `Deed` | guest to host, host to the others, 10 a second while one does something | what one holds or gestures (`Together/Deeds`): boat, rope, log, wave, point |

An unknown kind is skipped, never an error.

### Shared things are compared, not reported
About thirty places in the game change `Play.State`. None of them learns about the net. Four times a second the part `Together` compares the state with the last one agreed and sends the difference:

| in `AdventureState` | how it is sent | how the host takes it |
|---|---|---|
| `Store` | item and plus or minus | added; never below zero |
| `Built`, `Known` | what is new | joined; a card already built: what was paid comes back |
| `Found` | id, plus | added |
| `Numbers` | counters as plus or minus, all others as the new value | added, or the last one wins |
| `Day`, `Played` | not sent by guests | the host's |

A guest shows "agreed + own wishes not yet answered", so nothing jumps back and forth.

### Players, bags, costs
- `State.Players` are those who are here now, oneself first (`Me` stays `Players[0]`). So costs follow how many are playing.
- The host keeps the bags of all who were ever here, by key, in the block `part.together`. Who comes back finds their bag.
- A guest does not save the world as an adventure of its own.

### Sleeping
The night passes when all who are here are asleep. Until then those in bed see "Waiting for Ben". Someone away does not count.

### Being told
`Told` carries only `built`, `lit`, `stoked`, `found`, `met`, `caught`, `harvested`, `goal`. What came over the net is never sent on again and never holds the walker still.

### 3.1 The things of the parts
A part gives an `IShares` (`Together/Shared.cs`): `Look` (everything shared, as number and text), `Set` (a guest takes the host's word), `Take` (the host takes a guest's change). `SharedThings` compares four times a second. Alone none of it exists.

Message: how (ask, tell, or a piece of "everything"), whole, who asks, number of the asking, count, then per thing: part, list, number, name, (for an ask: how it was), how it is now.

- The host tells how a thing **is**, never a difference, so hearing it twice is harmless. A guest asks with before and after.
- Whoever becomes ready, also again after a cut line, gets everything at once (in pieces of about 48 KB), then repeats the askings that were not answered. An asking is taken once.

| part | things | how the host takes a guest's change |
|---|---|---|
| gathering | picked: key → day, times used | the larger count: two at once, gone once |
| | lying: id → item, count, place | new ones are added, a smaller count wins, a gone one stays gone |
| craft | fire → half hours of wood (and the exact hours) | more wood than before: fed once. Burning is each game's own |
| | bed → seed, watered day, grown | sown if empty, watered, harvested once. Only the host's beds grow by night |

Things being made at a station (the pot, the workbench) are not shared.

### 3.2 Animals
Only the host's `Wilds` thinks; its animals mind the nearest player. Per animal 15 bytes: id, kind, mood, pose, how far down, place (2.5 cm), yaw, speed. Then the food left for them and what was just heard or seen (with whose walker it was about: a growl or the walk home reaches only that one). Guests glide between. The fox's friendship is in `State.Numbers` and shared already. With four players and 200 animals a guest gets under 20 KB a second.

## 4. How a friend looks
A whole person, one of four (docs/credits/people.md), with a warm lantern light, the tool in the hand and the name
above:

| number | who | at a glance |
|---|---|---|
| 0 | the hiker (man) | red jacket, ginger hair, backpack |
| 1 | the fisherman (man) | yellow rain jacket, grey cap, white beard |
| 2 | the jungle explorer (woman) | hat, red braid, field shirt |
| 3 | the pilot (woman) | blond bob, teal jacket with a fur collar |

- **Who one is.** Each picks a person (docs/adventure-valley.md) and the server sends it along as `Friend.Person`;
  `FriendsView.PersonOf` is the one place that reads it. A friend from an older game without one: the seat.
- **Two of the same person** in one valley: the later one has the seat's colour on the jacket or shirt (blue, green,
  plum, orange), so all see the same.
- A person's model is loaded only when somebody is that person.
- Each stands at their own height, with a soft shade on the ground under them.
- A body whose head or chest is within 0.6 m of the eye is not drawn (two on one spot), nor its tool and lantern.
- **Movements** (made by `tools/models/people/build.py`, Humanoid in Unity): stand, walk, run, sit (also in the
  boat), chop (also mining; the blow falls when the doer's does), pick up (also stoking, watering, petting), warm
  hands, fish, eat, drink (sitting: the right arm alone), knock, sleep. Doors and the map have no movement of their
  own yet: hands held out.
- Asleep, a friend's position and yaw in `Here` are the bed's: where the head rests and which way the feet point.
  They lie on their back there.
- The gait follows the real speed, the feet stand on the slope, the head follows where the friend looks.
- Past 18 m the coarse body (2,000 triangles, not about 9,000).
- A model that cannot be loaded: the lantern, the tool beside it and the name, as before.
- Code: `FriendsView`, `FriendsPerson` (the body), `FriendsPersonSums` (tested), `Editor/PeopleImport`.

### A person of your own (only in builds you make yourself)

A person of your own takes the hiker's place (number 0). It is never put into the repository.

1. Get a model of a person with a skeleton (FBX) that you may use.
2. In Unity, in the Project window, make the folder `Assets/Wildbrush/OwnPeople/Resources`.
3. Drag the FBX into that folder. Click it, and in the Inspector open **Rig**, set **Animation Type** to
   **Humanoid**, press **Apply**. A tick beside **Configure** means Unity understood the skeleton.
4. Drag the model from the Project window into the Hierarchy, then drag it from the Hierarchy back into the folder.
   Choose **Original Prefab**. Delete it from the Hierarchy.
5. Name the prefab `OwnPerson`, exactly so.
6. Build as usual. To go back, delete the prefab.

## 5. The wire
```csharp
public interface IWire : IDisposable
{
    WireState State { get; }             // Closed, Opening, Open, Lost
    void Open(string address);
    void Send(string text);
    void Send(ArraySegment<byte> bytes);
    bool Take(out string text, out byte[] bytes);   // one message, false when none; main thread
}
```
`SocketWire` (PC and phone, `ClientWebSocket`), `TableWire` (in memory, for tests: a small server with the same rules), later one for the browser. A lost connection is tried again after 1, 2, 4, 8, then every 10 seconds, with the same key.
