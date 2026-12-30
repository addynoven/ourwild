"""Kitchen1..3: all that stands in the room at each step. The plan's boxes come from the same meshes."""
import math
from geo import Model, rng, shade, sub, length
from house import F, FRAME, METAL, BEAM
from shell import IX0, IX1, IZ0, CEIL, WINDOW
from kit import *

SILL = WINDOW[2] + 0.012
boxes, lamps, stations, sits = [], [], [], []


class Lean(Model):
    """Thin trim is not worth a bevel: it costs four times the triangles and nobody sees it."""

    def hexa(self, c, col, bevel=0.012, mat="Solid", skip=()):
        thin = min(length(sub(c[q], c[(0, 0, 0)])) for q in ((1, 0, 0), (0, 1, 0), (0, 0, 1)))
        super().hexa(c, col, 0.0 if thin < 0.046 and bevel < 0.02 else bevel, mat, skip)


def block(name, b):
    boxes.append(dict(zip(("name", "x0", "x1", "y0", "y1", "z0", "z1"), (name, *b))))


def lamp(name, x, y, z, switch):
    lamps.append({"name": name, "x": x, "y": y, "z": z, "switch": {"x": switch[0], "y": switch[1], "z": switch[2]}})


def station(name, kind, x, z, yaw):
    stations.append({"name": name, "kind": kind, "x": x, "y": F, "z": z, "yaw": yaw})


def bv(fine, b=0.012):
    return b if fine else 0.0


def stove_fire(m, x0, x1, y0, y1, z, fine):
    """A glowing fire door looking towards +z."""
    m.box(x0, x1, y0, y1, z - 0.012, z + 0.004, (0.45, 0.07, 0.01), 0.0, "Glow")
    if fine:
        w = (x1 - x0)
        for u, h, col, d in ((0.22, 0.6, FIRE, 0.006), (0.5, 0.85, FIRE, 0.006), (0.78, 0.5, FIRE, 0.006), (0.46, 0.45, FIRE_HI, 0.008), (0.66, 0.32, FIRE_HI, 0.008)):
            a, H = x0 + u * w, (y1 - y0) * h
            m.face([(a - w * 0.14, y0, z + d), (a + w * 0.14, y0, z + d), (a + w * 0.09, y0 + H * 0.55, z + d), (a - w * 0.02, y0 + H, z + d), (a - w * 0.1, y0 + H * 0.45, z + d)],
                   col, "Glow", (a, y0, z - 2))
        for i in (1, 2, 3):
            u = x0 + w * i / 4
            m.box(u - 0.007, u + 0.007, y0, y1, z + 0.006, z + 0.022, IRON, 0)
    for a, b, c, d in ((x0 - 0.035, x0, y0 - 0.035, y1 + 0.035), (x1, x1 + 0.035, y0 - 0.035, y1 + 0.035), (x0, x1, y0 - 0.035, y0), (x0, x1, y1, y1 + 0.035)):
        m.box(a, b, c, d, z - 0.012, z + 0.024, IRON, bv(fine, 0.008))


def split_log(m, x, y, z0, z1, r, fine):
    n = 6 if fine else 4
    a0 = rng.uniform(0, 1)
    rim = [(x + r * math.cos(a0 + 6.283 * k / n) * rng.uniform(0.8, 1.1), y + r * math.sin(a0 + 6.283 * k / n) * rng.uniform(0.8, 1.1)) for k in range(n)]
    mid = (x, y, (z0 + z1) / 2)
    bark = shade((0.085, 0.048, 0.028), 0.3)
    for k in range(n):
        p, q = rim[k], rim[(k + 1) % n]
        m.face([(p[0], p[1], z0), (p[0], p[1], z1), (q[0], q[1], z1), (q[0], q[1], z0)], shade(bark, 0.25), "Solid", mid)
    for z in (z0, z1):
        m.face([(p[0], p[1], z) for p in rim], shade((0.52, 0.31, 0.13), 0.18), "Solid", mid)


def pipe(m, x, z, y0, fine, r=0.075):
    n = sides(fine, 9)
    m.lathe((x, y0, z), [(r, 0.0), (r, CEIL - y0)], IRON, n)
    for y in (y0 + 0.02, y0 + (CEIL - y0) * 0.55, CEIL - 0.04):
        m.lathe((x, y, z), [(r * 1.3, 0.0), (r * 1.3, 0.035)], METAL, n)


def hearth(m, x0, x1, z0, z1, fine):
    """Flat stones under the stove."""
    nx = 3 if fine else 1
    for i in range(nx):
        a, b = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx
        m.box(a + 0.006, b - 0.006, F, F + 0.035 + rng.uniform(0, 0.008), z0, z1 + rng.uniform(-0.03, 0.02),
              shade((0.075, 0.075, 0.092), 0.2), bv(fine), jit=0.008 if fine else 0)


