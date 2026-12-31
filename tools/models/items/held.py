"""The tools one holds, seen from 50 cm. Origin in the middle of the grip, +y up.
`lod` 1 is the cheap one. `thick` and `short` are for the rod's picture only."""
import math

from kit import Model, rgb, step, add, sub, mul, norm, dot, cross, basis, bezier, lerp, TAU

BRASS, BRASS_D = rgb("#d9a43a"), rgb("#8a6220")
BLACK, BLACK_L = rgb("#1b1c22"), rgb("#3a3d48")


def ring_loop(m, centre, r, wire, col, plane="xy", n=10, sides=4, closed=False):
    """`closed` joins the last section to the first, so no two faces lie in each other at the seam."""
    pts = []
    for i in range(n if closed else n + 1):
        a = TAU * i / n
        u, v = r * math.cos(a), r * math.sin(a)
        d = (u, v, 0) if plane == "xy" else (0, u, v) if plane == "yz" else (u, 0, v)
        pts.append(add(centre, d))
    if not closed:
        m.sweep(pts, wire, col, sides, spread=0.1)
        return
    rings, u = [], None
    for k, p in enumerate(pts):
        d = norm(sub(pts[(k + 1) % n], pts[k - 1]))
        if u is None:
            u, _ = basis(d)
        u = norm(sub(u, mul(d, dot(u, d))))
        v = cross(d, u)
        rings.append([add(p, add(mul(u, wire * math.cos(TAU * i / sides)), mul(v, wire * math.sin(TAU * i / sides)))) for i in range(sides)])
    m.rings(rings + rings[:1], col, caps=(False, False), spread=0.1)


def fishing_rod(m, lod=0, thick=1.0, short=1.0):
    n = 8 if lod == 0 else 6
    cork = rgb("#c99a62")
    # cork handle, 2.6 cm thick, swelling where the palm lies
    zs = (-0.1425, -0.132, -0.10, -0.065, -0.03, 0.0, 0.03, 0.065, 0.10, 0.132, 0.1448)
    rs = (0.009, 0.013, 0.0136, 0.0122, 0.0128, 0.0134, 0.0128, 0.012, 0.0128, 0.012, 0.0085)
    if lod:
        zs, rs = zs[::2], rs[::2]
    m.sweep([(0, 0, z) for z in zs], [r * thick for r in rs], cork, n, spread=0.09)
    m.sweep([(0, 0, -0.215), (0, 0, -0.205), (0, 0, -0.19)], [0.008 * thick, 0.0135 * thick, 0.0115 * thick], BLACK, n)
    m.sweep([(0, 0, -0.192), (0, 0, -0.1345)], 0.0092 * thick, BLACK_L, n)
    for z in (-0.188, -0.146, 0.142):
        m.sweep([(0, 0, z), (0, 0, z + 0.008)], 0.0118 * thick, BRASS, n)
    # the dark rod, a little bowed by its own weight
    end = 1.98 * short
    ts = [i / (8 if lod == 0 else 4) for i in range((8 if lod == 0 else 4) + 1)]
    spine = lambda t: (0.0, -0.07 * short * t * t, 0.1475 + (end - 0.1475) * t)
    radius = lambda t: (0.0085 * (1 - t) + 0.0019 * t) * thick
    m.sweep([spine(t) for t in ts], [radius(t) for t in ts], rgb("#3a2a1c"), 6 if lod == 0 else 4, spread=0.05)
    # thin guide rings under it, each on a red wrapping
    guides = [(0.17, 0.020), (0.37, 0.016), (0.56, 0.013), (0.73, 0.011), (0.88, 0.009)]
    eyes = []
    for t, r in guides:
        p, rad = spine(t), radius(t)
        r *= thick ** 0.6
        c = (0.0, p[1] - rad - r * 1.1 - 0.001 * thick, p[2])
        eyes.append(c)
        m.sweep([spine(t - 0.008), spine(t + 0.008)], rad * 1.35, rgb("#9c3322"), 8 if lod == 0 else 5)
        ring_loop(m, c, r, 0.0013 * thick, BRASS, "xy", 6 if lod == 0 else 5, 3, closed=True)
        m.sweep([(0, p[1], p[2]), (0, c[1] + r, c[2])], 0.0012 * thick, BRASS_D, 3)
    tip = spine(1.0)
    eye = (0, tip[1] - 0.005 * thick, tip[2] - 0.003 * thick)  # behind the end of the rod, not in it
    ring_loop(m, eye, 0.005 * thick, 0.0011 * thick, BRASS, "xy", 6, 3, closed=True)
    eyes.append(eye)
    # brass reel below the grip
    k = thick ** 0.55
    cy, cz = -0.052 * k, -0.163
    m.sweep([(0, -0.004, cz), (0, cy, cz)], [0.0065 * k, 0.0055 * k], BRASS_D, 6)
    reel_n = 12 if lod == 0 else 8

    def disc(x0, x1, r, col):
        m.sweep([(x0 * k, cy, cz), (x1 * k, cy, cz)], r * k, col, reel_n, spread=0.08)

    disc(-0.0165, -0.010, 0.033, BRASS)
    disc(0.010, 0.0165, 0.033, BRASS)
    disc(-0.0122, 0.0122, 0.022, rgb("#e9e2c8"))  # the wound line
    disc(0.0144, 0.0205, 0.012, BRASS_D)
    disc(-0.0195, -0.0144, 0.009, BRASS_D)
    m.sweep([(0.021 * k, cy, cz), (0.023 * k, cy - 0.026 * k, cz - 0.008)], 0.0033 * k, BRASS, 5)
    m.sweep([(0.021 * k, cy - 0.026 * k, cz - 0.008), (0.042 * k, cy - 0.027 * k, cz - 0.008)], [0.0052 * k, 0.0062 * k], rgb("#5a3422"), 6)
    # the line, from the reel through every ring to the tip
    line = [(0, cy + 0.022 * k, cz + 0.008)] + eyes + [tip]
    m.sweep(line, 0.0008 * thick, rgb("#e9e2c8"), 3, spread=0.0)


