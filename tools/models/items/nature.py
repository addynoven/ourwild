"""Found things, plants, mushrooms, crops and seeds. Origin where the hand holds it."""
import math

from kit import Model, rng, rgb, step, add, sub, mul, norm, cross, bezier, lerp, TAU

BARK, BARK_D, PALE = rgb("#6b4a33"), rgb("#453024"), rgb("#d9ae72")
GREEN, GREEN_D, GREEN_L = rgb("#4f8f3a"), rgb("#2f6338"), rgb("#8fbf4a")
STRING = rgb("#c9a66b")


def stick(m):
    path = [(-0.24, -0.012, 0), (-0.14, 0.004, 0.012), (-0.05, -0.004, -0.004), (0.03, 0.0, 0.0), (0.11, 0.022, -0.016), (0.19, 0.018, 0.004), (0.25, 0.038, 0.0)]
    m.sweep(path, [0.017, 0.019, 0.017, 0.0165, 0.015, 0.012, 0.009], BARK, 7, spread=0.16, cap_col=(PALE, PALE))
    m.sweep([(-0.05, -0.004, -0.004), (-0.01, 0.045, -0.035), (-0.008, 0.075, -0.05), (0.018, 0.105, -0.056)], [0.011, 0.008, 0.007, 0.003], BARK, 6, spread=0.14, cap_col=(None, PALE))
    m.sweep([(0.11, 0.022, -0.016), (0.145, 0.012, 0.028), (0.156, 0.02, 0.048)], [0.008, 0.006, 0.0045], BARK_D, 5, cap_col=(None, PALE))
    m.sweep([(-0.14, 0.004, 0.012), (-0.162, 0.022, 0.044), (-0.158, 0.03, 0.058)], [0.008, 0.006, 0.003], BARK_D, 5, cap_col=(None, PALE))
    for x, y, z in ((-0.19, -0.004, 0.006), (0.065, 0.008, -0.006)):
        m.blob((x, y + 0.012, z), (0.016, 0.01, 0.014), BARK_D, 0.2, 0)
    m.leaf((0.018, 0.105, -0.056), (0.066, 0.13, -0.068), 0.026, rgb("#a8862f"))


def split_log(m, at, yaw, roll, long=0.27, r=0.06):
    """A wedge split from a log: bark on the round back, pale wood on the cuts, rings at the ends."""
    start = m.mark()
    arc = [(r * math.cos(a), r * math.sin(a)) for a in [math.radians(d) for d in (18, 45, 72, 100, 128, 158)]]
    sect = arc + [(-0.004, -0.008)]

    def ring(x, k):
        return [(x + rng.uniform(-.004, .004), y * k - r * 0.45, z * k) for z, y in sect]

    rings = [ring(-long / 2, 0.94), ring(-long / 2 + 0.02, 1.0), ring(0.01, 1.04), ring(long / 2 - 0.02, 0.98), ring(long / 2, 0.93)]
    m.rings(rings, lambda k, i: step(BARK if i < 5 else PALE, 0.14 if i < 5 else 0.07), cap_col=(PALE, PALE))
    for x, s in ((-long / 2 - 0.0012, -1), (long / 2 + 0.0012, 1)):
        for k, c in ((0.72, rgb("#b98650")), (0.55, PALE), (0.32, rgb("#b98650")), (0.16, PALE)):
            pts = [(x + s * (1 - k) * 0.001, y * k * 0.93 - r * 0.45 + (1 - k) * r * 0.25, z * k * 0.93) for z, y in sect]
            m.patch(pts, c, up=(s, 0, 0))
    m.move(start, at, yaw=yaw, roll=roll)


def wood(m):
    split_log(m, (0, -0.012, -0.045), 4, 0)
    split_log(m, (0.012, -0.012, 0.05), -5, 0, 0.25, 0.055)
    split_log(m, (-0.004, 0.036, 0.006), -13, 3, 0.26, 0.052)


def stone(m):
    g, light = rgb("#7d8494"), rgb("#aab0bb")
    m.blob((0, 0, 0), (0.068, 0.041, 0.052), g, 0.2, 2,
           paint=lambda d: step(light if d[1] > 0.55 and d[0] < 0.3 else (rgb("#d6d3c8") if abs(d[0] * .8 + d[1] * .5 - d[2] * .3 - .12) < .1 else g), 0.1),
           dents=(((1, 0.6, 0.4), 0.25, 0.55), ((-0.3, 0.2, -1), 0.2, 0.6)))


