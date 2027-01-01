"""The PC's finer cabin (Resources/ModelsFine): the same places and sizes, with rounded edges, grain in the vertex colour,
round turned things, soft cloth and some things more. geo.FINE turns it on. Pure Python, no bpy.

Nothing here draws from geo's shared random numbers: that would move what is built after it."""
import math
import random


LEVEL = 0  # how lean: 0 all of it; 1 and 2 for rooms that would pass their budget


def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)


def norm(a):
    n = math.sqrt(a[0] ** 2 + a[1] ** 2 + a[2] ** 2) or 1.0
    return (a[0] / n, a[1] / n, a[2] / n)


def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def noise(*key):
    """-1..1, the same for the same key on every run."""
    v = math.sin(sum(k * f for k, f in zip(key, (12.9898, 78.233, 37.719, 4.581)))) * 43758.5453
    return (v - math.floor(v)) * 2 - 1


def tint(col, k):
    return (col[0] * k, col[1] * k, col[2] * k)


# ---------------------------------------------------------------- solids

def solid(m, c, col, bevel, mat):
    """geo.hexa's six-sided solid as a rounded timber: a rounded section drawn along the longest side.
    False when it is too thin to round (the caller then builds it as before)."""
    size = []
    for a in range(3):
        edges = []
        for key, p in c.items():
            if key[a] == 0:
                q = tuple(1 if i == a else key[i] for i in range(3))
                edges.append(math.dist(c[q], p))
        size.append(sum(edges) / 4)
    if mat != "Solid" or min(size) < 0.018 or LEVEL > 2 and max(size) < 0.35:
        return False
    d = min(max(bevel * 2.5, 0.008), min(size) * 0.36)
    g = max(range(3), key=lambda a: size[a])
    a, b = [x for x in range(3) if x != g]
    A, B, L = size[a], size[b], size[g]
    seed = sum(p[0] * 3.1 + p[1] * 5.3 + p[2] * 7.7 for p in c.values())
    # wood grain shows on light wood; dark paint and metal keep nearly one tone (the houses' dye reads it)
    grain = 0.22 if max(col) > 0.12 else 0.09
    long = L > 0.25

    def steps(side):
        return min((5, 2, 1, 1)[LEVEL], int(side / 0.09)) if L > 0.5 and side > 0.12 else 1

    def section(i):
        r = max(d - i, 0.0)
        corners = ((A - i - r, B - i - r, 0), (i + r, B - i - r, 90), (i + r, i + r, 180), (A - i - r, i + r, 270))
        arcs = [[(x + r * math.cos(math.radians(t0 + k)), y + r * math.sin(math.radians(t0 + k))) for k in ((0, 45, 90), (0, 45, 90), (0, 90), (0, 90))[LEVEL]]
                for x, y, t0 in corners]
        out = []
        for n, arc in enumerate(arcs):
            out += [(p, 1.14 if 0 < k < len(arc) - 1 else 1.08 if len(arc) == 2 else 1.0) for k, p in enumerate(arc)]  # worn edges are paler
            p, q = arc[-1], arcs[(n + 1) % 4][0]
            parts = steps(A if n % 2 == 0 else B)
            out += [((p[0] + (q[0] - p[0]) * k / parts, p[1] + (q[1] - p[1]) * k / parts), 1.0) for k in range(1, parts)]
        return out

    mids = int((L - 2 * d) / (0.7, 1.6, 1e9, 1e9)[LEVEL]) if long else 0
    stations = [(0.0, d * 0.65), (d * 0.75, 0.0)]
    stations += [(d * 0.75 + (L - 1.5 * d) * k / (mids + 1), 0.0) for k in range(1, mids + 1)]
    stations += [(L - d * 0.75, 0.0), (L, d * 0.65)]

    def point(ua, ub, t):
        s = [0.0, 0.0, 0.0]
        s[a], s[b], s[g] = ua / A, ub / B, t / L
        out = (0.0, 0.0, 0.0)
        for key, p in c.items():
            w = 1.0
            for i in range(3):
                w *= s[i] if key[i] else 1 - s[i]
            out = add(out, mul(p, w))
        return out

    rings, colours = [], {}
    for n, (t, i) in enumerate(stations):
        ring = []
        for j, ((ua, ub), wear) in enumerate(section(i)):
            p = point(ua, ub, t)
            k = (1 + grain * noise(seed, j * 1.7) + grain * 0.35 * noise(seed, j * 0.9, n * 2.3)) * wear
            colours.setdefault(p, tint(col, min(1.26, max(0.9 if max(col) < 0.12 else 0.74, k))))
            ring.append(p)
        rings.append(ring)
    pick = colours.__getitem__
    centre = point(A / 2, B / 2, L / 2)
    for n in range(len(rings) - 1):
        p, q = rings[n], rings[n + 1]
        inner = point(A / 2, B / 2, (stations[n][0] + stations[n + 1][0]) / 2)
        for j in range(len(p)):
            k = (j + 1) % len(p)
            m.face([p[j], p[k], q[k], q[j]], pick, mat, inner)
    for ring in (rings[0], rings[-1]):
        m.face(ring, pick, mat, centre)
    return True