def old_stove(m, fine):
    m.begin()
    hearth(m, -3.74, -2.78, -6.72, -5.92, fine)
    for x in (-3.56, -2.98):
        for z in (-6.58, -6.14):
            s, t = (-1 if x < -3.3 else 1), (-1 if z < -6.3 else 1)
            m.beam((x + s * 0.06, F + 0.035, z + t * 0.04), (x + s * 0.035, F + 0.10, z + t * 0.02), 0.06, 0.06, IRON, bv(fine, 0.008))
            m.beam((x + s * 0.035, F + 0.09, z + t * 0.02), (x - s * 0.02, F + 0.22, z - t * 0.02), 0.075, 0.075, IRON, bv(fine, 0.012))
    c = {}
    for i, x in enumerate((0, 1)):
        for j, y in enumerate((F + 0.20, F + 0.76)):
            for k, z in enumerate((0, 1)):
                grow = 0.035 * (1 - j)
                c[(i, j, k)] = ((-3.58 - grow, -2.96 + grow)[i], y, (-6.62 - grow * 0.5, -6.14 + grow * 0.5)[k])
    m.hexa(c, IRON, bv(fine, 0.035))
    m.box(-3.66, -2.88, F + 0.76, F + 0.815, -6.70, -6.06, (0.05, 0.05, 0.062), bv(fine, 0.016))
    stove_fire(m, -3.44, -3.10, F + 0.34, F + 0.62, -6.135, fine)
    if fine:
        m.box(-3.05, -3.03, F + 0.42, F + 0.54, -6.11, -6.08, STEEL, 0.004)
        for x in (-3.45, -3.08):
            m.lathe((x, F + 0.815, -6.40), [(0.11, 0.0), (0.11, 0.008)], METAL, 9)
    pipe(m, -3.40, -6.52, F + 0.815, fine)
    block("stove", m.end())
    kettle(m, -3.10, F + 0.82, -6.30, (0.05, 0.10, 0.16), fine)
    lamp("stove_fire", -3.27, F + 0.48, -5.98, (-3.0, F + 0.48, -6.05))
    # split logs beside it, their pale ends to the room
    m.begin()
    for row, count in enumerate((4, 3, 2)):
        for i in range(count):
            x = -3.69 + i * 0.125 + row * 0.062
            y = F + 0.062 + row * 0.105
            split_log(m, x, y, -5.99 + rng.uniform(-0.02, 0.02), -5.63 + rng.uniform(-0.03, 0.03), rng.uniform(0.058, 0.072), fine)
    block("logs", m.end())


def big_stove(m, fine):
    """Step 2: a well made iron stove with two doors and a rail."""
    m.begin()
    hearth(m, -3.76, -2.64, -6.73, -5.94, fine)
    for x in (-3.64, -2.82):
        for z in (-6.62, -6.14):
            m.beam((x, F + 0.035, z), (x, F + 0.17, z), 0.085, 0.085, IRON, bv(fine, 0.022))
    m.box(-3.72, -2.74, F + 0.16, F + 0.80, -6.70, -6.11, IRON, bv(fine, 0.03))
    m.box(-3.76, -2.70, F + 0.80, F + 0.86, -6.73, -6.05, (0.05, 0.05, 0.062), bv(fine, 0.016))
    stove_fire(m, -3.60, -3.30, F + 0.40, F + 0.66, -6.098, fine)
    # oven door with a round boss
    m.box(-3.18, -2.82, F + 0.30, F + 0.70, -6.115, -6.085, (0.045, 0.045, 0.056), bv(fine))
    if fine:
        m.box(-3.10, -2.90, F + 0.62, F + 0.645, -6.085, -6.055, BRASS, 0.006)
        m.box(-3.60, -3.30, F + 0.22, F + 0.31, -6.115, -6.09, (0.04, 0.04, 0.05), 0.008)
        for x in (-3.68, -2.78):
            m.box(x - 0.012, x + 0.012, F + 0.74, F + 0.77, -6.11, -6.02, BRASS, 0.004)
        m.beam((-3.72, F + 0.755, -6.01), (-2.74, F + 0.755, -6.01), 0.022, 0.022, BRASS, 0.004)
    m.box(-3.72, -2.74, F + 0.86, F + 1.02, -6.73, -6.69, IRON, bv(fine))  # back upstand
    pipe(m, -3.45, -6.56, F + 0.86, fine, 0.085)
    block("stove", m.end())
    pot(m, -3.08, F + 0.86, -6.36, 0.14, BLUE, fine)
    kettle(m, -3.52, F + 0.86, -6.22, COPPER, fine)
    lamp("stove_fire", -3.40, F + 0.52, -5.96, (-2.82, F + 0.5, -6.02))