def resin(m):
    m.sweep([(-0.062, -0.022, 0.004), (-0.02, -0.018, -0.006), (0.03, -0.02, 0.004), (0.065, -0.014, 0.0)], [0.02, 0.031, 0.029, 0.016], BARK_D, 7, flat=0.45, spread=0.2, cap_col=(PALE, PALE))
    amber, hot = rgb("#f08a12"), rgb("#ffc94a")
    for c, s in (((-0.01, 0.006, 0.0), (0.034, 0.027, 0.029)), ((0.026, -0.002, 0.008), (0.022, 0.018, 0.019)), ((-0.036, -0.004, -0.006), (0.016, 0.014, 0.015))):
        m.blob(c, s, amber, 0.1, 1, paint=lambda d: step(hot if d[1] > 0.45 else (amber if d[1] > -0.2 else rgb("#b9520a")), 0.1))
    m.sweep([(0.028, -0.006, 0.022), (0.031, -0.028, 0.028), (0.032, -0.046, 0.027), (0.032, -0.053, 0.027)], [0.008, 0.0035, 0.0065, 0.0], amber, 6)


def reed(m):
    for i, (x, z, h, lean) in enumerate(((0.0, 0.0, 0.30, 0.02), (-0.016, 0.01, 0.24, -0.06), (0.018, -0.006, 0.27, 0.07))):
        top = (x + lean, h, z + lean * 0.2)
        mid = (x * 1.2 + lean * .25, h * 0.45, z)
        m.sweep([(x - lean * 0.3, -0.16, z), (x * 0.4, -0.02, z * 0.4), mid, top], [0.0055, 0.005, 0.0045, 0.0035], rgb("#9cab4c"), 5)
        d = norm(sub(top, mid))
        a = add(top, mul(d, -0.004))
        m.sweep([a, add(a, mul(d, 0.008)), add(a, mul(d, 0.072)), add(a, mul(d, 0.082))], [0.004, 0.0125, 0.012, 0.003], rgb("#6e3f22"), 7)
        m.sweep([add(a, mul(d, 0.082)), add(a, mul(d, 0.115))], [0.0025, 0.0], rgb("#d9c98a"), 4)
    m.leaf((0.004, -0.04, 0.004), (0.13, 0.20, 0.03), 0.028, rgb("#7f9c3e"), up=(0, 0, 1))
    m.leaf((-0.006, -0.06, 0.004), (-0.12, 0.14, 0.02), 0.024, rgb("#a9ac52"), up=(0, 0, 1))
    m.lathe([(0.020, -0.016), (0.0235, -0.006), (0.0235, 0.006), (0.020, 0.016)], STRING, 9, squash=0.8)


def moss(m):
    base = rgb("#3f6b2a")
    m.blob((0, -0.012, 0), (0.078, 0.022, 0.062), rgb("#4a3524"), 0.18, 1)
    for x, y, z, s in ((0, 0.004, 0, 0.044), (-0.042, -0.002, 0.012, 0.032), (0.04, -0.004, -0.008, 0.035), (0.008, -0.004, 0.034, 0.028), (-0.012, -0.002, -0.032, 0.03)):
        m.blob((x, y, z), (s, s * 0.62, s), base, 0.2, 1,
               paint=lambda d: step(rgb("#8db536") if d[1] > 0.55 else (rgb("#5d8a2c") if d[1] > 0 else base), 0.18))
    for _ in range(20):
        a, r = rng.uniform(0, TAU), rng.uniform(0.01, 0.062)
        p = (r * math.cos(a), 0.022 - r * 0.28, r * 0.8 * math.sin(a))
        q = add(p, (rng.uniform(-.008, .008), rng.uniform(.012, .022), rng.uniform(-.008, .008)))
        m.sweep([p, q], [0.0045, 0.0], step(rgb("#a6c93f"), 0.2), 3)
    for x, z in ((0.018, 0.008), (-0.024, -0.006)):
        m.sweep([(x, 0.02, z), (x * 1.2, 0.046, z), (x * 1.5, 0.058, z + .004)], [0.0016, 0.0014, 0.0035], rgb("#c56a2c"), 4)


def feather(m):
    spine = bezier((-0.115, -0.01, 0), (0.0, 0.012, 0.0), (0.118, 0.022, 0.014), 9)
    m.sweep(spine[:-1], [0.0028, 0.0028, 0.0026, 0.0023, 0.002, 0.0017, 0.0014, 0.001, 0.0007], rgb("#f2e6c8"), 7)
    widths = [0, 0, 0.022, 0.033, 0.037, 0.034, 0.030, 0.022, 0.012, 0]
    cols = [rgb("#e8e4da"), rgb("#e8e4da"), rgb("#2d6fa8"), rgb("#2d6fa8"), rgb("#1f4f86"), rgb("#2d6fa8"), rgb("#1b2a44"), rgb("#1b2a44"), rgb("#e8e4da")]
    for side in (-1, 1):
        for i in range(1, 9):
            a, b = spine[i], spine[i + 1]
            gap = 0.55 if (i, side) in ((4, 1), (6, -1)) else 1.0
            ea = add(a, (0.016, -0.004, side * widths[i]))
            eb = add(b, (0.016 * gap, -0.004, side * widths[i + 1] * gap)) if i < 8 else b
            ma, mb = add(lerp(a, ea, 0.55), (0, 0.004, 0)), add(lerp(b, eb, 0.55), (0, 0.004, 0))
            for up, dy in (((0, 1, 0), 0.0), ((0, -1, 0), -0.0005)):
                for q in ((a, b, mb, ma), (ma, mb, eb, ea)):
                    m.patch([add(p, (0, dy, 0)) for p in q], step(cols[i], 0.06), up=up)