def lathe_rings(profile):
    """Rounds the rim at both ends of a turned thing."""
    out = list(profile)
    for end, step in ((0, 1), (-1, -1)):
        r, h = profile[end]
        tall = abs(profile[end + step][1] - h)
        e = min(0.007, r * 0.15, tall * 0.35)
        if e > 0.001:
            at = 0 if end == 0 else len(out) - 1
            out[at] = (r, h + e * step)
            out.insert(at if end == 0 else at + 1, (r - e, h))
    return out


def tube(m, path, r, col, mat="Solid", n=8):
    """A round bar along `path`, without breaks at the bends."""
    n = min(n, (24, 6, 4, 4)[LEVEL])
    rings = []
    for i, p in enumerate(path):
        d = norm(sub(path[min(i + 1, len(path) - 1)], path[max(i - 1, 0)]))
        s = norm(cross((0, 1, 0) if abs(d[1]) < 0.9 else (1, 0, 0), d))
        t = cross(d, s)
        rings.append([add(p, add(mul(s, r * math.cos(6.2832 * k / n)), mul(t, r * math.sin(6.2832 * k / n)))) for k in range(n)])
    for i in range(len(rings) - 1):
        mid = mul(add(path[i], path[i + 1]), 0.5)
        for k in range(n):
            j = (k + 1) % n
            m.face([rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]], col, mat, mid)
    m.face(rings[0], col, mat, path[1])
    m.face(rings[-1], col, mat, path[-2])


