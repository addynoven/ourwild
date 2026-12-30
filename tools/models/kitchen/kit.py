"""The small things of a kitchen. Each takes the model, a place and `fine` (LOD0)."""
import math
from geo import Model, rng, shade, add
from house import FRAME, METAL, BEAM

IRON = (0.022, 0.022, 0.028)
BLUE = (0.028, 0.060, 0.135)
BLUE_D = (0.015, 0.028, 0.070)
ORANGE = (0.55, 0.16, 0.025)
RUST = (0.27, 0.060, 0.018)
CREAM = (0.66, 0.55, 0.38)
WOOD = (0.31, 0.155, 0.062)
WOOD_D = (0.14, 0.068, 0.030)
CLAY = (0.36, 0.12, 0.055)
GREEN = (0.045, 0.135, 0.052)
SAGE = (0.11, 0.17, 0.09)
STEEL = (0.20, 0.22, 0.25)
COPPER = (0.56, 0.19, 0.055)
BRASS = (0.52, 0.33, 0.07)
STONE_TOP = (0.19, 0.19, 0.22)
RED = (0.42, 0.028, 0.018)
STRAW = (0.45, 0.30, 0.09)
FIRE = (1.0, 0.34, 0.04)
FIRE_HI = (1.0, 0.72, 0.20)
WARM = (1.0, 0.60, 0.24)


def sides(fine, n=8):
    return n if fine else 5


def jar(m, x, y, z, fine, col=None, r=None, h=None):
    r = r or rng.uniform(0.050, 0.072)
    h = h or rng.uniform(0.11, 0.18)
    col = col or rng.choice((RUST, ORANGE, SAGE, CREAM, BLUE, STRAW))
    n = 6 if fine else 4
    if not fine:
        m.lathe((x, y, z), [(r, 0.0), (r, h)], col, n)
        return
    m.lathe((x, y, z), [(r * 0.86, 0.0), (r, h * 0.14), (r * 0.96, h * 0.72), (r * 0.62, h * 0.9)], col, n, wob=0.03, turn=rng.uniform(0, 1))
    m.lathe((x, y + h * 0.9, z), [(r * 0.75, 0.0), (r * 0.7, h * 0.13)], rng.choice((WOOD, WOOD_D, CREAM)), n)


def bowl(m, x, y, z, r, col, fine, inner=None):
    n = sides(fine, 8)
    m.lathe((x, y, z), [(r * 0.45, 0.0), (r * 0.85, r * 0.32), (r, r * 0.6), (r * 0.9, r * 0.62)], col, n, cap_top=inner or WOOD_D, wob=0.02)


def apple(m, x, y, z, col, r=0.038):
    m.lathe((x, y, z), [(r * 0.45, 0.0), (r * 0.95, r * 0.55), (r * 0.88, r * 1.45), (r * 0.5, r * 1.75), (r * 0.12, r * 1.5)],
            shade(col, 0.2), 6, turn=rng.uniform(0, 1), wob=0.07)
    m.beam((x, y + r * 1.45, z), (x + rng.uniform(-0.02, 0.02), y + r * 2.3, z + 0.008), 0.008, 0.008, WOOD_D, 0.0)


def fruit_bowl(m, x, y, z, fine, col=ORANGE):
    bowl(m, x, y, z, 0.15, BLUE, fine)
    if not fine:
        m.lathe((x, y + 0.07, z), [(0.12, 0.0), (0.05, 0.08)], col, 5)
        return
    for i in range(5):
        a = i * 1.28
        apple(m, x + 0.072 * math.cos(a), y + 0.065, z + 0.072 * math.sin(a), col if i % 2 else RED, 0.040)
    apple(m, x, y + 0.11, z, STRAW, 0.040)
    m.leaf((x + 0.01, y + 0.19, z), (x + 0.11, y + 0.21, z + 0.03), 0.05, GREEN)


def loaf(m, x, y, z, yaw, fine, length=0.30):
    """A long crusty loaf: humped, tapering to both ends, cut across the top."""
    cy, sy = math.cos(yaw), math.sin(yaw)

    def at(a, b, c):
        return (x + a * cy + c * sy, y + b, z - a * sy + c * cy)
    crust = (0.40, 0.17, 0.035)
    stations = ((-0.5, 0.030, 0.035), (-0.34, 0.062, 0.075), (0.0, 0.070, 0.092), (0.33, 0.064, 0.078), (0.5, 0.028, 0.038))
    rings = [[at(u * length, b, c) for c, b in ((-w, 0.0), (-w * 1.05, h * 0.55), (-w * 0.45, h), (w * 0.45, h), (w * 1.05, h * 0.55), (w, 0.0))]
             for u, w, h in stations]
    for i in range(len(rings) - 1):
        mid = at((stations[i][0] + stations[i + 1][0]) / 2 * length, 0.035, 0)
        for k in range(6):
            j = (k + 1) % 6
            m.face([rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]], shade(crust, 0.12), "Solid", mid)
    for i in (0, -1):
        m.face(rings[i], crust, "Solid", at(0, 0.03, 0))
    if fine:
        for u in (-0.17, 0.0, 0.17):
            a = (u - 0.025) * length
            m.beam(at(a, 0.090, -0.042), at(a + 0.05, 0.092, 0.042), 0.018, 0.012, CREAM, 0.0)