def clay(m):
    c = rgb("#b8663c")
    m.blob((0, 0, 0), (0.062, 0.043, 0.052), c, 0.07, 2, smooth=False, spread=0.05,
           paint=lambda d: step(rgb("#d88a57") if d[1] > 0.6 else c, 0.05),
           dents=(((0.3, 1, 0.3), 0.38, 0.72), ((-0.8, 0.5, 0.4), 0.3, 0.75), ((0.7, 0.2, -0.7), 0.25, 0.7)))
    m.blob((0.05, -0.022, 0.028), (0.026, 0.019, 0.022), c, 0.1, 1)


def iron(m):
    dark, rust, shine = rgb("#3d3f4c"), rgb("#c4561f"), rgb("#b9c2d0")
    m.blob((0, 0, 0), (0.062, 0.043, 0.05), dark, 0.27, 2,
           paint=lambda d: step(rust if math.sin(d[0] * 5 + d[1] * 3) + math.sin(d[2] * 6 - d[1] * 2) > 0.75 else dark, 0.18))
    for c, s in (((0.022, 0.036, 0.012), 0.018), ((-0.034, 0.022, 0.026), 0.015), ((0.006, 0.018, 0.047), 0.012)):
        m.blob(c, (s, s * .8, s), shine, 0.25, 0, spread=0.3)


def crystal(m):
    m.blob((0, -0.04, 0), (0.055, 0.022, 0.045), rgb("#4a4658"), 0.22, 1)
    lo, hi = rgb("#2a78c8"), rgb("#6fe6f0")
    for base, tip, r in (((0, -0.038, 0), (0.008, 0.096, 0.0), 0.022), ((-0.02, -0.036, 0.008), (-0.064, 0.044, 0.022), 0.015),
                         ((0.02, -0.036, 0.006), (0.063, 0.036, 0.008), 0.014), ((0.004, -0.036, 0.022), (0.022, 0.026, 0.056), 0.012),
                         ((-0.006, -0.036, -0.02), (-0.024, 0.05, -0.042), 0.012)):
        d = sub(tip, base)
        path = [base, add(base, mul(d, 0.76)), tip]
        start = m.mark()
        m.sweep(path, [r * 0.8, r, 0.0], lo, 6, spread=0.0)
        fs, mat, sm = m.parts[start]
        m.parts[start] = ([(p, step(hi if i % 3 == 0 or len(p) == 3 and i % 2 else lo, 0.16)) for i, (p, _) in enumerate(fs)], mat, sm)
        a = add(base, mul(d, 0.8))
        m.sweep([add(base, mul(d, 0.35)), add(a, (r * .5, 0, r * .62)), add(base, mul(d, 0.93))], [0.0, r * 0.22, 0.0], rgb("#c9fbff"), 4, mat="Glow", spread=0)


# ---------------------------------------------------------------- plants

def calyx(m, at, r, col, n=5, down=-0.3):
    for i in range(n):
        a = TAU * i / n + 0.4
        m.leaf(at, add(at, (r * math.cos(a), r * down, r * math.sin(a))), r * 0.55, col, curl=0.2)


def berry_red(m):
    twig = rgb("#6d7c33")
    m.sweep([(0.0, -0.045, 0.0), (0.002, 0.0, 0.0), (0.008, 0.035, 0.0), (0.02, 0.05, 0.0)], [0.0042, 0.004, 0.0032, 0.0022], twig, 5)
    red = rgb("#d81f3c")
    for c, tilt, r in (((-0.022, -0.004, 0.008), 24, 0.021), ((0.027, 0.012, 0.006), -32, 0.02), ((0.002, -0.014, -0.02), 8, 0.018)):
        start = m.mark()
        prof = [(r * .45, -r * 1.25), (r * .82, -r * .85), (r * 1.0, -r * .3), (r * .98, r * .25), (r * .72, r * .7), (r * .32, r * .9)]
        m.lathe(prof, lambda k, i: step(red if (k + i) % 2 else rgb("#f2485a"), 0.08), 9, shape=lambda k, i, a: 1.0 + (0.14 if (i + k) % 2 else -0.06))
        calyx(m, (0, r * 0.88, 0), r * 1.1, rgb("#5f9a3a"))
        m.move(start, c, roll=tilt)
        m.sweep([(0.006, 0.03, 0.0), (c[0] * .6, c[1] + r * 1.5, c[2] * .6), (c[0], c[1] + r * .75, c[2])], 0.0019, twig, 4)
    m.leaf((0.016, 0.047, 0.0), (0.078, 0.064, 0.012), 0.044, GREEN, teeth=4)
    m.leaf((0.01, 0.04, 0.0), (-0.05, 0.066, -0.016), 0.038, GREEN_D, teeth=4)


