"""Shared shapes and colours of the bedroom and the pier. Pure Python (no bpy): walk.py uses it too.
Colours and the soft folds, leaves and mugs follow the cabin's own shell.py and room.py."""
import math
from geo import Model, rng, shade, add, sub, mul, norm, cross

TIMBER = (0.020, 0.015, 0.017)
FRAME = (0.008, 0.008, 0.010)
ROOF = (0.012, 0.016, 0.026)
METAL = (0.010, 0.010, 0.012)
LIGHT = (0.46, 0.27, 0.12)
FLOOR = (0.25, 0.135, 0.060)
BEAM = (0.20, 0.095, 0.038)
DECK = (0.145, 0.085, 0.048)
PILE = (0.050, 0.034, 0.028)
STONE = (0.060, 0.062, 0.075)
STONE_L = (0.15, 0.155, 0.17)
GLASS = (0.16, 0.24, 0.32)
BLUE = (0.028, 0.060, 0.135)
BLUE_D = (0.015, 0.028, 0.070)
ORANGE = (0.55, 0.16, 0.025)
RUST = (0.27, 0.060, 0.018)
CREAM = (0.66, 0.55, 0.38)
WOOD = (0.31, 0.155, 0.062)
BARK = (0.085, 0.048, 0.028)
CLAY = (0.36, 0.12, 0.055)
GREEN = (0.045, 0.135, 0.052)
STEEL = (0.20, 0.22, 0.25)
ROPE = (0.34, 0.24, 0.11)
WICKER = (0.42, 0.23, 0.08)
WARM = (1.0, 0.60, 0.24)
FIRE = (1.0, 0.34, 0.04)

blocks, lamps = [], []


def reset(seed):
    blocks.clear()
    lamps.clear()
    rng.seed(seed)


def box_of(name, b):
    return dict(zip(("name", "x0", "x1", "y0", "y1", "z0", "z1"), (name, *[round(v, 3) for v in b])))


def block(name, b):
    blocks.append(box_of(name, b))


def lamp(name, pos, switch=None):
    s = switch or pos
    lamps.append({"name": name, "x": round(pos[0], 3), "y": round(pos[1], 3), "z": round(pos[2], 3),
                  "switch": {"x": round(s[0], 3), "y": round(s[1], 3), "z": round(s[2], 3)}})


def windy(col, a):
    """A colour with its wind weight."""
    return (col[0], col[1], col[2], a)


def sheet(m, grid, col_of, inside_up=False, thick=0.006):
    """A cloth given as rows of points, seen from both sides. col_of(row, column) is the colour."""
    for i in range(len(grid) - 1):
        for k in range(len(grid[0]) - 1):
            q = [grid[i][k], grid[i + 1][k], grid[i + 1][k + 1], grid[i][k + 1]]
            col = col_of(i, k)
            for tri in (q[:3], [q[0], q[2], q[3]]):
                n = cross(sub(tri[1], tri[0]), sub(tri[2], tri[0]))
                n = norm(n)
                if n[1] < -1e-3 or (abs(n[1]) <= 1e-3 and n[2] < 0):
                    n = mul(n, -1)
                c = mul(tuple(map(sum, zip(*tri))), 1 / 3)
                m.face(list(tri), col, "Solid", sub(c, n))
                if thick:
                    back = [sub(p, mul(n, thick)) for p in tri]
                    m.face(back, col, "Solid", add(sub(c, mul(n, thick)), n))


def prism(m, ring, y0, y1, col, mat="Solid", bottom=True):
    """An upright solid with the outline `ring` [(x, z), ...]."""
    cx = sum(p[0] for p in ring) / len(ring)
    cz = sum(p[1] for p in ring) / len(ring)
    mid = (cx, (y0 + y1) / 2, cz)
    for i, p in enumerate(ring):
        q = ring[(i + 1) % len(ring)]
        m.face([(p[0], y0, p[1]), (q[0], y0, q[1]), (q[0], y1, q[1]), (p[0], y1, p[1])], col, mat, mid)
    m.face([(p[0], y1, p[1]) for p in ring], col, mat, mid)
    if bottom:
        m.face([(p[0], y0, p[1]) for p in ring], col, mat, mid)


