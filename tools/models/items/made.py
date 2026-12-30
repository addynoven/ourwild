"""Food, made goods, finds and the things one carries."""
import math

from kit import Model, rng, rgb, step, add, sub, mul, norm, cross, bezier, lerp, TAU
from nature import carrot, potato_body, tomato_body, herb_mint, GREEN, GREEN_D, GREEN_L, BARK, PALE, STRING

CLAY, CLAY_D = rgb("#b5603a"), rgb("#7d3a26")
WOOD, WOOD_D = rgb("#a86f3d"), rgb("#754626")
PAPER, INK = rgb("#efe0b6"), rgb("#4a3626")
BRASS, BRASS_D = rgb("#e0a93a"), rgb("#9a6a1e")
IRON = rgb("#4d5260")


def bowl(m, r, h, outer, inner, rim, y=0.0, n=18):
    """A thick-walled bowl standing on y."""
    prof = [(r * .48, 0), (r * .55, h * .1), (r * .86, h * .45), (r * 1.0, h), (r * .91, h * 1.01), (r * .8, h * .55), (r * .5, h * .34)]
    cols = [outer, outer, outer, rim, inner, inner]
    m.lathe([(a, y + b) for a, b in prof], lambda k, i: step(cols[k], 0.06), n, wob=0.018, cap_col=(outer, inner))


def liquid(m, r, y, col, n=14):
    m.lathe([(r, y - 0.006), (r, y), (r * .6, y + 0.0015)], col, n, spread=0.04)


def leaflet(m, at, yaw, size, col):
    m.leaf(at, add(at, (size * math.cos(yaw), size * .18, size * math.sin(yaw))), size * .6, col)


def fish_shape(m, long, high, thick, back, side, belly, at=(0, 0, 0), stripes=None, spots=None, fin=None, tail_fork=1.0, snout=1.0, marks=None):
    """A lofted fish along x, head at +x, its flank towards +z."""
    start = m.mark()
    st = [(-0.34, .12, .1), (-0.22, .32, .3), (-0.05, .80, .75), (0.14, 1.0, 1.0), (0.30, .86, .95), (0.42, .56, .7), (0.5, .08, .1)]
    n = 10
    rings = []
    for x, hk, tk in st:
        rings.append([(x * long * (snout if x > .45 else 1), high / 2 * hk * math.sin(TAU * i / n), thick / 2 * tk * math.cos(TAU * i / n)) for i in range(n)])

    def col(k, i):
        s = math.sin(TAU * (i + .5) / n)
        if s > 0.55:
            return step(back, 0.08)
        if s < -0.45:
            return step(belly, 0.05)
        if stripes and k in (2, 4) and s > -0.2:
            return step(stripes, 0.06)
        return step(side, 0.08)

    m.rings(rings, col)
    fc = fin or back
    tx = -0.34 * long
    for s in (1, -1):
        m.leaf((tx + 0.012 * long, 0, 0), (tx - long * .17, s * high * .46 * tail_fork, 0), high * .36, fc, up=(0, 0, 1))
    m.leaf((tx + 0.02 * long, 0, 0), (tx - long * .11, 0, 0), high * .42, fc, up=(0, 0, 1))
    m.leaf((long * .06, high * .45, 0), (-long * .1, high * .84, 0), long * .13, fc, up=(0, 0, 1), teeth=3)
    m.leaf((-long * .08, -high * .36, 0), (-long * .2, -high * .62, 0), long * .09, fc, up=(0, 0, 1))
    for s in (1, -1):
        m.leaf((long * .22, -high * .16, s * thick * .44), (long * .1, -high * .34, s * thick * .72), high * .22, fc, up=(0, 0, s))
        e = (long * .37, high * .1, s * thick * .36)
        for rr, c, lift in ((high * .1, rgb("#f4e7b0"), .0006), (high * .055, rgb("#14141c"), .0012)):
            m.patch([add(e, (rr * math.cos(TAU * j / 7), rr * math.sin(TAU * j / 7), s * lift)) for j in range(7)], c, up=(0, 0, s))
        m.line([(long * .27, high * .3, s * (thick * .47 + .001)), (long * .235, 0, s * (thick * .5 + .001)), (long * .27, -high * .24, s * (thick * .45 + .001))], high * .045, rgb("#4a3a34"), up=(0, 0, s))
        if spots:
            for x, y in ((-.14, .12), (-.02, -.02), (.03, .2), (.12, .08), (-.2, -.02), (.17, .25), (.1, -.12), (-.07, .15)):
                p = (long * x, high * y, s * (thick * (.5 if x > -.1 else .34) + .0008))
                rr = high * .05
                m.patch([add(p, (rr * math.cos(TAU * j / 5), rr * math.sin(TAU * j / 5), 0)) for j in range(5)], spots, up=(0, 0, s))
        if marks:
            for x in marks:
                t = thick * (.5 if x > -.05 else .36) + .002
                m.line([(long * (x + .045), high * .3, s * t * .86), (long * x, 0, s * t * 1.04), (long * (x - .045), -high * .28, s * t * .86)], high * .085, rgb("#3a1a0c"), up=(0, 0, s))
    m.move(start, at)


def grilled_fish(m):
    m.prism([(-0.15, -0.078), (0.09, -0.088), (0.115, -0.03), (0.17, -0.022), (0.172, 0.022), (0.115, 0.03), (0.09, 0.086), (-0.15, 0.08), (-0.166, 0.0)],
            0.0, 0.022, WOOD, bevel=0.006, side=WOOD_D)
    for z in (-0.04, 0.025):
        m.line([(-0.14, 0.0224, z), (0.0, 0.0224, z + 0.008), (0.085, 0.0224, z)], 0.003, WOOD_D)
    start = m.mark()
    fish_shape(m, 0.24, 0.092, 0.042, rgb("#8a3f14"), rgb("#df8a2c"), rgb("#f4c064"), marks=(-.14, .0, .13), fin=rgb("#6b2e10"))
    m.move(start, (-0.012, 0.042, -0.012), pitch=-90)
    for x, z, a in ((0.02, 0.052, 0.3), (0.045, 0.055, 1.5), (-0.005, 0.05, 2.7), (0.03, 0.06, -0.7)):
        leaflet(m, (x, 0.028, z), a, 0.04, GREEN)
    m.sweep([(-0.04, 0.026, 0.05), (0.0, 0.028, 0.056), (0.05, 0.03, 0.055)], 0.0022, GREEN_D, 4)
    # a slice of lemon
    m.lathe([(0.03, 0.022), (0.031, 0.031)], rgb("#f2cf2c"), 12, at=(-0.09, 0, 0.042), cap_col=(None, rgb("#fbe98a")))
    for i in range(6):
        a = TAU * i / 6
        m.patch([(-0.09, 0.0316, 0.042)] + [(-0.09 + 0.025 * math.cos(a + d), 0.0316, 0.042 + 0.025 * math.sin(a + d)) for d in (0.08, 0.92)], rgb("#f6d94a"))


def jar(m, r, h, fill_col, fill_h):
    """Contents standing inside a see-through jar; origin at the jar's middle."""
    m.lathe([(r * .78, -h / 2 + .006), (r * .93, -h / 2 + .016), (r * .93, -h / 2 + fill_h), (r * .5, -h / 2 + fill_h + .004)], fill_col, 14, spread=0.09)
    m.lathe([(r * .82, -h / 2), (r, -h / 2 + .012), (r, h / 2 - .02), (r * .74, h / 2 - .006), (r * .74, h / 2 + .006)],
            rgb("#b8dce8"), 14, mat="Glass", smooth=True, caps=(True, False), spread=0)
    for i in (2, 3):  # two bright strokes, so the glass reads
        a = TAU * i / 14 + 0.12
        m.line([((r + .0006) * math.cos(a), -h / 2 + .018, (r + .0006) * math.sin(a)), ((r + .0006) * math.cos(a), h / 2 - .028, (r + .0006) * math.sin(a))],
               0.0035 if i == 2 else 0.0017, rgb("#f4fdff"), up=(math.cos(a), 0, math.sin(a)))