def berry_blue(m):
    twig = rgb("#7a5a35")
    m.sweep([(-0.004, -0.04, 0.0), (0.0, 0.0, 0.0), (0.004, 0.036, -0.004), (-0.004, 0.058, -0.008)], [0.004, 0.0038, 0.003, 0.002], twig, 5)
    for c, r in (((-0.022, 0.0, 0.006), 0.0175), ((0.022, 0.006, 0.004), 0.018), ((0.0, -0.022, 0.012), 0.019), ((0.004, 0.012, 0.026), 0.0155), ((0.012, -0.012, -0.018), 0.016)):
        m.blob(c, (r, r * .93, r), rgb("#3f55b8"), 0.04, 1,
               paint=lambda d: step(rgb("#8aa4e8") if d[1] > 0.5 and d[0] < 0.4 else rgb("#3f55b8") if d[1] > -0.3 else rgb("#2a2f6e"), 0.06))
        front = add(c, mul(norm((c[0] * 1.5, -0.3, 0.9)), r * 1.0))
        for i in range(5):
            a = TAU * i / 5
            m.patch([add(front, (-r * .08, 0, r * .03)), add(front, (r * .3 * math.cos(a), r * .3 * math.sin(a), r * .05)), add(front, (r * .11 * math.cos(a + .9), r * .11 * math.sin(a + .9), r * .07))], rgb("#1c1d45"), up=(0, 0, 1))
        m.sweep([(0.002, 0.026, -0.002), (c[0] * .7, c[1] + r * 1.1, c[2] * .7), (c[0], c[1] + r * .7, c[2])], 0.0017, twig, 4)
    m.leaf((-0.002, 0.052, -0.006), (0.062, 0.08, 0.0), 0.032, rgb("#5e9e4a"))
    m.leaf((-0.004, 0.056, -0.008), (-0.056, 0.074, 0.01), 0.03, rgb("#3f7f44"))


def herb_mint(m):
    stem = [(0.0, -0.05, 0.0), (0.004, 0.0, 0.002), (-0.002, 0.045, 0.0), (0.004, 0.095, 0.0)]
    m.sweep(stem, [0.0038, 0.0034, 0.0028, 0.0016], rgb("#5f8a35"), 5)
    for y, size, yaw, col in ((0.006, 0.072, 0.1, GREEN_D), (0.048, 0.062, 1.55, GREEN), (0.08, 0.043, 0.35, rgb("#6fae45"))):
        for s in (0, math.pi):
            a = yaw + s
            base = (0.001, y, 0.0)
            m.leaf(base, add(base, (size * math.cos(a), size * 0.36, size * math.sin(a))), size * 0.68, col, teeth=4, curl=0.14)
    for a in (0.6, 2.7, 4.7):
        m.leaf((0.004, 0.092, 0), (0.004 + 0.022 * math.cos(a), 0.118, 0.022 * math.sin(a)), 0.016, GREEN_L, up=(math.cos(a), .2, math.sin(a)))