def plank(m, x0, x1, y1, z0, z1, col, t=0.05, fine=True, along="x"):
    """A board with split, uneven ends running along x or z."""
    if not fine:
        m.box(x0, x1, y1 - t, y1, z0, z1, col, 0.0)
        return
    u0, u1, v0, v1 = (x0, x1, z0, z1) if along == "x" else (z0, z1, x0, x1)
    g = 0.006
    j = lambda: rng.uniform(-0.03, 0.035)
    ring = [(u0 + j(), v0 + g), ((u0 + u1) / 2, v0 + g + rng.uniform(-0.005, 0.008)), (u1 + j(), v0 + g),
            (u1 + j() * 1.6, (v0 + v1) / 2 + rng.uniform(-0.03, 0.03)), (u1 + j(), v1 - g),
            ((u0 + u1) / 2, v1 - g), (u0 + j(), v1 - g), (u0 + j() * 1.6, (v0 + v1) / 2 + rng.uniform(-0.03, 0.03))]
    if along == "z":
        ring = [(b, a) for a, b in ring]
    top = y1 - rng.uniform(0, 0.008)
    prism(m, ring, y1 - t, top, col)


def log(m, x, z, y0, y1, r, col, n=6, lean=(0.0, 0.0), taper=0.8, knots=True, cap=None):
    """A crooked, many-sided pile with a chipped head; never a clean tube."""
    levels = [y0, y0 + (y1 - y0) * 0.55, y1 - 0.14, y1 - 0.03] if knots else [y0, y1]
    a0 = rng.uniform(0, 6)
    radii = [r * (0.9 + 0.2 * rng.random()) for _ in range(n)]
    rings = []
    for li, y in enumerate(levels):
        t = (y - y0) / max(y1 - y0, 1e-3)
        k = 1.0 if li == 0 else (taper + (1 - taper) * (1 - t)) * rng.uniform(0.9, 1.14)
        ox, oz = lean[0] * t + rng.uniform(-0.012, 0.012), lean[1] * t + rng.uniform(-0.012, 0.012)
        ring = []
        for i in range(n):
            a = a0 + 2 * math.pi * i / n + li * 0.09
            top = rng.uniform(-0.035, 0.03) if li == len(levels) - 1 and knots else 0.0
            ring.append((x + ox + math.cos(a) * radii[i] * k, y + top, z + oz + math.sin(a) * radii[i] * k))
        rings.append(ring)
    for li in range(len(rings) - 1):
        mid = (x, (levels[li] + levels[li + 1]) / 2, z)
        c = shade(col, 0.18)
        for i in range(n):
            j = (i + 1) % n
            q = [rings[li][i], rings[li][j], rings[li + 1][j], rings[li + 1][i]]
            m.face(q[:3], c, "Solid", mid)
            m.face([q[0], q[2], q[3]], c, "Solid", mid)
    head = (x + lean[0], y1 + 0.02, z + lean[1])
    for i in range(n):
        m.face([rings[-1][i], rings[-1][(i + 1) % n], head], cap or shade((0.20, 0.11, 0.05), 0.2), "Solid", (x, y1 - 0.3, z))
    m.face(rings[0], col, "Solid", (x, y0 + 0.3, z))


def cord(m, a, b, sag, r, col, n=8):
    """A hanging rope from a to b; returns its points."""
    pts = []
    for i in range(n + 1):
        t = i / n
        p = add(a, mul(sub(b, a), t))
        pts.append((p[0], p[1] - sag * 4 * t * (1 - t), p[2]))
    for p, q in zip(pts, pts[1:]):
        m.beam(p, q, r * 2, r * 2, col, 0.0)
    return pts


def gem(m, x, y, z, r, h, col, mat="Glow"):
    """A small faceted bulb, a drop with a point below."""
    top, bot = (x, y + h * 0.4, z), (x, y - h * 0.6, z)
    ring = [(x + r * math.cos(a), y, z + r * math.sin(a)) for a in (0.4 + i * 2 * math.pi / 5 for i in range(5))]
    for i in range(5):
        for tip in (top, bot):
            m.face([ring[i], ring[(i + 1) % 5], tip], col, mat, (x, y, z))