def range_stove(m, fine):
    """Step 3: a big cast iron range under a copper hood."""
    m.begin()
    x0, x1 = -3.77, -2.47
    hearth(m, x0, x1 + 0.02, -6.74, -5.92, fine)
    m.box(x0 + 0.06, x1 - 0.06, F + 0.03, F + 0.14, -6.70, -6.14, METAL, bv(fine))
    m.box(x0 + 0.02, x1 - 0.02, F + 0.13, F + 0.82, -6.73, -6.10, IRON, bv(fine, 0.03))
    m.box(x0, x1 + 0.01, F + 0.82, F + 0.89, -6.75, -6.04, (0.055, 0.055, 0.068), bv(fine, 0.018))
    for x in (x0 + 0.06, x1 - 0.06):  # rounded corner pilasters
        m.box(x - 0.045, x + 0.045, F + 0.13, F + 0.82, -6.11, -6.075, (0.040, 0.040, 0.050), bv(fine, 0.018))
    stove_fire(m, -3.30, -2.95, F + 0.45, F + 0.70, -6.085, fine)
    for a, b in ((-3.63, -3.38), (-2.87, -2.56)):
        m.box(a, b, F + 0.26, F + 0.70, -6.10, -6.07, (0.045, 0.045, 0.056), bv(fine))
        if fine:
            m.box(a + 0.04, b - 0.04, F + 0.63, F + 0.655, -6.07, -6.04, BRASS, 0.006)
            for yy in (0.32, 0.56):
                m.box(a + 0.015, a + 0.075, F + yy, F + yy + 0.02, -6.07, -6.062, BRASS, 0)
    m.box(-3.30, -2.95, F + 0.22, F + 0.34, -6.10, -6.075, (0.04, 0.04, 0.05), bv(fine))
    for x in (x0 + 0.05, x1 - 0.04):
        m.box(x - 0.014, x + 0.014, F + 0.75, F + 0.785, -6.10, -5.98, BRASS, bv(fine, 0.004))
    m.beam((x0 + 0.03, F + 0.77, -5.985), (x1 - 0.02, F + 0.77, -5.985), 0.026, 0.026, BRASS, bv(fine, 0.005))
    if fine:  # a cloth over the rail
        m.box(-2.83, -2.64, F + 0.46, F + 0.79, -5.972, -5.955, CREAM, 0.006, jit=0.008)
        for yy in (0.50, 0.55):
            m.box(-2.832, -2.638, F + yy, F + yy + 0.02, -5.956, -5.948, RUST, 0)
    # tiled back up to the hood
    cols = 7 if fine else 1
    for i in range(cols):
        for j in range(3 if fine else 1):
            a = x0 + (x1 - x0) * i / cols
            b = a + (x1 - x0) / cols
            h = 0.54 / (3 if fine else 1)
            y = F + 0.89 + h * j
            m.box(a + 0.004, b - 0.004, y + 0.004, y + h - 0.004, -6.75, -6.73, shade(BLUE if (i + j) % 2 else BLUE_D, 0.15), bv(fine, 0.004), skip=((2, 0),))
    block("stove", m.end())
    # copper hood: a flared skirt, a sloping bell, a square flue
    m.begin()

    def ring(y, a, b, c, d):
        return [(a, y, c), (b, y, c), (b, y, d), (a, y, d)]
    levels = [ring(2.02, -3.78, -2.44, -6.745, -6.08), ring(2.11, -3.78, -2.44, -6.745, -6.08),
              ring(2.20, -3.64, -2.62, -6.745, -6.24), ring(2.42, -3.42, -2.90, -6.745, -6.42), ring(CEIL, -3.38, -2.94, -6.745, -6.45)]
    for k in range(len(levels) - 1):
        lo, hi = levels[k], levels[k + 1]
        for i in range(4):
            j = (i + 1) % 4
            m.face([lo[i], lo[j], hi[j], hi[i]], (COPPER[0] * (0.8, 1.15, 0.92, 1.0)[k], COPPER[1] * (0.8, 1.15, 0.92, 1.0)[k], COPPER[2]), "Solid", (-3.16, (lo[0][1] + hi[0][1]) / 2, -6.6))
    m.face(levels[0], METAL, "Solid", (-3.16, 2.3, -6.4))
    for y, a, b, d in ((2.11, -3.79, -2.43, -6.07), (2.42, -3.43, -2.89, -6.41)):
        m.box(a, b, y - 0.015, y + 0.015, -6.74, d, BRASS, bv(fine, 0.006))
        if fine:
            for i in range(9):
                u = a + 0.05 + (b - a - 0.1) * i / 8
                m.box(u - 0.009, u + 0.009, y - 0.009, y + 0.009, d, d + 0.008, IRON, 0)
    m.end()
    pot(m, -3.45, F + 0.89, -6.36, 0.15, COPPER, fine)
    pot(m, -2.75, F + 0.89, -6.44, 0.11, BLUE, fine, lid=False)
    kettle(m, -2.76, F + 0.89, -6.17, COPPER, fine)
    lamp("stove_fire", -3.12, F + 0.57, -5.94, (-2.55, F + 0.6, -6.0))


def cupboards(m, x0, x1, z0, z1, top, body, knob, fine, doors):
    m.box(x0 + 0.02, x1 - 0.02, F, F + 0.09, z0, z1 - 0.08, WOOD_D, bv(fine))
    m.box(x0, x1, F + 0.09, top, z0, z1 - 0.03, body, bv(fine))
    w = (x1 - x0) / doors
    for i in range(doors):
        a, b = x0 + w * i + 0.02, x0 + w * (i + 1) - 0.02
        drawer = top - 0.20
        for y0, y1 in ((F + 0.12, drawer - 0.02), (drawer, top - 0.03)):
            m.box(a, b, y0, y1, z1 - 0.035, z1 - 0.012, shade(body, 0.18), bv(fine, 0.008))
            if fine:
                for u0, u1, v0, v1 in ((a, a + 0.045, y0, y1), (b - 0.045, b, y0, y1), (a + 0.045, b - 0.045, y0, y0 + 0.04), (a + 0.045, b - 0.045, y1 - 0.04, y1)):
                    m.box(u0, u1, v0, v1, z1 - 0.012, z1 + 0.004, shade(body, 0.18), 0.004)
        if fine:
            u = b - 0.07 if i % 2 == 0 else a + 0.07
            m.box(u - 0.016, u + 0.016, drawer - 0.14, drawer - 0.108, z1 + 0.004, z1 + 0.032, knob, 0.008)
            m.box((a + b) / 2 - 0.05, (a + b) / 2 + 0.05, top - 0.13, top - 0.11, z1 - 0.012, z1 + 0.026, knob, 0.006)