def herb_yarrow(m):
    stem = rgb("#7d9060")
    m.sweep([(0.0, -0.07, 0.0), (0.0, -0.01, 0.0), (0.002, 0.05, 0.0)], [0.004, 0.0035, 0.0028], stem, 5)
    for tx, ty, tz in ((0.0, 0.118, 0.0), (-0.046, 0.094, 0.012), (0.045, 0.1, -0.006), (-0.016, 0.104, -0.032), (0.018, 0.098, 0.034)):
        m.sweep([(0.001, 0.035, 0.0), (tx * .55, ty * .72, tz * .55), (tx, ty, tz)], [0.0022, 0.0018, 0.0014], stem, 3)
        for i in range(5):
            a = TAU * i / 5 + tx * 30
            r = 0.0145 if i else 0.0
            c = (tx + r * math.cos(a), ty + rng.uniform(0, 0.007), tz + r * math.sin(a))
            m.sweep([add(c, (0, -0.006, 0)), add(c, (0, 0.002, 0))], [0.002, 0.0095], step(rgb("#f3eedc"), 0.05), 4, spread=0.04, cap_col=(None, rgb("#fbf7e8")))
            m.patch([add(c, (0.0035 * math.cos(TAU * j / 3), 0.0026, 0.0035 * math.sin(TAU * j / 3))) for j in range(3)], rgb("#e3b838"))
    for y, a, ln in ((-0.028, 0.2, 0.07), (0.0, 3.4, 0.064), (0.024, 1.5, 0.05)):
        d = (math.cos(a), 0.5, math.sin(a))
        tip = add((0, y, 0), mul(d, ln))
        m.sweep([(0, y, 0), lerp((0, y, 0), tip, 0.6), tip], [0.0016, 0.0012, 0.0], stem, 3)
        for t in (0.3, 0.55, 0.8):
            b = lerp((0, y, 0), tip, t)
            for s in (-1, 1):
                m.leaf(b, add(b, (0.016 * math.cos(a) - s * 0.016 * math.sin(a), 0.012, 0.016 * math.sin(a) + s * 0.016 * math.cos(a))), 0.007, rgb("#7fa06a"))


def flower_head(m, top, face, n, ln, width, col, core, teeth=0, cup=0.2):
    face = norm(face)
    u = norm(cross(face, (1, 0, 0)))
    v = cross(face, u)
    for i in range(n):
        a = TAU * i / n + rng.uniform(-.08, .08)
        d = add(mul(u, math.cos(a)), mul(v, math.sin(a)))
        tip = add(add(top, mul(d, ln * rng.uniform(.88, 1.08))), mul(face, ln * (cup + (i % 2) * .12)))
        m.leaf(add(top, mul(d, ln * .14)), tip, width, col, up=face, teeth=teeth, curl=-0.06)
    m.sweep([add(top, mul(face, -0.012)), add(top, mul(face, -0.002)), add(top, mul(face, 0.008)), add(top, mul(face, 0.013))],
            [0.004, ln * .27, ln * .23, ln * .08], core, 9, spread=0.18)


def flower_stem(m, top, leaf_col):
    m.sweep(bezier((0.0, -0.08, 0.0), (-0.012, 0.01, 0.0), top, 5), [0.0038, 0.0035, 0.0032, 0.003, 0.0028, 0.0028], rgb("#557f38"), 5)
    m.leaf((-0.005, -0.015, 0.0), (-0.062, 0.035, 0.012), 0.022, leaf_col, up=(0, 0, 1))
    m.leaf((-0.006, -0.038, 0.0), (0.05, 0.004, 0.012), 0.02, leaf_col, up=(0, 0, 1))


def flower_blue(m):
    top = (0.004, 0.078, 0.004)
    flower_stem(m, top, rgb("#6d9a5a"))
    flower_head(m, top, (0.05, 0.5, 0.85), 8, 0.05, 0.026, rgb("#3a6fe0"), rgb("#4b2a7a"), teeth=2, cup=0.32)
    flower_head(m, add(top, (0, 0.004, 0.006)), (0.05, 0.5, 0.85), 6, 0.027, 0.012, rgb("#7aa6ff"), rgb("#3a2066"), cup=0.7)


def flower_white(m):
    top = (0.004, 0.078, 0.004)
    flower_stem(m, top, rgb("#4f8a40"))
    flower_head(m, top, (0.05, 0.5, 0.85), 15, 0.048, 0.017, rgb("#f7f4ea"), rgb("#f2b21e"), cup=0.1)


# ---------------------------------------------------------------- mushrooms

def gills(m, centre_y, r_out, r_in, y_in, col, n=18):
    for i in range(n):
        a, b = TAU * i / n, TAU * (i + 0.45) / n
        m.patch([(r_in * math.cos(a), y_in, r_in * math.sin(a)), (r_out * math.cos(a), centre_y - .001, r_out * math.sin(a)),
                 (r_out * math.cos(b), centre_y - .001, r_out * math.sin(b))], col, up=(0, -1, 0))


def mush_bolete(m):
    m.lathe([(0.016, -0.042), (0.029, -0.026), (0.028, -0.004), (0.02, 0.022), (0.019, 0.04)], rgb("#e9d5a8"), 10, wob=0.07, spread=0.07)
    cap, hi = rgb("#8a4a1f"), rgb("#b06a2c")
    m.lathe([(0.048, 0.03), (0.066, 0.038), (0.063, 0.052), (0.047, 0.069), (0.025, 0.079), (0.004, 0.082)],
            lambda k, i: step(rgb("#e8c94e") if k == 0 else (cap if k < 3 else hi), 0.07), 13, wob=0.07, cap_col=(rgb("#d9b83c"), hi))
    m.lathe([(0.012, -0.05), (0.015, -0.038), (0.004, -0.03)], rgb("#8a7452"), 7, at=(0.022, 0, 0.006))


