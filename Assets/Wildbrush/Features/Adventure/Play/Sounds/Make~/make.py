"""Makes every sound of the adventure from numbers: our own, no recordings.

    python3 -I make.py ../Resources/AdventureSounds

Needs numpy and ffmpeg. Loops are built on a circle (noise by FFT, events wrapped round the end),
so they have no seam. The same run gives the same files.
"""
import os
import subprocess
import sys

import numpy as np

R = 44100
rng = np.random.default_rng(7)


def n(seconds):
    return int(R * seconds)


def u(a, b):
    return float(rng.uniform(a, b))


def t(seconds):
    return np.arange(n(seconds)) / R


def band(seconds, lo, hi, soft=.3):
    """Noise between lo and hi Hz, periodic over its length, peak about 1."""
    size = n(seconds)
    f = np.fft.rfftfreq(size, 1 / R)
    spectrum = np.fft.rfft(rng.standard_normal(size))
    shape = 1 / (1 + np.exp(-(f - lo) / (lo * soft * .5 + 4))) / (1 + np.exp((f - hi) / (hi * soft * .5 + 4)))
    out = np.fft.irfft(spectrum * shape, size)
    return out / (np.abs(out).std() * 4 + 1e-9)


def fade(x, rise=.004, fall=.02):
    x = x.copy()
    a, b = max(1, min(len(x), n(rise))), max(1, min(len(x), n(fall)))
    x[:a] *= np.linspace(0, 1, a)
    x[-b:] *= np.linspace(1, 0, b)
    return x


def hit(seconds, decay, attack=.002):
    s = t(seconds)
    return np.minimum(1, s / attack) * np.exp(-s * decay)


def sweep(seconds, f0, f1, harmonics=(1,), vibrato=0, rate=0, bend=0):
    s = t(seconds)
    x = s / seconds
    f = f0 + (f1 - f0) * x + bend * np.sin(np.pi * x)
    if vibrato:
        f = f + vibrato * np.sin(2 * np.pi * rate * s)
    phase = 2 * np.pi * np.cumsum(f) / R
    return sum(level * np.sin((i + 1) * phase) for i, level in enumerate(harmonics))


def swell(seconds, f0, f1, **kw):
    s = sweep(seconds, f0, f1, **kw)
    return s * np.sin(np.pi * np.linspace(0, 1, len(s))) ** 1.5


def put(buf, clip, at, gain=1.0):
    """Lay a clip onto a loop or a shot; over the end it comes round to the start."""
    i = (n(at) + np.arange(len(clip))) % len(buf)
    np.add.at(buf, i, clip * gain)


def shot(seconds, *parts):
    buf = np.zeros(n(seconds))
    for at, clip, gain in parts:
        clip = clip[: len(buf) - n(at)]
        buf[n(at): n(at) + len(clip)] += clip * gain
    return buf


def echo(x, times, tail=.0):
    out = np.zeros(len(x) + n(times[-1][0] + tail) + 1)
    out[: len(x)] += x
    for delay, gain in times:
        out[n(delay): n(delay) + len(x)] += x * gain
    return out


def note(freq, seconds, decay=3.0, partials=(1, .3, .08)):
    s = t(seconds)
    x = sum(level * np.sin(2 * np.pi * freq * (i + 1) * s) * np.exp(-s * decay * (1 + .6 * i))
            for i, level in enumerate(partials))
    return fade(x, .008, .25)


# --- small pieces -------------------------------------------------------------

def knock(freq, decay=38, noise=.5, lo=200, hi=2500):
    s = .25
    body = np.sin(2 * np.pi * freq * t(s)) + .4 * np.sin(2 * np.pi * freq * 2.31 * t(s))
    return fade(body * hit(s, decay) + noise * band(s, lo, hi) * hit(s, decay * 2.2))


def rustle(seconds, lo=1500, hi=7000, grains=14):
    buf = np.zeros(n(seconds))
    for _ in range(grains):
        length = u(.02, .07)
        put(buf, fade(band(length, lo, hi) * hit(length, 40)), u(0, seconds - length), u(.3, 1))
    return buf * np.sin(np.pi * np.linspace(0, 1, len(buf))) ** .6


def drop(f):
    s = .09
    return fade(sweep(s, f, f * 2.1) * hit(s, 45))


