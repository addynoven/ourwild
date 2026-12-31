"""GreenhouseShell, Greenhouse1..3 and PlanGreenhouse. x -8..-4, z -7..-3.03, floor 0.6."""
import math
from geo import Model, rng, shade, add
from kit import *

X0, X1, Z0, Z1 = -8.0, -4.0, -7.0, -3.03
T = 0.16
EAVE, RIDGE, RX = 2.72, 3.50, -6.0
BASE = 1.12   # top of the brick wall
X_IN = X1 + 0.05   # everything towards the kitchen ends inside its wall


def roof_y(x):
    return RIDGE - (RIDGE - EAVE) * abs(x - RX) / 2.0


def bricks(m, a, b, along_x, w0, w1, fine):
    """A low brick wall from a to b; w0..w1 is its thickness."""
    def box(u0, u1, y0, y1, d0, d1, col):
        if along_x:
            m.box(u0, u1, y0, y1, d0, d1, col, 0.0)
        else:
            m.box(d0, d1, y0, y1, u0, u1, col, 0.0)
    if not fine:
        box(a, b, 0.40, BASE, w0, w1, BRICK)
        return
    box(a + 0.02, b - 0.02, 0.40, 1.05, w0 + 0.018, w1 - 0.018, MORTAR)
    for row in range(5):
        y = 0.40 + row * 0.13
        u = a
        first = 0.16 if row % 2 else 0.31
        while u < b - 0.02:
            v = min(b, u + first)
            if b - v < 0.1:
                v = b
            proud = rng.uniform(-0.008, 0.008)
            box(u + 0.006, v - 0.006, y + 0.008, y + 0.124 - rng.uniform(0, 0.012), w0 - proud, w1 + proud, shade(BRICK, 0.4))
            u = v
            first = 0.31
    u = a
    while u < b - 0.02:   # stone sill, chipped
        v = min(b, u + rng.uniform(0.5, 0.75))
        if b - v < 0.2:
            v = b
        box(u + 0.004, v - 0.004, 1.05, BASE + rng.uniform(-0.008, 0.008), w0 - 0.025, w1 + 0.025, shade(STONE, 0.3))
        u = v