def pillow(m, rng, centre, size, col, yaw, tilt, n, puff, lump):
    """A cushion or quilt with a rounded outline, small creases and a piped seam."""
    # the same numbers as geo's cushion draws, so that what comes after stays where it was
    rough = {side: [[rng.uniform(-lump, lump) if 0 < i < n and 0 < k < n else 0.0 for k in range(n + 1)]
                    for i in range(n + 1)] for side in (-1, 1)}
    cy, sy, ct, st = math.cos(yaw), math.sin(yaw), math.cos(tilt), math.sin(tilt)
    fine = (max(10, n * 2), 8, 6, 5)[LEVEL]

    def place(x, y, z):
        y, z = y * ct - z * st, y * st + z * ct
        x, z = x * cy + z * sy, -x * sy + z * cy
        return add(centre, (x, y, z))

    def bumps(grid, u, v):
        x, y = (u + 1) / 2 * n, (v + 1) / 2 * n
        i, k = min(int(x), n - 1), min(int(y), n - 1)
        fx, fy = x - i, y - k
        return (grid[i][k] * (1 - fx) * (1 - fy) + grid[i + 1][k] * fx * (1 - fy)
                + grid[i][k + 1] * (1 - fx) * fy + grid[i + 1][k + 1] * fx * fy)

    def soft(w):  # closer rows towards the seam
        return math.sin(w * math.pi / 2)

    grids, colours = {}, {}
    for side in (-1, 1):
        g = []
        for i in range(fine + 1):
            row = []
            for k in range(fine + 1):
                u, v = soft(i / fine * 2 - 1), soft(k / fine * 2 - 1)
                full = max(0.0, (1 - u * u) * (1 - v * v)) ** 0.33
                crease = 0.007 * full * math.sin(u * 5.1 + v * 3.3 + centre[0] * 9) * math.sin(v * 4.2 - u * 2.1 + centre[2] * 7)
                t = side * (size[1] / 2 * (1 - puff + puff * full) + crease) + bumps(rough[side], u, v)
                edge = max(abs(u), abs(v))
                if edge > 0.999:
                    t = side * min(size[1] / 2 * (1 - puff), 0.012)
                x = u * size[0] / 2 * (1 - 0.07 * v ** 6)
                z = v * size[2] / 2 * (1 - 0.07 * u ** 6)
                p = place(x, t, z)
                colours[p] = tint(col, 1.1 if edge > 0.999 else 0.93 + 0.1 * full)
                row.append(p)
            g.append(row)
        grids[side] = g
    pick = colours.__getitem__
    for side, g in grids.items():
        for i in range(fine):
            for k in range(fine):
                m.face([g[i][k], g[i + 1][k], g[i + 1][k + 1]], pick, "Solid", centre)
                m.face([g[i][k], g[i + 1][k + 1], g[i][k + 1]], pick, "Solid", centre)
    lo, hi = grids[-1], grids[1]
    edge = [(i, 0) for i in range(fine)] + [(fine, k) for k in range(fine)]
    edge += [(i, fine) for i in range(fine, 0, -1)] + [(0, k) for k in range(fine, 0, -1)]
    for e, (i, k) in enumerate(edge):
        i2, k2 = edge[(e + 1) % len(edge)]
        m.face([lo[i][k], lo[i2][k2], hi[i2][k2], hi[i][k]], pick, "Solid", centre)


def cloth(m, at, across, along, col, away, thick=0.006):
    """A hanging or thrown cloth: at(u, v) over 0..1, both faces."""
    grid = [[at(i / across, k / along) for k in range(along + 1)] for i in range(across + 1)]
    colours = {}
    for i in range(across + 1):
        for k in range(along + 1):
            colours[grid[i][k]] = tint(col, 1.0 + 0.16 * math.cos(i / across * math.pi * across / 4) + 0.04 * noise(i, k))
    pick = colours.__getitem__
    back = {p: add(p, mul(away, -thick)) for row in grid for p in row}
    for p, q in back.items():
        colours[q] = colours[p]
    for i in range(across):
        for k in range(along):
            quad = [grid[i][k], grid[i + 1][k], grid[i + 1][k + 1], grid[i][k + 1]]
            mid = mul(tuple(map(sum, zip(*quad))), 0.25)
            for tri in (quad[:3], [quad[0], quad[2], quad[3]]):
                m.face(tri, pick, "Solid", sub(mid, away))
                m.face([back[p] for p in tri], pick, "Solid", add(mid, away))


def curtain(m, x, side, start, step, width, rows, pinch, col, folds):
    """A drawn-back curtain in round folds, gathered in the middle."""
    def between(values, v):
        f = v * (len(values) - 1)
        i = min(int(f), len(values) - 2)
        t = f - i
        t = t * t * (3 - 2 * t)
        return values[i] + (values[i + 1] - values[i]) * t

    def at(u, v):
        deep = 0.032 * math.sin(u * folds * math.pi) * (0.5 + 0.5 * abs(between(pinch, v) - 0.4) / 0.6)
        hem = 0.012 * math.sin(u * folds * 2.1) if v > 0.999 else 0.0
        return (x + 0.008 + deep, between(rows, v) + hem, start + step * u * width * between(pinch, v))

    cloth(m, at, folds * 4, 12, col, (1, 0, 0), 0.005)