def mush_fly(m):
    cream = rgb("#f2ead2")
    m.lathe([(0.022, -0.055), (0.024, -0.04), (0.013, -0.022), (0.0115, 0.02), (0.011, 0.055)], cream, 9, wob=0.05)
    m.lathe([(0.012, 0.028), (0.024, 0.012), (0.027, 0.008)], rgb("#e6dbb8"), 11, caps=(False, False), shape=lambda k, i, a: 1 + (i % 2) * .18 * (k == 2))
    m.lathe([(0.027, 0.008), (0.022, 0.013), (0.0115, 0.028)], rgb("#cfc39c"), 11, caps=(False, False), shape=lambda k, i, a: 1 + (i % 2) * .18 * (k == 0))
    prof = [(0.062, 0.048), (0.058, 0.064), (0.044, 0.08), (0.024, 0.09), (0.003, 0.093)]
    m.lathe(prof, rgb("#d3261d"), 14, wob=0.035, spread=0.07, cap_col=(cream, rgb("#e0382a")))
    gills(m, 0.047, 0.06, 0.012, 0.05, rgb("#cdbf98"))
    for a, t in ((0.3, .6), (1.5, 1.7), (2.6, .5), (3.6, 2.2), (4.6, 1.0), (5.6, 1.9), (0.9, 2.7), (3.0, 3.2), (5.0, 3.0)):
        k = int(t)
        f = t - k
        r = prof[k][0] * (1 - f) + prof[min(k + 1, 4)][0] * f
        y = prof[k][1] * (1 - f) + prof[min(k + 1, 4)][1] * f
        p = (r * math.cos(a) * 1.0, y + 0.0015, r * math.sin(a))
        m.blob(p, (0.0085, 0.0042, 0.0085), cream, 0.3, 0)


def mush_chanterelle(m):
    egg, deep = rgb("#f5a81c"), rgb("#e07f0c")
    for off, s, lean in (((0, 0, 0), 1.0, -6), ((0.042, -0.012, 0.012), 0.62, -34)):
        start = m.mark()
        wave = lambda k, i, a: 1 + (0.2 * math.sin(3 * a + 1) + 0.1 * math.sin(5 * a)) * (k >= 2) + (0.07 if i % 2 else -0.04) * (k in (1, 2))
        m.lathe([(0.009, -0.04), (0.014, -0.005), (0.03, 0.026), (0.054, 0.046), (0.05, 0.052), (0.028, 0.046), (0.004, 0.034)],
                lambda k, i: step((deep if i % 2 else egg) if k < 3 else rgb("#ffc23a"), 0.06), 16, shape=wave)
        m.move(start, off, roll=lean, scale=s)


def mush_morel(m):
    m.lathe([(0.02, -0.045), (0.022, -0.03), (0.016, -0.005), (0.018, 0.018)], rgb("#ecdcb6"), 9, wob=0.09)
    ridge, pit = rgb("#b98a4c"), rgb("#4a2f1a")
    prof = [(0.022, 0.012), (0.035, 0.024), (0.039, 0.04), (0.037, 0.056), (0.031, 0.071), (0.022, 0.085), (0.011, 0.096), (0.002, 0.102)]
    n = 12
    rings = []
    for k, (r, y) in enumerate(prof):
        ring = []
        for i in range(n):
            a = TAU * (i + 0.5 * (k % 2)) / n
            s = 1.12 if (i + k) % 2 == 0 else 0.76
            if k in (0, len(prof) - 1):
                s = 1.0
            ring.append((r * s * math.cos(a), y + rng.uniform(-.003, .003), r * s * math.sin(a)))
        rings.append(ring)
    m.rings(rings, lambda k, i: step(ridge if (i + k) % 2 == 0 else pit, 0.14))