def build_shell(lod=0):
    rng.seed(41)
    m = Model("GreenhouseShell")
    fine = lod == 0
    # the side wall runs on into the other two, so the corners have no slit
    bricks(m, X0, X_IN, True, Z0 + 0.01, Z0 + T, fine)
    bricks(m, X0, X_IN, True, Z1 - T, Z1 - 0.01, fine)
    bricks(m, Z0 + 0.05, Z1 - 0.05, False, X0 + 0.01, X0 + T, fine)

    def bar(a, b, w, h=None):
        m.beam(a, b, w, h or w, FRAME, 0.0)

    def glass(pts, out):
        m.face(pts, GLASS, "Glass", out)

    # corner posts
    for x0, x1 in ((X0 + 0.03, X0 + 0.13), (X1 - 0.11, X_IN)):
        for z in (Z0 + 0.08, Z1 - 0.08):
            m.box(x0, x1, BASE - 0.04, EAVE + 0.02, z - 0.05, z + 0.05, FRAME, 0.01 if fine else 0)
    # front and back: mullions, transom, gable
    for z, out in ((Z0 + 0.08, -20), (Z1 - 0.08, 20)):
        xs = [X0 + 0.08 + i * (X1 - X0 - 0.14) / 6 for i in range(7)]
        if fine:
            for x in xs[1:-1]:
                bar((x, BASE, z), (x, roof_y(x) - 0.03, z), 0.035, 0.05)
            bar((xs[0], 2.34, z), (xs[-1], 2.34, z), 0.035)
            bar((xs[0], EAVE, z), (xs[-1], EAVE, z), 0.05)
            # small pointed arches in the top lights
            for a, b in zip(xs, xs[1:]):
                mid = (a + b) / 2
                bar((a, 2.16, z), (mid, 2.33, z), 0.018)
                bar((mid, 2.33, z), (b, 2.16, z), 0.018)
        glass([(X0 + 0.02, BASE - 0.03, z), (X_IN, BASE - 0.03, z), (X_IN, EAVE + 0.03, z), (X0 + 0.02, EAVE + 0.03, z)], (RX, 2, z + out))
        glass([(X0 + 0.02, EAVE + 0.03, z), (X_IN, EAVE + 0.03, z), (RX, RIDGE, z)], (RX, 2, z + out))
    # the west side
    x = X0 + 0.08
    zs = [Z0 + 0.08 + i * (Z1 - Z0 - 0.16) / 6 for i in range(7)]
    glass([(x, BASE - 0.03, zs[0]), (x, BASE - 0.03, zs[-1]), (x, EAVE + 0.03, zs[-1]), (x, EAVE + 0.03, zs[0])], (-20, 2, -5))
    if fine:
        for z in zs[1:-1]:
            bar((x, BASE, z), (x, EAVE, z), 0.05, 0.035)
        bar((x, 2.34, zs[0]), (x, 2.34, zs[-1]), 0.035)
    for x0, x1 in ((X0 + 0.02, X0 + 0.12), (X1 - 0.11, X_IN)):   # eave beams
        m.box(x0, x1, EAVE - 0.02, EAVE + 0.05, Z0 + 0.02, Z1 - 0.02, FRAME, 0.008 if fine else 0)
    # roof
    for ex in (X0 + 0.02, X1 - 0.01):
        glass([(ex, EAVE + 0.03, Z0 + 0.05), (ex, EAVE + 0.03, Z1 - 0.05), (RX, RIDGE, Z1 - 0.05), (RX, RIDGE, Z0 + 0.05)], (RX, 0, -5))
        for i in range(7):
            if not fine and i not in (0, 6):
                continue
            z = Z0 + 0.05 + i * (Z1 - Z0 - 0.10) / 6
            m.beam((ex, EAVE + 0.02, z), (RX, RIDGE, z), 0.075 if i in (0, 6) else 0.045, 0.06, FRAME, 0.0)
        if fine:   # one glazing bar half way up each slope
            hx = (ex + RX) / 2
            bar((hx, roof_y(hx) + 0.02, Z0 + 0.05), (hx, roof_y(hx) + 0.02, Z1 - 0.05), 0.025)
    m.box(RX - 0.05, RX + 0.05, RIDGE - 0.04, RIDGE + 0.04, Z0, Z1 - 0.005, FRAME, 0.01 if fine else 0)
    if fine:   # iron cresting and finials
        z = Z0 + 0.22
        i = 0
        while z < Z1 - 0.2:
            h = 0.065 if i % 2 else 0.04
            m.face([(RX, RIDGE + 0.03, z - 0.05), (RX, RIDGE + 0.03, z + 0.05), (RX, RIDGE + 0.03 + h, z)], METAL, "Solid", (RX - 1, RIDGE, z))
            m.face([(RX - 0.004, RIDGE + 0.03, z - 0.05), (RX - 0.004, RIDGE + 0.03, z + 0.05), (RX - 0.004, RIDGE + 0.03 + h, z)], METAL, "Solid", (RX + 1, RIDGE, z))
            z += 0.17
            i += 1
        for z in (Z0 + 0.06, Z1 - 0.06):
            m.lathe((RX, RIDGE + 0.02, z), [(0.035, 0.0), (0.012, 0.03), (0.032, 0.055), (0.004, 0.10)], METAL, 6)
    # floor: a grid of slats over the dark ground
    m.box(X0 + 0.05, X_IN, 0.50, 0.565, Z0 + 0.05, Z1 - 0.05, (0.030, 0.016, 0.009), 0.0)
    if fine:
        nx, nz = 6, 6
        w, d = (X1 - X0 - T) / nx, (Z1 - Z0 - 2 * T) / nz
        for i in range(nx):
            for k in range(nz):
                x, z = X0 + T + i * w, Z0 + T + k * d
                col = shade(FLOOR, 0.3)
                for s in range(4):
                    if (i + k) % 2:
                        m.box(x + 0.012, x + w - 0.012, 0.555, F, z + s * d / 4 + 0.012, z + (s + 1) * d / 4 - 0.008, shade(col, 0.1), 0.0, skip=((1, 0),))
                    else:
                        m.box(x + s * w / 4 + 0.012, x + (s + 1) * w / 4 - 0.008, 0.555, F, z + 0.012, z + d - 0.012, shade(col, 0.1), 0.0, skip=((1, 0),))
    else:
        m.box(X0 + T, X1, 0.565, F, Z0 + T, Z1 - T, FLOOR, 0.0, skip=((1, 0),))
    # footing: posts and dark beams under the floor
    for z in (Z0 + 0.09, Z1 - 0.09):
        m.box(X0 + 0.02, X1, 0.28, 0.40, z - 0.07, z + 0.07, TIMBER, 0.0)
    m.box(X0 + 0.02, X0 + 0.16, 0.28, 0.40, Z0 + 0.16, Z1 - 0.16, TIMBER, 0.0)
    for x in (X0 + 0.1, RX, X1 - 0.12):
        for z in (Z0 + 0.1, Z1 - 0.1):
            m.box(x - 0.08, x + 0.08, 0.0, 0.28, z - 0.08, z + 0.08, shade(STONE, 0.3), 0.03 if fine else 0, jit=0.015 if fine else 0)
    return m


