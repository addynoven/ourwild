# Credits

Recordings, all CC0 (public domain). They are in `Assets/Wildbrush/Features/Sound/Resources/Sound/`.

| files | from | author | link | licence |
|---|---|---|---|---|
| `bird_1.ogg` to `bird_4.ogg` (short cuts of `park_ambience_birds.wav`, filtered and trimmed) | Park ambiences | Thimras | https://opengameart.org/content/park-ambiences | CC0 |
| `stone01`, `wood01` to `wood03`, `leaves01`, `leaves02`, `gravel`, `mud02` (`.ogg`) | Different steps on wood, stone, leaves, gravel and mud | TinyWorlds | https://opengameart.org/content/different-steps-on-wood-stone-leaves-gravel-and-mud | CC0 |
| `forest_loop.ogg` (cut, filtered, looped) | Forest Ambience | TinyWorlds | https://opengameart.org/content/forest-ambience | CC0 |
| `river_loop.ogg` (cut of `02_River_High_Flow`, looped) | CC0 nature, rain, water ambiences (AustralWaves) | yorgen | https://opengameart.org/content/cc0-nature-rain-water-ambiences-11-long-field-recordings-%C2%B7-52-min | CC0 |
| `fire_loop.ogg` (cut, looped) | Fireplace sound loop | PagDev | https://opengameart.org/content/fireplace-sound-loop | CC0 |
| `crickets_loop.ogg` (cut, looped) | Crickets ambient noise, loopable | Wolfgang_ | https://opengameart.org/content/crickets-ambient-noise-loopable | CC0 |
| `sea_loop.ogg` (four waves overlapped and looped) | beach ocean waves | jasinski (posted by qubodup) | https://opengameart.org/content/beach-ocean-waves | CC0 |
| `gull_1.ogg` to `gull_3.ogg` (trimmed, filtered) | Solo Seagull Sound Effects | Rango Mango | https://opengameart.org/content/solo-seagull-sound-effects | CC0 |
| `oar_1.ogg`, `oar_2.ogg` (from `splash_02`, `splash_07`, filtered) | 40 CC0 water / splash / slime SFX | rubberduck | https://opengameart.org/content/40-cc0-water-splash-slime-sfx | CC0 |
| `door_open.ogg`, `door_close.ogg`, `creak1.ogg` to `creak3.ogg` | 50 RPG sound effects | Kenney | https://opengameart.org/content/50-rpg-sound-effects | CC0 |
| `wind_balcony.ogg` (8 s mono cut of `wind woosh loop.ogg`, quieter, faded at both ends) | Wind whoosh loop | SketchMan3 | https://opengameart.org/content/wind-whoosh-loop | CC0 |
| `sand01.ogg`, `sand02.ogg` (single steps, `Fantozzi-SandL1` and `Fantozzi-SandR2`, mono, quieter) | Fantozzi's Footsteps (Grass/Sand & Stone) | Fantozzi (uploaded by Raassh) | https://opengameart.org/content/fantozzis-footsteps-grasssand-stone | CC0 |
| `switch_big.ogg` (`metal_close_01`, mono, quieter, cut short) | 100 CC0 metal and wood SFX | rubberduck | https://opengameart.org/content/100-cc0-metal-and-wood-sfx | CC0 |
| `waves_rock_1.ogg` to `waves_rock_3.ogg` (4 s cuts of `sea_loop.ogg` from 1 s, 5.5 s and 9 s, faded, quieter; they are wave sounds on a beach, not on rock) | beach ocean waves | jasinski (posted by qubodup) | https://opengameart.org/content/beach-ocean-waves | CC0 |
| `stairs_wood.ogg` (`wood02.ogg`, quieter, cut short) | Different steps on wood, stone, leaves, gravel and mud | TinyWorlds | https://opengameart.org/content/different-steps-on-wood-stone-leaves-gravel-and-mud | CC0 |
| `dig_soft.ogg` (`mud02.ogg`, quieter, cut short) | Different steps on wood, stone, leaves, gravel and mud | TinyWorlds | https://opengameart.org/content/different-steps-on-wood-stone-leaves-gravel-and-mud | CC0 |
| `stone_put.ogg` (`stone01.ogg`, quieter, cut short) | Different steps on wood, stone, leaves, gravel and mud | TinyWorlds | https://opengameart.org/content/different-steps-on-wood-stone-leaves-gravel-and-mud | CC0 |