# ---------------------------------------------------------------- what the fine cabin has on top

IRON = (0.022, 0.022, 0.026)
BRASS = (0.35, 0.22, 0.07)
PAPER = (0.72, 0.64, 0.48)


def shingles(m, ceil_y, roof, z0, z1):
    """Single wooden shingles over both slopes, in rows from the eave to the ridge."""
    r = random.Random(41)
    rows = 18
    for s in (-1, 1):
        for row in range(rows):
            low, high = 4.70 - row * 4.62 / rows, 4.70 - (row + 1.45) * 4.62 / rows
            high = max(high, 0.02)
            z = z0 - 0.03 - r.uniform(0, 0.2)
            while z < z1 + 0.02:
                w = r.uniform(0.2, 0.34)
                a, b = max(z, z0 - 0.04), min(z + w - 0.012, z1 + 0.04)
                z += w
                if b - a < 0.05:
                    continue
                drop = r.uniform(-0.035, 0.035)
                col = tint(roof, r.uniform(0.75, 1.35))
                lift = r.uniform(0.0, 0.008)
                x0, x1 = low + drop, high

                def p(x, up, zz, s=s):
                    return (s * x, ceil_y(x) + 0.23 + up, zz)
                k = min(0.035, (b - a) / 4)
                # the lower edge has its corners worn round
                butt = [(x0 - 0.04, a), (x0, a + k), (x0, b - k), (x0 - 0.04, b)]
                top = [p(x, 0.034 + lift, zz) for x, zz in butt] + [p(x1, 0.006, b), p(x1, 0.006, a)]
                under = (s * (x0 + x1) / 2, ceil_y((x0 + x1) / 2) + 0.1, (a + b) / 2)
                for tri in ((0, 1, 2), (0, 2, 3), (0, 3, 4), (0, 4, 5)):
                    m.face([top[i] for i in tri], col, "Solid", under)
                foot = [p(x, 0.004, zz) for x, zz in butt]
                for i in range(3):
                    m.face([top[i], top[i + 1], foot[i + 1], foot[i]], tint(col, 1.25), "Solid", under)
                for i, j, zz in ((0, 5, a), (3, 4, b)):
                    m.face([top[i], top[j], p(x1, 0.0, zz), foot[i]], col, "Solid", (s * (x0 + x1) / 2, under[1] + 0.15, (a + b) / 2))


def sag(m, ceil_y):
    """The roof's middle has settled a little: only what lies on the roof moves."""
    def down(p):
        x, y, z = p
        over = (y - ceil_y(x) - 0.07) / 0.13
        if over <= 0 or abs(x) > 4.9:
            return p
        along = max(0.0, 1 - ((z - 0.35) / 3.8) ** 2)
        return (x, y - 0.085 * min(1.0, over) * along * (1 - 0.65 * abs(x) / 4.9), z)
    m.faces = [([down(p) for p in pts], col, mat) for pts, col, mat in m.faces]


def casing(m, P, o, col, sill):
    """A second, deeper frame outside a window, with a drip board over it and a thick sill under it."""
    u0, u1, v0, v1 = o

    def board(a, b, c, d, out):
        m.hexa({(i, j, k): P(u, v, w) for i, u in enumerate((a, b)) for j, v in enumerate((c, d)) for k, w in enumerate((-out, -0.025))},
               col, 0.012)
    board(u0 - 0.075, u0 - 0.015, v0 - 0.04, v1 + 0.04, 0.115)
    board(u1 + 0.015, u1 + 0.075, v0 - 0.04, v1 + 0.04, 0.115)
    board(u0 - 0.13, u1 + 0.13, v1 + 0.06, v1 + 0.12, 0.17)
    board(u0 - 0.10, u1 + 0.10, v1 + 0.02, v1 + 0.065, 0.13)
    if sill:
        board(u0 - 0.12, u1 + 0.12, v0 - 0.10, v0 - 0.035, 0.18)
        for u in (u0 - 0.04, u1 - 0.02):
            board(u, u + 0.06, v0 - 0.22, v0 - 0.09, 0.09)