def plates(m, x, y, z, count, fine, col=CREAM, r=0.11):
    if not fine:
        m.lathe((x, y, z), [(r * 0.7, 0.0), (r, count * 0.014)], col, 6)
        return
    for i in range(count):
        m.lathe((x + rng.uniform(-0.005, 0.005), y + i * 0.016, z), [(r * 0.65, 0.0), (r, 0.013)], shade(col, 0.1), 10, cap_top=col)


def plate_up(m, x, y, z, r, col, fine):
    """A plate standing on a shelf of the right wall, its painted face towards -x."""
    n = 10 if fine else 6

    def ring(rr, d):
        return [(x + d, y + r + rr * math.sin(6.283 * i / n), z + rr * math.cos(6.283 * i / n)) for i in range(n)]
    back_, rim, mid = ring(r * 0.55, 0.018), ring(r, -0.006), ring(r * 0.6, 0.006)
    for i in range(n):
        j = (i + 1) % n
        m.face([rim[i], rim[j], mid[j], mid[i]], col, "Solid", (x + 1, y + r, z))
        m.face([rim[i], rim[j], back_[j], back_[i]], col, "Solid", (x, y + r, z))
    m.face(mid, BLUE, "Solid", (x + 1, y + r, z))
    m.face(back_, col, "Solid", (x - 1, y + r, z))


def mug(m, x, y, z, col, fine):
    m.lathe((x, y, z), [(0.035, 0.0), (0.044, 0.09)], col, 7 if fine else 5, cap_top=(0.05, 0.022, 0.012))
    if fine:
        m.tube([(x + 0.04, y + 0.072, z), (x + 0.075, y + 0.06, z), (x + 0.064, y + 0.025, z), (x + 0.038, y + 0.02, z)], 0.008, col)


def pot(m, x, y, z, r, col, fine, lid=True):
    n = sides(fine, 9)
    m.lathe((x, y, z), [(r * 0.8, 0.0), (r, r * 0.25), (r * 0.95, r * 1.15), (r * 1.06, r * 1.22)], col, n)
    if lid:
        m.lathe((x, y + r * 1.22, z), [(r * 1.0, 0.0), (r * 0.55, r * 0.22), (r * 0.14, r * 0.26), (r * 0.18, r * 0.42)], col, n)
    if fine:
        for s in (-1, 1):
            m.tube([(x + s * r * 0.95, y + r, z - 0.03), (x + s * (r + 0.045), y + r * 0.95, z), (x + s * r * 0.95, y + r, z + 0.03)], 0.008, METAL)


def kettle(m, x, y, z, col, fine):
    n = sides(fine, 9)
    m.lathe((x, y, z), [(0.085, 0.0), (0.11, 0.05), (0.075, 0.14), (0.035, 0.16), (0.022, 0.19)], col, n)
    if fine:
        m.tube([(x + 0.09, y + 0.05, z), (x + 0.15, y + 0.11, z), (x + 0.175, y + 0.17, z)], 0.014, col)
        m.tube([(x - 0.07, y + 0.13, z), (x - 0.07, y + 0.23, z), (x, y + 0.26, z), (x + 0.07, y + 0.23, z), (x + 0.07, y + 0.13, z)], 0.008, IRON)


def pan(m, x, y, z, r, col, fine, facing="z"):
    """A pan hanging from its handle at (x, y, z); `facing` is the axis its bottom looks along."""
    n = 10 if fine else 6
    cy = y - 0.17 - r

    def ring(rr, d):
        out = []
        for i in range(n):
            a = 6.283 * i / n
            u, v = rr * math.cos(a), rr * math.sin(a)
            out.append((x + u, cy + v, z + d) if facing == "z" else (x + d, cy + v, z + u))
        return out
    back_, front = ring(r * 0.85, 0.0), ring(r, 0.05)
    mid = (x, cy, z + 0.025) if facing == "z" else (x + 0.025, cy, z)
    for i in range(n):
        j = (i + 1) % n
        m.face([back_[i], back_[j], front[j], front[i]], col, "Solid", mid)
    m.face(back_, col, "Solid", mid)
    m.face(front, (col[0] * 0.4, col[1] * 0.4, col[2] * 0.4), "Solid", mid)
    d = (0, 0, 0.035) if facing == "z" else (0.035, 0, 0)
    m.beam(add((x, cy + r * 0.9, z), d), add((x, y - 0.02, z), d), 0.028, 0.02, col, 0.0)
    if fine:
        m.tube([add((x - 0.018, y - 0.02, z), d), add((x, y + 0.015, z), d), add((x + 0.018, y - 0.02, z), d)] if facing == "z" else
               [add((x, y - 0.02, z - 0.018), d), add((x, y + 0.015, z), d), add((x, y - 0.02, z + 0.018), d)], 0.006, IRON)


