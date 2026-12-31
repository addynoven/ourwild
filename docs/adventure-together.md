# Adventure: playing together

Up to four people in one adventure. Two programs that are written apart from each other meet here: the play server (`server/play/`) and the game (`Features/Adventure/Play/Together/`). What stands here is fixed; whoever needs it changed asks first.

## 1. Who decides
- **The game of whoever starts is the true one** ("host"). It keeps the save. The others ("guests") have a copy that follows.
- **The server only passes messages on.** It knows rooms, places at the table and who is there. It never looks into what the games send each other and keeps nothing on disk.
- **Nothing is taken from a player because of the net.** When two take the last log at the same moment, both have one. When two build the same card, one of them gets everything back.
- Alone, nothing changes: without a room no part of this runs, and the save is the same as before.

## 2. The server
A WebSocket at `/play`, plus `GET /health` (`{"ok":true,"rooms":n,"players":n}`). Port from `PORT`, 8787 without it; it listens on `HOST`, `127.0.0.1` without it.

**Text frames are JSON between one game and the server:**

| from the game | |
|---|---|
| `{"do":"start","v":1,"name":"Ana","key":"…"}` | open a room, be its host |
| `{"do":"join","v":1,"code":"KFMRT","name":"Ben","key":"…"}` | into a room, also again after a lost connection |
| `{"do":"leave"}` | leave for good: the place is free at once |
| `{"do":"close"}` | host only: the room ends |
| `{"do":"ping","t":123}` | answered at once |

| from the server | |
|---|---|
| `{"is":"in","code":"KFMRT","slot":0,"host":0,"players":[{"slot":0,"name":"Ana","here":true}]}` | you are in |
| `{"is":"came","slot":1,"name":"Ben","again":false}` | someone came (`again`: back after a lost connection) |
| `{"is":"away","slot":1}` | connection lost, the place is kept 10 minutes |
| `{"is":"left","slot":1}` | gone for good |
| `{"is":"closed","why":"host left"}` | the room is over |
| `{"is":"no","why":"code"}` | refused: `code` (no such room), `full`, `version`, `name`, `busy`, `rate`, `size`, `bad` |
| `{"is":"pong","t":123}` | |

- **Code:** five letters out of `ABCDEFGHJKMNPQRSTUVWXYZ`, small letters accepted. From a real random source.
- **Key:** 32 hex signs the game makes once and keeps. It says who comes back. The server never sends a key to anyone and never writes one to a log.
- **Slots** 0 to 3, 0 is the host. The same key gets the same slot back, and an older connection with that key is closed.
- **Host away:** the room waits 3 minutes, then `closed`.
- **Names:** 1 to 16 signs, no control signs, trimmed.

**Binary frames go from game to game.** Sent: one byte for whom (`255` all others, else a slot), then the payload. Received: one byte from whom, then the payload. Order between two players is kept. At most 64 KB in a frame. A sender above 256 KB a second for more than 10 seconds gets `rate` and is closed, only the host may send 2 MB a second (a guest who comes needs the whole world). A guest may send only to the host, except kind 1 (`Here`), which goes to all.

## 3. Between the games
The payload begins with one byte, the kind. Numbers are little-endian, text is a `BinaryWriter` string.

| kind | from | what |
|---|---|---|
| 1 `Here` | all, 10 a second, once a second when standing | position (3 floats), yaw, pitch (2 half-size shorts, degrees × 100), held item, deed now being done, flags: lantern, sitting, asleep, in the boat, inside |
| 2 `Welcome` | host to one | version of the shared things, how many bytes follow, the guest's own bag |
| 3 `Piece` | host to one | a part of the packed world file, in order, up to 60 KB |
| 4 `Ready` | guest to host | the world is loaded; from here on changes are sent |
| 5 `Wish` | guest to host | a number of its own, then changes to shared things (below) |
| 6 `Now` | host to all | version + 1, whose wish and its number, the changes as they were taken, and what is given back to the one who wished |
| 7 `Clock` | host, every 2 s | day, hour, how many are asleep, how many are here |
| 8 `Told` | all through the host | a `Happening` others should hear |
| 9 `BagIs` | guest to host, after a change, at most once a second | the guest's whole bag, so that the host's save has it |
| 10 `Hello` | guest to host, when in | its key (text) and whether it has the world already |
| 32 `Things` | guest asks, host tells | land, fires, beds (section 3.1) |
| 33 `Animals` | host to all, 4 a second | the animals near any player (3.2) |
| 34 `AnimalWish` | guest to host | noise, food left, fox stroked, crouching |
| 35 `Line` | guest to host, host to the others | a float, or a catch |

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
A warm lantern light that walks along, with the name above it and the tool it holds. No face, no body.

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
