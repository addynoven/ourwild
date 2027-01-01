# Adventure: the sounds

Part `sounds` (`Features/Adventure/Play/Sounds/`). The studio's forest, water, wind, crickets, birds, door,
creaks and steps go on as before; this lies on top. Volume and mute are the studio's.

## Where they come from
Every file in `Resources/AdventureSounds/` (50 files, about 2.4 MB, mono 44.1 kHz OGG) is our own, made from
numbers by `Make~/make.py`. No recordings, nothing downloaded, so nothing to credit. Change the script and run

    cd Assets/Wildbrush/Features/Adventure/Play/Sounds/Make~
    python3 -I make.py ../Resources/AdventureSounds

It needs numpy and ffmpeg. Unity leaves folders ending in `~` alone.

Also used: the studio's recordings `bird_1..4` (their source is in the credits of the studio's sounds).

| Files | What |
|---|---|
| `bed_*` | loops of 22 to 38 s: dawn, noon, evening, night, shore, deep forest, clearing |
| `at_*` | loops of a spot: fire, stove, clock, rain on the roof, greenhouse, pier, cave |
| `gain_*`, `chop_*`, `mine_*`, `log_fall`, `tree_crack`, `tree_thump`, `cook`, `craft`, `build`, `paper`, `find`, `sow`, `water`, `harvest`, `tool_*`, `lit`, `radio` | deeds |
| `cast`, `splash`, `reel`, `fish_on`, `line_gone` | fishing |
| `owl`, `duck`, `deer_step`, `deer_snort`, `fox_yip`, `bear_growl`, `drop` | afar |

## Asking for a sound
Most deeds are heard from `Tell`. For one that is not told: `Sounds.Cue("fish_on", at)`. The useful names:
`fish_on`, `line_gone`, `splash`, `water` (watering), and `cast`, `reel`, `log_fall`, which are otherwise
guessed from the hands and the axe.

Rain: a part that implements `IRain` (in `Sounds.cs`) is heard.

## Music
Only at the first sight of the cabin, at night by the fire, for a room built (six minutes of nature between
them), and from the radio. The studio's own slow music is faded out for the length of an adventure.