def splash(seconds=.9, size=1.0):
    buf = shot(seconds, (0, band(seconds, 500, 5000) * hit(seconds, 7, .006), 1),
               (0, np.sin(2 * np.pi * 120 * t(.3)) * hit(.3, 18), .6 * size))
    for _ in range(int(14 * size)):
        put(buf, drop(u(500, 1400)), u(.06, seconds - .1), u(.05, .25))
    return fade(buf, .003, .1)


def chirps(style):
    """One phrase of a small bird."""
    parts, at = [], 0.0
    if style == 0:  # two-note caller
        for _ in range(int(u(2, 4))):
            parts += [(at, swell(.11, 4200, 3900), 1), (at + .16, swell(.16, 3200, 3050), .8)]
            at += .45
    elif style == 1:  # trill
        f = u(4600, 5600)
        for i in range(int(u(8, 15))):
            parts.append((at, swell(.04, f, f * .8), .5 + .5 * np.sin(i / 14 * np.pi)))
            at += .065
    elif style == 2:  # rising question
        for i in range(int(u(3, 5))):
            parts.append((at, swell(.09, 2500 + 260 * i, 3300 + 260 * i), 1))
            at += .15
    else:  # blackbird: low, fluted, unhurried
        for _ in range(int(u(4, 7))):
            length = u(.14, .34)
            f = float(rng.choice([1500, 1760, 1980, 2350, 2640, 2960]))
            parts.append((at, swell(length, f, f * u(.85, 1.2), harmonics=(1, .12), vibrato=45, rate=u(9, 16)), 1))
            at += length + u(.02, .09)
        parts.append((at, swell(.18, 3600, 4400, vibrato=260, rate=38), .35))
        at += .2
    return shot(at + .4, *parts)


def far(x, amount):
    """Dull and with a little of the trees round it."""
    size = len(x) + n(.5)
    f = np.fft.rfftfreq(size, 1 / R)
    dull = np.fft.irfft(np.fft.rfft(x, size) / (1 + (f / (9000 - 6500 * amount)) ** 4), size)
    return echo(dull, [(.071, .28 * amount), (.133, .19 * amount), (.229, .11 * amount)])


# --- beds: loops of the hour and the place ------------------------------------

def breathing(seconds, waves, depth=.5):
    """A slow swell that meets itself again at the end."""
    s = t(seconds) / seconds * 2 * np.pi
    return 1 + depth * (.6 * np.sin(s * waves + 1) + .4 * np.sin(s * (waves + 3) + 4))


def bed_dawn():
    d = 32
    buf = band(d, 300, 1800) * breathing(d, 2) * .025
    for _ in range(34):
        put(buf, far(chirps(int(rng.integers(0, 3))), u(.3, 1)), u(0, d), u(.05, .2))
    return buf


def bed_noon():
    d = 24
    buf = band(d, 300, 1500) * breathing(d, 2) * .02
    s = t(d)
    for lo, rate, level in ((4300, 31, .05), (5600, 47, .035), (6900, 62, .02)):
        pulse = .55 + .45 * np.sin(2 * np.pi * rate * s)
        buf += band(d, lo, lo + 500, .08) * pulse * np.maximum(0, breathing(d, int(u(2, 5)), .9)) * level
    bee = sweep(2.5, 190, 175, harmonics=(1, .6, .3, .2), vibrato=9, rate=6)
    for at in (5, 17):
        put(buf, bee * np.sin(np.pi * np.linspace(0, 1, len(bee))) ** 2, at, .025)
    return buf


def bed_evening():
    d = 38
    buf = band(d, 200, 900) * breathing(d, 2) * .025
    for at in (1.5, 9, 15.5, 24, 31):
        put(buf, far(chirps(3), u(.25, .55)), at + u(0, 1.5), u(.14, .24))
    return buf


def bed_night():
    d = 30
    buf = band(d, 100, 500) * breathing(d, 2) * .02
    for freq, every, level in ((4150, .52, .09), (4600, .71, .05), (3850, .93, .045), (5050, .63, .025)):
        chirp = np.concatenate([np.concatenate([swell(.018, freq, freq), np.zeros(n(.012))]) for _ in range(4)])
        steps = int(d / every)
        offset, rest = u(0, d), u(0, 6.28)
        for i in range(steps):
            if np.sin(i / steps * 2 * np.pi * 3 + rest) > -.55:
                put(buf, chirp, offset + i * d / steps, level * u(.8, 1))
    for _ in range(5):  # frogs at the edge of the lake
        at = u(0, d)
        for i in range(int(u(2, 5))):
            put(buf, far(swell(.16, 420, 520, harmonics=(1, .6, .4), vibrato=110, rate=34), .6), at + i * .34, .045)
    return buf


