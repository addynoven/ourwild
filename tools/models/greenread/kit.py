"""Colours, small props and plan helpers shared by the greenhouse and the reading room."""
import math
from geo import Model, rng, shade, add, sub, mul, norm, cross

TIMBER = (0.020, 0.015, 0.017)
FRAME = (0.008, 0.008, 0.010)
METAL = (0.010, 0.010, 0.012)
ROOF = (0.012, 0.016, 0.026)
LIGHT = (0.46, 0.27, 0.12)
FLOOR = (0.25, 0.135, 0.060)
BEAM = (0.20, 0.095, 0.038)
WOOD = (0.31, 0.155, 0.062)
OLD = (0.17, 0.115, 0.075)
BARK = (0.085, 0.048, 0.028)
STONE = (0.060, 0.062, 0.075)
BRICK = (0.20, 0.060, 0.032)
MORTAR = (0.10, 0.075, 0.065)
SOIL = (0.040, 0.020, 0.012)
BURLAP = (0.30, 0.20, 0.09)
CLAY = (0.40, 0.13, 0.05)
GREEN = (0.045, 0.135, 0.052)
LEAF = (0.070, 0.200, 0.060)
BLUE = (0.028, 0.060, 0.135)
BLUE_D = (0.015, 0.028, 0.070)
ORANGE = (0.55, 0.16, 0.025)
RUST = (0.27, 0.060, 0.018)
CREAM = (0.66, 0.55, 0.38)
PAPER = (0.72, 0.64, 0.46)
BRASS = (0.45, 0.26, 0.055)
STEEL = (0.20, 0.22, 0.25)
GLASS = (0.16, 0.24, 0.32)
WARM = (1.0, 0.60, 0.24)
FIRE = (1.0, 0.34, 0.04)

F = 0.60
BOOKS = (BLUE, RUST, GREEN, CREAM, ORANGE, BLUE_D, (0.10, 0.04, 0.06), BEAM)


def turned(cx, cz, yaw):
    """Local (x, height above floor, z) to room space; local +z is the piece's front."""
    c, s = math.cos(yaw), math.sin(yaw)

    def at(x, y, z):
        return (cx + x * c + z * s, F + y, cz - x * s + z * c)
    return at


def prism(m, pts, y0, y1, col, mat="Solid", top=None):
    """An upright solid over the outline pts [(x, z)], going from y0 to y1."""
    mid = (sum(p[0] for p in pts) / len(pts), (y0 + y1) / 2, sum(p[1] for p in pts) / len(pts))
    n = len(pts)
    for i in range(n):
        a, b = pts[i], pts[(i + 1) % n]
        m.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], col, mat, mid)
    m.face([(x, y1, z) for x, z in pts], top or col, mat, mid)
    m.face([(x, y0, z) for x, z in pts], col, mat, mid)


def path(m, pts, r0, r1, col):
    """A bent stem through pts, thinning from r0 to r1."""
    n = len(pts) - 1
    for i, (a, b) in enumerate(zip(pts, pts[1:])):
        r = r0 + (r1 - r0) * i / max(1, n - 1)
        m.beam(a, b, r * 2, r * 2, col, 0.0)


def leaves(m, at, count, spread, size, col, droop=0.3):
    for i in range(count):
        a = i * 2.4 + rng.uniform(-0.5, 0.5)
        base = add(at, (rng.uniform(-spread, spread) * 0.5, rng.uniform(-spread, spread) * 0.5, rng.uniform(-spread, spread) * 0.5))
        s = size * rng.uniform(0.7, 1.25)
        tip = add(base, (math.cos(a) * s, rng.uniform(-droop - 0.4, 0.5) * s, math.sin(a) * s))
        m.leaf(base, tip, s * 0.62, shade(col, 0.45))


def pot(m, x, y, z, r, fine, col=CLAY, soil=True):
    """A clay pot with a thick rim; its own lean and shade."""
    c = shade(col, 0.25)
    m.lathe((x, y, z), [(r * 0.66, 0.0), (r * 0.98, r * 1.45), (r * 1.18, r * 1.5), (r * 1.14, r * 1.85)], c, 8 if fine else 5,
            cap_top=SOIL if soil else shade(col, 0.1), turn=rng.uniform(0, 1))