def herbs(m, x, top, z, fine, col=None):
    """A tied bunch hanging head down."""
    col = col or rng.choice((SAGE, GREEN, STRAW, SAGE))
    y = top - rng.uniform(0.07, 0.12)
    m.box(x - 0.003, x + 0.003, y, top, z - 0.003, z + 0.003, STRAW, 0)
    if fine:
        m.box(x - 0.016, x + 0.016, y - 0.035, y, z - 0.016, z + 0.016, RUST, 0.004)
    for i in range(9 if fine else 3):
        a = i * 2.4
        out = rng.uniform(0.03, 0.09)
        tip = (x + math.cos(a) * out, y - rng.uniform(0.17, 0.30), z + math.sin(a) * out * 0.7)
        m.leaf((x, y - 0.02, z), tip, rng.uniform(0.05, 0.075), shade(col, 0.35))


def onions(m, x, top, z, fine):
    """A plait of onions and garlic."""
    m.beam((x, top, z), (x, top - 0.42, z), 0.014, 0.014, STRAW, 0.0)
    for i in range(6 if fine else 3):
        s = 1 if i % 2 else -1
        y = top - 0.14 - i * 0.058
        col = shade((0.50, 0.22, 0.05) if i % 3 else CREAM, 0.2)
        m.lathe((x + s * 0.028, y, z), [(0.012, 0.0), (0.040, 0.022), (0.026, 0.055), (0.004, 0.085)], col, 6, turn=i)


def candle(m, x, y, z, h, fine):
    m.lathe((x, y, z), [(0.045, 0.0), (0.05, 0.008), (0.018, 0.02), (0.012, 0.05)], BRASS, 7 if fine else 4)
    m.box(x - 0.013, x + 0.013, y + 0.05, y + 0.05 + h, z - 0.013, z + 0.013, CREAM, 0.005 if fine else 0)
    b = y + 0.06 + h
    pts = [(x - 0.012, b, z), (x, b - 0.008, z + 0.012), (x + 0.012, b, z), (x, b - 0.008, z - 0.012)]
    for i in range(4):
        p, q = pts[i], pts[(i + 1) % 4]
        m.face([p, q, (x + 0.004, b + 0.055, z)], FIRE_HI, "Glow", (x, b, z))
        m.face([p, q, (x, b - 0.012, z)], FIRE, "Glow", (x, b + 0.01, z))


def pendant(m, x, z, y, r, col, fine, ceil=2.70):
    """A cord, a flared shade, a warm bulb under it. y is the rim of the shade."""
    n = sides(fine, 10)
    m.box(x - 0.005, x + 0.005, y + 0.17, ceil, z - 0.005, z + 0.005, METAL, 0)
    m.lathe((x, y, z), [(r, 0.0), (r * 0.86, 0.045), (r * 0.42, 0.11), (r * 0.2, 0.15), (r * 0.14, 0.19)], col, n)
    m.lathe((x, y - 0.03, z), [(r * 0.35, 0.0), (r * 0.55, 0.032)], WARM, n, "Glow")


def leaves_pot(m, x, y, z, r, fine, col=GREEN, reach=0.13, pot_col=CLAY):
    m.lathe((x, y, z), [(r * 0.68, 0.0), (r, r * 1.4), (r * 1.14, r * 1.45), (r * 1.1, r * 1.75)], pot_col, sides(fine, 8),
            cap_top=(0.02, 0.012, 0.008))
    base = (x, y + r * 1.75, z)
    for i in range(11 if fine else 5):
        a = i * 2.4 + rng.uniform(-0.4, 0.4)
        out, up = rng.uniform(0.3, 1.0) * reach, rng.uniform(0.3, 1.5) * reach
        mid = (x + math.cos(a) * out * 0.45, base[1] + up, z + math.sin(a) * out * 0.35)
        if fine and i % 2 == 0:
            m.tube([base, mid], 0.004, col)
        tip = (x + math.cos(a) * out, mid[1] + rng.uniform(-0.03, 0.07), z + math.sin(a) * out * 0.7)
        m.leaf(mid, tip, reach * rng.uniform(0.35, 0.6), shade(col, 0.4))