def worktop_sink(m, fine, body, top_col, knob, tap, stone):
    """Cupboards along the window wall with a sink let into the top."""
    m.begin()
    x0, x1, z0, z1 = -2.42, 0.78, -6.75, -6.14
    y = F + 0.90
    cupboards(m, x0, x1, z0, z1, y - 0.06, body, knob, fine, 5)
    sx0, sx1, sz0, sz1 = -1.34, -0.72, -6.66, -6.26
    th = 0.075 if stone else 0.055
    j = 0.006 if fine and stone else 0.0
    for a, b, c, d in ((x0 - 0.02, sx0, z0, z1 + 0.035), (sx1, x1, z0, z1 + 0.035), (sx0, sx1, z0, sz0), (sx0, sx1, sz1, z1 + 0.035)):
        m.box(a, b, y - th, y + 0.004, c, d, top_col, bv(fine, 0.018 if stone else 0.01), jit=j)
    basin = (0.33, 0.33, 0.37) if stone else STEEL
    m.box(sx0, sx1, y - 0.20, y - 0.17, sz0, sz1, basin, 0)
    for a, b, c, d in ((sx0, sx0 + 0.03, sz0, sz1), (sx1 - 0.03, sx1, sz0, sz1), (sx0 + 0.03, sx1 - 0.03, sz0, sz0 + 0.03), (sx0 + 0.03, sx1 - 0.03, sz1 - 0.03, sz1)):
        m.box(a, b, y - 0.17, y + 0.016, c, d, basin, bv(fine, 0.01))
    cx = (sx0 + sx1) / 2
    m.tube([(cx, y, -6.70), (cx, y + 0.27, -6.70), (cx, y + 0.31, -6.64), (cx, y + 0.29, -6.52), (cx, y + 0.23, -6.50)], 0.018, tap)
    if fine:
        for s in (-1, 1):
            m.box(cx + s * 0.13 - 0.018, cx + s * 0.13 + 0.018, y, y + 0.07, -6.715, -6.68, tap, 0.008)
            m.box(cx + s * 0.13 - 0.045, cx + s * 0.13 + 0.045, y + 0.07, y + 0.088, -6.706, -6.688, tap, 0.004)
    block("worktop", m.end())
    return y + 0.004


def table_set(m, fine, top_col, legs, cloth):
    """The table for four: bench along the house wall, two chairs across."""
    cx, cz = -0.05, -3.86
    y = F + 0.76
    m.begin()
    for i in range(5 if fine else 1):
        w = 0.74 / (5 if fine else 1)
        a = cz - 0.37 + w * i
        m.box(cx - 0.66, cx + 0.66, y - 0.05, y - rng.uniform(0, 0.005) * fine, a + 0.003 * fine, a + w - 0.003 * fine, shade(top_col, 0.18), bv(fine, 0.008))
    for dx in (-0.55, 0.55):
        for dz in (-0.27, 0.27):
            m.beam((cx + dx * 1.05, F, cz + dz * 1.08), (cx + dx, y - 0.05, cz + dz), 0.075, 0.075, legs, bv(fine))
        m.box(cx + dx - 0.025, cx + dx + 0.025, y - 0.13, y - 0.05, cz - 0.27, cz + 0.27, legs, bv(fine))
    m.box(cx - 0.55, cx + 0.55, F + 0.20, F + 0.26, cz - 0.03, cz + 0.03, legs, bv(fine))
    block("table", m.end())
    if cloth:
        m.box(cx - 0.45, cx + 0.45, y - 0.002, y + 0.006, cz - 0.17, cz + 0.17, cloth, 0.003 if fine else 0)
        for s in (-1, 1):
            m.box(cx + s * 0.664, cx + s * 0.676, y - 0.19, y + 0.006, cz - 0.17, cz + 0.17, cloth, 0.003 if fine else 0)
            m.box(*sorted((cx + s * 0.45, cx + s * 0.672)), y - 0.002, y + 0.0055, cz - 0.169, cz + 0.169, cloth, 0)
    # bench with a back, against the house
    m.begin()
    m.box(cx - 0.68, cx + 0.68, F + 0.42, F + 0.48, -3.40, -3.08, shade(top_col, 0.1), bv(fine))
    for dx in (-0.60, 0.60):
        m.box(cx + dx - 0.03, cx + dx + 0.03, F, F + 0.42, -3.38, -3.12, legs, bv(fine))
        m.beam((cx + dx, F + 0.44, -3.10), (cx + dx, F + 0.92, -3.065), 0.05, 0.05, legs, bv(fine))
    m.box(cx - 0.68, cx + 0.68, F + 0.74, F + 0.90, -3.10, -3.06, shade(top_col, 0.1), bv(fine))
    block("bench", m.end())
    for i, dx in enumerate((-0.33, 0.33)):
        m.begin()
        chair(m, cx + dx, F, -4.36, 1, fine, BLUE if not cloth else (0.04, 0.075, 0.15), None)
        block("chair_%d" % (i + 1), m.end())
    if fine:
        for i, dx in enumerate((-0.32, 0.32)):
            m.pillow((cx + dx, F + 0.51, -3.24), (0.42, 0.07, 0.27), ORANGE if i else RUST, yaw=0.05 - 0.1 * i, n=3)
    for i, dx in enumerate((-0.33, 0.33)):
        sits.append({"name": "bench_%d" % (i + 1), "x": cx + dx, "y": F + 0.50, "z": -3.27, "yaw": 180})
        sits.append({"name": "chair_%d" % (i + 1), "x": cx + dx, "y": F + 0.475, "z": -4.34, "yaw": 0})
    return cx, y, cz