def shade_lamp(m, x, y, z, r, col, name, fine=True):
    """A crooked paper shade with a glowing mouth; y is its lower rim."""
    n = 7 if fine else 5
    a0 = rng.uniform(0, 6)
    low = [(x + r * (1.0 if i % 2 else 0.86) * math.cos(a0 + i * 6.283 / n), y + (0.012 if i % 2 else -0.012),
            z + r * (1.0 if i % 2 else 0.86) * math.sin(a0 + i * 6.283 / n)) for i in range(n)]
    up = [(x + 0.012 + r * 0.42 * math.cos(a0 + i * 6.283 / n), y + r * 1.25, z + r * 0.42 * math.sin(a0 + i * 6.283 / n)) for i in range(n)]
    lit = (1.0, 0.52, 0.16)
    for i in range(n):
        j = (i + 1) % n
        m.face([low[i], low[j], up[j], up[i]], shade(col, 0.15), "Solid", (x, y + r * 0.6, z))
        m.face([low[i], low[j], (x, y + r * 0.35, z)], lit, "Glow", (x, y + r, z))
    m.face(up, col, "Solid", (x, y, z))
    lamp(name, (x, y + 0.02, z))


def leaves_pot(m, x, y, z, r, count, reach, height, fine, pot=CLAY):
    m.lathe((x, y, z), [(r * 0.62, 0.0), (r, r * 1.35), (r * 1.16, r * 1.42), (r * 1.1, r * 1.75)], pot, 7 if fine else 5,
            cap_top=(0.02, 0.012, 0.008), wob=0.06)
    base = (x, y + r * 1.75, z)
    for i in range(count if fine else count // 3):
        a = i * 2.4 + rng.uniform(-0.4, 0.4)
        up = rng.uniform(0.35, 1.0) * height
        out = rng.uniform(0.35, 1.0) * reach
        mid = (x + math.cos(a) * out * 0.45, base[1] + up * 0.8, z + math.sin(a) * out * 0.45)
        m.beam(base, mid, 0.012, 0.012, GREEN, 0.0)
        tip = (x + math.cos(a) * out, mid[1] + rng.uniform(-0.2, 0.08) * height, z + math.sin(a) * out)
        m.leaf(mid, tip, reach * rng.uniform(0.35, 0.55), windy(shade(GREEN, 0.4), 0.08))


def books(m, x, y, z, count, yaw=0.0, sink=0.0):
    """`sink` lets each book reach that far into the one below, so their faces do not share a plane."""
    for _ in range(count):
        h = rng.uniform(0.028, 0.05)
        w, d = rng.uniform(0.18, 0.26), rng.uniform(0.13, 0.17)
        a = yaw + rng.uniform(-0.3, 0.3)
        m.obox((x, y + h / 2, z), (w, h, d), rng.choice((BLUE, RUST, GREEN, CREAM, ORANGE)), a, 0.0)
        m.obox((x, y + h / 2, z), (w - 0.012, h - 0.014, d + 0.008), (0.6, 0.52, 0.38), a, 0.0)
        y += h - sink
    return y


def curtain(m, x0, x1, z, top, foot, col, folds, gather_left, out, fine):
    """A tied-back curtain in the x-y plane at depth z; `out` is the direction of its folds."""
    n = folds if fine else 3
    heights = [top, top - (top - foot) * 0.45, top - (top - foot) * 0.64, foot]
    pinch = [1.0, 0.72, 0.46, 0.80]
    if not fine:
        heights, pinch = [top, foot], [1.0, 0.8]
    edge, far = (x0, x1) if gather_left else (x1, x0)
    grid = []
    for r, y in enumerate(heights):
        row = []
        for k in range(n + 1):
            t = k / n
            dy = rng.uniform(-0.035, 0.035) if r == len(heights) - 1 else 0.0
            row.append((edge + (far - edge) * t * pinch[r], y + dy, z + out * (0.045 if k % 2 else -0.012)))
        grid.append(row)
    cols = [shade(col, 0.22) for _ in range(n)]
    sheet(m, grid, lambda i, k: windy(cols[k], 0.03 * i))
    if fine:  # the tie
        y = heights[2]
        m.box(min(edge, edge + (far - edge) * 0.5) - 0.01, max(edge, edge + (far - edge) * 0.5) + 0.01, y - 0.02, y + 0.025,
              z - 0.03, z + 0.065, ROPE, 0.006)