# ---------------------------------------------------------------- what stands inside
# beds: x0, x1, z0, z1, where one stands to plant, yaw
BEDS = [
    (-7.80, -7.14, -6.80, -5.22, (-6.78, -5.85), -90),
    (-7.80, -7.14, -4.92, -3.23, (-6.76, -4.30), -90),
    (-7.00, -5.72, -6.80, -6.16, (-6.36, -5.78), 180),
    (-5.52, -4.24, -6.80, -6.16, (-4.88, -5.78), 180),
    (-6.96, -5.72, -3.85, -3.23, (-6.34, -4.22), 0),
    (-5.52, -4.24, -3.85, -3.23, (-4.88, -4.22), 0),
]
BED_TOP = F + 0.46
SOIL_Y = F + 0.40


def pots_of(bed):
    x0, x1, z0, z1 = bed[:4]
    long_x = x1 - x0 > z1 - z0
    na, nb = 4, 2
    out = []
    for i in range(na):
        for k in range(nb):
            u, v = (i + 0.5) / na, (k + 0.5) / nb
            a, b = (u, v) if long_x else (v, u)
            out.append([round(x0 + 0.07 + a * (x1 - x0 - 0.14), 3), round(SOIL_Y + 0.02, 3), round(z0 + 0.07 + b * (z1 - z0 - 0.14), 3)])
    return out


def bed(m, b, fine):
    x0, x1, z0, z1 = b[:4]
    for h0, h1 in ((0.03, 0.21), (0.225, 0.41)) if fine else ((0.03, 0.41),):
        for (a, c, along) in ((z0, z0 + 0.045, True), (z1 - 0.045, z1, True), (x0, x0 + 0.045, False), (x1 - 0.045, x1, False)):
            col = shade(OLD, 0.4)
            top = F + h1 - rng.uniform(0, 0.025)
            if along:
                m.box(x0 + 0.01, x1 - 0.01, F + h0, top, a, c, col, 0.01 if fine else 0, jit=0.008 if fine else 0)
            else:
                m.box(a, c, F + h0, top, z0 + 0.05, z1 - 0.05, col, 0.01 if fine else 0, jit=0.008 if fine else 0)
    for x in (x0 + 0.02, x1 - 0.02):
        for z in (z0 + 0.02, z1 - 0.02):
            m.box(x - 0.035, x + 0.035, F, BED_TOP - rng.uniform(0, 0.04), z - 0.035, z + 0.035, shade(BARK, 0.3), 0.012 if fine else 0, jit=0.01 if fine else 0)
    # raked soil: furrows along the long side
    long_x = x1 - x0 > z1 - z0
    nu, nv = (5, 7) if fine else (1, 2)
    grid = []
    for i in range(nu + 1):
        row = []
        for k in range(nv + 1):
            u, v = i / nu, k / nv
            a, c = (u, v) if long_x else (v, u)
            y = SOIL_Y + (rng.uniform(-0.008, 0.022) if 0 < i < nu and 0 < k < nv else -0.006)
            row.append((x0 + 0.04 + a * (x1 - x0 - 0.08), y if fine else SOIL_Y, z0 + 0.04 + c * (z1 - z0 - 0.08)))
        grid.append(row)
    for i in range(nu):
        for k in range(nv):
            col = SOIL
            q = [grid[i][k], grid[i + 1][k], grid[i + 1][k + 1], grid[i][k + 1]]
            below = ((x0 + x1) / 2, 0, (z0 + z1) / 2)
            m.face(q[:3], col, "Solid", below)
            m.face([q[0], q[2], q[3]], col, "Solid", below)
    for i in range(16 if fine else 0):
        clod(m, rng.uniform(x0 + 0.09, x1 - 0.09), SOIL_Y, rng.uniform(z0 + 0.09, z1 - 0.09), rng.uniform(0.022, 0.05), shade((0.075, 0.038, 0.020), 0.35))