# ---------------------------------------------------------------- step 1: second-hand
def step1(m, fine):
    old_stove(m, fine)
    bev = bv(fine)
    # one worktop on trestles
    m.begin()
    trestle(m, -1.90, F, F + 0.85, -6.70, -6.14, WOOD_D, fine)
    trestle(m, -0.45, F, F + 0.85, -6.70, -6.14, WOOD_D, fine)
    for i, (c, d) in enumerate(((-6.73, -6.52), (-6.515, -6.32), (-6.315, -6.09))):
        m.box(-2.15 - 0.04 * (i % 2), -0.15 + 0.05 * (i == 1), F + 0.85, F + 0.90 - 0.004 * i, c, d, shade(WOOD, 0.3), bev, jit=0.004 * fine)
    block("worktop", m.end())
    y = F + 0.90
    bowl(m, -1.75, y, -6.40, 0.17, (0.30, 0.34, 0.38), fine)
    m.obox((-1.05, y + 0.016, -6.34), (0.40, 0.032, 0.25), shade((0.45, 0.27, 0.11), 0.1), 0.15, bev)
    loaf(m, -1.09, y + 0.032, -6.36, 0.35, fine, 0.24)
    if fine:
        m.beam((-0.92, y + 0.038, -6.28), (-0.74, y + 0.038, -6.22), 0.05, 0.008, STEEL, 0.002)
        m.beam((-0.74, y + 0.042, -6.22), (-0.64, y + 0.042, -6.19), 0.03, 0.022, WOOD_D, 0.006)
    jar(m, -0.42, y, -6.55, fine, SAGE, 0.075, 0.20)
    mug(m, -0.30, y, -6.30, (0.45, 0.42, 0.36), fine)
    # a bucket of water underneath
    m.lathe((-1.15, F, -6.45), [(0.12, 0.0), (0.155, 0.28)], (0.12, 0.13, 0.15), sides(fine, 9), cap_top=(0.02, 0.05, 0.09))
    if fine:
        m.tube([(-1.30, F + 0.27, -6.45), (-1.15, F + 0.42, -6.45), (-1.00, F + 0.27, -6.45)], 0.008, IRON)
    # a pan on a nail
    m.box(-2.64, -2.62, 2.20, 2.22, -6.75, -6.70, IRON, 0)
    pan(m, -2.63, 2.21, -6.735, 0.17, IRON, fine)
    # the shelf with a few jars
    m.begin()
    shelf(m, IX0, IX0 + 0.27, 1.82, -4.30, -3.30, -1, fine, WOOD_D)
    block("shelf", m.end())
    for z in (-4.14, -3.95, -3.72, -3.47):
        jar(m, IX0 + 0.13, 1.82, z + rng.uniform(-0.03, 0.03), fine)
    m.begin()
    m.box(IX0 + 0.03, IX0 + 0.45, F, F + 0.34, -4.15, -3.62, shade(WOOD_D, 0.2), bev)
    if fine:
        for z in (-4.09, -3.68):
            m.box(IX0 + 0.45, IX0 + 0.465, F + 0.02, F + 0.32, z - 0.03, z + 0.03, WOOD, 0.004)
    block("crate", m.end())
    sack(m, IX0 + 0.22, F + 0.34, -3.88, 0.15, 0.34, fine)
    station("cook", "cook", -3.20, -5.55, 180)
    station("store", "store", -3.02, -3.80, 270)
    # a small table with two stools
    m.begin()
    cx, cz = 0.0, -3.80
    for i, c in enumerate((-0.30, -0.098, 0.104)):
        m.box(cx - 0.40 - 0.01 * i, cx + 0.40, F + 0.68, F + 0.72 - 0.003 * i, cz + c, cz + c + 0.196, shade(WOOD, 0.28), bev, jit=0.004 * fine)
    for dx in (-0.32, 0.32):
        for dz in (-0.23, 0.23):
            m.beam((cx + dx * 1.12, F, cz + dz * 1.15), (cx + dx, F + 0.68, cz + dz), 0.06, 0.06, WOOD_D, bev)
        m.box(cx + dx - 0.02, cx + dx + 0.02, F + 0.60, F + 0.68, cz - 0.23, cz + 0.23, WOOD_D, bev)
    block("table", m.end())
    for i, (x, z) in enumerate(((-0.60, -3.82), (0.56, -3.60))):
        m.begin()
        stool(m, x, F, z, 0.4 + i, fine)
        block("stool_%d" % (i + 1), m.end())
    mug(m, -0.14, F + 0.72, -3.72, BLUE, fine)
    bowl(m, 0.18, F + 0.72, -3.86, 0.10, CLAY, fine)
    candle(m, 0.0, F + 0.72, -3.98, 0.12, fine)
    lamp("table_candle", 0.0, F + 0.95, -3.98, (0.0, F + 0.75, -3.98))
    pendant(m, -1.45, -5.55, 2.36, 0.13, (0.05, 0.09, 0.09), fine)
    lamp("kitchen_lamp", -1.45, 2.31, -5.55, (-1.0, 1.9, -3.1))