def bed_shore():
    d = 22
    buf = band(d, 120, 700) * breathing(d, 7, .8) * .05
    for i in range(16):
        length = u(.7, 1.4)
        lap = band(length, 400, u(1500, 3200)) * np.sin(np.pi * np.linspace(0, 1, n(length))) ** 3
        put(buf, lap, i * d / 16 + u(0, .6), u(.07, .16))
        put(buf, drop(u(350, 800)), i * d / 16 + u(.4, 1.1), u(.02, .08))
    return buf


def bed_deep():
    d = 34
    buf = band(d, 150, 800) * breathing(d, 3, .7) * .05 + band(d, 1500, 4500) * np.maximum(0, breathing(d, 5, .9)) * .012
    for at in (7.0, 26.0):  # a woodpecker a long way off
        for i in range(11):
            put(buf, far(knock(620, 70), .8), at + i * .062, .10 * (1 - i / 16))
    creak = swell(.9, 150, 190, harmonics=(1, .5, .35, .2), vibrato=25, rate=19)
    for at in (15.0, 31.0):
        put(buf, far(creak, .7), at, .03)
    return buf


def bed_clearing():
    d = 26
    buf = band(d, 700, 3200) * np.maximum(0, breathing(d, 3, .9)) * .035 + band(d, 150, 600) * breathing(d, 2) * .025
    for _ in range(7):
        put(buf, far(chirps(int(rng.integers(0, 3))), u(.4, .9)), u(0, d), u(.04, .1))
    return buf


# --- places -------------------------------------------------------------------

def place_fire():
    d = 20
    buf = band(d, 80, 600) * breathing(d, 9, .35) * .09
    for _ in range(230):
        length = u(.004, .02)
        put(buf, fade(band(length, u(900, 2500), u(4000, 9000)) * hit(length, 250, .0005), .0005, .002), u(0, d), u(.03, .3) ** 1.3)
    for _ in range(14):
        put(buf, knock(u(250, 600), 90, 1.2, 800, 5000), u(0, d), u(.1, .3))
    return buf


def place_stove():
    d = 20
    buf = band(d, 60, 320) * breathing(d, 11, .2) * .13
    for _ in range(45):
        put(buf, fade(band(.012, 700, 2600) * hit(.012, 300)), u(0, d), u(.04, .16))
    for _ in range(6):  # iron that ticks as it warms
        put(buf, note(u(1900, 2700), .2, 30), u(0, d), .035)
    return buf


def place_clock():
    buf = np.zeros(n(20))
    for i in range(20):
        put(buf, knock(1500 if i % 2 == 0 else 1150, 110, .3, 2000, 6000), i + .01, .28 if i % 2 == 0 else .22)
    return buf


def place_rain():
    d = 20
    buf = band(d, 400, 2600) * .07 * breathing(d, 5, .15)
    for _ in range(900):
        put(buf, knock(u(180, 520), 130, 1, 600, 3000), u(0, d), u(.02, .13))
    return buf


def place_greenhouse():
    d = 24
    buf = band(d, 200, 900) * breathing(d, 2, .3) * .012
    for at in (2.0, 5.5, 11.0, 12.3, 19.5):
        put(buf, echo(drop(u(700, 1300)), [(.05, .25)]), at, .16)
    for at in (8.0, 21.0):  # glass that settles
        put(buf, note(u(2900, 3600), .5, 14), at, .03)
    return buf


def place_pier():
    d = 24
    buf = band(d, 90, 420) * breathing(d, 8, .7) * .08
    for i in range(14):
        at = i * d / 14 + u(0, 1)
        gulp = sweep(.22, u(150, 260), u(320, 480)) * hit(.22, 16, .02)
        put(buf, fade(gulp), at, u(.08, .18))
        put(buf, fade(band(.5, 300, 1600) * np.sin(np.pi * np.linspace(0, 1, n(.5))) ** 3), at - .2, u(.04, .09))
    for at in (4.0, 13.5, 20.0):
        put(buf, knock(u(110, 160), 22, .2, 200, 900), at, .12)
    return buf