def axe(m, lod=0):
    n = 9 if lod == 0 else 6
    ash, ash_d = rgb("#d8b47c"), rgb("#a87f4c")
    ys = [-0.098, -0.085, -0.06, -0.01, 0.06, 0.16, 0.27, 0.38, 0.45, 0.505, 0.525]
    zs = [-0.012, -0.009, -0.001, 0.003, 0.002, -0.006, -0.011, -0.008, -0.002, 0.0, 0.0]
    rs = [0.015, 0.0225, 0.0185, 0.016, 0.0165, 0.0158, 0.0152, 0.016, 0.0178, 0.0172, 0.012]
    if lod:
        ys, zs, rs = ys[::2], zs[::2], rs[::2]
    m.sweep([(0, y, z) for y, z in zip(ys, zs)], rs, ash, n, flat=1.0, spread=0.07, cap_col=(ash_d, ash_d))
    if lod == 0:
        for a in (0.6, 2.5):
            m.line([(0.0163 * math.cos(a), y, 0.0163 * math.sin(a) + z) for y, z in ((0.04, 0.0025), (0.12, -0.003), (0.2, -0.008), (0.29, -0.011))], 0.0028, ash_d, up=(math.cos(a), 0, math.sin(a)))
    # the forged head: (z, top, bottom, half thickness), poll to edge
    sect = [(-0.052, 0.486, 0.428, 0.017), (-0.046, 0.492, 0.422, 0.021), (-0.018, 0.490, 0.424, 0.0225), (0.022, 0.490, 0.424, 0.0225),
            (0.048, 0.484, 0.425, 0.014), (0.082, 0.496, 0.396, 0.0095), (0.112, 0.512, 0.366, 0.0055), (0.128, 0.516, 0.357, 0.0007)]
    rings = []
    for z, top, bot, th in sect:
        mid = (top + bot) / 2
        belly = 0.008 if z > 0.12 else 0.0
        rings.append([(-th * .7, top, z), (th * .7, top, z), (th, mid, z + belly), (th * .7, bot, z), (-th * .7, bot, z), (-th, mid, z + belly)])
    steel, dark, bright = rgb("#565d6e"), rgb("#343946"), rgb("#d7e0ee")
    m.rings(rings, lambda k, i: step(bright if k >= 5 else (steel if k in (0, 4) or i in (0, 3) else dark), 0.08), cap_col=(steel, bright))
    m.box(-0.011, 0.011, 0.489, 0.497, -0.012, 0.014, ash_d)  # the end of the haft in the eye
    m.box(-0.0035, 0.0035, 0.496, 0.4995, -0.013, 0.015, dark)  # its wedge