def watering_can(m, x, z, yaw, fine, y=0.0):
    at = turned(x, z, yaw)
    col = (0.07, 0.19, 0.20)
    c = at(0, y, 0)
    m.lathe(c, [(0.115, 0.0), (0.135, 0.02), (0.11, 0.22), (0.12, 0.235)], col, 9 if fine else 6, cap_top=(0.012, 0.03, 0.035))
    path(m, [at(0.09, y + 0.05, 0), at(0.22, y + 0.17, 0), at(0.32, y + 0.27, 0)], 0.022, 0.014, col)
    m.beam(at(0.30, y + 0.255, 0), at(0.36, y + 0.305, 0), 0.075, 0.075, BRASS, 0.02 if fine else 0)
    m.tube([at(-0.10, y + 0.2, 0), at(-0.19, y + 0.19, 0), at(-0.18, y + 0.08, 0), at(-0.10, y + 0.05, 0)], 0.013, col)
    m.tube([at(-0.07, y + 0.23, 0), at(-0.03, y + 0.31, 0), at(0.06, y + 0.31, 0), at(0.10, y + 0.23, 0)], 0.012, col)


def sack(m, x, z, h, yaw, fine, open_top=False):
    """A slumped sack: square at the foot, leaning, tied or rolled open at the top."""
    at = turned(x, z, yaw)
    n = 10 if fine else 6
    rows = [(0.0, 0.17, 0.13), (0.10, 0.205, 0.165), (0.45, 0.19, 0.15), (0.75, 0.15, 0.11), (0.88, 0.055 if not open_top else 0.17, 0.045 if not open_top else 0.13), (1.0, 0.11 if not open_top else 0.19, 0.04 if not open_top else 0.15)]
    lean = rng.uniform(0.03, 0.09)
    rings = []
    for t, rx, rz in rows:
        ring = []
        for i in range(n):
            a = 6.283 * i / n + 0.3
            c, s = math.cos(a), math.sin(a)
            k = 1 + rng.uniform(-0.09, 0.09)
            ring.append(at(math.copysign(abs(c) ** 0.6, c) * rx * k + lean * t * t, t * h * (1 + (rng.uniform(-0.05, 0.05) if t else 0)), math.copysign(abs(s) ** 0.6, s) * rz * k))
        rings.append(ring)
    col = shade(BURLAP, 0.25)
    for j in range(len(rings) - 1):
        for i in range(n):
            k = (i + 1) % n
            q = [rings[j][i], rings[j][k], rings[j + 1][k], rings[j + 1][i]]
            inside = at(lean * rows[j][0] ** 2, h * (rows[j][0] + rows[j + 1][0]) / 2, 0)
            cc = shade(col, 0.07)
            m.face(q[:3], cc, "Solid", inside)
            m.face([q[0], q[2], q[3]], cc, "Solid", inside)
    m.face(rings[0], col, "Solid", at(0, 0.2, 0))
    m.face(rings[-1], SOIL if open_top else col, "Solid", at(lean, 0, 0))
    if open_top:
        for i in range(10 if fine else 0):
            p = at(lean + rng.uniform(-0.1, 0.1), h, rng.uniform(-0.08, 0.08))
            clod(m, p[0], p[1] - 0.01, p[2], 0.04, shade(SOIL, 0.4))
    elif fine:
        a, b = at(lean * 0.8 - 0.075, h * 0.88, 0), at(lean * 0.8 + 0.075, h * 0.88, 0)
        m.beam(a, b, 0.09, 0.025, RUST, 0.006)


def spill(m, x, z, r, fine):
    if not fine:
        return
    for i in range(14):
        a, d = rng.uniform(0, 6.3), rng.uniform(0, r)
        clod(m, x + math.cos(a) * d, F, z + math.sin(a) * d, rng.uniform(0.02, 0.055), shade(SOIL, 0.4))


def trowel(m, x, y, z, yaw):
    at = turned(x, z, yaw)
    y -= F
    m.face([at(-0.04, y + 0.006, 0), at(0.04, y + 0.006, 0), at(0.028, y + 0.01, 0.09), at(0, y + 0.006, 0.14), at(-0.028, y + 0.01, 0.09)], STEEL, "Solid", at(0, y - 1, 0))
    m.beam(at(0, y + 0.012, 0), at(0, y + 0.03, -0.11), 0.028, 0.028, BEAM, 0.008)