def stud(m, x, y, z, s, r, col=IRON):
    """A round nail head facing along x."""
    ring = [(x, y + r * math.cos(k * 0.785), z + r * math.sin(k * 0.785)) for k in range(8)]
    tip = (x + s * r * 0.7, y, z)
    for k in range(8):
        m.face([ring[k], ring[(k + 1) % 8], tip], col, "Solid", (x - s, y, z))


def door_iron(m, w):
    """Strap hinges, nail heads and a ring to knock with; the leaf runs from the hinge towards -z."""
    for x, s in ((-0.13, -1), (-0.06, 1)):
        face = x + s * 0.006
        for y in (0.34, 1.93):
            m.box(*sorted((x, face + s * 0.006)), y - 0.032, y + 0.032, -w * 0.66, -0.015, IRON, 0.004)
            tip = [(face + s * 0.006, y + 0.055, -w * 0.66), (face + s * 0.006, y, -w * 0.76), (face + s * 0.006, y - 0.055, -w * 0.66)]
            m.face(tip, IRON, "Solid", (x - s, y, -w * 0.6))
            for k in range(5):
                stud(m, face + s * 0.006, y, -0.07 - k * w * 0.13, s, 0.014)
            tube(m, [(face, y - 0.055, -0.012), (face, y + 0.055, -0.012)], 0.016, IRON)
        for y in (0.12, 2.02):
            for k in range(6):
                stud(m, x, y, -0.09 - k * (w - 0.18) / 5, s, 0.011)
    zc, yc = -(w - 0.12), 1.38
    tube(m, [(-0.04, yc + 0.065 * math.cos(k * 0.524), zc + 0.065 * math.sin(k * 0.524)) for k in range(13)], 0.008, IRON)
    m.box(-0.06, -0.035, yc + 0.05, yc + 0.095, zc - 0.022, zc + 0.022, IRON, 0.006)


def outside(m, shell):
    """More on the house: the roof of single shingles, the windows' deep casings, the loft beams, worn stones."""
    F, LOFT = shell.F, shell.LOFT
    shingles(m, shell.ceil_y, shell.ROOF, -3.45, 4.15)
    for P, o in ((shell.back, shell.BACK_WIN), (shell.back, shell.LOFT_WIN), (shell.right, shell.RIGHT_WIN), (shell.left, shell.LEFT_WIN)):
        casing(m, P, o, shell.TRIM, True)
    d = shell.DOOR
    casing(m, shell.right, (d["z0"], d["z1"], F, F + d["h"]), shell.TRIM, False)
    # thick beams under the loft, with knees against the back wall
    for x in (-2.45, -1.1, 0.36, 1.55, 2.75):
        m.box(x - 0.07, x + 0.07, LOFT - 0.235, LOFT - 0.062, -2.79, -0.162, shell.BEAM, 0.022)
        m.beam((x, LOFT - 0.62, -2.80), (x, LOFT - 0.22, -2.42), 0.09, 0.09, shell.BEAM, 0.016)
    # nail heads at the ends of the floor boards
    for i in range(40):
        x = -3.70 + i * 0.19
        for z in (-2.62, 0.02 + 0.04 * noise(i), 2.62):
            m.lathe((x, F, z), [(0.009, 0.0), (0.007, 0.003)], IRON, 6)