def mush_ink(m):
    white = rgb("#efe9da")
    for off, s, lean in (((0, 0, 0), 1.0, 4), ((0.036, -0.014, 0.01), 0.68, -20)):
        start = m.mark()
        m.lathe([(0.013, -0.05), (0.009, -0.03), (0.0075, 0.03)], white, 7)
        prof = [(0.03, 0.0), (0.028, 0.022), (0.027, 0.046), (0.023, 0.068), (0.016, 0.086), (0.004, 0.095)]
        m.lathe(prof, lambda k, i: step(rgb("#1e1a26") if k == 0 else white, 0.05), 9, shape=lambda k, i, a: 1 + (0.14 if i % 2 and k < 2 else 0),
                cap_col=(rgb("#14111a"), rgb("#b88a5a")))
        for k in (1, 2, 3, 4):
            for i in range(2 if s < 1 else 3):
                a = TAU * (i + k * .37) / (2 if s < 1 else 3)
                r, y = prof[k]
                p = (r * math.cos(a), y + 0.006, r * math.sin(a))
                tip = (r * 1.38 * math.cos(a), y - 0.01, r * 1.38 * math.sin(a))
                m.leaf(p, tip, 0.012, rgb("#c99a66") if k > 2 else rgb("#d8c7a8"), up=(math.cos(a), 0.2, math.sin(a)))
        for a in (0.6, 2.4, 4.2):
            p = (0.029 * math.cos(a), 0.002, 0.029 * math.sin(a))
            m.sweep([p, add(p, (0, -0.012, 0)), add(p, (0, -0.02, 0))], [0.004, 0.0035, 0.0], rgb("#1e1a26"), 5)
        m.move(start, off, roll=lean, scale=s)


def mush_glow(m):
    m.blob((0, -0.045, 0), (0.042, 0.015, 0.032), rgb("#2e3440"), 0.22, 1)
    stem = rgb("#8fd8cc")
    for x, z, h, r, bend in ((0.0, 0.0, 0.10, 0.028, 0.006), (-0.026, 0.008, 0.058, 0.021, -0.022), (0.026, 0.004, 0.072, 0.023, 0.022), (0.004, 0.022, 0.032, 0.014, 0.006)):
        top = (x + bend, -0.038 + h, z)
        m.sweep(bezier((x * .5, -0.04, z * .5), (x, -0.038 + h * .5, z), top, 4), [0.0052, 0.004, 0.0034, 0.0032, 0.0032], stem, 5)
        start = m.mark()
        m.lathe([(r, -r * .18), (r * .93, r * .2), (r * .66, r * .56), (r * .3, r * .78), (r * .06, r * .86)],
                lambda k, i: step(rgb("#2fe0c8") if k else rgb("#9dfff0"), 0.1), 10, mat="Glow", wob=0.05,
                shape=lambda k, i, a: 1 + (i % 2) * .1 * (k == 0), cap_col=(rgb("#1a8f9a"), rgb("#8ffff0")))
        m.move(start, top, roll=-bend * 500)


# ---------------------------------------------------------------- crops and seeds

def carrot(m, tops=True):
    orange = rgb("#ee7414")
    path = [(0.0, -0.105, 0.0), (0.004, -0.085, 0.0), (0.001, -0.045, 0.0), (-0.002, 0.0, 0.0), (0.0, 0.04, 0.0), (0.0, 0.056, 0.0), (0.0, 0.062, 0.0)]
    m.sweep(path, [0.0, 0.006, 0.012, 0.0185, 0.023, 0.019, 0.009], orange, 9, spread=0.05, cap_col=(None, rgb("#b8560e")))
    for y, r, a in ((-0.05, 0.0122, 1.2), (-0.015, 0.017, 2.4), (0.02, 0.0215, 0.5), (0.036, 0.0232, 2.0)):
        m.line([(r * math.cos(a + t), y + 0.0015 * t, r * math.sin(a + t)) for t in (-0.7, 0.0, 0.7)], 0.0022, rgb("#a8480a"), up=(math.cos(a), 0, math.sin(a)))
    if not tops:
        return
    for dx, dz, h in ((0.0, 0.0, 0.105), (-0.038, 0.01, 0.085), (0.036, -0.008, 0.09)):
        tip = (dx, 0.058 + h, dz)
        mid = (dx * .35, 0.058 + h * .55, dz * .35)
        m.sweep([(0, 0.058, 0), mid, tip], [0.0034, 0.0024, 0.001], rgb("#6fa03a"), 4)
        for t in (0.0, 0.5, 0.85):
            b = lerp(mid, tip, t)
            for s in (-1, 1):
                m.leaf(b, add(b, (s * 0.02, 0.02, s * 0.004)), 0.011, GREEN if t < .8 else GREEN_L, up=(0, 0, 1), teeth=2)


def potato_body(m, centre, size, col):
    m.blob(centre, size, col, 0.07, 2, smooth=False,
           paint=lambda d: step(col, 0.045), dents=(((0.4, 0.5, 0.8), 0.14, 0.88), ((-0.7, 0.1, 0.7), 0.13, 0.9)))
    for d in ((0.38, 0.52, 0.76), (-0.68, 0.12, 0.72), (0.1, -0.35, 0.93), (0.75, 0.55, 0.3), (-0.2, 0.9, 0.3)):
        d = norm(d)
        p = tuple(centre[i] + d[i] * size[i] * 0.965 for i in range(3))
        u = norm(cross((0, 1, 0), d))
        v = cross(d, u)
        m.patch([add(p, mul(u, -0.008)), add(p, mul(v, 0.0026)), add(p, mul(u, 0.008)), add(p, mul(v, -0.001))], rgb("#7a4f24"), up=d)


