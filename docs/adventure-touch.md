# The adventure by touch

For the app on a phone. On a computer nothing changes: no button is drawn and every key is as before.

**How it works.** A button types the key the computer has, on a keyboard of its own (`WildThumb`,
`StudioScreen.Touch.cs`). Parts read `Play.Keys` as always and know nothing of fingers. A new key in a part
therefore needs a button in `TouchOverlay.Adventure.cs` and a line here.

## Keys and their way by touch

| Key | Does | By touch |
|---|---|---|
| W A S D, arrows | walk, row; walk away from a line | stick under the left thumb |
| mouse move | look | drag on the picture |
| Shift | run | push the stick to its edge |
| Space | jump, stand up | jump button, lower right (moving the stick also stands up) |
| E, tap | what is offered | round button lower right, saying what it does; or tap the thing |
| E, held | warm hands, reel, draw a cast | hold the round button |
| 1 to 5 | axe, rod, lantern, pick, mug | the held tool's button opens a strip of the tools one has |
| F | lantern | in the strip |
| F | let a caught fish go | "Put back", over the round button while the line is out |
| C, Ctrl | creep | "Creep" button, on and off |
| B | next bait | "Bait", while the rod is in the hand |
| Esc, right mouse | give the line up | "Stop", while the line is out |
| mouse wheel | other seed | "Other seed", while sowing is offered |
| left mouse | cast, lift, reel | the round button |
| I, L, U, M | bag, book, plans, map | one button top right opens the four |
| Esc | the adventure's menu | menu button top left, "Adventure menu"; Android's back |
| Esc, the page's key, E | close a page | close button, top right, always there |
| Tab | next leaf of the pages | tap the leaf's word |
| arrows, Enter | choose and press on pages | tap |
| Shift + click | the whole pile | rest the finger a moment, then lift |
| mouse wheel on pages | scroll | slide the list |
| A D, arrows in the book | turn pages | tap the arrows, or slide along the small pictures |
| J (painting) | the adventure's page | menu, "Adventure" |
| H | always show controls | menu, Settings |
| O, T, [ ] | season and time | the sky button, as before |
| - =, N | sound | menu, Settings |
| P | photo | menu, "Photo" |
| (sheet "Play with friends") | the friends' valley: go in, make one, code, name, who | title: tap "Play with friends"; in an adventure: "Adventure menu", then the same word |

No way by touch, on purpose: F11 (full screen), K (keep a visited world, browser), Tab on a walk begun from the
maker's cards page and the keys of that page (`G`, a maker's tool for the computer).

## The doings

| | By touch |
|---|---|
| Fishing | yes: round button casts (hold, let go), lifts and reels; drag to lean the rod; "Stop", "Put back", "Bait" |
| Fishing from a boat | yes: a round button left of "Get out", "Cast" (hold, let go), "Draw in", "Keep"; it holds F8, which only fishing reads |
| Chopping, mining | yes: round button |
| Rowing | yes: the stick rows and turns; "Get out" on the round button |
| Photos | yes: menu, "Photo" |
| Sitting | yes: round button; stick or jump stands up |
| Sleeping | yes: round button in bed; morning comes by itself |
| Campfire | yes: a tap opens its page, holding warms the hands |
| Garden | yes: round button; "Other seed" |
| Animals | yes: round button; "Creep" to come near |

## Sizes

A point is a 160th of an inch, smaller if the safe area would not hold 640 by 340 of them. Walking buttons are
at least 48 points and are checked for 2400x1080 and 1600x720 with a notch (`AdventureTouchTests`). On the
paper pages a finger reaches at least 44 points around a thing (`TouchMath.Pick`), stacked rows stand further
apart, and only a finger that did not slide presses.

**The friends' sheet** (`ValleyPageRules`, `ValleyPage`). Every thing one presses is at least 52 units high
(48 is the floor), rows stand 8 units apart (`ValleyPageRules.Gap`), and each of the four faces is 115 wide.
On a phone the sheet is centred in `Screen.safeArea`, so it keeps out of the notch and the rounded corners.
"Copy invitation" copies the invitation, and on a phone also opens the share sheet with
"Come into my Wildbrush valley: CODE" (`Phone.Share`). The code and name lines open the phone's own box when
tapped (`ITouchTyping`).
