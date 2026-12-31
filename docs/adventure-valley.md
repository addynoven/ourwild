# The shared valley

Up to four people own one valley together. Anyone of them can play in it alone, leave, and another goes on hours later. No computer has to stay on: the valley is kept on Cloudflare. What the games say to each other is in [adventure-together.md](adventure-together.md); where the two differ, this one counts. What stands here is fixed; whoever needs it changed asks first.

## 1. The rules
- **One running game for each valley.** Who opens a valley somebody is playing in joins that game.
- **One game leads.** Its state is the true one. Any of the four can lead; the leader is no longer slot 0.
- **The lead moves by itself.** Nobody reloads, nobody sees a waiting page, nobody is moved or loses a thing in the bag. Everybody's walking, looking and doing goes on during the change.
- **The valley is always saved**, also when all leave at once.
- **A slot is a person.** The first four who come in are the members, slots 0 to 3, for good. Bags are kept by slot, never by key.
- Playing alone in one's own adventure stays as it is: no net, no part of this runs.

## 2. The server: `server/valley/`
A Cloudflare Worker with one SQLite Durable Object for each valley, WebSocket hibernation. Free plan only. It passes messages on, says who leads, keeps the saves. It does not understand the game.

**Code:** eight letters out of `ABCDEFGHJKMNPQRSTUVWXYZ`, shown as `KFMR-TWXB`; small letters, spaces and the dash are accepted. A valley stays for good, so five letters could be guessed. **Key:** 32 hex signs a game makes once; the server keeps only its SHA-256.

| HTTP, `Authorization: Bearer <key>` | |
|---|---|
| `POST /valley?name=Ana&title=…` | a new valley, the caller is slot 0; answers `{"code":"…"}` |
| `PUT /valley/CODE/land` | the whole packed world file, once, by slot 0, at most 6 MB |
| `GET /valley/CODE/land` | members only |
| `PUT /valley/CODE/state?turn=5&version=812` | the changing part, at most 4 MB; only from who leads now, and never older than what is kept, else 409 |
| `GET /valley/CODE/state` | the newest, with headers `X-Turn`, `X-Version`, `X-Saved` (unix seconds) |
| `GET /valley/CODE` | title, member names, who is in now, when last played |

Kept: the newest 5 states and one for each of the last 7 days on which it was played. A state is whole or not there: written in one transaction, in pieces of at most 1 MB. `land` comes before the first `state`; until both are there nobody else can come in.

**WebSocket `/valley/CODE/play`.** Text frames:

| from the game | |
|---|---|
| `{"do":"enter","v":2,"name":"Ben","key":"…"}` | into the valley, also again after a lost line |
| `{"do":"quiet","turn":5}` | "I hear nothing from the leader" |
| `{"do":"leave"}` | gone; a leader sends it after its last save |
| `{"do":"ping","t":123}` | answered at once |
| `{"do":"signal","to":2,"line":7,"s":"…"}` | to open a straight line; passed on unread, wrong ones dropped |

| from the server | |
|---|---|
| `{"is":"in","slot":1,"lead":0,"turn":5,"passed":812,"away":0,"players":[{"slot":0,"name":"Ana","here":true}]}` | you are in. `away`: seconds since the last save, only when nobody was in; then you lead |
| `{"is":"came","slot":1,"name":"Ben"}` · `{"is":"gone","slot":1}` | |
| `{"is":"leads","slot":2,"turn":6,"passed":815}` | from now on slot 2 leads |
| `{"is":"no","why":"code"}` | `code`, `full`, `version`, `name`, `busy`, `rate`, `size`, `bad`, `empty` |
| `{"is":"pong","t":123}` | |
| `{"is":"signal","from":0,"line":7,"s":"…"}` | from another player, to open a straight line |