# ---------------------------------------------------------------- step 2: well made
def step2(m, fine):
    big_stove(m, fine)
    bev = bv(fine)
    y = worktop_sink(m, fine, (0.24, 0.12, 0.048), (0.44, 0.25, 0.10), BRASS, STEEL, False)
    m.obox((-1.85, y + 0.018, -6.40), (0.46, 0.036, 0.30), (0.48, 0.30, 0.13), -0.1, bev)
    loaf(m, -1.86, y + 0.036, -6.40, 0.2, fine)
    fruit_bowl(m, -0.30, y, -6.42, fine)
    jar(m, 0.15, y, -6.58, fine, CREAM, 0.08, 0.22)
    jar(m, 0.34, y, -6.55, fine, RUST, 0.065, 0.17)
    plates(m, 0.57, y, -6.38, 5, fine)
    leaves_pot(m, -2.10, SILL, -6.72, 0.055, fine, SAGE, 0.11)
    leaves_pot(m, 0.20, SILL, -6.72, 0.05, fine, GREEN, 0.10)
    # pans on a rail by the stove
    m.beam((IX0 + 0.05, 2.20, -6.02), (IX0 + 0.05, 2.20, -5.56), 0.025, 0.025, IRON, bv(fine, 0.005))
    for z, r, col in ((-5.93, 0.14, COPPER), (-5.67, 0.11, IRON)):
        pan(m, IX0 + 0.02, 2.19, z, r, col, fine, "x")
    # herbs drying from a pole under the beam
    for x in (-2.30, -1.68):
        m.box(x - 0.006, x + 0.006, 2.52, CEIL, -6.456, -6.444, STRAW, 0)
    m.beam((-2.36, 2.52, -6.45), (-1.62, 2.52, -6.45), 0.03, 0.03, WOOD_D, bv(fine, 0.006))
    for x in (-2.26, -2.08, -1.90, -1.72):
        herbs(m, x, 2.51, -6.45, fine)
    # wall shelves with stores on the left
    m.begin()
    for yy in (1.72, 2.16):
        shelf(m, IX0, IX0 + 0.27, yy, -4.45, -3.12, -1, fine)
    cupboards_side(m, fine)
    block("shelf", m.end())
    for yy in (1.72, 2.16):
        z = -4.33
        while z < -3.22:
            if rng.random() < 0.78:
                jar(m, IX0 + 0.13, yy, z, fine)
            else:
                plates(m, IX0 + 0.14, yy, z + 0.02, 4, fine)
                z += 0.07
            z += 0.18
    basket(m, IX0 + 0.21, F + 0.62, -3.45, 0.17, fine)
    pot(m, IX0 + 0.20, F + 0.62, -4.12, 0.13, CLAY, fine)
    # two shelves on the right wall
    for yy in (1.80, 2.20):
        shelf(m, IX1 - 0.22, IX1, yy, -4.42, -3.25, 1, fine)
    for z in (-4.25, -4.05, -3.85):
        plate_up(m, IX1 - 0.06, 1.80, z, 0.10, CREAM, fine)
    for z in (-3.62, -3.45):
        mug(m, IX1 - 0.12, 1.80, z, rng.choice((BLUE, ORANGE)), fine)
    for z in (-4.25, -4.0, -3.45):
        jar(m, IX1 - 0.11, 2.20, z, fine)
    station("cook", "cook", -3.15, -5.52, 180)
    station("store", "store", -2.98, -3.80, 270)
    cx, ty, cz = table_set(m, fine, WOOD, WOOD_D, None)
    for dx in (-0.33, 0.33):
        for dz in (-0.19, 0.19):
            plates(m, cx + dx, ty, cz + dz, 1, fine, CREAM, 0.12)
            mug(m, cx + dx + 0.18, ty, cz + dz, BLUE, fine)
    jar(m, cx, ty, cz, fine, BLUE, 0.07, 0.17)
    for i in range(7 if fine else 3):
        a = i * 0.9
        tip = (cx + 0.13 * math.cos(a), ty + 0.33 + 0.04 * (i % 3), cz + 0.11 * math.sin(a))
        m.tube([(cx, ty + 0.15, cz), tip], 0.004, GREEN)
        m.lathe(tip, [(0.006, -0.012), (0.035, 0.008), (0.008, 0.02)], ORANGE if i % 2 else CREAM, 6)
    pendant(m, cx, cz, 2.02, 0.22, (0.52, 0.15, 0.022), fine)
    lamp("table_lamp", cx, 1.97, cz, (-1.0, 1.9, -3.1))
    pendant(m, -0.45, -5.55, 2.36, 0.13, BLUE, fine)
    lamp("kitchen_lamp", -0.45, 2.31, -5.55, (-1.0, 1.9, -3.1))


def cupboards_side(m, fine):
    """The low store cupboard under the left shelves."""
    x0, x1 = IX0, IX0 + 0.40
    m.box(x0, x1 - 0.02, F, F + 0.58, -4.42, -3.14, (0.24, 0.12, 0.048), bv(fine))
    m.box(x0, x1 + 0.02, F + 0.58, F + 0.62, -4.45, -3.11, WOOD, bv(fine))
    for a, b in ((-4.37, -3.80), (-3.76, -3.19)):
        m.box(x1 - 0.025, x1, F + 0.08, F + 0.52, a, b, shade((0.24, 0.12, 0.048), 0.2), bv(fine, 0.008))
        if fine:
            u = b - 0.07 if a < -4 else a + 0.07
            m.box(x1, x1 + 0.03, F + 0.34, F + 0.375, u - 0.016, u + 0.016, BRASS, 0.008)