def potting_table(m, fine):
    bev = 0.01 if fine else 0
    x0, x1, z0, z1 = -6.95, -5.75, -3.80, -3.23
    top = F + 0.82
    for x in (x0 + 0.05, x1 - 0.05):
        for z in (z0 + 0.05, z1 - 0.05):
            m.box(x - 0.035, x + 0.035, F, top - 0.04, z - 0.035, z + 0.035, BEAM, bev)
    for i in range(4 if fine else 1):
        d = (z1 - z0) / (4 if fine else 1)
        m.box(x0, x1, top - 0.04, top - rng.uniform(0, 0.006), z0 + i * d + 0.004, z0 + (i + 1) * d - 0.004, shade(WOOD, 0.25), bev)
    m.box(x0, x1, top, top + 0.16, z1 - 0.03, z1, shade(OLD, 0.3), bev)
    for x in (x0, x1 - 0.03):
        m.hexa({(i, j, k): (x + i * 0.03, top + (0 if j == 0 else (0.03 if k == 0 else 0.16)), z0 + 0.08 if k == 0 else z1 - 0.03) for i in (0, 1) for j in (0, 1) for k in (0, 1)}, shade(OLD, 0.3), 0)
    m.box(x0 + 0.04, x1 - 0.04, F + 0.22, F + 0.25, z0 + 0.04, z1 - 0.04, shade(OLD, 0.2), bev)
    for x, r in ((-6.72, 0.07), (-6.53, 0.055), (-6.1, 0.08)):
        pot(m, x, F + 0.25, -3.5, r, fine, soil=False)
    for i in range(3):
        pot(m, -5.90, top + i * 0.05, -3.40, 0.075, fine, soil=False)
    pot(m, -6.78, top, -3.45, 0.08, fine)
    leaves(m, (-6.78, top + 0.17, -3.45), 9 if fine else 3, 0.04, 0.11, LEAF)
    if fine:
        for i in range(18):
            clod(m, -6.35 + rng.uniform(-0.15, 0.15), top, -3.52 + rng.uniform(-0.1, 0.1), rng.uniform(0.02, 0.05), shade(SOIL, 0.4))
        trowel(m, -6.12, top, -3.58, 1.9)


def shelves(m, fine):
    bev = 0.01 if fine else 0
    x0, x1, z0, z1 = -5.45, -4.22, -3.58, -3.23
    for x in (x0, x1):
        for z in (z0 + 0.03, z1 - 0.03):
            m.beam((x, F, z), (x + (0.02 if x == x0 else -0.02), F + 1.62, z), 0.045, 0.045, BEAM, bev)
    for i, y in enumerate((F + 0.14, F + 0.62, F + 1.08, F + 1.54)):
        m.box(x0 - 0.05, x1 + 0.03, y, y + 0.03, z0, z1, shade(WOOD, 0.25), bev)
        x = x0 + 0.13
        while x < x1 - 0.1:
            r = rng.uniform(0.05, 0.085) * (1.0 if i < 3 else 0.8)
            pot(m, x, y + 0.03, (z0 + z1) / 2, r, fine, soil=rng.random() < 0.5)
            if fine and rng.random() < 0.3:
                leaves(m, (x, y + 0.03 + r * 1.95, (z0 + z1) / 2), 6, 0.03, 0.09, LEAF)
            x += r * 2.3 + rng.uniform(0.02, 0.12)


def round_table(m, fine):
    cx, cz = -5.72, -4.90
    n = 12 if fine else 7
    top = F + 0.72
    m.lathe((cx, top - 0.035, cz), [(0.29, 0.0), (0.33, 0.012), (0.325, 0.035)], shade(WOOD), n)
    m.lathe((cx, F + 0.20, cz), [(0.045, 0.0), (0.03, 0.12), (0.05, 0.38), (0.035, 0.49)], METAL, 6)
    for i in range(3):
        a = i * 2.094 + 0.5
        c, s = math.cos(a), math.sin(a)
        m.tube([(cx, F + 0.24, cz), (cx + c * 0.12, F + 0.20, cz + s * 0.12), (cx + c * 0.19, F + 0.06, cz + s * 0.19), (cx + c * 0.27, F + 0.015, cz + s * 0.27)], 0.016, METAL)
    mug(m, cx + 0.12, top, cz + 0.05, ORANGE)
    book_stack(m, cx - 0.10, top, cz - 0.07, 2, 0.6)
    pot(m, cx - 0.02, top, cz + 0.16, 0.05, fine)
    for i in range(7 if fine else 0):
        a = i * 0.9
        tip = (cx - 0.02 + 0.07 * math.cos(a), top + 0.21 + 0.03 * (i % 3), cz + 0.16 + 0.07 * math.sin(a))
        m.beam((cx - 0.02, top + 0.09, cz + 0.16), tip, 0.006, 0.006, GREEN, 0)
        bulb_col = ORANGE if i % 2 else CREAM
        clod(m, tip[0], tip[1], tip[2], 0.028, bulb_col)
    # a bentwood chair, turned to the table
    at = turned(-6.34, -4.90, math.pi / 2)
    prism(m, [(at(x, 0, z)[0], at(x, 0, z)[2]) for x, z in ((-0.17, -0.19), (0.17, -0.19), (0.21, 0.05), (0.13, 0.20), (-0.13, 0.20), (-0.21, 0.05))], F + 0.43, F + 0.475, shade(BEAM, 0.2))
    for x in (-0.15, 0.15):
        path(m, [at(x * 1.25, 0, 0.19), at(x, 0.25, 0.14), at(x, 0.43, 0.14)], 0.02, 0.022, FRAME)
    hoop = [at(-0.19, 0, -0.24), at(-0.15, 0.45, -0.17), at(-0.19, 0.72, -0.20), at(-0.12, 0.90, -0.23), at(0, 0.95, -0.24), at(0.12, 0.90, -0.23), at(0.19, 0.72, -0.20), at(0.15, 0.45, -0.17), at(0.19, 0, -0.24)]
    path(m, hoop, 0.022, 0.022, FRAME)
    for x in (-0.06, 0.06):
        path(m, [at(x, 0.47, -0.17), at(x * 1.7, 0.70, -0.20), at(x * 0.6, 0.93, -0.235)], 0.011, 0.011, BEAM)