def lantern(m, lod=0):
    """Hangs below the hand: the grip of the wire handle is the origin."""
    n = 6
    drop = -0.135  # the top of the cap
    wire = 0.0028
    handle = [(-0.052, drop - 0.024, 0), (-0.058, drop + 0.04, 0), (-0.044, -0.028, 0), (-0.022, -0.001, 0), (0.0, 0.0, 0),
              (0.022, -0.001, 0), (0.044, -0.028, 0), (0.058, drop + 0.04, 0), (0.052, drop - 0.024, 0)]
    m.sweep(handle, wire, BLACK_L, 5 if lod == 0 else 3)
    m.sweep([(-0.026, -0.001, 0), (0.0, 0.0015, 0), (0.026, -0.001, 0)], [0.0055, 0.0075, 0.0055], rgb("#8a5a32"), 8 if lod == 0 else 5)
    # cap, vent and base
    m.lathe([(0.064, drop - 0.038), (0.066, drop - 0.03), (0.04, drop - 0.016), (0.024, drop - 0.012), (0.024, drop), (0.032, drop + 0.003), (0.012, drop + 0.012)],
            BLACK, 12 if lod == 0 else 6, spread=0.12, cap_col=(BLACK_L, BLACK))
    floor = drop - 0.178
    m.lathe([(0.058, floor - 0.02), (0.064, floor - 0.012), (0.056, floor), (0.046, floor + 0.01)], BLACK, 12 if lod == 0 else 6, spread=0.12)
    # warm glass with the flame inside, and four posts with a belt of wire
    m.lathe([(0.042, floor + 0.008), (0.052, floor + 0.05), (0.051, floor + 0.09), (0.04, drop - 0.038)], rgb("#ffab3c"), 12 if lod == 0 else 6,
            mat="Glass", smooth=True, caps=(False, False), spread=0)
    m.lathe([(0.016, floor + 0.01), (0.018, floor + 0.026), (0.008, floor + 0.04)], BRASS, 8 if lod == 0 else 5)
    m.lathe([(0.007, floor + 0.038), (0.0145, floor + 0.056), (0.01, floor + 0.078), (0.0015, floor + 0.102)],
            lambda k, i: rgb("#ffb02e") if k != 1 else rgb("#ffe58a"), 8 if lod == 0 else 5, mat="Glow", spread=0)
    for i in range(4):
        a = TAU * i / 4 + TAU / 8
        pt = lambda r, y: (r * math.cos(a), y, r * math.sin(a))
        m.sweep([pt(0.05, floor - 0.003), pt(0.061, floor + 0.05), pt(0.06, floor + 0.095), pt(0.052, drop - 0.034)], 0.0036, BLACK, 4)
    if lod == 0:
        ring_loop(m, (0, floor + 0.07, 0), 0.0625, 0.0022, BLACK_L, "xz", 16, 3)


def mug(m, lod=0):
    """Enamel; the origin is in the handle, the cup towards -x."""
    n = 18 if lod == 0 else 9
    blue, pale, inside = rgb("#23407a"), rgb("#e6ebf2"), rgb("#c9d2e2")
    prof = [(0.035, -0.048), (0.041, -0.043), (0.0405, 0.0), (0.0415, 0.040), (0.0442, 0.045), (0.0436, 0.049), (0.039, 0.0485), (0.0375, 0.030), (0.0365, 0.012)]
    cols = [blue, blue, blue, pale, pale, pale, inside, inside]
    start = m.mark()
    m.lathe(prof, lambda k, i: step(cols[k], 0.04), n, cap_col=(rgb("#16284f"), inside))
    m.lathe([(0.0374, 0.026), (0.0374, 0.031), (0.02, 0.032)], lambda k, i: step(rgb("#4a2812"), 0.1), n)
    if lod == 0:  # two chips where the enamel is gone
        for a, y, r in ((1.25, 0.0445, 0.005), (2.3, -0.036, 0.0042)):
            rad = 0.0447 if y > 0 else 0.0418
            u = (-math.sin(a), 0, math.cos(a))
            c = (rad * math.cos(a), y, rad * math.sin(a))
            m.patch([add(c, mul(u, r)), add(c, (0, r * 0.7, 0)), add(c, mul(u, -r * 0.8)), add(c, (0, -r * 0.5, 0))], rgb("#141820"), up=(math.cos(a), 0, math.sin(a)))
    m.move(start, (-0.064, 0, 0))
    m.sweep([(-0.025, 0.028, 0), (-0.006, 0.033, 0), (0.004, 0.018, 0), (0.0045, -0.006, 0), (-0.005, -0.024, 0), (-0.024, -0.028, 0)],
            [0.0062, 0.0056, 0.0052, 0.0052, 0.0056, 0.0064], blue, 8 if lod == 0 else 5, flat=1.45, spread=0.06)


def basket(m, lod=0):
    """A woven basket: its picture and what one holds. It stands on y = 0."""
    a, b = rgb("#c99048"), rgb("#8a5a28")
    n = 20 if lod == 0 else 10
    prof = [(0.11, 0.0), (0.135, 0.028), (0.15, 0.056), (0.162, 0.084), (0.172, 0.112), (0.176, 0.14)]
    m.lathe(prof if lod == 0 else prof[::5], lambda k, i: step(a if (i + k) % 2 else b, 0.06), n, caps=(True, False), cap_col=(b, b),
            shape=lambda k, i, t: 1.035 if (i + k) % 2 else 0.99)
    m.lathe([(0.166, 0.138), (0.14, 0.06), (0.1, 0.02)], b, n, caps=(False, True), cap_col=(None, rgb("#5a3818")))
    ring_loop(m, (0, 0.142, 0), 0.174, 0.012, rgb("#e0ac62"), "xz", 24 if lod == 0 else 10, 6 if lod == 0 else 3)
    turns = 10 if lod == 0 else 5
    arc = [(0.17 * math.cos(math.pi * i / turns), 0.14 + 0.14 * math.sin(math.pi * i / turns), 0) for i in range(turns + 1)]
    m.sweep(arc, 0.0115, rgb("#b07c3a"), 6 if lod == 0 else 3, twist=0.6, spread=0.16)


HELD = {"FishingRod": fishing_rod, "Axe": axe, "Lantern": lantern, "Mug": mug, "Basket": basket}