def steps(m, shell):
    """The way up to the deck: a worn nosing on each step, flat stones at the foot."""
    r = random.Random(53)
    for z0, z1, y in ((0.0, 0.30, 0.30), (0.30, 0.60, 0.60)):  # a worn nosing on each step
        m.box(3.99, 5.43, y - 0.045, y + 0.004, z0 - 0.025, z0 + 0.04, tint(shell.DECK, r.uniform(0.9, 1.2)), 0.014)
    for x, z in ((4.35, -0.22), (4.95, -0.34)):  # flat stones at the foot
        m.lathe((x, -0.03, z), [(0.24, 0.0), (0.22, 0.045), (0.14, 0.055)], tint(shell.STONE, 1.3), 9, wob=0.09)

def open_book(m, cx, y, cz, yaw):
    c, s = math.cos(yaw), math.sin(yaw)

    def at(x, h, z):
        return (cx + x * c + z * s, y + h, cz - x * s + z * c)
    for side in (-1, 1):
        def page(u, v, side=side):
            return at(side * u * 0.155, 0.016 + 0.020 * math.sin(min(1.0, u * 1.5) * math.pi * 0.75), (v - 0.5) * 0.21)
        cloth(m, page, 8, 2, PAPER, (0, 1, 0), 0.014)
        m.obox(at(side * 0.081, 0.004, 0), (0.17, 0.008, 0.23), (0.10, 0.025, 0.018), yaw, 0.004)
        for k in range(8):  # lines of writing
            u0, u1, v = 0.18, 0.88 - 0.25 * abs(noise(side, k)), 0.14 + k * 0.1
            pts = [add(page(u, v + dv), (0, 0.0012, 0)) for u, dv in ((u0, 0), (u1, 0), (u1, 0.022), (u0, 0.022))]
            m.face(pts, (0.10, 0.08, 0.07), "Solid", at(0, -1, 0))
    m.beam(at(0.01, 0.022, -0.02), at(0.05, 0.012, 0.15), 0.014, 0.003, (0.27, 0.060, 0.018), 0)


def candle(m, x, y, z, h):
    m.lathe((x, y, z), [(0.045, 0.0), (0.05, 0.012)], BRASS, 10)
    m.lathe((x, y + 0.012, z), [(0.019, 0.0), (0.017, h)], (0.75, 0.68, 0.50), 8)
    m.lathe((x, y + h + 0.012, z), [(0.006, 0.0), (0.009, 0.014), (0.002, 0.038)], (1.0, 0.55, 0.12), 6, "Glow")