def vine(m, pts, fine, density, fruit=None):
    """A climbing stem through pts with leaves all the way."""
    fine_pts = []
    for a, b in zip(pts, pts[1:]):
        steps = 4 if fine else 1
        for i in range(steps):
            t = i / steps
            fine_pts.append((a[0] + (b[0] - a[0]) * t + rng.uniform(-0.05, 0.05), a[1] + (b[1] - a[1]) * t + rng.uniform(-0.04, 0.04), a[2] + (b[2] - a[2]) * t + rng.uniform(-0.05, 0.05)))
    fine_pts.append(pts[-1])
    path(m, fine_pts, 0.016, 0.006, (0.05, 0.07, 0.025))
    for i, p in enumerate(fine_pts[1:]):
        leaves(m, p, density if fine else 3, 0.14, 0.11 if fine else 0.2, rng.choice((LEAF, GREEN)))
        if fine and fruit and i % 3 == 1:
            for k in range(3):
                bulb_at = (p[0] + rng.uniform(-0.05, 0.05), p[1] - 0.07 - k * 0.04, p[2] + rng.uniform(-0.05, 0.05))
                m.lathe(bulb_at, [(0.012, -0.022), (0.028, 0.0), (0.014, 0.022)], fruit, 5)


def hanging_pot(m, x, z, drop, fine):
    top = roof_y(x) - 0.04
    y = drop
    pot(m, x, y, z, 0.085, fine)
    for i in range(3):
        a = i * 2.094
        m.beam((x + 0.09 * math.cos(a), y + 0.15, z + 0.09 * math.sin(a)), (x, y + 0.42, z), 0.007, 0.007, METAL, 0)
    m.beam((x, y + 0.42, z), (x, top, z), 0.008, 0.008, METAL, 0)
    leaves(m, (x, y + 0.17, z), 12 if fine else 4, 0.07, 0.12, LEAF, 0.6)
    for i in range(5 if fine else 2):
        a = i * 1.3 + rng.uniform(0, 0.5)
        p = (x + 0.09 * math.cos(a), y + 0.14, z + 0.09 * math.sin(a))
        trail = [p]
        for k in range(3):
            p = (p[0] + 0.025 * math.cos(a), p[1] - rng.uniform(0.07, 0.13), p[2] + 0.025 * math.sin(a))
            trail.append(p)
        path(m, trail, 0.005, 0.003, GREEN)
        for p in trail[1:]:
            leaves(m, p, 3, 0.02, 0.06, LEAF, 0.8)


STRINGS = [((-7.86, 2.62, -6.82), (-7.86, 2.62, -3.20)), ((-7.82, 2.60, -6.82), (-4.14, 2.60, -6.82)), ((-7.82, 2.60, -3.22), (-4.14, 2.60, -3.22))]


def string_lamps(m, fine):
    for a, b in STRINGS:
        n = 10 if fine else 4
        pts = []
        for i in range(n + 1):
            t = i / n
            sag = 0.17 * abs(math.sin(t * 2 * math.pi))
            pts.append((a[0] + (b[0] - a[0]) * t, a[1] - sag, a[2] + (b[2] - a[2]) * t))
        m.tube(pts, 0.005, METAL)
        for p in pts[1:-1]:
            bulb(m, p[0], p[1] - 0.04, p[2], 0.028 if fine else 0.05)