def potato(m):
    potato_body(m, (0, 0, 0), (0.06, 0.042, 0.044), rgb("#c99a55"))


def tomato_body(m, r, n=20):
    red = rgb("#dd2a18")
    m.lathe([(r * .3, -r * .78), (r * .72, -r * .7), (r * .98, -r * .3), (r * 1.0, r * .2), (r * .82, r * .6), (r * .45, r * .76), (r * .12, r * .66)],
            lambda k, i: step(red if k < 4 or i % 5 else rgb("#f4572a"), 0.04), n, smooth=False, shape=lambda k, i, a: 1.0 + 0.07 * abs(math.cos(a * 2.5)) * (0 < k < 6))


def tomato(m):
    r = 0.045
    tomato_body(m, r)
    for i in range(6):
        a = TAU * i / 6 + 0.3
        m.leaf((0, r * .68, 0), (r * .78 * math.cos(a), r * (.82 + .1 * (i % 2)), r * .78 * math.sin(a)), r * .3, rgb("#4e8a2e"), curl=0.12)
    m.sweep([(0, r * .66, 0), (0.002, r * 1.05, 0), (0.012, r * 1.3, 0.002)], [0.0055, 0.0042, 0.0038], rgb("#5c8a30"), 6)


def packet(m, paper, band, emblem):
    """A folded seed packet, its picture towards +z."""
    w, h = 0.042, 0.056
    levels = [(-h, 0.95, 0.003), (-h * .8, 1.0, 0.0085), (-h * .2, 0.98, 0.012), (h * .45, 0.97, 0.009), (h * .82, 1.0, 0.0028), (h, 1.03, 0.002)]
    rings = [[(-w * k, y, t * .3), (-w * k * .6, y, t), (w * k * .6, y, t), (w * k, y, t * .3), (w * k * .6, y, -t), (-w * k * .6, y, -t)] for y, k, t in levels]
    m.rings(rings, lambda k, i: step(band if k in (0, 4) else paper, 0.04))
    # the folded top
    m.prism([(-w, -0.0045), (w, -0.0045), (w, 0.0045), (-w, 0.0045)], h - 0.008, h + 0.004, band)
    m.patch([(-0.031, -0.038, 0.0128), (0.031, -0.038, 0.0128), (0.031, 0.022, 0.0128), (-0.031, 0.022, 0.0128)], rgb("#fbf1d6"), up=(0, 0, 1))
    start = m.mark()
    emblem(m)
    m.move(start, (0, -0.008, 0.0165))
    for x, y in ((-0.03, -0.064), (-0.012, -0.068), (0.02, -0.063), (0.032, -0.069)):
        m.blob((x, y + 0.006, 0.008), (0.006, 0.004, 0.0045), rgb("#6b4a26") if x < 0 else rgb("#e8d49a"), 0.15, 0)


def seed_carrot(m):
    def emb(m):
        s = m.mark()
        carrot(m)
        m.move(s, (0, 0, 0), roll=-18, scale=0.26)
        m.move(s, (-0.001, -0.004, 0))
    packet(m, rgb("#e8a04a"), rgb("#b85a1a"), emb)


def seed_potato(m):
    def emb(m):
        s = m.mark()
        potato(m)
        m.move(s, (0, -0.006, -0.004), roll=20, scale=0.4)
        for a in (-0.6, 0.4):
            m.leaf((0.004, 0.006, 0.002), (0.004 + 0.022 * a, 0.026, 0.004), 0.013, GREEN, up=(0, 0, 1))
    packet(m, rgb("#b8905a"), rgb("#7a5530"), emb)


def seed_tomato(m):
    def emb(m):
        s = m.mark()
        tomato(m)
        m.move(s, (0, -0.006, -0.002), pitch=20, scale=0.46)
    packet(m, rgb("#8fb04c"), rgb("#4f7a2a"), emb)


def seed_herb(m):
    def emb(m):
        s = m.mark()
        herb_mint(m)
        m.move(s, (0, -0.012, 0), scale=0.28)
    packet(m, rgb("#7aa6c0"), rgb("#3c6486"), emb)


ITEMS = [stick, wood, stone, resin, reed, moss, feather, clay, iron, crystal, berry_red, berry_blue, herb_mint, herb_yarrow,
         flower_blue, flower_white, mush_bolete, mush_fly, mush_chanterelle, mush_morel, mush_ink, mush_glow,
         seed_carrot, seed_potato, seed_tomato, seed_herb, carrot, potato, tomato]