**Binary frames** as before: first byte for whom (255 all others, else a slot), arriving as from whom. New:
- A frame to 255 goes out to all in one go, in one order for everybody.
- A frame of kind 6 (`Now`) is taken only from who leads, and only when its turn is the present one. Its version is remembered as `passed`. All other kinds that only a leader may send (2, 3, 7, 32 told, 33) are dropped from anybody else.

**Who leads.** `turn` goes up by one at each change and never down, and is stored.
- The leader sends `leave`, or its connection closes: at once, in the same call, the next one leads.
- The connection stays open but is silent: a game that heard nothing from the leader for 1 second sends `quiet`. The server switches when it, too, has had nothing from the leader for 1 second. No timers, no alarms.
- The next one is who has been in longest without a gap and has the world loaded (has sent `Ready`). Nobody ready: the longest in.
- A leader who comes back is a guest.

**Details both sides rely on.**
- **`Now` on the wire:** `[255][6][turn, int32][version, int32][the rest]`, little-endian. One not sent to 255 is dropped.
- **`quiet` is repeated**, about every 250 ms, as long as the leader is silent: the server ignores it while it heard the leader under 1 s ago, and after sleeping it counts the leader as heard just now. One passed over as silent is asked last until it is heard again.
- **`Ready`** (kind 4) is sent after every `enter` once the world is loaded, also after a lost line.
- **The offered copy.** When all drop, each closing line still raises `turn`. So a `state` with an older turn is taken only if its sender came first into the empty valley and still leads, that turn is the last one anybody really played (a `Now` or a saved state), and (turn, version) is higher than what is kept. It is offered before anything else is saved.
- **The first state** is put by slot 0 while none is kept; `turn=0` is fine. The same turn and version again replaces it.
- **`GET /valley/CODE`** is for members only and answers `{"title":"…","names":["Ana"],"here":[true],"played":1798700000}`.
- **HTTP refusals** are `{"error":"word"}`: 400 `bad`, 403 `not-yours`, 404 `unknown` or `empty`, 409 `empty`, `kept` (land again) or `stale` (state), 413 `too-big`, 429 `too-many`, 503 `busy`.

## 3. The game
- **Leader's beat:** something from the leader to all at least 4 times a second (when nothing else, `Here`).
- **`Now` goes to 255** with the turn in front of the version. Everyone, not only its sender, keeps from it: version, the last wish number taken of each slot, and what was given back. So whoever takes over knows all that was passed on.
- **Bags:** each member's bag goes to 255 when it changed, at most once a second. Everyone keeps all four, also of those who are not in.
- **The parts' shared things** (`IShares`) and the animals are already whole on every guest. The new leader's `Wilds` begins to think from the animals where they stand.

**When `leads` comes**
- *It is me:* become host from my own copy, in the same frame. No world is packed or sent. My own open wishes are taken at once as mine. Beds, fires, animals, the clock: run here from now on.
- *It is another:* send `Hello` with "I have the world", my turn and version, then my open wishes. Same version: nothing is sent but the new `Now`s. Else the leader sends the changing state (`Again`), never the land.
- *I led and am no longer:* what I did after `passed` was never told to anyone. It is kept as a list of changes (the last 10 minutes) and becomes wishes to the new leader. Nothing I built or gathered is lost.

**Saving.** The land never changes in an adventure. So a save is the changing part only: all `WorldData.Blocks`, the hour, places and names written on the map, gzipped off the main thread.
- The leader saves 20 seconds after a change at the latest, and at once after a card was built, a night was slept, a goal was reached, and before it leaves (waiting at most 2 seconds for it).
- Every member's game writes the same part to its own disk every 20 seconds, with turn and version, beside the land. When all lost the line at the same moment, the first to come back offers its copy: it is taken when its turn is the last one played and its version is higher (section 2, "The offered copy"). It is never taken over what others have played since.
- Never written over: the player's own `adventure.wild`.