def berry_jam(m):
    jar(m, 0.044, 0.105, rgb("#b01840"), 0.072)
    red, white = rgb("#d63a34"), rgb("#f6ead2")
    top = 0.0525
    m.lathe([(0.049, top - .008), (0.042, top + .006), (0.038, top + .016), (0.02, top + .022), (0.003, top + .023)],
            lambda k, i: red if (i // 2 + k) % 2 else white, 16, shape=lambda k, i, a: 1 + (.13 if i % 2 else -.04) * (k == 0), cap_col=(red, red))
    m.lathe([(0.0405, top + .002), (0.043, top + .007), (0.039, top + .012)], STRING, 16)
    for s in (-1, 1):
        m.sweep([(s * .004, top + .008, .042), (s * .018, top - .006, .050), (s * .022, top - .024, .048)], [0.0022, 0.002, 0.0008], STRING, 4)
    m.patch([(math.sin(a) * .0447, y, math.cos(a) * .0447) for a, y in ((-.55, -.03), (0, -.033), (.55, -.03), (.55, .008), (0, .012), (-.55, .008))], white, up=(0, 0, 1))
    for x, y in ((-.007, -.008), (.008, -.006), (0, -.019)):
        m.patch([(x + .0075 * math.cos(TAU * j / 7), y + .0075 * math.sin(TAU * j / 7), .0456) for j in range(7)], rgb("#8c1038"), up=(0, 0, 1))
    m.patch([(0, .0, .0458), (.012, .008, .0458), (.001, .007, .0458)], GREEN, up=(0, 0, 1))


def spoon(m, a, b):
    d = norm(sub(b, a))
    m.sweep([a, lerp(a, b, 0.5), b], [0.0055, 0.0045, 0.006], PALE, 6, flat=0.6)
    m.sweep([sub(a, mul(d, 0.03)), sub(a, mul(d, 0.012)), a], [0.008, 0.014, 0.005], PALE, 7, flat=0.35)


def mushroom_soup(m):
    bowl(m, 0.08, 0.058, WOOD, rgb("#c58a50"), rgb("#d9a066"))
    liquid(m, 0.069, 0.047, rgb("#e3c58c"))
    for x, z, a in ((-0.028, 0.012, 20), (0.022, -0.022, -55), (0.024, 0.026, 130)):
        start = m.mark()
        out = [(-0.022, 0.0), (-0.017, 0.012), (-0.004, 0.018), (0.012, 0.014), (0.02, 0.0), (0.006, -0.002), (0.005, -0.018), (-0.007, -0.018), (-0.007, -0.002)]
        m.prism(out, 0.0, 0.006, rgb("#f4e2bc"), side=rgb("#8a4a1f"))
        m.line([(-0.015, 0.0064, 0.002), (0.0, 0.0064, 0.004), (0.014, 0.0064, 0.002)], 0.0035, rgb("#b9804a"))
        m.move(start, (x, 0.0465, z), yaw=a)
    for i in range(3):
        leaflet(m, (-0.004, 0.051, -0.004), i * 2.1 + .5, 0.022, GREEN)
    spoon(m, (0.045, 0.052, 0.018), (0.125, 0.092, 0.05))


def fish_stew(m):
    bowl(m, 0.082, 0.06, rgb("#3f4658"), rgb("#5a6478"), rgb("#8b97ac"))
    liquid(m, 0.071, 0.048, rgb("#c4461c"))
    for x, z, a in ((-0.03, -0.014, 25), (0.016, 0.028, -40)):
        start = m.mark()
        m.box(-0.019, 0.019, -0.006, 0.012, -0.015, 0.015, rgb("#f2e2cc"), bevel=0.005, jit=0.003)
        m.patch([(-0.015, 0.0125, -0.011), (0.015, 0.0125, -0.011), (0.015, 0.0125, -0.003), (-0.015, 0.0125, -0.003)], rgb("#7d8a9c"))
        m.move(start, (x, 0.05, z), yaw=a, roll=8)
    for x, z, t in ((0.03, -0.022, 14), (-0.022, 0.032, -12)):
        start = m.mark()
        m.lathe([(0.016, 0.0), (0.0165, 0.007)], rgb("#f28a1e"), 10, cap_col=(None, rgb("#ffac3a")))
        m.patch([(0.007 * math.cos(TAU * j / 7), 0.0074, 0.007 * math.sin(TAU * j / 7)) for j in range(7)], rgb("#ffc966"))
        m.move(start, (x, 0.047, z), roll=t)
    m.blob((0.04, 0.053, 0.01), (0.017, 0.012, 0.015), rgb("#e8c26a"), 0.18, 0)
    for i in range(4):
        leaflet(m, (0.0, 0.056, 0.0), i * 1.6, 0.022, GREEN_L)


def herb_tea(m):
    """A clay cup on a small saucer, held by the handle: origin in the handle."""
    start = m.mark()
    bowl(m, 0.068, 0.016, CLAY_D, CLAY, rgb("#d08a5a"), n=18)
    outer = [(0.03, 0.009), (0.04, 0.02), (0.044, 0.05), (0.043, 0.078), (0.037, 0.079), (0.035, 0.05), (0.025, 0.04)]
    cols = [rgb("#3e7c82"), rgb("#3e7c82"), rgb("#4e949a"), rgb("#e8d8b4"), rgb("#c9b48a"), rgb("#c9b48a")]
    m.lathe(outer, lambda k, i: step(cols[k], 0.05), 16, wob=0.012)
    liquid(m, 0.0358, 0.068, rgb("#d9a01e"), 14)
    m.sweep([(0.04, 0.066, 0), (0.062, 0.068, 0), (0.07, 0.05, 0), (0.06, 0.033, 0), (0.04, 0.03, 0)], [0.0065, 0.006, 0.0058, 0.0055, 0.006], rgb("#3e7c82"), 7, flat=1.4)
    for a in (0.4, 2.6):
        m.leaf((-0.004, 0.071, 0.002), (-0.004 + .027 * math.cos(a), 0.074, 0.002 + .027 * math.sin(a)), 0.017, GREEN, teeth=3)
    m.move(start, (-0.064, -0.048, 0))


def plate(m, r, col, rim):
    m.lathe([(r * .55, 0), (r * .68, .004), (r, .018), (r * .93, .019), (r * .68, .01), (r * .1, .01)],
            lambda k, i: step([col, col, rim, rim, col][k], 0.05), 20, wob=0.015, cap_col=(col, col))


def baked_potato(m):
    plate(m, 0.09, rgb("#5c7896"), rgb("#8fabc4"))
    skin, flesh = rgb("#a96a2c"), rgb("#f6d77a")
    for s in (-1, 1):
        start = m.mark()
        prof = [(-0.062, .3), (-0.048, .72), (-0.018, 1.0), (0.02, .98), (0.05, .72), (0.064, .28)]
        n = 9
        rings = []
        for x, k in prof:
            ring = [(x, -0.033 * k * math.sin(math.pi * i / (n - 3)), 0.027 * k * math.cos(math.pi * i / (n - 3))) for i in range(n - 2)]
            ring += [(x, 0.006 * k, -0.012 * k), (x, 0.008 * k, 0.013 * k)]
            rings.append(ring)
        m.rings(rings, lambda k, i: step(skin if i < n - 3 else flesh, 0.08), cap_col=(skin, skin))
        m.move(start, (0, 0.044, s * 0.026), pitch=s * 30)
    m.blob((0, 0.038, 0), (0.05, 0.013, 0.016), flesh, 0.22, 1, spread=0.07)
    start = m.mark()
    m.box(-0.016, 0.016, 0.0, 0.015, -0.012, 0.012, rgb("#ffe35a"), bevel=0.005, jit=0.0015)
    m.move(start, (0.006, 0.047, 0.0), yaw=32, roll=-6)
    for x, z in ((-.035, .006), (-.022, -.008), (.032, .004), (.044, -.006), (-.008, .014), (.02, -.012)):
        m.sweep([(x - .005, .051, z), (x + .005, .053, z + .003)], 0.0022, GREEN, 4)


def berry_pie(m):
    tin, crust, gold = rgb("#8c96a8"), rgb("#d9953f"), rgb("#f0b85c")
    m.lathe([(0.082, 0.0), (0.104, 0.038), (0.11, 0.04), (0.106, 0.043), (0.096, 0.04)], tin, 22, cap_col=(tin, tin))
    m.lathe([(0.098, 0.038), (0.101, 0.052), (0.093, 0.058), (0.083, 0.05), (0.08, 0.042)], lambda k, i: step(gold if k in (1, 2) and i % 2 else crust, 0.06), 20,
            shape=lambda k, i, a: 1 + (0.035 if i % 2 else -0.025), caps=(False, False))
    m.lathe([(0.084, 0.038), (0.084, 0.046), (0.05, 0.053), (0.004, 0.055)], lambda k, i: step(rgb("#8a1438"), 0.22), 16)
    for x, z in ((-.03, -.012), (.012, .032), (.036, -.03), (-.012, .056), (-.052, .03), (.052, .014), (.004, -.052)):
        m.blob((x, 0.051, z), (0.01, 0.008, 0.01), rgb("#c01c48"), 0.1, 0, spread=0.25)
    for turn in (35, -55):
        for off in (-0.046, 0.0, 0.046):
            half = math.sqrt(0.088 ** 2 - off ** 2)
            start = m.mark()
            y = 0.058 + (0.0035 if turn > 0 else 0)
            path = [(-half, y - .012, off), (-half * .55, y, off), (0, y + .004, off), (half * .55, y, off), (half, y - .012, off)]
            m.sweep(path, 0.0105, gold if turn < 0 else crust, 4, flat=0.34)
            m.move(start, yaw=turn)


def salad(m):
    bowl(m, 0.09, 0.055, rgb("#d9a66a"), rgb("#b98248"), rgb("#f0c68a"))
    m.blob((0, 0.035, 0), (0.07, 0.016, 0.07), GREEN_D, 0.2, 1)
    for i in range(13):
        a = TAU * i / 13 * 1.0 + (i % 2) * .2
        r = 0.02 + 0.012 * (i % 3)
        col = (rgb("#7dbb3c"), rgb("#a9d24e"), rgb("#4f9636"), rgb("#8a3a62"))[i % 4 if i % 5 else 0]
        base = (r * .3 * math.cos(a), 0.045, r * .3 * math.sin(a))
        m.leaf(base, ((r + .055) * math.cos(a), 0.062 + (i % 3) * .008, (r + .055) * math.sin(a)), 0.045, col, teeth=4, curl=0.2)
    for x, z, yaw in ((-0.028, 0.018, 30), (0.032, -0.014, 200), (-0.004, -0.034, 110)):
        start = m.mark()
        m.sweep([(-0.022, 0, 0), (-0.012, 0.009, 0), (0.008, 0.01, 0), (0.022, 0, 0)], [0.0, 0.013, 0.013, 0.0], rgb("#e23a22"), 6, flat=0.8)
        m.patch([(-0.016, 0.0165, -0.002), (0.002, 0.0205, -0.008), (0.016, 0.0165, 0.001), (0.0, 0.0205, 0.007)], rgb("#ff9a62"))
        m.move(start, (x, 0.063, z), yaw=yaw)
    for x, z, t in ((0.018, 0.028, 18), (0.008, 0.004, -14)):
        start = m.mark()
        m.lathe([(0.015, 0.0), (0.0155, 0.005)], rgb("#f28a1e"), 9, cap_col=(None, rgb("#ffb23e")))
        m.move(start, (x, 0.068, z), roll=t, pitch=-t)


# ---------------------------------------------------------------- made goods

def plank(m):
    out = [(-0.24, -0.052), (-0.1, -0.056), (0.11, -0.05), (0.232, -0.054), (0.24, -0.02), (0.228, 0.004), (0.244, 0.022), (0.236, 0.052), (0.05, 0.056), (-0.12, 0.05), (-0.238, 0.055), (-0.244, 0.0)]
    m.prism(out, -0.012, 0.012, rgb("#dba45e"), bevel=0.004, side=rgb("#a86f3d"), spread=0.03)
    dark = rgb("#9c6430")
    for z, k in ((-0.03, 1), (-0.008, -1), (0.018, 1), (0.036, -1)):
        m.line([(-0.225, .0123, z), (-0.11, .0123, z + .006 * k), (0.02, .0123, z - .002), (0.12, .0123, z + .007 * k), (0.215, .0123, z)], 0.0028, dark)
    for x, z, r in ((-0.07, 0.004, 0.016), (0.14, -0.022, 0.011)):
        for k, c in ((1.0, rgb("#8a5226")), (0.5, rgb("#5a3018"))):
            m.patch([(x + r * 1.5 * k * math.cos(TAU * j / 8), .0126 + (1 - k) * .001, z + r * k * math.sin(TAU * j / 8)) for j in range(8)], c)
    for x, z, l in ((-0.239, 0.026, -0.03), (0.236, -0.034, 0.026), (0.234, 0.036, 0.018)):
        m.sweep([(x, 0.004, z), (x + l * 0.5, 0.006, z + 0.002), (x + l, 0.004, z + 0.004)], [0.007, 0.004, 0.0], rgb("#c88c4c"), 5)
    for x, s in ((-0.2438, -1), (0.2418, 1)):
        for r in (0.008, 0.017, 0.027):
            m.line([(x + s * 0.0006, -0.008 + 0.014 * math.sin(math.pi * k / 4), r * math.cos(math.pi * k / 4)) for k in range(5)], 0.0016, dark, up=(s, 0, 0))
    for x in (-0.205, 0.205):
        for z in (-0.028, 0.028):
            m.patch([(x + .004 * math.cos(TAU * j / 5), .0128, z + .004 * math.sin(TAU * j / 5)) for j in range(5)], IRON)


def rope(m):
    a_col, b_col = rgb("#d5ac68"), rgb("#a87c42")
    turns, per = 3, 15
    path = []
    for i in range(turns * per + 1):
        a = TAU * i / per
        t = i / (turns * per)
        r = 0.078 - 0.008 * math.sin(t * 9)
        path.append((r * math.cos(a) * 1.06, -0.024 + 0.048 * t + 0.003 * math.sin(a * 2.7), r * math.sin(a)))
    path = [(path[0][0] + 0.02, path[0][1] - 0.004, -0.065), (path[0][0] + 0.006, path[0][1], -0.032)] + path + [(0.098, 0.026, 0.035), (0.11, 0.008, 0.07)]
    start = m.mark()
    m.sweep(path, 0.0115, a_col, 6, twist=0.5)
    fs, mat, sm = m.parts[start]
    m.parts[start] = ([(p, step(a_col if i % 6 in (0, 1, 2) else b_col, 0.05)) for i, (p, _) in enumerate(fs)], mat, sm)
    for e, d in ((path[0], (0.014, 0, -0.012)), (path[-1], (0.008, -0.004, 0.022))):
        for k in (-1, 0, 1):
            m.sweep([e, add(e, add(d, (k * .007, k * .003, 0)))], [0.004, 0.0], b_col, 3)
    m.sweep([(0.064, -0.032, 0.004), (0.084, -0.038, 0.004), (0.1, 0.0, 0.004), (0.084, 0.036, 0.004), (0.062, 0.03, 0.004), (0.056, -0.004, 0.004), (0.064, -0.032, 0.004)], 0.0065, CLAY_D, 5)


def nail(m):
    steel = rgb("#8a93a6")
    for i, (at, yaw) in enumerate((((-0.014, 0, 0.0), -12), ((0.008, 0.001, 0.0), 9), ((0.0, 0.011, 0.004), 46))):
        start = m.mark()
        m.sweep([(0, 0, -0.05), (0, 0, -0.03), (0, 0, 0.042)], [0.0, 0.0042, 0.0052], steel, 4, spread=0.22)
        m.sweep([(0, 0, 0.04), (0, 0, 0.044), (0, 0, 0.051), (0, 0, 0.054)], [0.005, 0.0125, 0.0105, 0.003], IRON, 7, spread=0.25)
        for k in range(3):
            m.lathe([(0.0056, 0), (0.0056, 0.0018)], IRON, 6)
            m.parts[-1] = ([([(p[0], p[2] - 0.0, p[1] + 0.012 + k * 0.006) for p in reversed(pts)], c) for pts, c in m.parts[-1][0]], "Solid", False)
        m.move(start, at, yaw=yaw)


def glass(m):
    for k, (at, yaw) in enumerate((((0, 0, 0), 0), ((0.022, 0.018, -0.012), -9))):
        start = m.mark()
        out = [(-0.11, -0.082), (0.11, -0.082), (0.11, 0.05), (0.078, 0.082), (-0.11, 0.082)]
        m.prism(out, -0.004, 0.004, rgb("#9fd8e8"), mat="Glass", side=rgb("#5fc4d0"), spread=0.02)
        loop = [(x, 0.0046, z) for x, z in out]
        m.line(loop + loop[:1], 0.006, rgb("#cdf3f8"))
        if k:
            for x, w in ((-0.05, 0.016), (-0.018, 0.006)):
                m.patch([(x, .0048, .066), (x + w, .0048, .066), (x + w + .07, .0048, -.064), (x + .07, .0048, -.064)], rgb("#f4feff"), mat="Glass")
                m.line([(x + w / 2, .005, .066), (x + w / 2 + .07, .005, -.064)], w * .35, rgb("#ffffff"))
        m.move(start, at, yaw=yaw)
    for x, z, a, r in ((0.1, 0.09, 0.4, 0.024), (-0.085, -0.1, 2.0, 0.018), (0.132, -0.06, 4.1, 0.016), (-0.128, 0.05, 5.3, 0.014), (0.12, 0.03, 1.2, 0.009)):
        pts = [(x + r * math.cos(a + t), z + r * math.sin(a + t)) for t in (0.0, 2.3, 3.6)]
        m.prism(pts, -0.004, 0.003, rgb("#cdf3f8"), mat="Glass", side=rgb("#5fc4d0"), bevel=0.0015)
    for k in range(10):  # crumbs of glass along the near edge
        x, z = -0.1 + 0.023 * k, -0.1 - 0.008 * (k % 3)
        m.prism([(x, z), (x + 0.007, z + 0.002), (x + 0.002, z + 0.007)], -0.004, -0.001, rgb("#e4fbff"), mat="Glass")


def lamp_oil(m):
    m.lathe([(0.034, -0.054), (0.042, -0.044), (0.044, -0.004), (0.043, 0.012), (0.02, 0.016)], rgb("#f0a019"), 8, spread=0.14)
    m.lathe([(0.04, -0.06), (0.049, -0.05), (0.049, 0.018), (0.04, 0.036), (0.018, 0.05), (0.015, 0.072), (0.021, 0.077), (0.021, 0.083)],
            rgb("#bfe0e8"), 8, mat="Glass", caps=(True, False), spread=0.03)
    m.lathe([(0.014, 0.074), (0.0175, 0.096), (0.012, 0.099)], rgb("#9c6a3a"), 8)
    m.lathe([(0.017, 0.056), (0.019, 0.061), (0.017, 0.066)], STRING, 10)
    m.sweep([(0.017, 0.061, 0.006), (0.034, 0.05, 0.02), (0.042, 0.028, 0.03)], 0.002, STRING, 4)
    for a, w in ((math.radians(112), 0.006), (math.radians(57), 0.0022)):
        m.line([(0.0465 * math.cos(a), y, 0.0465 * math.sin(a)) for y in (-0.044, 0.012)], w, rgb("#fff4d0"), up=(math.cos(a), 0, math.sin(a)))
    pts = [(x, y, 0.047) for x, y in ((-.016, -.036), (.016, -.036), (.016, -.006), (-.016, -.006))]
    m.patch(pts, PAPER, up=(0, 0, 1))
    m.patch([(0, -.01, .0475), (.008, -.025, .0475), (0, -.032, .0475), (-.008, -.025, .0475)], rgb("#e0461a"), up=(0, 0, 1))


def cloth(m):
    blue, blue_d, cream = rgb("#3f6fb0"), rgb("#2c5088"), rgb("#f2e6c6")
    y = -0.034
    for k, (w, d, col) in enumerate(((0.095, 0.072, blue_d), (0.092, 0.07, blue), (0.088, 0.066, blue))):
        h = 0.022
        sect = [(-d, h * .2), (-d * .93, h * .9), (0.0, h), (d * .8, h * .96), (d, h * .62), (d * 1.015, h * .3), (d * .9, 0.0), (-d * .9, 0.0)]
        rings = []
        for x, s in ((-w, .9), (-w * .94, 1.0), (-w * .3, 1.06), (w * .35, .95), (w * .94, 1.02), (w, .88)):
            rings.append([(x + rng.uniform(-.003, .003), y + yy * s, z * (0.97 + 0.03 * s) + rng.uniform(-.0015, .0015)) for z, yy in sect])
        m.rings(rings, lambda kk, i: step(col, 0.05))
        y += h * 0.98
    for x, wd in ((0.042, 0.016), (0.066, 0.007)):
        m.patch([(x, y + .0015, -.061), (x + wd, y + .0015, -.061), (x + wd, y + .0018, .052), (x, y + .0018, .052)], cream)
        m.patch([(x, y + .0018, .052), (x + wd, y + .0018, .052), (x + wd, y - .008, .0665), (x, y - .008, .0665)], cream, up=(0, 1, 1))


# ---------------------------------------------------------------- finds

def blueprint(m):
    """A half unrolled sheet; the roll lies along x."""
    blue, deep, white = rgb("#2f66b8"), rgb("#1f4684"), rgb("#e8f2ff")
    n = 14
    for x, r in ((-0.135, .028), (0.135, .028)):
        pass
    rings = []
    for x, r in ((-0.14, .0275), (-0.138, .029), (0.0, .03), (0.138, .029), (0.14, .0275)):
        rings.append([(x, r * math.cos(TAU * i / n), -0.045 + r * math.sin(TAU * i / n)) for i in range(n)])
    m.rings(rings, lambda k, i: step(blue, 0.05), caps=(False, False))
    for x, s in ((-0.14, -1), (0.14, 1)):
        for r, c in ((.0275, white), (.0215, deep), (.015, white), (.009, deep), (.004, white)):
            m.patch([(x + s * (0.03 - r) * .08, r * math.cos(TAU * i / n), -0.045 + r * math.sin(TAU * i / n)) for i in range(n)], c, up=(s, 0, 0))
    sheet = [(-0.045, -0.029), (0.0, -0.0292), (0.04, -0.026), (0.078, -0.018)]
    for (z0, y0), (z1, y1) in zip(sheet, sheet[1:]):
        for up, dy in (((0, 1, 0), 0.0), ((0, -1, 0), -0.0012)):
            m.patch([(-0.138, y0 + dy, z0), (0.138, y0 + dy, z0), (0.138, y1 + dy, z1), (-0.138, y1 + dy, z1)], step(blue if up[1] > 0 else deep, 0.04), up=up)
    y = lambda z: (-0.0285 if z < 0.0 else -0.0285 + (z / 0.04) * 0.003 if z < 0.04 else -0.0255 + (z - .04) / .038 * .008) + 0.001
    def ln(pts, w=0.0026):
        m.line([(x, y(z), z) for x, z in pts], w, white)
    ln([(-0.09, -0.004), (-0.03, -0.004), (-0.03, 0.04), (-0.09, 0.04), (-0.09, -0.004)])
    ln([(-0.098, -0.004), (-0.06, -0.016), (-0.022, -0.004)])
    ln([(-0.07, 0.04), (-0.07, 0.018), (-0.052, 0.018), (-0.052, 0.04)])
    ln([(0.01, 0.0), (0.08, 0.0), (0.08, 0.04)]), ln([(0.01, 0.0), (0.01, 0.04), (0.08, 0.04)]), ln([(0.045, 0.0), (0.045, 0.04)])
    ln([(0.01, 0.058), (0.08, 0.058)], 0.0016), ln([(-0.11, 0.06), (-0.03, 0.06)], 0.0016), ln([(0.1, -0.008), (0.1, 0.05)], 0.0016)
    for k in (-1, 1):
        m.rings([[(k * 0.085 + d, rr * math.cos(TAU * i / n), -0.045 + rr * math.sin(TAU * i / n)) for i in range(n)] for d, rr in ((-.004, .0308), (0, .033), (.004, .0308))],
                lambda kk, i: step(rgb("#c9472e"), 0.08), caps=(False, False))
        break


def letter(m):
    cream, fold, red = rgb("#f1e2ba"), rgb("#cdb582"), rgb("#b81f2c")
    out = [(-0.088, -0.058), (0.09, -0.056), (0.087, 0.058), (-0.09, 0.056)]
    m.prism(out, -0.004, 0.004, cream, side=fold)
    for z in (-0.057, 0.056):
        pass
    a, b, c, d = (-0.087, 0.0044, -0.055), (0.089, 0.0044, -0.053), (0.0, 0.0044, 0.008), (0.0, 0.0044, 0.0)
    m.patch([a, b, (0.006, 0.0046, 0.01), (-0.006, 0.0046, 0.01)], rgb("#e3cc98"))
    m.line([a, (0.0, 0.0048, 0.012), b], 0.0026, rgb("#a68a58"))
    m.line([(-0.087, .0046, .054), (-0.018, .0046, .004)], 0.002, rgb("#b89c68"))
    m.line([(0.086, .0046, .056), (0.018, .0046, .004)], 0.002, rgb("#b89c68"))
    m.lathe([(0.02, 0.004), (0.022, 0.007), (0.017, 0.0105), (0.012, 0.0095)], red, 13, at=(0, 0, 0.01), wob=0.09, cap_col=(red, rgb("#d8343e")))
    for i in range(3):
        aa = TAU * i / 3 + 0.5
        m.patch([(0, 0.0098, 0.01), (0.009 * math.cos(aa - .45), 0.0098, 0.01 + 0.009 * math.sin(aa - .45)), (0.009 * math.cos(aa + .45), .0098, .01 + .009 * math.sin(aa + .45))], rgb("#7c0f1c"))
    m.prism([(-0.078, 0.022), (-0.056, 0.022), (-0.056, 0.048), (-0.078, 0.048)], 0.004, 0.0052, rgb("#fbf6e6"))
    m.patch([(-0.075, .0054, .025), (-0.059, .0054, .025), (-0.059, .0054, .045), (-0.075, .0054, .045)], rgb("#3f7a8c"))
    m.patch([(-0.074, .0056, .042), (-0.066, .0056, .029), (-0.06, .0056, .042)], rgb("#24483c"))
    for x in (0.046, 0.052):
        m.sweep([(x, 0.0048, -0.058), (x, 0.0052, 0.0), (x, 0.0048, 0.058), (x, -0.0048, 0.058), (x, -0.0048, -0.058), (x, 0.0048, -0.058)], 0.0016, rgb("#a8763c"), 5)
    m.line([(-0.045, -0.0046, 0.03), (0.045, -0.0046, 0.03)], 0.003, INK, up=(0, -1, 0))
    for x, z, w in ((0.028, 0.036, 0.042), (0.034, 0.045, 0.03)):
        m.line([(x, .0046, z), (x + w, .0046, z + .001)], 0.0022, INK)


def photo(m):
    """A print with a white border; it stands, the picture towards +z."""
    white = rgb("#f6f1e2")
    start = m.mark()
    m.prism([(-0.056, -0.064), (0.056, -0.064), (0.056, 0.064), (-0.056, 0.064)], -0.0016, 0.0016, white, side=rgb("#cfc6ae"), spread=0)

    def p(pts, col, lift):
        m.patch([(x, 0.0017 + lift * 0.0004, z) for x, z in pts], col)

    # z grows downwards in the picture
    p([(-.048, -.056), (.048, -.056), (.048, -.022), (-.048, -.022)], rgb("#f0a05a"), 1)
    p([(-.048, -.022), (.048, -.022), (.048, .004), (-.048, .004)], rgb("#f6c67a"), 1)
    p([(.012 + .012 * math.cos(TAU * i / 10), -.03 + .012 * math.sin(TAU * i / 10)) for i in range(10)], rgb("#fff0b0"), 2)
    p([(-.048, .006), (-.048, -.016), (-.02, -.038), (.004, -.01), (.022, -.022), (.048, .0), (.048, .006)], rgb("#4a5a8a"), 3)
    p([(-.028, -.0316), (-.02, -.038), (-.012, -.0286), (-.02, -.03)], rgb("#e8ecf4"), 4)
    p([(-.048, .004), (.048, .004), (.048, .036), (-.048, .036)], rgb("#2c5f92"), 2)
    for x, z, w in ((-.02, .012, .03), (.0, .022, .02), (.01, .014, .016)):
        p([(x, z), (x + w, z), (x + w, z + .0025), (x, z + .0025)], rgb("#f6c67a"), 4)
    p([(-.048, .03), (-.01, .033), (.048, .028), (.048, .038), (-.048, .038)], rgb("#1f3a34"), 4)
    for x, h in ((-.042, .034), (-.03, .046), (-.019, .028), (.036, .038), (.026, .024)):
        p([(x - .008, .036), (x, .036 - h), (x + .008, .036)], rgb("#16302c"), 5)
    m.line([(-.026, .0022, .05), (-.008, .0022, .047), (.004, .0022, .052), (.026, .0022, .049)], 0.0018, INK)
    for x, z, l in ((-0.043, -0.063, 1), (0.043, 0.063, -1)):
        m.sweep([(x - 0.014, 0.0026, z - 0.004 * l), (x, 0.0036, z), (x + 0.014, 0.0026, z + 0.004 * l)], 0.0055, rgb("#e6cf8a"), 10, flat=0.25)
    for k in range(9):
        a = TAU * k / 9
        m.patch([(.012 + .0155 * math.cos(a), .0019, -.03 + .0155 * math.sin(a)), (.012 + .022 * math.cos(a + .12), .0019, -.03 + .022 * math.sin(a + .12)), (.012 + .0155 * math.cos(a + .3), .0019, -.03 + .0155 * math.sin(a + .3))], rgb("#fff0b0"))
    for x, z, k in ((-.03, -.042, 1.0), (-.018, -.048, .7), (-.038, -.049, .6)):
        for s in (-1, 1):
            p([(x, z), (x + s * .007 * k, z - .0035 * k), (x + s * .0065 * k, z - .0015 * k), (x, z + .0018 * k)], rgb("#3a2a34"), 6)
    for x in (-.034, -.018, .03, .042):
        p([(x - .004, .036), (x, .02), (x + .004, .036)], rgb("#16302c"), 7)
    for x, z in ((-.04, -.03), (.036, -.05), (.04, -.04), (-.006, -.052)):
        p([(x - .0018, z), (x, z - .0018), (x + .0018, z), (x, z + .0018)], rgb("#fff6d8"), 7)
    for z, w in ((-.02, .07), (0.0, .055), (.02, .064), (.04, .03)):
        m.line([(-.035, -.0018, z), (-.035 + w * .5, -.0018, z + .002), (-.035 + w, -.0018, z)], 0.0016, INK, up=(0, -1, 0))
    m.move(start, pitch=90)


def old_key(m):
    """Held at the bow, the bit pointing to +x."""
    def rod(path, r, col=BRASS, n=6):
        m.sweep(path, r, col, n, spread=0.14)
    for cx, cy in ((-0.022, 0.0), (0.0, 0.017), (0.0, -0.017)):
        loop = [(cx + 0.0145 * math.cos(TAU * i / 10), cy + 0.0145 * math.sin(TAU * i / 10), 0) for i in range(11)]
        rod(loop, 0.0046, n=5)
    m.blob((-0.002, 0, 0), (0.011, 0.011, 0.0065), BRASS_D, 0.0, 1)
    m.sweep([(0.006, 0, 0), (0.014, 0, 0), (0.017, 0, 0), (0.021, 0, 0), (0.084, 0, 0), (0.088, 0, 0), (0.094, 0, 0)],
            [0.006, 0.0062, 0.0095, 0.0062, 0.0056, 0.0075, 0.001], BRASS, 8, spread=0.1)
    start = m.mark()
    out = [(0.058, 0.0), (0.084, 0.0), (0.084, 0.03), (0.076, 0.03), (0.076, 0.019), (0.069, 0.019), (0.069, 0.026), (0.058, 0.026)]
    m.prism(out, -0.004, 0.004, BRASS, side=BRASS_D)
    m.move(start, (0, 0, 0), pitch=-90)
    m.move(start, (0, -0.002, 0), pitch=180)


def radio_part(m):
    """An old radio valve on its socket, with a small coil."""
    m.lathe([(0.03, -0.052), (0.034, -0.044), (0.033, -0.02), (0.027, -0.014)], rgb("#2c2a34"), 10, cap_col=(None, BRASS_D))
    m.lathe([(0.0342, -0.036), (0.0345, -0.029)], BRASS, 10)
    for i in range(4):
        a = TAU * i / 4 + .5
        m.sweep([(0.018 * math.cos(a), -0.05, 0.018 * math.sin(a)), (0.02 * math.cos(a), -0.072, 0.02 * math.sin(a))], [0.0035, 0.0028], BRASS, 5)
    m.lathe([(0.027, -0.016), (0.031, 0.0), (0.031, 0.036), (0.025, 0.052), (0.012, 0.061), (0.004, 0.064), (0.0025, 0.072)],
            rgb("#bfe4ee"), 12, mat="Glass", smooth=True, caps=(False, True), spread=0)
    m.box(-0.013, 0.013, -0.006, 0.03, -0.006, 0.006, rgb("#7c8498"), bevel=0.003)
    for x in (-0.017, 0.017):
        m.sweep([(x * .6, -0.015, 0), (x, 0.0, 0), (x, 0.038, 0)], 0.0018, rgb("#c9d0dc"), 4)
    m.sweep([(-0.017, 0.038, 0), (-0.006, 0.046, 0), (0.0, 0.034, 0), (0.006, 0.046, 0), (0.017, 0.038, 0)], 0.0017, rgb("#ff9a3a"), 4, mat="Glow")
    m.line([(-.018, -.006, .0312), (-.016, .036, .0312)], 0.004, rgb("#f6feff"), up=(0, 0, 1))
    coil = [(0.052 + 0.016 * math.cos(TAU * i / 8), -0.05 + i * 0.0014, 0.016 * math.sin(TAU * i / 8)) for i in range(33)]
    m.sweep(coil, 0.0028, rgb("#d46a2c"), 4)
    m.sweep([coil[0], (0.036, -0.05, 0.0), (0.028, -0.046, 0.0)], 0.0024, rgb("#d46a2c"), 4)


def carving(m):
    """A small owl whittled from one block, left in flat knife cuts."""
    wood, light, dark = rgb("#a8682f"), rgb("#d9a05a"), rgb("#5a3218")
    m.lathe([(0.034, -0.062), (0.037, -0.05), (0.033, -0.044)], dark, 8)
    m.lathe([(0.02, -0.046), (0.033, -0.026), (0.034, -0.002), (0.027, 0.018), (0.024, 0.026), (0.031, 0.04), (0.03, 0.056), (0.022, 0.066)],
            wood, 8, wob=0.04, spread=0.17, squash=0.85)
    for s in (-1, 1):
        m.leaf((s * .012, .06, .002), (s * .032, .09, .0), .017, wood, up=(0, 0, 1))
        m.sweep([(s * .026, .014, .004), (s * .036, -.012, .002), (s * .022, -.044, -.008)], [0.004, 0.0095, 0.0], dark, 5, flat=0.55)
        e = (s * .013, .046, .0245)
        for r, c, z in ((.0125, light, .002), (.0072, dark, .0032), (.0026, rgb("#f4d9a0"), .0042)):
            m.patch([add(e, (r * math.cos(TAU * i / 8), r * math.sin(TAU * i / 8), z)) for i in range(8)], c, up=(0, 0, 1))
        m.sweep([(s * .012, -.046, .016), (s * .014, -.047, .033)], [0.006, 0.0025], dark, 5)
    m.sweep([(0, .04, .027), (0, .029, .035), (0, .019, .029)], [0.0062, 0.0042, 0.0], rgb("#e8a83a"), 5)
    for k, y in enumerate((0.004, -0.012, -0.028)):
        for x in ([-.012, 0, .012] if k % 2 == 0 else [-.006, .006]):
            z = .0305 - abs(x) * .2 - (0.003 if k == 2 else 0)
            m.patch([(x - .0055, y, z), (x + .0055, y, z), (x, y - .009, z + .001)], light, up=(0, 0, 1))


# ---------------------------------------------------------------- carried things

def map_sheet(m):
    """An unfolded map, lying flat, north to +z; held at the middle of the near edge."""
    xs = [-0.2, -0.135, -0.068, 0.0, 0.066, 0.134, 0.2]
    zs = [0.0, 0.07, 0.14, 0.21, 0.28]
    fold = lambda i, j: 0.007 if (i in (1, 5)) else (-0.001 if i == 3 else 0.002 if j == 2 else 0.0)

    def pt(i, j, dy=0.0):
        x, z = xs[i], zs[j]
        if i in (0, 6) or j in (0, 4):
            x += rng.uniform(-.004, .004)
            z += rng.uniform(-.004, .004)
        return (x, fold(i, j) + dy, z)

    grid = [[pt(i, j) for j in range(5)] for i in range(7)]
    for i in range(6):
        for j in range(4):
            q = [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]
            m.patch(q, step(PAPER, 0.06))
            m.patch([add(p, (0, -0.001, 0)) for p in q], step(rgb("#c9b27e"), 0.05), up=(0, -1, 0))

    def height(x, z):
        i = max(0, min(5, next((k for k in range(6) if x <= xs[k + 1]), 5)))
        t = (x - xs[i]) / (xs[i + 1] - xs[i])
        return max(fold(i, 1), fold(i, 2)) * 0 + fold(i, 1) * (1 - t) + fold(i + 1, 1) * t + 0.003

    def flat(pts, col, lift=0.0):
        m.patch([(x, height(x, z) + lift, z) for x, z in pts], col)

    def ln(pts, w, col):
        fine = [lerp(a, b, k / 3) for a, b in zip(pts, pts[1:]) for k in range(3)] + [pts[-1]]
        m.line([(x, height(x, z) + 0.001, z) for x, z in fine], w, col)

    lake = [(-.005, .17), (.02, .215), (.058, .22), (.064, .175), (.05, .14), (.022, .128), (.002, .143)]
    for i in range(len(lake)):
        flat([(.03, .175), lake[i], lake[(i + 1) % len(lake)]], rgb("#6aa6c4"), 0.0006)
    ln(lake + lake[:1], 0.0036, rgb("#2f6488"))
    ln([(-.165, .045), (-.11, .07), (-.075, .115), (-.02, .125), (.005, .145)], 0.0038, rgb("#a8462a"))
    ln([(.064, .175), (.1, .185), (.125, .15), (.17, .14)], 0.0034, rgb("#2f6488"))
    for x, z in ((-.16, .17), (-.14, .19), (-.12, .165), (-.15, .22), (-.11, .215), (-.085, .195), (.1, .07), (.125, .085), (.15, .065), (.075, .055), (-.035, .235), (-.06, .06)):
        flat([(x - .011, z), (x + .011, z), (x, z + .027)], rgb("#3f6a3a"), 0.0012)
    for x, z in ((.12, .215), (.15, .2), (.095, .235)):
        flat([(x - .022, z), (x + .022, z), (x, z + .032)], rgb("#8a6a48"), 0.0012)
        flat([(x - .007, z + .022), (x + .007, z + .022), (x, z + .032)], rgb("#f6efd8"), 0.0016)
    for s in (-1, 1):
        ln([(-.02 - .014, .093 - .014 * s), (-.02 + .014, .093 + .014 * s)], 0.006, rgb("#c0231c"))
    for i in range(4):
        a = TAU * i / 4
        flat([(.158 + .026 * math.cos(a), .036 + .026 * math.sin(a)), (.158 + .007 * math.cos(a + 1.57), .036 + .007 * math.sin(a + 1.57)), (.158 + .007 * math.cos(a - 1.57), .036 + .007 * math.sin(a - 1.57))],
             rgb("#c0231c") if i == 1 else INK, 0.0016)


def compass(m):
    """The case and dial; the needle is a mesh of its own."""
    r = 0.036
    m.lathe([(r * .84, 0.0), (r, 0.004), (r, 0.015), (r * .93, 0.018), (r * .84, 0.0165), (r * .8, 0.012)],
            lambda k, i: step(BRASS if k != 2 else BRASS_D, 0.08), 24, cap_col=(BRASS_D, rgb("#f4ead0")))
    y = 0.0122
    for i in range(24):
        a = TAU * i / 24
        big = i % 6 == 0
        r0 = r * (.56 if big else .68)
        w = .09 if big else .03
        m.patch([(r0 * math.cos(a), y, r0 * math.sin(a)), (r * .77 * math.cos(a - w), y, r * .77 * math.sin(a - w)), (r * .77 * math.cos(a + w), y, r * .77 * math.sin(a + w))],
                rgb("#c0231c") if i == 6 else INK)
    for i in range(4):
        a = TAU * i / 4 + TAU / 8
        m.patch([(r * .5 * math.cos(a), y, r * .5 * math.sin(a)), (r * .12 * math.cos(a + .9), y, r * .12 * math.sin(a + .9)), (r * .12 * math.cos(a - .9), y, r * .12 * math.sin(a - .9))], rgb("#b89a58"))
    # crown with its ring, towards +z
    m.sweep([(0, .009, r * .96), (0, .009, r * 1.12), (0, .009, r * 1.24)], [0.0042, 0.0042, 0.006], BRASS, 8)
    loop = [(0.009 * math.cos(TAU * i / 10), 0.009, r * 1.24 + 0.008 + 0.009 * math.sin(TAU * i / 10)) for i in range(11)]
    m.sweep(loop, 0.0022, BRASS_D, 5)


NEEDLE_PIVOT = (0.0, 0.0148, 0.0)


def needle(m):
    """Around its own pivot, red end to +z."""
    for s, col in ((1, rgb("#d5251c")), (-1, rgb("#2b3450"))):
        m.sweep([(0, 0, 0), (0, 0, s * 0.008), (0, 0, s * 0.028)], [0.004, 0.0062, 0.0], col, 4, flat=0.3)
    m.lathe([(0.0042, -0.0012), (0.0042, 0.0014), (0.0018, 0.003)], BRASS, 8)


COVER, COVER_D, PAGE, RIBBON = rgb("#46664e"), rgb("#2e4636"), rgb("#f3e7c4"), rgb("#c4472e")


def sketchbook(m):
    """Closed, lying flat, spine at -x; origin in its middle."""
    w, d = 0.075, 0.105
    out = [(-w, -d), (w - .008, -d), (w, -d + .008), (w, d - .008), (w - .008, d), (-w, d)]
    for y0, y1 in ((-0.016, -0.011), (0.011, 0.016)):
        m.prism(out, y0, y1, COVER, side=COVER_D, spread=0.025)
    m.box(-w + .006, w - .006, -0.0112, 0.0112, -d + .005, d - .005, PAGE)
    for y in (-0.005, 0.001, 0.006):
        for up, pts in (((1, 0, 0), [(w - .0058, y, -d + .01), (w - .0058, y, d - .01)]), ((0, 0, 1), [(-w + .012, y, d - .0048), (w - .012, y, d - .0048)])):
            m.line(pts, 0.0011, rgb("#c2b08a"), up=up)
    m.sweep([(-w + .001, -0.0135, -d), (-w + .001, -0.0135, 0), (-w + .001, -0.0135, d)], 0.0042, COVER_D, 6)
    m.sweep([(-w + .001, 0.0135, -d), (-w + .001, 0.0135, 0), (-w + .001, 0.0135, d)], 0.0042, COVER_D, 6)
    m.box(-w - .005, -w + .004, -0.0135, 0.0135, -d + .002, d - .002, COVER_D)
    m.box(w - .034, w - .021, 0.0155, 0.0178, -d - .001, d + .001, RIBBON)
    for z in (-d - .001, d + .001):
        m.box(w - .034, w - .021, -0.0165, 0.0175, z - .0012, z + .0012, RIBBON)
    for x in (w - .033, w - .024):  # the ribbon's tail
        m.leaf((x + .002, -0.012, -d), (x + .002 + (x - w + .028) * 1.4, -0.015, -d - .03), 0.008, RIBBON)
    m.patch([(-0.045, .0163, .02), (0.022, .0163, .02), (0.022, .0163, .062), (-0.045, .0163, .062)], PAGE)
    m.patch([(-0.022, .0167, .03), (-0.012, .0167, .055), (-0.002, .0167, .03)], COVER_D)
    m.line([(-0.036, .0167, .028), (0.012, .0167, .028)], 0.0022, COVER_D)


def sketchbook_open(m):
    """Open in both hands; the spine runs along z, the far edge of the pages at +z."""
    w, d = 0.15, 0.105
    for s in (-1, 1):
        start = m.mark()
        m.box(0.001, w, -0.012, -0.007, -d, d, COVER)
        m.parts[start] = ([(p, c) for p, c in m.parts[start][0]], "Solid", False)
        sect = [(0.002, -0.0072), (0.006, 0.004), (0.022, 0.0115), (0.05, 0.0105), (0.095, 0.006), (w - .007, 0.0015), (w - .007, -0.0072)]
        rings = [[(x, y, z) for x, y in sect] for z in (-d + .005, d - .005)]
        m.rings(rings, lambda k, i: step(PAGE if i < 5 else rgb("#d8c79c"), 0.02))
        if s < 0:
            for i in range(start, len(m.parts)):
                fs, mat, sm = m.parts[i]
                m.parts[i] = ([([(-p[0], p[1], p[2]) for p in reversed(f)], c) for f, c in fs], mat, sm)

    def h(x):
        x = abs(x)
        pts = [(0.002, -0.0072), (0.006, 0.004), (0.022, 0.0115), (0.05, 0.0105), (0.095, 0.006), (w - .007, 0.0015)]
        for (a, b), (c, e) in zip(pts, pts[1:]):
            if x <= c:
                return b + (e - b) * max(0, x - a) / (c - a) + 0.0009
        return 0.0024

    def ln(pts, wd=0.0018, col=INK):
        fine = [lerp(a, b, k / 4) for a, b in zip(pts, pts[1:]) for k in range(4)] + [pts[-1]]
        m.line([(x, h(x), z) for x, z in fine], wd, col)

    # left page: pines and a hill
    ln([(-.13, -.01), (-.1, .03), (-.075, .006), (-.05, .045), (-.022, -.008)])
    for x, z, k in ((-.11, -.06, 1.0), (-.082, -.055, 1.35), (-.052, -.062, .8)):
        ln([(x, z), (x, z + .045 * k)])
        for t in (.3, .55, .8):
            zz = z + .045 * k * t
            ln([(x - .013 * k * (1 - t * .6), zz - .006), (x, zz + .004), (x + .013 * k * (1 - t * .6), zz - .006)], 0.0015)
    ln([(-.128, -.066), (-.03, -.068)])
    # right page: a fish and lines of writing
    ln([(.04, .045), (.06, .062), (.09, .062), (.108, .046), (.126, .06), (.126, .03), (.108, .046), (.09, .03), (.06, .03), (.04, .045)])
    ln([(.055, .047), (.059, .048)], 0.004)
    for i, z in enumerate((.004, -.013, -.03, -.047, -.064)):
        ln([(.026, z), (.066, z + .001), (.088 + (i % 3) * .016, z)], 0.0014, rgb("#8a7458"))
    ln([(0.0, -d + .006), (0.0, d - .006)], 0.001, rgb("#b8a478"))
    m.sweep([(0.003, 0.006, -0.02), (0.012, 0.012, -0.09), (0.016, 0.006, -0.125)], 0.0032, RIBBON, 4, flat=0.3)


def pick(m):
    """Held near the end of the haft, which runs up +y; the points lie along z."""
    path = [(0, -0.12, -0.008), (0, -0.095, -0.004), (0, 0.0, 0.0), (0, 0.16, 0.004), (0, 0.31, 0.0), (0, 0.45, 0.0), (0, 0.475, 0.0)]
    m.sweep(path, [0.019, 0.023, 0.0165, 0.018, 0.02, 0.022, 0.018], rgb("#b47a42"), 7, flat=0.78, spread=0.1, cap_col=(PALE, PALE))
    for k in range(6):
        y = -0.06 + k * 0.017
        m.sweep([(0, y, -0.0015), (0, y + 0.008, -0.001), (0, y + 0.014, 0)], [0.018, 0.0205, 0.018], rgb("#6a3424"), 7, flat=0.82, spread=0.12)
    steel, edge = rgb("#5b6478"), rgb("#b9c4d6")
    head = [(0, 0.355, -0.19), (0, 0.392, -0.15), (0, 0.428, -0.08), (0, 0.44, -0.025), (0, 0.441, 0.0), (0, 0.44, 0.025), (0, 0.428, 0.08), (0, 0.395, 0.14), (0, 0.366, 0.17)]
    start = m.mark()
    m.sweep(head, [0.0, 0.009, 0.015, 0.019, 0.02, 0.019, 0.015, 0.011, 0.008], steel, 6, spread=0.09, cap_col=(None, edge))
    fs, mat, sm = m.parts[start]
    m.parts[start] = ([(p, edge if len(p) == 3 and p and abs(p[0][2]) > .14 else c) for p, c in fs], mat, sm)
    m.box(-0.02, 0.02, 0.415, 0.466, -0.028, 0.028, rgb("#434a5c"), bevel=0.006)
    m.patch([(.0202, .428, -.008), (.0202, .452, -.008), (.0202, .452, .008), (.0202, .428, .008)], edge, up=(1, 0, 0))
    m.move(start - 0, (0, 0, 0))


# fish stand-ins, for pictures only: their models belong to another part
def fish_minnow(m):
    fish_shape(m, 0.09, 0.024, 0.013, rgb("#6c7a3a"), rgb("#c9cfa4"), rgb("#f4efd8"), stripes=rgb("#8a9058"), fin=rgb("#d0a84a"))


def fish_perch(m):
    fish_shape(m, 0.22, 0.09, 0.036, rgb("#4e5e24"), rgb("#c0b43c"), rgb("#f2e6a0"), stripes=rgb("#33401c"), fin=rgb("#e8561c"))


def fish_trout(m):
    fish_shape(m, 0.3, 0.08, 0.042, rgb("#5a6a48"), rgb("#e0a0a0"), rgb("#f4e6d8"), spots=rgb("#2a2a28"), fin=rgb("#a87a58"), tail_fork=0.8)


def fish_pike(m):
    fish_shape(m, 0.5, 0.092, 0.052, rgb("#2f4a24"), rgb("#6f8c34"), rgb("#e4e4a8"), spots=rgb("#e8e090"), fin=rgb("#b86a24"), snout=1.24)


def fish_char(m):
    fish_shape(m, 0.28, 0.082, 0.044, rgb("#1e3c66"), rgb("#3c6c98"), rgb("#f0582c"), spots=rgb("#ffd0b0"), fin=rgb("#d8401c"))


def fish_eel(m):
    path = bezier((-0.22, -0.01, 0), (-0.11, -0.09, 0), (-0.02, -0.005, 0), 7) + bezier((-0.02, -0.005, 0), (0.08, 0.09, 0), (0.17, 0.012, 0), 7)[1:] + [(0.2, 0.004, 0), (0.214, 0.001, 0)]
    r = [0.002, 0.006, 0.01, 0.013, 0.015, 0.017, 0.018, 0.019, 0.02, 0.021, 0.022, 0.022, 0.021, 0.02, 0.019, 0.015, 0.004]
    start = m.mark()
    m.sweep(path, r, rgb("#2e3248"), 8, flat=0.75)
    fs, mat, sm = m.parts[start]
    m.parts[start] = ([(p, step(rgb("#c9b45a") if sum(v[1] for v in p) / len(p) < sum(v[1] for v in path) / len(path) - 0.012 and False else (rgb("#c9b45a") if i % 8 in (5, 6) else rgb("#2e3248")), 0.08)) for i, (p, c) in enumerate(fs)], mat, sm)
    for i in range(1, 12, 2):
        a, b = path[i], path[i + 2]
        m.leaf(add(a, (0, r[i] * .6, 0)), add(b, (0, r[i + 2] + .016, 0)), 0.02, rgb("#48506e"), up=(0, 0, 1))
    for s in (1, -1):
        e = (0.185, 0.015, s * 0.0135)
        for rr, c, l in ((0.0058, rgb("#f4d860"), .0004), (0.003, rgb("#101018"), .0009)):
            m.patch([add(e, (rr * math.cos(TAU * j / 7), rr * math.sin(TAU * j / 7), s * l)) for j in range(7)], c, up=(0, 0, s))


ITEMS = [grilled_fish, berry_jam, mushroom_soup, fish_stew, herb_tea, baked_potato, berry_pie, salad,
         plank, rope, nail, glass, lamp_oil, cloth, blueprint, letter, photo, old_key, radio_part, carving]
FISH = [fish_minnow, fish_perch, fish_trout, fish_pike, fish_char, fish_eel]