Wind, piano, pads, chimes, bells and plops are made in code (`Features/Sound/Synth.cs`), wing beats
and the owl in `Features/Studio/StudioSounds.cs`. The steps on snow (`snow01.ogg` to `snow03.ogg`) are our own
synthesis (`tools/sound/snow_steps.py`). The mixer in `Features/Sound` is shared with our
town game and copied from it.

## Music in the video

The 30-second video on the page uses a part of Sunset Plains by Yoiyami (MrAmogus on OpenGameArt), CC0:
https://opengameart.org/content/sunset-plains

## Code

The sea follows ideas from Shadeland (MIT, Copyright (c) 2026 Shikhar), https://github.com/xikhar/shadeland: the distance field to the shore,
the foam lines, the net of light on the bottom, the rings on the water and the painted rock of cliffs
(rock-shapes.js, rocks.js, cliffs.js, terrain.js). It is written anew for
Unity.

Footprints in snow and wet sand (`Features/World/Seasons.cs`, `Features/Land/Footprints.cs`,
`SeasonPrints.shader`) take their idea from GroundsJS (Apache License 2.0, Max Liebscher),
https://github.com/maxliebscher/GroundsJS: a stamp for each planted foot that fills in again. It is written anew for
Unity; none of its code is copied.

Shadeland's licence: permission is hereby granted, free of charge, to any person obtaining a copy of that software to deal in it without restriction, provided that the copyright notice above and this permission notice are included in all copies or substantial portions of it. It is provided "as is", without warranty of any kind.

The fog on the PC (Scenery/Resources/PcAir.shader) follows the march, the jitter and the depth-aware upsample of
Unity-URP-Volumetric-Light (MIT, Copyright (c) 2024-2026 Cristian Qiu),
https://github.com/CristianQiu/Unity-URP-Volumetric-Light, rewritten for the game's own haze.

## Straight lines between friends

The libraries in `Assets/Plugins/DataChannel` are not ours; `tools/native/datachannel.sh` makes them again.
The Linux and Android files are built by us without any change to the sources; the Windows file is the
release's own.

| library | what | licence | exact source |
|---|---|---|---|
| libdatachannel 0.25.1, Copyright Paul-Louis Ageneau | WebRTC data channels | MPL-2.0 | https://github.com/paullouisageneau/libdatachannel/tree/a4baabcb729bad013abf4770aa0863d17a014f4e |
| libjuice 1.7.7, Paul-Louis Ageneau | ICE and STUN | MPL-2.0 | https://github.com/paullouisageneau/libjuice/tree/637a61398cd6461f9870dfefd0c21a6c545292e9 |
| usrsctp, Copyright Randall Stewart and Michael Tuexen | SCTP | BSD-3-Clause | https://github.com/sctplab/usrsctp/tree/b80710d09ae9e5921d32fa23d1f9db22fa851c83 |
| plog, Copyright Sergey Podobry | logging | MIT | https://github.com/SergiusTheBest/plog/tree/94899e0b926ac1b0f4750bfbd495167b4a6ae9ef |
| Mbed TLS 3.6.8, The Mbed TLS Contributors (Linux, Android) | DTLS | Apache-2.0 (of Apache-2.0 or GPL-2.0-or-later) | https://github.com/Mbed-TLS/mbedtls/releases/tag/mbedtls-3.6.8 |
| OpenSSL 3.5.10, The OpenSSL Project (Windows) | DTLS | Apache-2.0 | https://github.com/openssl/openssl/tree/openssl-3.5.10 |
| libSRTP, Copyright Cisco Systems (Windows; unused) | media encryption | BSD-3-Clause | https://github.com/cisco/libsrtp |

The licence texts: https://mozilla.org/MPL/2.0/, https://www.apache.org/licenses/LICENSE-2.0, and in each source above.

## Fonts

Small Latin subsets of two fonts, both under the SIL Open Font License 1.1 (the licence files lie beside them in
`Assets/Wildbrush/Features/Studio/Resources/Fonts`), taken from [google/fonts](https://github.com/google/fonts):

- **Fraunces** (Light), Copyright 2018 The Fraunces Project Authors
  ([undercasetype/Fraunces](https://github.com/undercasetype/Fraunces)).
- **Figtree** (Medium), Copyright 2022 The Figtree Project Authors
  ([erikdkennedy/figtree](https://github.com/erikdkennedy/figtree)).