**Time away.** Who comes in when nobody was in leads and gets `away`. One hour of the game is 300 seconds, at most 72 game hours pass. Parts take it through
```csharp
public interface ITimeAway { void Pass(float hours, int dawns); }
```
Good and neutral things only: plants grow as if watered, berries and mushrooms are back, fires burn down, the clock and the day go on. No story, no goals, no losses, no visitors. `AdventurePlay.PassAway(float seconds)` (`TimeAway.cs`) does it; `Valley` calls it once, before the first picture, and saves at once. `ITimeAway` stands in `Between.cs`.

**Nothing is overwritten by an older copy.** A state is only put by a copy that comes from the newest one kept: of a later turn, or of the same turn and as far.
- Who comes back alone to find others have played since loads the valley anew, whole, as on first entering. What was done on the old copy and is in no saved state is done again there: changes of the shared things as wishes (kind 11), beds, fires and gathered things as askings. Until then nothing is saved to the server.
- All keep the last `Now`s for 10 minutes. Back after a lost line, a guest sends those above the copy the new lead began from; the things of the parts told in the 10 seconds before the line was lost are asked again where the leader does not have them.

- What was done without a line is also kept on disk (`valleys/CODE/offline.bin`, written with the copy every 20 s). A game that was closed before all was through does it again when it next comes into that valley, each thing once: wishes by their number, askings of the parts by who asked and the number, both saved in the state. The leader deletes the file when the server took a state; a guest 30 s after all was answered.

### Who you are

One of four: 0 the hiker (man), 1 the fisherman (man), 2 the explorer (woman), 3 the pilot (woman). The names are `ValleyPageRules.People`.

- `Together.PlayerPerson` is kept in the settings like the name; -1 while never chosen. Nothing is chosen for the player.
- The sheet "Play with friends" asks with the name (four portraits, `Resources/People/Portrait0` to `3`, 256 x 256, see-through; without one the name stands alone), and also a player who has a name but never chose. Going in without a choice: "Pick who you are." Click, tap, or left and right.
- To change it: the row "You are ..." on the title's list of valleys and on the sheet inside the valley.
- Sent by the games themselves (kind 12, `Am`); the server passes it on and keeps nothing, so who is not here has no person. To all on getting in and on a change, and to each who comes. It stays known when the lead changes.
- `Friend.Person` and `TogetherSession.Person` (oneself) are what the bodies read; who has not said, or plays an older game, reads as the seat's number. Two may be the same.
- With a large finger a full sheet drops the words that name the lines to write on (the empty line says it), lowers the portraits, and at the very most drops its heading.

### Room to stand

Who comes into a valley, or is put somewhere (the start, the cabin), within 1 m of somebody stands 1.3 m beside (`Aside`, `Explorer.Beside`): each seat tries another direction first, on ground at about the same height, through no wall, not in water, a trunk, a boulder or a campfire. Only who came moves. Walking up to somebody moves nobody. With no free place around, one stays.

## 4. What the pages use
```csharp
public static class Valley   // Features/Adventure/Play/Together/Valley.cs
{
    static IReadOnlyList<Known> All { get; }                    // the valleys on this computer, last played first
    static void Share(string name, string title);                // the adventure now being played becomes a valley
    static void Enter(StudioScreen studio, Kit kit, string code, string name);
    static void Leave();                                         // saves, then goes
    static void Forget(string code);                             // only from this computer's list
    static void Ask(string code, Action<Seen> then);             // title, names, who is in now; null when not reachable
    static ValleyPhase Phase { get; }   // None, Sharing, Entering, Loading, Playing, Lost, Over
    static string Code { get; }  static string Why { get; }  static float Part { get; }
}
public sealed class Known { public string Code, Title; public long Played; public string[] Names; }
public sealed class Seen { public string Title; public string[] Names; public bool[] Here; public long Played; }
```
`Lost`: no line; one plays on, and what one does is sent when the line is back.

## 5. Later
A straight line between the games (WebRTC) is described in [adventure-direct.md](adventure-direct.md). It is only another `IWire` beside this one. Nothing here may count on the server seeing a frame's content except the kind, the turn and the version of `Now`.
