# What Wildbrush talks to

Written from the game's own code, on 2026-12-31. No network traffic was recorded, so it says what the code
asks for, not what a wire has shown. Unity's analytics and crash reports are switched off in the project's
settings.

## Playing alone on a PC

The game's code opens no connection. Your world and your adventure are files on your computer.

## Playing alone in the browser

The page is fetched from where the game is published (addynoven.github.io), with its title picture. It also loads
two fonts from Google (fonts.googleapis.com). It adds to a few daily counters on our sharing server: the game was
opened, someone stepped into it, a shared world was visited. A counter is a day, a name and a number.

## Playing with friends

Only when you use "Play with friends". The sheet asks our server about your valleys while it is open.

- **Our server**, `wss://wildbrush-valley.wildbrush-share.workers.dev` (and the same address with `https://`).
  It runs on Cloudflare. It gets your name, the valley's title, the land, the saved game and what you do while
  you play, and a random key that says you are the same person again.
- **Cloudflare's address finder**, `stun:stun.cloudflare.com:3478` (STUN). Your computer asks it "what is my
  address from outside?", so that friends can reach you.
- **Your friends' computers**, directly, where a line can be made: what moves (people, animals) goes straight
  to them, the rest over our server. For this your friends' computers learn your internet address, and you
  learn theirs.

The game can be started with `-server <address>` to use another server than ours.

**libdatachannel** is the open library that makes the direct lines on Windows, Linux and Android (WebRTC data
channels). A browser has this built in. It is not used for anything else.

### What our server keeps

For a valley: its title, the members' names, a fingerprint (SHA-256) of their keys, the land and the saved
states. Nothing is deleted yet, and a valley cannot be deleted by a player. Your internet address is used to stop
too many tries; it is held in memory for a minute, scrambled, and not written down.

## Sharing a world or a brush

In the browser and in the phone app, only when you share or open a link:
`https://wildbrush-share.wildbrush-share.workers.dev`. It gets the world or brush, its name and the maker's name
you typed. A shared thing can be opened by anyone who has the link, and you can take it down again. Reports and
the daily limit keep a scrambled form of your address: reports for 30 days, the limit until the next day.