def furnishings(m, room):
    """Things that say someone lives here. All on furniture, on the walls or overhead: nothing new to walk into."""
    F, LOFT = room.F, room.LOFT
    wood = room.WOOD
    # the table grows heavy: thick legs and rails, and the book left open on it
    top = F + 0.4625
    for x in (-1.43, -0.47):
        for z in (1.25, 1.65):
            m.beam((x, F, z), (x, F + 0.40, z), 0.085, 0.085, wood, 0.018)
    for z in (1.25, 1.65):
        m.box(-1.43, -0.47, F + 0.33, F + 0.40, z - 0.02, z + 0.02, wood, 0.01)
    for x in (-1.43, -0.47):
        m.box(x - 0.02, x + 0.02, F + 0.33, F + 0.40, 1.25, 1.65, wood, 0.01)
    open_book(m, -0.94, top, 1.42, -0.16)
    candle(m, -0.50, top, 1.62, 0.085)
    for s in (-1, 1):  # spectacles
        tube(m, [(-0.86 + s * 0.031 + 0.024 * math.cos(k * 0.628), top + 0.006, 1.63 + 0.022 * math.sin(k * 0.628)) for k in range(11)], 0.0028, BRASS, n=6)
    tube(m, [(-0.867, top + 0.012, 1.63), (-0.853, top + 0.012, 1.63)], 0.0028, BRASS, n=6)
    # herbs drying from the beam over the kitchen
    r = random.Random(61)
    for x in (1.25, 1.45, 2.95, 3.2):
        y, z = LOFT - 0.24, -0.20
        tube(m, [(x, y, z), (x, y - 0.09, z)], 0.004, room.CREAM, n=5)
        for i in range(16):
            a, out = i * 2.4, r.uniform(0.02, 0.08)
            base = (x, y - 0.08, z)
            tip = (x + out * math.cos(a), y - r.uniform(0.19, 0.27), z + out * math.sin(a))
            m.leaf(base, tip, 0.045, tint(room.GREEN if x < 2 else (0.20, 0.13, 0.05), r.uniform(0.7, 1.5)))
    # a clock on the back wall
    cx, cy = -2.95, F + 1.78
    ring = [(cx + 0.17 * math.cos(k * 0.314), cy + 0.17 * math.sin(k * 0.314), -2.755) for k in range(20)]
    m.face(ring, room.CREAM, "Solid", (cx, cy, -3))
    tube(m, ring + ring[:1], 0.024, wood)
    tube(m, [(cx, cy, -2.74), (cx, cy + 0.11, -2.74)], 0.006, IRON, n=5)
    tube(m, [(cx, cy, -2.735), (cx + 0.075, cy - 0.02, -2.735)], 0.008, IRON, n=5)
    # a board shelf by the door with jars and a lantern, above the heads
    m.box(3.58, 3.80, F + 1.92, F + 1.955, -0.55, 0.55, wood, 0.012)
    for z in (-0.45, 0.45):
        m.beam((3.79, F + 1.74, z), (3.63, F + 1.92, z), 0.03, 0.03, IRON, 0.006)
    for i, z in enumerate((-0.40, -0.22, -0.06)):
        r_, h = 0.055 + 0.008 * noise(i), 0.12 + 0.04 * noise(i, 3)
        m.lathe((3.69, F + 1.955, z), [(r_, 0.0), (r_, h), (r_ * 0.7, h + 0.03)], (room.CLAY, room.CREAM, room.GREEN)[i], 12)
    for i in range(3):
        y = F + 1.955 + i * 0.042
        m.obox((3.69, y + 0.021, 0.18), (0.17, 0.040, 0.23), (room.BLUE, room.RUST, room.GREEN)[i], 0.12 * noise(i, 5), 0.007)
    candle(m, 3.68, F + 1.955, 0.42, 0.11)
    # a knitted runner thrown over the back of the sofa
    def throw(u, v):
        x = -0.62 + u * 0.36
        path = ((-0.285, 0.60), (-0.31, 0.775), (-0.39, 0.805), (-0.50, 0.77), (-0.52, 0.45))
        f = v * (len(path) - 1)
        i = min(int(f), len(path) - 2)
        t = f - i
        z = path[i][0] + (path[i + 1][0] - path[i][0]) * t
        y = path[i][1] + (path[i + 1][1] - path[i][1]) * t
        return (x + 0.012 * math.sin(v * 7 + u * 3), F + y + 0.012 + 0.008 * math.sin(u * 17) , z)
    cloth(m, throw, 12, 12, room.CREAM, (0, 1, 0), 0.01)
    # a rolled map and a pencil pot on the desk
    y = F + 0.775
    tube(m, [(-2.30, y + 0.03, 2.62), (-1.92, y + 0.03, 2.68)], 0.028, PAPER, n=12)
    tube(m, [(-2.16, y + 0.03, 2.642), (-2.10, y + 0.03, 2.652)], 0.030, room.RUST, n=12)
    m.lathe((-1.72, y, 2.50), [(0.038, 0.0), (0.042, 0.09)], room.BLUE_D, 12, cap_top=(0.01, 0.01, 0.015))
    for k in range(4):
        a = k * 1.7
        tube(m, [(-1.72, y + 0.05, 2.50), (-1.72 + 0.04 * math.cos(a), y + 0.17 + 0.012 * k, 2.50 + 0.04 * math.sin(a))], 0.0045, room.ORANGE if k % 2 else room.GREEN, n=6)
