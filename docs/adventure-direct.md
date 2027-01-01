# Straight lines between friends (WebRTC)

What moves goes straight from game to game; what counts stays on the valley server. So a straight line may come, go or never open, and nothing is lost: only the friends' movements are a little later.

## What goes which way
- **Straight, loose:** `Here` (1) and `Animals` (33). Both say how it is now, so a lost one does not matter and an older one is dropped.
- **Over the server, always:** everything else. The order for everybody, who leads, `Now` with its version, saving and coming in stay as in docs/adventure-valley.md.
- Whoever has no open straight line gets the loose ones over the server too.
- The server moves the lead when it hears no frame from the leader for 1 second (`SILENT_AFTER`). So who leads sends one loose frame over the server, to all, at least every 400 ms, also with every straight line open. It is a `Here`, never `Animals` (they carry one-off news). A guest that gets both keeps the newer: while the straight line has brought a kind from a friend in the last 600 ms, the server's frames of that kind from that friend are dropped.
- A frame too long for a straight line (16 KB with the number) goes over the server.

## Finding each other
Text frames of the valley line, only between those who are in:
- up `{"do":"signal","to":2,"line":7,"s":"..."}`, down `{"is":"signal","from":0,"line":7,"s":"..."}`. `line` is the try's number (int, from the side that offers), `s` at most 8000 characters. The server passes it on unread and keeps nothing. To a seat that is not in, to oneself or not valid: dropped without an answer. Limit: 120 a line in 10 seconds, more are dropped.
- `s`: `o` + SDP of the offer, `a` + SDP of the answer, `c` + mid + `\n` + candidate. The same in the browser and in the native peer.
- The lower seat offers. Candidates are sent as they are found; those that come before the description wait for it.
- Not open after 10 s, or Failed: that peer is thrown away. New tries (by who offers) after 5, 20 and 60 s, then none until one of the two comes in anew. A line that opened starts the count again.
- A broken server line closes no straight line. `in` closes all of one's own, `came` closes the one to that seat, and both sides start afresh: whoever comes in again, the others hear `came`, so the two sides can't differ. `gone` closes.
- An older game does not know `signal` and never answers: that pair stays on the server.

## The channels
Two, both agreed beforehand (`negotiated`), so neither side waits for the other's: id 0 `whole`, ordered and safe (not used yet); id 1 `loose`, unordered, `maxRetransmits` 0. A peer is Open when both are. STUN only (`Direct.Stun`), no TURN: who can't be reached stays on the server. That is the way back, not an error, and no page says so as one.

## A straight frame
`[u16 number, little endian][payload as in a server frame, from the kind on]`. The number counts up per pair and sender; one that is not newer (with wrap-around) is dropped. Who it is from is known from the line, never read from the frame. Dropped too: other kinds than the two above, `Animals` from who does not lead, longer than 16 KB.

## Parts
- `Together/IPeer.cs`: `IPeer`, `PeerState`, `Direct` (fixed; every part keeps to it).
- `Together/DirectWire.cs`: an `IWire` round the server's wire. `TogetherSession` does not know of it.
- `Together/NativePeer.cs`: PC, Windows, Android with libdatachannel (MPL-2.0).
- `Together/BrowserPeer.cs` and `BrowserPeer.jslib`: the browser's own `RTCPeerConnection`.
- `server/valley`: passes `signal` on.

Friends on a straight line can see each other's internet address, as in any game played directly. Only who has the valley's code comes that far.