def place_cave():
    d = 24
    s = t(d)
    buf = band(d, 35, 180) * breathing(d, 3, .5) * .12
    for f, level in ((55, .09), (55.25, .07), (82.5, .03)):  # whole turns in 24 s: no seam
        buf += np.sin(2 * np.pi * f * s) * level * breathing(d, 2, .3)
    return buf


# --- deeds --------------------------------------------------------------------

def gain_wood():
    return shot(.4, (0, knock(330, 34, .3), 1), (.07, knock(415, 40, .2), .7))


def gain_stone():
    return shot(.35, (0, knock(900, 80, 1.0, 1200, 5000), 1), (.06, knock(1180, 90, .8, 1500, 6000), .6))


def gain_plant():
    return shot(.45, (0, rustle(.3), .8), (.05, swell(.14, 520, 700), .35))


def gain_glass():
    return shot(.8, (0, note(1760, .7, 7, (1, .4, .2)), 1), (.06, note(2637, .6, 9, (1, .3)), .5))


def gain_soft():
    return shot(.5, (0, note(587.3, .45, 8), 1), (.0, rustle(.18, 800, 4000, 5), .3))


def hit_chop(f):
    return shot(.45, (0, knock(f, 26, .8, 300, 3500), 1), (0, knock(f * 2.7, 70, 1.3, 1500, 6000), .5),
                (.03, rustle(.25, 1200, 5000, 6), .18))


def hit_mine(f):
    return echo(shot(.45, (0, knock(f, 45, 1.2, 1500, 7000), 1), (0, note(f * 2.4, .35, 18, (1, .5)), .35),
                     (.05, rustle(.3, 900, 4000, 9), .2)), [(.09, .15)])


def log_fall():
    creak = swell(.9, 130, 240, harmonics=(1, .6, .4, .3), vibrato=38, rate=23)
    return shot(2.2, (0, creak, .35), (.55, rustle(.7, 1000, 6000, 26), .5),
                (1.15, knock(75, 9, .9, 60, 900), 1), (1.3, knock(105, 16, .6, 100, 1200), .6),
                (1.2, rustle(.8, 700, 4000, 22), .35))


def tree_crack():
    creak = swell(.7, 90, 170, harmonics=(1, .7, .5, .3), vibrato=30, rate=31)
    return shot(1.0, (0, knock(310, 30, 1.4, 700, 6000), 1), (.07, knock(240, 34, 1.2, 600, 5000), .7),
                (.16, knock(410, 45, 1.0, 900, 6500), .45), (.12, creak, .4))


def tree_thump():
    return shot(1.8, (0, knock(55, 7, .8, 40, 500), 1), (.01, knock(82, 11, .9, 60, 1200), .8),
                (.02, rustle(1.2, 600, 4500, 44), .5), (.24, knock(64, 14, .5, 50, 600), .45),
                (.3, rustle(.9, 1500, 6000, 18), .25))


def cook():
    d = 5.0
    sizzle = band(d, 2500, 8000) * np.minimum(1, t(d) / .3) * np.exp(-t(d) * .5) * .4
    bubbles = np.zeros(n(d))
    for _ in range(70):
        put(bubbles, drop(u(160, 420)), u(.6, 4.2), u(.15, .5))
    return fade(sizzle + bubbles * np.minimum(1, (d - t(d)) / 1.2), .02, .6)


def craft():
    scrape = band(.28, 900, 3800) * np.sin(np.pi * np.linspace(0, 1, n(.28))) ** 2
    return shot(1.6, (0, knock(420, 40), .7), (.22, knock(380, 40), .6), (.45, scrape, .5), (.8, scrape, .45),
                (1.15, knock(500, 30, .4), .9))


def build():
    stroke = band(.3, 1100, 4200) * (.6 + .4 * np.sin(2 * np.pi * 75 * t(.3))) * np.sin(np.pi * np.linspace(0, 1, n(.3)))
    parts = [(i * .34, knock(210 + 12 * (i % 2), 30, .8), 1) for i in range(3)]
    parts += [(1.15 + i * .36, stroke, .55 if i % 2 == 0 else .4) for i in range(4)]
    parts += [(2.75, knock(230, 26, .8), .9)]
    for i, f in enumerate((146.8, 220, 293.7, 370, 440)):  # D major, rolled
        parts.append((3.15 + i * .07, note(f, 2.8, 1.3), .42))
    return shot(6.0, *parts)