def clod(m, x, y, z, r, col):
    a = rng.uniform(0, 3)
    base = [(x + r * math.cos(a + i * 2.09), y, z + r * math.sin(a + i * 2.09)) for i in range(3)]
    top = (x + rng.uniform(-r, r) * 0.3, y + r * 0.7, z + rng.uniform(-r, r) * 0.3)
    for i in range(3):
        m.face([base[i], base[(i + 1) % 3], top], col, "Solid", (x, y - 0.05, z))


def bulb(m, x, y, z, r, col=WARM):
    """A small pointed lamp."""
    ring = [(x + r * math.cos(i * 1.5708), y, z + r * math.sin(i * 1.5708)) for i in range(4)]
    for i in range(4):
        for tip in ((x, y + r * 1.1, z), (x, y - r * 1.6, z)):
            m.face([ring[i], ring[(i + 1) % 4], tip], col, "Glow", (x, y, z))


def books_row(m, x0, x1, y, zback, depth, h_max, face=1, fine=True):
    """Books standing on a shelf, some leaning, with gaps; spines look towards +z*face."""
    x = x0
    while x < x1 - 0.03:
        if not fine:
            w = min(x1 - x, rng.uniform(0.3, 0.6))
            m.box(x, x + w - 0.04, y, y + h_max * rng.uniform(0.65, 0.9), *sorted((zback, zback + face * depth * 0.8)), rng.choice(BOOKS), 0)
            x += w
            continue
        r = rng.random()
        if r < 0.07:
            x += rng.uniform(0.05, 0.14)
            continue
        w = rng.uniform(0.028, 0.068)
        if x + w > x1:
            break
        h = h_max * rng.uniform(0.6, 0.95)
        d = depth * rng.uniform(0.7, 0.95)
        lean = rng.uniform(0.04, 0.09) if r > 0.93 else 0.0
        c = {}
        for i, px in enumerate((x, x + w - 0.004)):
            for j, py in enumerate((y, y + h)):
                for k, pz in enumerate((zback, zback + face * d)):
                    c[(i, j, k)] = (px + lean * j, py, pz)
        m.hexa(c, shade(rng.choice(BOOKS), 0.2), 0.0, skip=((1, 0),))
        x += w + lean


def book_stack(m, x, y, z, count, yaw=0.0):
    for i in range(count):
        h = rng.uniform(0.028, 0.05)
        w, d = rng.uniform(0.19, 0.27), rng.uniform(0.13, 0.18)
        a = yaw + rng.uniform(-0.3, 0.3)
        m.obox((x, y + h / 2, z), (w, h, d), rng.choice(BOOKS), a, 0.0)
        m.obox((x, y + h / 2, z), (w - 0.012, h - 0.014, d + 0.008), PAPER, a, 0.0)
        y += h
    return y


def mug(m, x, y, z, col):
    m.lathe((x, y, z), [(0.036, 0.0), (0.046, 0.095)], col, 7, cap_top=(0.05, 0.022, 0.012))
    m.tube([(x + 0.04, y + 0.075, z), (x + 0.078, y + 0.055, z), (x + 0.04, y + 0.022, z)], 0.008, col)


def box_dict(name, x0, x1, y0, y1, z0, z1, step=None):
    d = dict(zip(("name", "x0", "x1", "y0", "y1", "z0", "z1"), (name, *(round(v, 3) for v in (x0, x1, y0, y1, z0, z1)))))
    if step:
        d["step"] = step
    return d


def place(name, x, y, z, yaw, step=None, **extra):
    d = {"name": name, "x": round(x, 3), "y": round(y, 3), "z": round(z, 3), "yaw": yaw}
    d.update(extra)
    if step:
        d["step"] = step
    return d


def lamp_dict(name, pos, switch, step=None):
    d = {"name": name, "x": round(pos[0], 3), "y": round(pos[1], 3), "z": round(pos[2], 3),
         "switch": {"x": round(switch[0], 3), "y": round(switch[1], 3), "z": round(switch[2], 3)}}
    if step:
        d["step"] = step
    return d