def lantern(m, x, y, z):
    m.box(x - 0.07, x + 0.07, y, y + 0.025, z - 0.07, z + 0.07, METAL, 0.006)
    m.box(x - 0.048, x + 0.048, y + 0.025, y + 0.17, z - 0.048, z + 0.048, WARM, 0.012, "Glow")
    for dx in (-0.055, 0.055):
        for dz in (-0.055, 0.055):
            m.box(x + dx - 0.008, x + dx + 0.008, y + 0.025, y + 0.18, z + dz - 0.008, z + dz + 0.008, METAL, 0)
    m.lathe((x, y + 0.17, z), [(0.10, 0.0), (0.03, 0.06)], METAL, 4, turn=0.785)
    m.tube([(x - 0.04, y + 0.22, z), (x, y + 0.29, z), (x + 0.04, y + 0.22, z)], 0.007, METAL)


def build_step(step, lod=0):
    rng.seed(50 + step)
    m = Model("Greenhouse%d" % step)
    fine = lod == 0
    for b in BEDS[:step * 2]:
        bed(m, b, fine)
    if step == 1:
        watering_can(m, -5.75, -5.90, 2.6, fine)
        sack(m, -4.55, -6.45, 0.72, 0.25, fine)
        sack(m, -5.02, -6.52, 0.62, -0.35, fine)
        sack(m, -4.62, -5.98, 0.46, 0.9, fine, True)
        spill(m, -4.95, -5.85, 0.3, fine)
        for i in range(3):   # spare boards and a bucket waiting for the next bed
            m.obox((-6.35 + i * 0.06, F + 0.02 + i * 0.038, -3.42 + i * 0.03), (1.25, 0.035, 0.17), shade(OLD, 0.35), 0.06 * (i - 1), 0.006 if fine else 0)
        m.lathe((-6.55, F, -6.45), [(0.11, 0.0), (0.15, 0.27), (0.162, 0.29)], STEEL, 9 if fine else 6, cap_top=SOIL)
        m.tube([(-6.70, F + 0.27, -6.45), (-6.65, F + 0.41, -6.45), (-6.45, F + 0.41, -6.45), (-6.40, F + 0.27, -6.45)], 0.008, METAL)
        # an old crate with a few pots, a leaning spade and fork
        for h in (0.02, 0.14, 0.26):
            for z in (-3.72, -3.30):
                m.box(-4.78, -4.26, F + h, F + h + 0.09, z - 0.012, z + 0.012, shade(OLD, 0.35), 0.006 if fine else 0)
            for x in (-4.77, -4.27):
                m.box(x - 0.012, x + 0.012, F + h, F + h + 0.09, -3.71, -3.31, shade(OLD, 0.35), 0.006 if fine else 0)
        m.box(-4.78, -4.26, F + 0.34, F + 0.37, -3.74, -3.28, shade(WOOD), 0.008 if fine else 0)
        for x, z, r in ((-4.66, -3.56, 0.08), (-4.45, -3.44, 0.065), (-4.42, -3.62, 0.05)):
            pot(m, x, F + 0.37, z, r, fine, soil=False)
        for x, lean in ((-5.25, 0.05), (-5.52, -0.08)):
            m.beam((x, F + 0.20, -3.45), (x + lean, F + 1.20, -3.24), 0.035, 0.035, BEAM, 0.008 if fine else 0)
            m.beam((x + lean - 0.07, F + 1.21, -3.235), (x + lean + 0.07, F + 1.21, -3.235), 0.035, 0.035, BEAM, 0)
            m.hexa({(i, j, k): (x + (i - 0.5) * (0.19 if j else 0.15), F + 0.20 - 0.19 * (1 - j), -3.49 + 0.05 * j + k * 0.014) for i in (0, 1) for j in (0, 1) for k in (0, 1)}, STEEL, 0.004 if fine else 0)
    if step == 2:
        potting_table(m, fine)
        shelves(m, fine)
        watering_can(m, -6.98, -5.07, 0.7, fine)
        sack(m, -4.42, -3.95, 0.55, 1.7, fine, True)
        spill(m, -4.6, -4.0, 0.22, fine)
        lantern(m, -6.55, F + 0.98, -3.245)
    if step == 3:
        round_table(m, fine)
        watering_can(m, -6.98, -5.07, 0.7, fine)
        e = EAVE - 0.06
        vine(m, [(-7.75, SOIL_Y, -6.72), (-7.84, 1.9, -6.75), (-7.82, e, -6.6), (-7.0, roof_y(-7.0) - 0.08, -6.55), (-6.0, RIDGE - 0.1, -6.4), (-6.0, RIDGE - 0.12, -5.3)], fine, 11, (0.55, 0.05, 0.015))
        vine(m, [(-4.30, SOIL_Y, -6.72), (-4.16, 1.9, -6.76), (-4.2, e, -6.5), (-5.0, roof_y(-5.0) - 0.08, -5.8), (-5.96, RIDGE - 0.1, -5.0), (-6.0, RIDGE - 0.1, -4.0)], fine, 11)
        vine(m, [(-7.75, SOIL_Y, -3.32), (-7.84, 2.0, -3.28), (-7.7, e, -3.4), (-6.9, roof_y(-6.9) - 0.08, -3.3), (-6.0, RIDGE - 0.12, -3.35)], fine, 11, (0.65, 0.22, 0.02))
        vine(m, [(-7.80, SOIL_Y, -5.3), (-7.86, 1.8, -5.1), (-7.83, 2.4, -4.4), (-7.82, e, -3.7)], fine, 9)
        vine(m, [(-4.28, SOIL_Y, -3.3), (-4.14, 1.9, -3.26), (-4.4, 2.45, -3.24), (-5.3, 2.62, -3.25)], fine, 9, (0.55, 0.05, 0.015))
        hanging_pot(m, -6.95, -5.95, 2.12, fine)
        hanging_pot(m, -5.0, -3.9, 2.30, fine)
        hanging_pot(m, -6.9, -4.0, 2.28, fine)
        hanging_pot(m, -4.95, -5.95, 2.34, fine)
        string_lamps(m, fine)
    return m