def paper():
    a = band(.22, 1800, 7500) * np.sin(np.pi * np.linspace(0, 1, n(.22))) ** 2
    return shot(.6, (0, a, .45), (.12, rustle(.34, 2200, 8000, 16), .8))


def find():
    return echo(shot(1.8, (0, note(440, 1.4, 2.6), .8), (.24, note(587.3, 1.5, 2.2), 1)), [(.17, .18)])


def sow():
    return shot(.8, (0, knock(130, 30, 1, 200, 1200), .7), (.18, rustle(.4, 2000, 7000, 22), .5))


def pour():
    d = 1.6
    stream = band(d, 700, 4200) * np.sin(np.pi * np.linspace(0, 1, n(d))) ** .8 * (1 + .3 * np.sin(2 * np.pi * 13 * t(d))) * .35
    for _ in range(40):
        put(stream, drop(u(500, 1500)), u(.1, 1.4), u(.05, .2))
    return fade(stream, .1, .25)


def harvest():
    return shot(.8, (0, rustle(.35, 1200, 6000), .8), (.2, sweep(.12, 180, 420) * hit(.12, 30), .7), (.28, rustle(.3), .4))


def tool_out():
    return shot(.4, (0, rustle(.24, 500, 2600, 9), .7), (.17, knock(640, 70, .5), .4))


def tool_in():
    return shot(.4, (0, knock(300, 60, .4), .35), (.05, rustle(.28, 350, 1800, 9), .7))


def cast():
    s = t(.45)
    whoosh = (band(.45, 500, 1800) * (1 - s / .45) + band(.45, 1800, 6000) * (s / .45)) * np.sin(np.pi * s / .45) ** 3
    ticks = [(.3 + i * .035 * (1 + i * .06), knock(2400, 260, .2, 3000, 7000), .14) for i in range(10)]
    return shot(1.0, (0, whoosh, 1), *ticks)


def reel():
    return shot(.8, *[(i * .08, knock(1900 + 90 * (i % 2), 190, .5, 2500, 7000), u(.6, 1)) for i in range(9)])


def fish_on():
    return shot(1.0, (0, drop(380), .9), (.14, drop(520), 1), (.2, splash(.5, .4), .5), (.34, note(880, .55, 7), .45))


def line_gone():
    twang = sweep(.35, 620, 180, harmonics=(1, .5, .2), vibrato=30, rate=28) * hit(.35, 9)
    return shot(1.0, (0, knock(1500, 90, 1), .6), (0, fade(twang), .8), (.3, drop(240), .5))


def lit():
    strike = band(.25, 2000, 8000) * np.sin(np.pi * np.linspace(0, 1, n(.25))) * (.5 + .5 * np.sin(2 * np.pi * 90 * t(.25)))
    catch = band(1.2, 100, 1400) * np.minimum(1, t(1.2) / .35) * np.exp(-t(1.2) * 2.5)
    return shot(1.7, (0, strike, .5), (.3, catch, .9), (.8, knock(500, 90, 1.2, 1000, 5000), .25), (1.2, knock(420, 90, 1.2, 900, 4000), .18))


def cave_drop():
    return echo(shot(.25, (0, drop(u(800, 1000)), 1)), [(.19, .42), (.41, .22), (.68, .11), (.97, .05)], .3)


def radio():
    d = 4.6
    parts, at = [], .5
    scale = (392, 440, 523.3, 587.3, 659.3)
    while at < d - .8:
        length = u(.09, .2)
        f = float(rng.choice(scale))
        parts.append((at, swell(length, f, f * u(.92, 1.1), harmonics=(1, .5, .45, .25)), .5))
        at += length + (u(.25, .45) if rng.random() < .2 else u(.01, .05))
    buf = shot(d, (0, knock(700, 90, 1), .5), *parts)
    buf += band(d, 1000, 4000) * .03 * np.minimum(1, (d - t(d)) / .4)
    size = len(buf)
    f = np.fft.rfftfreq(size, 1 / R)  # through a small old speaker
    return np.fft.irfft(np.fft.rfft(buf) * ((f > 320) & (f < 3200)), size)


# --- animals ------------------------------------------------------------------

def owl():
    hoo = lambda s: swell(s, 380, 345, harmonics=(1, .1))
    return far(shot(2.4, (0, hoo(.55), 1), (.95, hoo(.24), .7), (1.3, hoo(.75), 1)), .5)