def sack(m, x, y, z, r, h, fine):
    n = sides(fine, 9)
    cloth = shade((0.36, 0.25, 0.12), 0.12)
    m.lathe((x, y, z), [(r * 0.9, 0.0), (r * 1.2, h * 0.18), (r * 1.02, h * 0.5), (r * 0.6, h * 0.72), (r * 0.24, h * 0.8)], cloth, n, wob=0.14)
    neck = y + h * 0.8
    if fine:
        m.lathe((x, neck - 0.012, z), [(r * 0.3, 0.0), (r * 0.3, 0.028)], RUST, n)
    for i in range(7 if fine else 3):  # the cloth above the string
        a = i * 6.283 / (7 if fine else 3)
        tip = (x + r * 0.66 * math.cos(a), neck + h * rng.uniform(0.11, 0.22), z + r * 0.66 * math.sin(a))
        m.leaf((x, neck, z), tip, r * 0.62, shade(cloth, 0.3))


def basket(m, x, y, z, r, fine, fill=STRAW):
    n = sides(fine, 10)
    m.lathe((x, y, z), [(r * 0.72, 0.0), (r, r * 0.95)], (0.27, 0.14, 0.04), n, cap_top=WOOD_D)
    for h in (0.3, 0.92) if fine else ():
        m.lathe((x, y + r * h, z), [(r * (0.74 + 0.29 * h), 0.0), (r * (0.77 + 0.29 * h), r * 0.11)], (0.40, 0.23, 0.07), n, cap_top=WOOD_D)
    for i in range(5 if fine else 2):
        a = i * 1.26
        apple(m, x + r * 0.45 * math.cos(a), y + r * 0.9, z + r * 0.45 * math.sin(a), fill, r * 0.3)


def trestle(m, x, y0, y1, z0, z1, col, fine):
    bev = 0.008 if fine else 0.0
    mid = (z0 + z1) / 2
    for z, s in ((z0 + 0.04, 1), (z1 - 0.04, -1)):
        for dx in (-0.11, 0.11):
            m.beam((x + dx, y0, z), (x + dx * 0.25, y1 - 0.05, z + s * 0.07), 0.055, 0.05, shade(col, 0.2), bev)
    m.box(x - 0.05, x + 0.05, y1 - 0.08, y1, z0 + 0.04, z1 - 0.04, col, bev)
    m.box(x - 0.025, x + 0.025, y0 + 0.24, y0 + 0.29, z0 + 0.08, z1 - 0.08, col, bev)


def stool(m, x, y, z, yaw, fine, col=WOOD):
    bev = 0.012 if fine else 0.0
    n = 7 if fine else 5
    for i in range(3):
        a = yaw + 2.094 * i
        m.beam((x + 0.17 * math.cos(a), y, z + 0.17 * math.sin(a)), (x + 0.07 * math.cos(a), y + 0.43, z + 0.07 * math.sin(a)), 0.042, 0.042, WOOD_D, bev * 0.6)
    m.lathe((x, y + 0.43, z), [(0.155, 0.0), (0.17, 0.022), (0.15, 0.052)], shade(col, 0.15), n, wob=0.05, turn=yaw)


def chair(m, x, y, z, face, fine, col=BLUE, cushion=None):
    """face: +1 looks towards +z, -1 towards -z."""
    bev = 0.01 if fine else 0.0
    for dx in (-0.17, 0.17):
        m.beam((x + dx * 1.08, y, z + face * 0.18), (x + dx, y + 0.45, z + face * 0.16), 0.045, 0.045, col, bev)
        m.beam((x + dx * 1.05, y, z - face * 0.21), (x + dx, y + 0.95, z - face * 0.23), 0.045, 0.045, col, bev)
    m.box(x - 0.21, x + 0.21, y + 0.43, y + 0.475, z - 0.20, z + 0.20, shade(col, 0.1), bev)
    for h, hh in ((0.66, 0.05), (0.83, 0.11)):
        m.box(x - 0.19, x + 0.19, y + h, y + h + hh, z - face * 0.232 - 0.014, z - face * 0.232 + 0.014, col, bev)
    if cushion:
        m.pillow((x, y + 0.50, z), (0.34, 0.07, 0.32), cushion, n=3 if fine else 2)


def shelf(m, x0, x1, y, z0, z1, side, fine, col=WOOD):
    """A shelf board on a side wall with its brackets; side -1: wall on the left, +1: on the right."""
    bev = 0.01 if fine else 0.0
    m.box(x0, x1, y - 0.035, y, z0, z1, shade(col, 0.12), bev)
    wall, out = (x0, x1) if side < 0 else (x1, x0)
    for z in (z0 + 0.12, z1 - 0.12):
        m.beam((wall, y - 0.19, z), (wall + (out - wall) * 0.8, y - 0.04, z), 0.035, 0.035, WOOD_D, bev * 0.5)