# ---------------------------------------------------------------- step 3: rich and finished
def step3(m, fine):
    range_stove(m, fine)
    bev = bv(fine)
    y = worktop_sink(m, fine, (0.030, 0.072, 0.155), STONE_TOP, BRASS, BRASS, True)
    m.obox((-1.90, y + 0.018, -6.38), (0.50, 0.036, 0.32), (0.48, 0.30, 0.13), -0.12, bev)
    loaf(m, -1.93, y + 0.036, -6.42, 0.25, fine)
    loaf(m, -1.80, y + 0.036, -6.29, -0.15, fine, 0.22)
    jar(m, -1.55, y, -6.58, fine, ORANGE, 0.075, 0.20)
    jar(m, -2.25, y, -6.56, fine, CREAM, 0.08, 0.23)
    fruit_bowl(m, -0.32, y, -6.42, fine)
    plates(m, 0.12, y, -6.44, 7, fine)
    bowl(m, 0.14, y + 0.11, -6.44, 0.09, BLUE, fine)
    pot(m, 0.52, y, -6.46, 0.12, COPPER, fine)
    # plants in the window
    for x, r, col, reach, pc in ((-2.18, 0.058, SAGE, 0.12, CLAY), (-1.78, 0.045, GREEN, 0.09, CREAM), (-0.52, 0.05, GREEN, 0.13, CLAY),
                                 (-0.18, 0.062, SAGE, 0.11, BLUE), (0.22, 0.048, GREEN, 0.14, CLAY)):
        leaves_pot(m, x, SILL, -6.72, r, fine, col, reach, pc)
    if fine:  # red blossoms in one of them
        for i in range(6):
            a = i * 1.9
            m.lathe((-0.52 + 0.08 * math.cos(a), SILL + 0.19 + 0.025 * (i % 3), -6.71 + 0.05 * math.sin(a)), [(0.006, 0.0), (0.026, 0.016), (0.005, 0.03)], RED, 6)
    # copper pans on a rail by the stove, onions, herbs
    m.beam((IX0 + 0.05, 1.96, -6.02), (IX0 + 0.05, 1.96, -5.55), 0.025, 0.025, BRASS, bv(fine, 0.005))
    for z, r in ((-5.94, 0.125), (-5.68, 0.095)):
        pan(m, IX0 + 0.02, 1.95, z, r, COPPER, fine, "x")
    for x in (-2.30, -0.30):
        m.box(x - 0.006, x + 0.006, 2.52, CEIL, -6.456, -6.444, STRAW, 0)
    m.beam((-2.36, 2.52, -6.45), (-0.24, 2.52, -6.45), 0.035, 0.035, WOOD_D, bv(fine, 0.006))
    for i, x in enumerate((-2.27, -2.10, -1.94, -1.79, -0.66, -0.50)):
        herbs(m, x, 2.51, -6.45, fine)
    onions(m, -0.34, 2.51, -6.45, fine)
    # full larder on the left: cupboard, three shelves, sacks
    m.begin()
    for z in (-4.45, -3.11):
        m.box(IX0, IX0 + 0.29, F + 0.62, 2.54, z - 0.025, z + 0.025, WOOD_D, bev)
    for yy in (1.60, 1.99, 2.36):
        m.box(IX0, IX0 + 0.28, yy - 0.035, yy, -4.43, -3.13, shade(WOOD, 0.12), bev)
    m.box(IX0, IX0 + 0.32, 2.54, 2.59, -4.50, -3.07, WOOD, bev)
    cupboards_side(m, fine)
    block("shelf", m.end())
    for yy in (1.60, 1.99, 2.36):
        z = -4.33
        while z < -3.20:
            roll = rng.random()
            if roll < 0.70 or yy > 2.2:
                jar(m, IX0 + 0.14, yy, z, fine, h=rng.uniform(0.10, 0.14 if yy > 2.2 else 0.19))
                z += 0.155
            elif roll < 0.85:
                plates(m, IX0 + 0.14, yy, z + 0.03, 6, fine)
                z += 0.24
            else:
                bowl(m, IX0 + 0.14, yy, z + 0.03, 0.10, rng.choice((BLUE, CLAY, CREAM)), fine)
                z += 0.23
    basket(m, IX0 + 0.21, F + 0.62, -3.40, 0.17, fine, ORANGE)
    loaf(m, IX0 + 0.20, F + 0.62, -3.85, 1.6, fine)
    pot(m, IX0 + 0.20, F + 0.62, -4.20, 0.13, CLAY, fine)
    m.begin()
    sack(m, IX0 + 0.55, F, -4.28, 0.14, 0.42, fine)
    block("sack", m.end())
    # crockery dresser on the right, between the worktop and the opening
    m.begin()
    x0, x1, z0, z1 = IX1 - 0.34, IX1, -6.11, -5.56
    blue = (0.030, 0.072, 0.155)
    m.box(x0, x1, F, F + 0.86, z0, z1, blue, bev)
    m.box(x0 - 0.025, x1, F + 0.86, F + 0.91, z0 - 0.02, z1 + 0.02, WOOD, bev)
    for a, b in ((z0 + 0.03, (z0 + z1) / 2 - 0.008), ((z0 + z1) / 2 + 0.008, z1 - 0.03)):
        m.box(x0 - 0.018, x0, F + 0.08, F + 0.78, a, b, shade(blue, 0.2), bv(fine, 0.008))
        if fine:
            u = b - 0.05 if a < -5.9 else a + 0.05
            m.box(x0 - 0.048, x0 - 0.018, F + 0.48, F + 0.515, u - 0.015, u + 0.015, BRASS, 0.008)
    for z in (z0 + 0.02, z1 - 0.02):
        m.box(x1 - 0.20, x1, F + 0.91, 2.50, z - 0.02, z + 0.02, blue, bev)
    m.box(x1 - 0.02, x1, F + 0.91, 2.50, z0 + 0.04, z1 - 0.04, WOOD_D, 0)
    for yy in (1.83, 2.17):
        m.box(x1 - 0.20, x1 - 0.02, yy - 0.025, yy, z0 + 0.04, z1 - 0.04, WOOD, bev)
    m.box(x1 - 0.25, x1, 2.50, 2.56, z0 - 0.03, z1 + 0.03, blue, bev)
    block("dresser", m.end())
    for yy in (1.83, 2.17):
        for z in (-5.98, -5.835, -5.69):
            plate_up(m, x1 - 0.07, yy, z, 0.095 if yy < 2 else 0.11, CREAM, fine)
    for z in (-5.98, -5.82, -5.67):
        mug(m, x1 - 0.14, 1.51, z, ORANGE, fine)
    # plate shelf and a hanging plant on the right wall by the table
    for yy in (1.86, 2.26):
        shelf(m, IX1 - 0.22, IX1, yy, -4.42, -3.20, 1, fine)
    for z in (-4.26, -4.04, -3.82):
        plate_up(m, IX1 - 0.06, 1.86, z, 0.105, CREAM, fine)
    leaves_pot(m, IX1 - 0.12, 1.86, -3.42, 0.07, fine, GREEN, 0.17)
    for z in (-4.22, -3.97):
        jar(m, IX1 - 0.11, 2.26, z, fine)
    basket(m, IX1 - 0.13, 2.26, -3.55, 0.11, fine, RED)
    station("cook", "cook", -3.10, -5.50, 180)
    station("store", "store", -2.98, -3.80, 270)
    # the set table, with candles
    cx, ty, cz = table_set(m, fine, (0.36, 0.17, 0.060), WOOD_D, CREAM)
    ty += 0.006
    for dx in (-0.33, 0.33):
        for dz in (-0.21, 0.21):
            s = 1 if dx < 0 else -1
            plates(m, cx + dx, ty, cz + dz, 1, fine, BLUE, 0.125)
            bowl(m, cx + dx, ty + 0.016, cz + dz, 0.082, CREAM, fine, ORANGE)
            mug(m, cx + dx + s * 0.19, ty, cz + dz * 0.75, ORANGE, fine)
            if fine:
                m.box(cx + dx - 0.165, cx + dx - 0.145, ty, ty + 0.008, cz + dz - 0.08, cz + dz + 0.08, BRASS, 0)
    for dx, h in ((-0.12, 0.19), (0.13, 0.14)):
        candle(m, cx + dx, ty, cz + 0.02, h, fine)
        lamp("candle_%d" % (1 if dx < 0 else 2), cx + dx, ty + h + 0.1, cz + 0.02, (cx + dx, ty + 0.05, cz + 0.02))
    loaf(m, cx + 0.0, ty, cz - 0.11, 1.57, fine, 0.2)
    pot(m, cx + 0.0, ty, cz + 0.17, 0.085, COPPER, fine)
    # three pendant lamps
    for name, x, z, rim, r in (("table_lamp", cx, cz, 2.06, 0.23), ("kitchen_lamp", -1.70, -5.55, 2.36, 0.16), ("sink_lamp", -0.55, -5.55, 2.36, 0.16)):
        pendant(m, x, z, rim, r, COPPER, fine)
        lamp(name, x, round(rim - 0.05, 3), z, (-1.0, 1.9, -3.1))
    # a woven rug between the doors
    m.begin()
    for i in range(9 if fine else 3):
        w = 2.1 / (9 if fine else 3)
        a = -2.45 + w * i
        m.box(a, a + w, F, F + 0.012 + 0.0005 * (i % 2), -5.55, -4.80, (RUST, ORANGE, RUST, BLUE, CREAM)[i % 5], 0.004 if fine else 0, skip=((1, 0),))
    m.end()
    if fine:
        for x in (-2.47, -0.33):
            for i in range(9):
                z = -5.52 + i * 0.088
                m.box(x - 0.03, x + 0.03, F, F + 0.008, z, z + 0.02, CREAM, 0)


STEPS = {1: step1, 2: step2, 3: step3}


def build_step(step, lod=0):
    rng.seed(100 + step)
    for store in (boxes, lamps, stations, sits):
        store.clear()
    m = Lean("Kitchen%d" % step)
    STEPS[step](m, lod == 0)
    return m


def plan_of(step):
    """The plan's entries that belong to one step."""
    build_step(step, 0)
    tag = lambda items: [dict(i, step=step) for i in items]
    return {"furniture": tag(boxes), "lamps": tag(lamps), "stations": tag(stations), "sit": tag(sits)}
