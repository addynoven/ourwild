# The painter's powers in an adventure

One question decides: `StudioScreen.May(Power)`, from `Powers.Allowed` (`Features/Explore/Powers.cs`).
"Reachable" is how it was before this change, read from the code.

| Control | What it does | In an adventure | Was reachable | Now |
| --- | --- | --- | --- | --- |
| WASD, Shift, mouse, Space, C | walk, run, look, jump, creep | yes | yes | yes |
| Shift+Space | high jump | no | no | no |
| F, second Space | fly | no | yes, after travel by map | no; a kept flight comes down |
| E | use, sit, lie, boat | yes | yes | yes |
| Tab, touch "Back to painting" | step out to paint | no | key no, touch call yes | no |
| Map "Go there" | travel | no | yes | not offered |
| Map "Explore", pencils, Undo, Redo, New world | paint and remake | no | no on foot | no |
| Map: read, rename a place | | yes | yes | yes |
| Map: copy code | share the world | no | yes, where the world has a code | not shown |
| T, hold T | set or stop the time | no | yes | no; a stopped clock runs again |
| O | next season | no | yes | no |
| Sky button (touch, web) | time, season, stop | no | yes | hidden |
| Ctrl+Z / Y, touch "undo" | undo | no | call yes, button only while painting | no |
| Number keys, brushes, `[ ]`, Q, V, wheel while painting | paint | no | no | no (there is no painting view) |
| R | new seed | no | no | no |
| B, J, G | brush maker, adventures, cards | no | no on foot | no |
| Open a link or file, keep or restore a world | replace the world | no | link and web page yes | refused |
| Web "Share" | share the world | no | yes | refused (the button stays on the page) |
| P, menu photo | photo | yes | yes | yes |
| N, - = | sound | yes | yes | yes |
| H | help, coach | yes | yes | yes |
| Bag, book, plans, tools | sketchbook and the story's own | yes | yes | yes |
| Lighthouse deeds (E) | climb, lamp | yes | yes | yes |
| F11, menu, Esc | full screen, menu | yes | yes | yes |