def duck():
    def quack(s):
        x = sweep(s, 330, 260, harmonics=(.3, .5, 1, .9, .7, .5, .35, .2), vibrato=18, rate=45)
        return fade(x * hit(s, 9, .02), .01, .05)
    return far(shot(1.2, (0, quack(.22), 1), (.32, quack(.18), .7), (.58, quack(.16), .45)), .25)


def deer_step():
    parts = []
    for i, at in enumerate((0, .42, .9)):
        parts += [(at, knock(95, 40, .5, 150, 900), .8 - .12 * i), (at + .02, rustle(.22, 1500, 5000, 7), .35)]
    return shot(1.4, *parts)


def deer_snort():
    def blow(s):
        return band(s, 250, 2200) * (.55 + .45 * np.sin(2 * np.pi * 34 * t(s))) * hit(s, 9, .025)
    return far(shot(1.1, (0, fade(blow(.4)), 1), (.55, fade(blow(.25)), .5)), .3)


def fox_yip():
    def yip(s, f):
        x = sweep(s, f, f * 1.1, harmonics=(1, .55, .3, .12), bend=f * .55)
        return x * np.sin(np.pi * np.linspace(0, 1, len(x))) ** .8
    return far(shot(1.0, (0, yip(.13, 760), 1), (.27, yip(.16, 820), .85)), .45)


def bear_growl():
    d = 1.8
    x = sweep(d, 82, 64, harmonics=(1, .8, .65, .45, .35, .25, .15), vibrato=6, rate=11)
    rough = .6 + .4 * np.sin(2 * np.pi * 27 * t(d) + 2 * np.sin(2 * np.pi * 3 * t(d)))
    env = np.sin(np.pi * np.linspace(0, 1, len(x))) ** .7
    return far(fade((x * rough + band(d, 90, 500) * .8) * env, .1, .2), .7)


BEDS = dict(dawn=bed_dawn, noon=bed_noon, evening=bed_evening, night=bed_night, shore=bed_shore,
            deep=bed_deep, clearing=bed_clearing)
PLACES = dict(fire=place_fire, stove=place_stove, clock=place_clock, rain=place_rain,
              greenhouse=place_greenhouse, pier=place_pier, cave=place_cave)
SHOTS = dict(gain_wood=gain_wood, gain_stone=gain_stone, gain_plant=gain_plant, gain_glass=gain_glass,
             gain_soft=gain_soft, chop_1=lambda: hit_chop(150), chop_2=lambda: hit_chop(172),
             mine_1=lambda: hit_mine(820), mine_2=lambda: hit_mine(960), log_fall=log_fall, cook=cook,
             craft=craft, build=build, paper=paper, find=find, sow=sow, water=pour, harvest=harvest,
             tool_out=tool_out, tool_in=tool_in, cast=cast, splash=splash, reel=reel, fish_on=fish_on,
             line_gone=line_gone, lit=lit, drop=cave_drop, radio=radio, owl=owl, duck=duck,
             deer_step=deer_step, deer_snort=deer_snort, fox_yip=fox_yip, bear_growl=bear_growl,
             tree_crack=tree_crack, tree_thump=tree_thump)


def save(folder, name, x, loop):
    x = np.asarray(x, dtype=float)
    if loop:
        # Beds and places sit at one loudness; the game's Mix sets how much of each is heard.
        x = x - x.mean()
        x *= min(.055 / (np.sqrt(np.mean(x * x)) + 1e-9), .7 / np.abs(x).max())
    else:
        x = fade(x, .001, .03)
        x *= .6 / np.abs(x).max()
    data = (np.clip(x, -1, 1) * 32767).astype("<i2").tobytes()
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", str(R), "-ac", "1", "-i", "-",
                    "-c:a", "libvorbis", "-q:a", "3", "-map_metadata", "-1", "-fflags", "+bitexact",
                    "-flags:a", "+bitexact", os.path.join(folder, name + ".ogg")], input=data, check=True)


def main():
    folder = sys.argv[1]
    os.makedirs(folder, exist_ok=True)
    for kind, made, loop in (("bed_", BEDS, True), ("at_", PLACES, True), ("", SHOTS, False)):
        for name, make in made.items():
            save(folder, kind + name, make(), loop)
    total = sum(os.path.getsize(os.path.join(folder, f)) for f in os.listdir(folder) if f.endswith(".ogg"))
    print(f"{len(BEDS) + len(PLACES) + len(SHOTS)} files, {total / 1e6:.2f} MB")


if __name__ == "__main__":
    main()