def plan():
    walls = [box_dict("wall_back", X0, X1, 0, RIDGE, Z0, Z0 + T), box_dict("wall_front", X0, X1, 0, RIDGE, Z1 - T, Z1),
             box_dict("wall_west", X0, X0 + T, 0, RIDGE, Z0, Z1),
             box_dict("wall_kitchen_a", -4.0, -3.85, 0, 2.85, Z0, -5.5), box_dict("wall_kitchen_b", -4.0, -3.85, 0, 2.85, -4.55, Z1)]
    floors = [{"name": "greenhouse", "x0": X0 + T, "x1": X1, "z0": round(Z0 + T, 3), "z1": round(Z1 - T, 3), "y": F},
              {"name": "greenhouse_door", "x0": -4.1, "x1": -3.75, "z0": -5.5, "z1": -4.55, "y": F}]
    furniture, stations, sit, lamps = [], [], [], []
    for step in (1, 2, 3):
        for i, b in enumerate(BEDS[:step * 2]):
            furniture.append(box_dict("bed_%d" % (i + 1), b[0], b[1], F, BED_TOP, b[2], b[3], step))
            stations.append(place("bed_%d" % (i + 1), b[4][0], F, b[4][1], b[5], step, kind="plant", pots=pots_of(b)))
    furniture += [
        box_dict("sacks", -5.24, -4.32, F, F + 0.72, -6.70, -6.30, 1), box_dict("sack_open", -4.82, -4.44, F, F + 0.46, -6.16, -5.82, 1),
        box_dict("crate", -4.79, -4.25, F, F + 0.55, -3.74, -3.28, 1), box_dict("tools", -5.62, -5.15, F, F + 1.2, -3.52, -3.20, 1),
        box_dict("can", -5.95, -5.55, F, F + 0.32, -6.10, -5.75, 1),
        box_dict("potting_table", -6.95, -5.75, F, F + 0.98, -3.80, -3.23, 2), box_dict("pot_shelf", -5.50, -4.19, F, F + 1.7, -3.58, -3.23, 2),
        box_dict("sack_open", -4.62, -4.22, F, F + 0.55, -4.12, -3.78, 2),
        box_dict("round_table", -6.05, -5.39, F, F + 0.95, -5.23, -4.57, 3), box_dict("chair", -6.60, -6.12, F, F + 0.95, -5.12, -4.68, 3)]
    sit.append(place("greenhouse_chair", -6.34, F + 0.475, -4.90, 90, 3))
    for i, (a, b) in enumerate(STRINGS):
        mid = tuple((p + q) / 2 for p, q in zip(a, b))
        lamps.append(lamp_dict("greenhouse_string_%d" % (i + 1), mid, (-4.05, F + 1.3, -4.42), 3))
    lamps.append(lamp_dict("potting_lantern", (-6.55, F + 1.08, -3.30), (-6.55, F + 1.08, -3.30), 2))
    return {"space": "Unity axes, metres, origin of the cabin: x right, y up, z forward to the lake",
            "walker": {"eye": 1.65, "radius": 0.3, "maxStep": 0.42},
            "floors": floors, "walls": walls, "furniture": furniture, "lamps": lamps, "sit": sit,
            "openings": [box_dict("to_kitchen", -4.0, -3.85, F, 2.7, -5.5, -4.55)], "plugs": [], "stations": stations}
