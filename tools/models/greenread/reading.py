"""ReadingShell, Reading1..3 and PlanReading. x -8..-4.03, z -2.95..1.2, floor 0.6; leans on the house at x = -4.03."""
import math
from geo import Model, rng, shade, add
from kit import *

X0, X1, Z0, Z1 = -8.0, -4.03, -2.95, 1.20
T = 0.17
WIN = (-2.35, 0.60, 1.12, 2.55)   # the big window: z from/to, y from/to
SEAT_X = -7.17
SEAT_TOP = F + 0.45
DOOR = (-0.55, 0.40)
X_IN = X1 + 0.07   # walls, roof and floor end inside the house wall


def ceil_y(x):
    return 3.17 - (X1 - x) * 0.078


# ---------------------------------------------------------------- shell
def level_board(m, x0, v, top, z_in, mid, col, bev):
    """An inside board from height v to top, running up 6 cm behind the sloping ceiling."""
    over = 0.06
    at_x = lambda h: X1 - (3.17 + over - h) / 0.078   # where the raised ceiling line is at height h
    left = max(x0, at_x(v + 0.03))
    if left > X_IN - 0.1:
        return
    if at_x(top) <= left:   # wholly under the ceiling
        m.hexa({(p, q, r): ((left, X_IN)[p], (v, top)[q], (z_in, mid)[r if mid > z_in else 1 - r]) for p in (0, 1) for q in (0, 1) for r in (0, 1)}, col, bev)
        return
    kink = min(at_x(top), X_IN)
    outline = [(left, v), (X_IN, v), (X_IN, min(top, ceil_y(X_IN) + over))]
    if left < kink < X_IN:
        outline.append((kink, top))
    outline.append((left, min(top, ceil_y(left) + over)))
    centre = ((left + X_IN) / 2, v + 0.01, (z_in + mid) / 2)
    for z in (z_in, mid):
        m.face([(x, y, z) for x, y in outline], col, "Solid", centre)
    for i, a in enumerate(outline):
        b = outline[(i + 1) % len(outline)]
        m.face([(a[0], a[1], z_in), (b[0], b[1], z_in), (b[0], b[1], mid), (a[0], a[1], mid)], col, "Solid", centre)


def walls(m, fine):
    bev = 0.01 if fine else 0.0

    def cuts(a, b, step):
        n = max(1, round((b - a) / step))
        return [a + (b - a) * i / n for i in range(n + 1)]

    # back and front: dark upright boards outside, light level boards inside.
    # Every part runs a few cm on behind its neighbours, so that no joint lets the night through.
    for z_out, z_in, sign in ((Z0 + 0.01, Z0 + T, -1), (Z1 - 0.01, Z1 - T, 1)):
        mid = z_out - sign * 0.08
        deep = mid - sign * 0.015   # the outside boards reach a little into the inside ones
        xs = cuts(X0 + 0.02, X1, 0.22 if fine else 9)
        xs[-1] = X_IN
        for i, (a, b) in enumerate(zip(xs, xs[1:])):
            proud = z_out + sign * (0.022 if i % 2 else 0.0) - sign * 0.022
            c = {(p, q, r): (x, (F - 0.18) if q == 0 else ceil_y(x) + 0.08, (deep, proud)[r if sign > 0 else 1 - r]) for p, x in enumerate((a, b)) for q in (0, 1) for r in (0, 1)}
            m.hexa(c, shade(TIMBER, 0.3), bev * 0.8)
        v = F
        while v < 3.16:
            top = v + (0.21 if fine else 9)
            col = shade(LIGHT, 0.13)
            level_board(m, X0 + 0.10, v, top - 0.004, z_in, mid, col, bev * 0.7)
            v = top
    # the west wall round the window
    for x_out, x_in in ((X0 + 0.02, X0 + 0.115),):
        zs = cuts(Z0 + 0.10, Z1 - 0.10, 0.22 if fine else 9)
        edges = sorted(set([round(z, 3) for z in zs] + [WIN[0], WIN[1]]))
        for i, (a, b) in enumerate(zip(edges, edges[1:])):
            out = x_out - (0.022 if i % 2 else 0.0) + 0.022
            spans = [(F - 0.18, WIN[2]), (WIN[3], ceil_y(X0 + 0.1) + 0.07)] if a >= WIN[0] - 0.01 and b <= WIN[1] + 0.01 else [(F - 0.18, ceil_y(X0 + 0.1) + 0.07)]
            col = shade(TIMBER, 0.3)
            for y0, y1 in spans:
                m.box(out, x_in, y0, y1, a, b, col, bev * 0.8)
    v = F
    while v < ceil_y(X0 + 0.15) + 0.04:
        top = min(v + (0.21 if fine else 9), ceil_y(X0 + 0.15) + 0.06)
        col = shade(LIGHT, 0.13)
        for y0, y1 in ((v, min(top, WIN[2])), (max(v, WIN[2]), min(top, WIN[3])), (max(v, WIN[3]), top)):
            if y1 - y0 < 0.02:
                continue
            inside = y0 >= WIN[2] - 0.01 and y1 <= WIN[3] + 0.01
            for z0, z1 in ((Z0 + 0.09, WIN[0]), (WIN[1], Z1 - 0.09)) if inside else ((Z0 + 0.09, Z1 - 0.09),):
                m.box(X0 + 0.10, X0 + T, y0, y1 - 0.004, z0, z1, col, bev * 0.7)
        v = top
    for z in (Z0 + 0.07, Z1 - 0.07):   # corner posts
        m.box(X0, X0 + 0.14, F - 0.20, ceil_y(X0) + 0.02, z - 0.07, z + 0.07, FRAME, bev)


def window(m, fine):
    bev = 0.01 if fine else 0.0
    z0, z1, y0, y1 = WIN
    x0, x1 = X0 - 0.0, X0 + T + 0.03
    for a, b in ((z0 - 0.08, z0 + 0.02), (z1 - 0.02, z1 + 0.08)):
        m.box(x0, x1, y0, y1, a, b, FRAME, bev)
    m.box(x0, x1 + 0.02, y1 - 0.02, y1 + 0.09, z0 - 0.11, z1 + 0.11, FRAME, bev)
    m.box(x0, x1 + 0.03, y0 - 0.07, y0 + 0.02, z0 - 0.11, z1 + 0.11, BEAM, bev)
    for z in (z0 + 0.74, z1 - 0.74):
        m.box(X0 + 0.04, X0 + 0.11, y0, y1, z - 0.028, z + 0.028, FRAME, bev * 0.6)
    m.box(X0 + 0.05, X0 + 0.10, y1 - 0.38, y1 - 0.335, z0, z1, FRAME, 0)
    if fine:   # leaded diamonds in the top lights
        for a, b in ((z0, z0 + 0.71), (z0 + 0.77, z1 - 0.77), (z1 - 0.71, z1)):
            n = 3 if b - a > 1.0 else 2
            w = (b - a) / n
            for i in range(n):
                c = a + (i + 0.5) * w
                pts = [(X0 + 0.075, y1 - 0.02, c), (X0 + 0.075, y1 - 0.17, c - w / 2), (X0 + 0.075, y1 - 0.335, c), (X0 + 0.075, y1 - 0.17, c + w / 2), (X0 + 0.075, y1 - 0.02, c)]
                m.tube(pts, 0.008, FRAME)
    m.face([(X0 + 0.07, y0, z0), (X0 + 0.07, y0, z1), (X0 + 0.07, y1, z1), (X0 + 0.07, y1, z0)], GLASS, "Glass", (-20, 1.8, -1))


def seat(m, fine):
    """The deep window seat: panelled front, cheeks up to a canopy board, a mattress and pillows."""
    bev = 0.012 if fine else 0.0
    z0, z1 = WIN[0] - 0.12, WIN[1] + 0.12
    xw = X0 + T
    m.box(xw, SEAT_X - 0.04, F, SEAT_TOP - 0.12, z0, z1, BEAM, bev)
    m.box(xw, SEAT_X + 0.02, SEAT_TOP - 0.12, SEAT_TOP - 0.07, z0 - 0.01, z1 + 0.01, WOOD, bev)
    if fine:
        w = (z1 - z0) / 4
        for i in range(4):
            a = z0 + i * w
            m.box(SEAT_X - 0.045, SEAT_X - 0.02, F + 0.05, SEAT_TOP - 0.15, a + 0.05, a + w - 0.05, shade(WOOD, 0.2), 0.012)
            m.lathe((SEAT_X - 0.012, F + 0.19, a + w / 2), [(0.022, -0.012), (0.014, 0.012)], BRASS, 6)
    for z in (z0 - 0.05, z1 + 0.05):   # cheeks
        outline = [(SEAT_X, F), (SEAT_X, F + 0.62), (SEAT_X - 0.12, F + 0.80), (SEAT_X - 0.16, 2.30), (SEAT_X, 2.52), (SEAT_X, 2.66), (xw, 2.66), (xw, F)]
        for s in (-1, 1):
            m.face([(x, y, z + s * 0.045) for x, y in outline], shade(WOOD, 0.15), "Solid", (-7.5, 1.6, z))
        for i, a in enumerate(outline):
            b = outline[(i + 1) % len(outline)]
            m.face([(a[0], a[1], z - 0.045), (b[0], b[1], z - 0.045), (b[0], b[1], z + 0.045), (a[0], a[1], z + 0.045)], BEAM, "Solid", (-7.5, 1.6, z))
    m.box(xw, SEAT_X + 0.01, 2.64, 2.74, z0 - 0.11, z1 + 0.11, BEAM, bev)
    n = 5 if fine else 2
    half = (z1 - z0) / 2
    for i in range(2):
        cz = z0 + half * (i + 0.5)
        m.pillow((-7.50, SEAT_TOP - 0.02, cz), (0.62, 0.13, half - 0.03), BLUE, n=n, puff=0.35)
    for z, col, yaw in ((z0 + 0.22, ORANGE, 0.25), (z1 - 0.2, CREAM, -0.3), (z1 - 0.47, RUST, 0.12)):
        m.pillow((-7.55 if col != RUST else -7.66, SEAT_TOP + 0.21, z), (0.40, 0.14, 0.40), col, yaw=yaw + math.pi / 2, tilt=1.35, n=n)


def build_shell(lod=0):
    rng.seed(61)
    m = Model("ReadingShell")
    fine = lod == 0
    bev = 0.01 if fine else 0.0
    walls(m, fine)
    window(m, fine)
    if fine:
        seat(m, fine)
    else:
        m.box(X0 + T, SEAT_X, F, SEAT_TOP, WIN[0] - 0.12, WIN[1] + 0.12, BEAM, 0)
    # outside: a little hood on braces over the big window, and a flower box under it
    m.hexa({(i, j, k): ((X0 - 0.36, X0 + 0.02)[i], (2.66, 2.80)[i] + j * 0.06, (WIN[0] - 0.22, WIN[1] + 0.22)[k]) for i in (0, 1) for j in (0, 1) for k in (0, 1)}, ROOF, 0.012 if fine else 0)
    for z in (WIN[0] - 0.14, WIN[1] + 0.14):
        m.beam((X0 + 0.01, 2.30, z), (X0 - 0.28, 2.66, z), 0.06, 0.06, FRAME, 0)
    m.box(X0 - 0.22, X0 + 0.02, 0.84, 1.03, WIN[0] + 0.15, WIN[1] - 0.15, BEAM, 0.01 if fine else 0)
    if fine:
        for i in range(9):
            z = WIN[0] + 0.28 + i * 0.30
            leaves(m, (X0 - 0.11, 1.07, z), 5, 0.06, 0.13, LEAF, 0.6)
            clod(m, X0 - 0.13, 1.11 + 0.03 * (i % 2), z + 0.08, 0.035, ORANGE if i % 3 else CREAM)
    # floor boards, running towards the house
    n = 17 if fine else 1
    w = (Z1 - Z0 - 0.20) / n
    for i in range(n):
        z = Z0 + 0.10 + i * w
        joint = rng.uniform(-6.8, -5.0)
        for a, b in ((X0 + 0.10, joint), (joint, X_IN)) if fine else ((X0 + 0.10, X_IN),):
            m.box(a + 0.003, b - 0.003, F - 0.08, F, z + 0.004, z + w - 0.004, shade(FLOOR, 0.18), 0.006 if fine else 0, skip=((1, 0),))
    m.box(X1, -3.82, F - 0.08, F - 0.002, DOOR[0], DOOR[1], BEAM, 0)   # threshold
    m.box(X0 + 0.04, X_IN, F - 0.11, F - 0.065, Z0 + 0.04, Z1 - 0.04, BARK, 0)   # under the boards: no night through their gaps
    # footing
    for z in (Z0 + 0.09, Z1 - 0.09):
        m.box(X0 + 0.02, X1, F - 0.28, F - 0.18, z - 0.07, z + 0.07, FRAME, 0)
    m.box(X0 + 0.02, X0 + 0.16, F - 0.28, F - 0.08, Z0 + 0.16, Z1 - 0.16, FRAME, 0)
    for x in (X0 + 0.11, -6.0, X1 - 0.12):
        for z in (Z0 + 0.12, Z1 - 0.12):
            m.box(x - 0.08, x + 0.08, 0.0, F - 0.28, z - 0.08, z + 0.08, shade(STONE, 0.3), 0.03 if fine else 0, jit=0.015 if fine else 0)
    # low shed roof: ceiling boards, the dark covering, rafters, eave
    zs = [Z0 + 0.09 + i * (Z1 - Z0 - 0.18) / (12 if fine else 1) for i in range(13 if fine else 2)]
    for a, b in zip(zs, zs[1:]):
        c = {(i, j, k): (x, ceil_y(x) + j * 0.05, z) for i, x in enumerate((X0 + 0.05, X_IN)) for j in (0, 1) for k, z in enumerate((a, b))}
        m.hexa(c, shade(LIGHT, 0.12), 0.006 if fine else 0, skip=((1, 1),))
    c = {(i, j, k): (x, ceil_y(x) + 0.05 + j * 0.11, z) for i, x in enumerate((X0, X_IN)) for j in (0, 1) for k, z in enumerate((Z0, Z1))}
    m.hexa(c, ROOF, 0.02 if fine else 0)
    if fine:
        z = Z0 + 0.22
        while z < Z1 - 0.1:
            m.beam((X0 + 0.02, ceil_y(X0) + 0.175, z), (X1, ceil_y(X1) + 0.175, z), 0.04, 0.035, METAL, 0)
            z += 0.46 + rng.uniform(-0.01, 0.01)
        for z in (-1.85, -0.75, 0.25):
            m.beam((X0 + 0.11, ceil_y(X0 + 0.11) - 0.045, z), (X_IN, ceil_y(X_IN) - 0.045, z), 0.11, 0.09, BEAM, bev)
        for z in (Z0 + 0.03, Z1 - 0.03):
            m.beam((X0, ceil_y(X0) + 0.10, z), (X1, ceil_y(X1) + 0.10, z), 0.05, 0.17, METAL, bev)
    m.box(X0, X0 + 0.07, ceil_y(X0) - 0.01, ceil_y(X0) + 0.19, Z0, Z1, METAL, bev)
    return m


# ---------------------------------------------------------------- furniture
def armchair(m, cx, cz, yaw, col, fine, worn=False):
    """A wing chair: flared wings, a waisted back with a scalloped top, rolled arms, turned feet."""
    at = turned(cx, cz, yaw)
    bev = 0.035 if fine else 0.0
    dark = (col[0] * 0.6, col[1] * 0.6, col[2] * 0.6)

    def solid(pts8, c, b=bev):
        m.hexa({k: at(*v) for k, v in pts8.items()}, c, b)

    def block(x0, x1, y0, y1, z0, z1, c, b=bev):
        solid({(i, j, k): ((x0, x1)[i], (y0, y1)[j], (z0, z1)[k]) for i in (0, 1) for j in (0, 1) for k in (0, 1)}, c, b)

    for x in (-0.31, 0.31):
        for z in (-0.27, 0.29):
            if worn and x > 0 and z > 0:
                book_stack(m, *at(x, 0, z), 3, yaw)
                continue
            path(m, [at(x * 1.13, 0, z * 1.1), at(x * 0.96, 0.07, z * 0.95), at(x, 0.13, z)], 0.022, 0.038, FRAME)
    block(-0.36, 0.36, 0.11, 0.28, -0.32, 0.34, dark)
    # back: three leaning panels, the outer ones lower, so the top is shaped
    for x0, x1, h0, h1 in ((-0.29, -0.10, 0.98, 1.08), (-0.10, 0.10, 1.08, 1.08), (0.10, 0.29, 1.08, 0.98)):
        solid({(i, j, k): ((x0, x1)[i], 0.26 if j == 0 else (h0, h1)[i] - (0.05 if worn and x0 > 0 else 0), (-0.33 if j == 0 else -0.46) + k * (0.17 if j == 0 else 0.13))
               for i in (0, 1) for j in (0, 1) for k in (0, 1)}, col, bev * 0.6)
    for s in (-1, 1):
        # wings
        solid({(i, j, k): (s * ((0.27, 0.36)[i] + (0.05 * j if k else 0.02 * j)), (0.55, 0.97)[j] - (0.09 if k and j else 0), (-0.36 if j == 0 else -0.46) + k * ((0.30, 0.26)[j]))
               for i in (0, 1) for j in (0, 1) for k in (0, 1)}, col)
        # arms with a roll on top
        block(*sorted((s * 0.27, s * 0.38)), 0.24, 0.56, -0.30, 0.33, col)
        roll = [(0.325 + 0.075 * math.cos(a), 0.575 + 0.062 * math.sin(a)) for a in (math.pi * 2 * i / (8 if fine else 5) for i in range(8 if fine else 5))]
        front = [at(s * x, y, 0.37) for x, y in roll]
        rear = [at(s * x, y, -0.30) for x, y in roll]
        for i in range(len(roll)):
            j = (i + 1) % len(roll)
            m.face([rear[i], rear[j], front[j], front[i]], col, "Solid", at(s * 0.325, 0.575, 0))
        m.face(front, shade(dark, 0.2), "Solid", at(s * 0.325, 0.575, 0))
        m.face(rear, dark, "Solid", at(s * 0.325, 0.575, 0))
    n = 4 if fine else 2
    m.pillow(at(0.0, 0.335 if worn else 0.355, 0.05), (0.54, 0.11 if worn else 0.16, 0.58), shade(col, 0.2), yaw=yaw, tilt=0.03 if worn else 0, n=n, puff=0.4)
    m.pillow(at(0.0, 0.66, -0.25), (0.46, 0.12, 0.46), col, yaw=yaw, tilt=1.38, n=n, puff=0.5)
    if not fine:
        return
    if worn:   # patches, and a blanket over one arm
        for x, y, z, c in ((0.388, 0.40, 0.05, BURLAP), (-0.388, 0.36, -0.1, RUST)):
            m.face([at(x, y - 0.07, z - 0.07), at(x, y - 0.06, z + 0.07), at(x, y + 0.08, z + 0.05), at(x, y + 0.06, z - 0.08)], c, "Solid", at(0, y, z))
        for i in range(4):
            z0, z1 = -0.14 + i * 0.09, -0.05 + i * 0.09
            c = ORANGE if i % 2 else RUST
            pts = [(-0.24, 0.45), (-0.25, 0.64), (-0.335, 0.655), (-0.41, 0.62), (-0.42, 0.30 - 0.03 * (i % 3))]
            for a, b in zip(pts, pts[1:]):
                q = [at(a[0], a[1], z0), at(b[0], b[1], z0), at(b[0], b[1], z1), at(a[0], a[1], z1)]
                m.face(q, c, "Solid", at(-0.33, 0.45, z0))
    else:   # brass studs
        for s in (-1, 1):
            for i in range(5):
                bulb_at = at(s * 0.362, 0.20, -0.24 + i * 0.13)
                clod(m, bulb_at[0], bulb_at[1], bulb_at[2], 0.014, BRASS)
        m.pillow(at(0.14, 0.54, -0.12), (0.30, 0.11, 0.28), ORANGE if col != ORANGE else CREAM, yaw=yaw + 0.4, tilt=1.2, n=3)


def floor_lamp(m, x, z, fine, name="", h=1.55, shade_col=CREAM, lean=0.28):
    n = 9 if fine else 6
    m.lathe((x, F, z), [(0.14, 0.0), (0.12, 0.025), (0.03, 0.05)], METAL, n)
    path(m, [(x, F + 0.04, z), (x - 0.01, F + h * 0.65, z), (x + 0.04, F + h * 0.92, z), (x + lean * 0.55, F + h, z), (x + lean, F + h * 0.95, z)], 0.015, 0.013, METAL)
    cx, cy = x + lean, F + h * 0.95 - 0.19
    m.lathe((cx, cy, z), [(0.19, 0.0), (0.165, 0.07), (0.09, 0.17), (0.035, 0.19)], shade_col, n, wob=0.02)
    m.lathe((cx, cy - 0.02, z), [(0.09, 0.0), (0.12, 0.018)], WARM, n, "Glow")
    return (cx, cy - 0.03, z)


def crate(m, x, z, yaw, fine):
    at = turned(x, z, yaw)
    bev = 0.006 if fine else 0
    for y in (0.02, 0.17, 0.32):
        for s in (-1, 1):
            m.beam(at(-0.27, y + 0.05, s * 0.19), at(0.27, y + 0.05, s * 0.19), 0.018, 0.10, shade(OLD, 0.4), bev)
            m.beam(at(s * 0.26, y + 0.05, -0.18), at(s * 0.26, y + 0.05, 0.18), 0.018, 0.10, shade(OLD, 0.4), bev)
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.beam(at(sx * 0.24, 0, sz * 0.165), at(sx * 0.24, 0.43, sz * 0.165), 0.035, 0.035, BARK, bev)
    for i in range(3):
        m.beam(at(-0.29, 0.445, -0.14 + i * 0.14), at(0.29, 0.445, -0.14 + i * 0.14 + rng.uniform(-0.01, 0.01)), 0.13, 0.022, shade(OLD, 0.35), bev)


def picture(m, P, w, h, art, fine):
    """A framed drawing. P(u, v, d): u along the wall, v up, d out from the wall."""
    hw, hh = w / 2, h / 2

    def quad(u0, u1, v0, v1, d0, d1, col):
        m.hexa({(i, j, k): P(u, v, d) for i, u in enumerate((u0, u1)) for j, v in enumerate((v0, v1)) for k, d in enumerate((d0, d1))}, col, 0.006 if fine else 0)

    def flat(pts, col, d=0.019):
        m.face([P(u * hw, v * hh, d) for u, v in pts], col, "Solid", P(0, 0, -1))

    for a in ((-hw - 0.035, -hw, -hh, hh), (hw, hw + 0.035, -hh, hh), (-hw - 0.035, hw + 0.035, -hh - 0.035, -hh), (-hw - 0.035, hw + 0.035, hh, hh + 0.035)):
        quad(*a, 0.0, 0.04, FRAME if art != "fox" else BRASS)
    quad(-hw, hw, -hh, hh, 0.0, 0.015, PAPER)
    if not fine:
        return
    if art == "fox":
        flat([(-.55, -.35), (-.15, .15), (.3, .1), (.35, -.35)], ORANGE)
        flat([(.2, 0), (.35, .55), (.45, .25), (.62, .55), (.66, .05), (.45, -.12)], ORANGE, 0.020)
        flat([(-.55, -.35), (-.85, .2), (-.62, .35), (-.3, -.05)], RUST, 0.021)
        flat([(-.1, -.35), (0, -.65), (.1, -.35)], BARK)
    elif art == "deer":
        flat([(-.55, -.1), (.2, 0), (.3, .35), (.62, .3), (.48, .05), (.35, -.35), (-.5, -.4)], BEAM)
        for u in (-.45, -.25, .1, .28):
            flat([(u, -.3), (u + .08, -.3), (u + .03, -.8)], BARK, 0.020)
        for s in (-1, 1):
            flat([(.45, .32), (.45 + s * .28, .82), (.45 + s * .22, .6), (.45 + s * .4, .62), (.47, .3)], BARK, 0.021)
    elif art == "fish":
        flat([(-.62, 0), (-.1, .4), (.35, 0), (-.1, -.35)], (0.07, 0.17, 0.22))
        flat([(.3, 0), (.75, .42), (.58, 0), (.72, -.36)], RUST, 0.020)
        flat([(-.42, .05), (-.36, .14), (-.3, .05), (-.36, -.04)], FRAME, 0.021)
    else:   # a plant
        flat([(-.04, -.75), (.04, -.75), (.02, .55), (-.02, .55)], GREEN)
        for i in range(4):
            y = -.45 + i * .27
            s = .62 - i * .09
            flat([(0, y), (-s * .5, y + .24), (-s, y + .14), (-s * .5, y - .02)], LEAF, 0.020)
            flat([(0, y + .1), (s * .5, y + .34), (s, y + .24), (s * .5, y + .08)], GREEN, 0.020)
        flat([(0, .5), (-.16, .68), (0, .9), (.16, .68)], ORANGE, 0.021)


def rug(m, cx, cz, w, d, fine):
    """A woven rug with a border, diamonds and a fringe."""
    def layer(sx, sz, y, col, jit):
        pts = [(cx - sx, cz - sz), (cx, cz - sz * 1.03), (cx + sx, cz - sz), (cx + sx * 1.02, cz), (cx + sx, cz + sz), (cx, cz + sz * 1.02), (cx - sx, cz + sz), (cx - sx * 1.02, cz)]
        m.face([(x + rng.uniform(-jit, jit), y, z + rng.uniform(-jit, jit)) for x, z in pts], col, "Solid", (cx, 0, cz))
    layer(w / 2, d / 2, F + 0.006, RUST, 0.025)
    layer(w / 2 - 0.09, d / 2 - 0.09, F + 0.009, CREAM, 0.012)
    layer(w / 2 - 0.15, d / 2 - 0.15, F + 0.012, BLUE, 0.012)
    for i in (-1, 0, 1):
        x = cx + i * w * 0.24
        for r, col, y in ((0.20, ORANGE, 0.015), (0.09, CREAM, 0.018)):
            m.face([(x - r, F + y, cz), (x, F + y, cz - r * 1.5), (x + r, F + y, cz), (x, F + y, cz + r * 1.5)], col, "Solid", (x, 0, cz))
    if fine:
        z = cz - d / 2 + 0.05
        while z < cz + d / 2 - 0.04:
            for s in (-1, 1):
                x = cx + s * w / 2
                m.face([(x, F + 0.006, z), (x + s * rng.uniform(0.06, 0.09), F + 0.004, z + 0.012), (x, F + 0.006, z + 0.025)], CREAM, "Solid", (x, 0, z))
            z += 0.06


def stove(m, x, z, yaw, fine):
    """A small round-bellied iron stove with bent legs; the pipe goes up through the roof."""
    at = turned(x, z, yaw)
    n = 10 if fine else 6
    iron = (0.016, 0.015, 0.018)
    m.box(x - 0.30, x + 0.30, F, F + 0.03, z - 0.30, z + 0.30, STONE, 0.008 if fine else 0, jit=0.012 if fine else 0)
    for i in range(4):
        a = i * 1.5708 + 0.785
        path(m, [at(math.cos(a) * 0.23, 0.03, math.sin(a) * 0.23), at(math.cos(a) * 0.21, 0.09, math.sin(a) * 0.21), at(math.cos(a) * 0.14, 0.19, math.sin(a) * 0.14)], 0.022, 0.03, iron)
    m.lathe((x, F + 0.18, z), [(0.14, 0.0), (0.21, 0.08), (0.225, 0.24), (0.17, 0.38), (0.19, 0.41), (0.19, 0.44)], iron, n)
    m.lathe((x, F + 0.62, z), [(0.085, 0.0), (0.06, 0.07)], iron, n)
    m.lathe((x, F + 0.66, z), [(0.055, 0.0), (0.055, ceil_y(x) - F - 0.64)], iron, n)
    m.lathe((x, ceil_y(x) - 0.01, z), [(0.10, 0.0), (0.085, 0.03)], METAL, n)
    m.lathe((x, ceil_y(x) + 0.14, z), [(0.06, 0.0), (0.06, 0.20), (0.11, 0.22), (0.02, 0.30)], METAL, n)
    # the glowing door on the front
    door = [at(px, py, 0.228) for px, py in ((-0.08, 0.30), (0.08, 0.30), (0.085, 0.42), (0.04, 0.47), (-0.04, 0.47), (-0.085, 0.42))]
    m.face(door, FIRE, "Glow", at(0, 0.4, 0))
    for px in (-0.04, 0.0, 0.04):
        m.beam(at(px, 0.30, 0.234), at(px, 0.47, 0.234), 0.011, 0.008, iron, 0)
    m.tube([door[i] for i in (0, 1, 2, 3, 4, 5, 0)], 0.014, iron)
    # a squat kettle keeping warm
    m.lathe(at(0.09, 0.62, 0.02), [(0.075, 0.0), (0.08, 0.035), (0.05, 0.075), (0.012, 0.09)], ORANGE, n)
    path(m, [at(0.15, 0.65, 0.02), at(0.20, 0.69, 0.02), at(0.23, 0.72, 0.02)], 0.014, 0.008, ORANGE)
    m.tube([at(0.03, 0.68, 0.02), at(0.04, 0.75, 0.02), at(0.13, 0.75, 0.02), at(0.15, 0.68, 0.02)], 0.008, iron)


def desk(m, fine):
    bev = 0.012 if fine else 0
    x0, x1, z0, z1 = -6.75, -5.40, 0.45, 1.00
    top = F + 0.76
    m.box(x0, x1, top - 0.045, top, z0, z1, WOOD, bev)
    for x in (x0 + 0.05, x1 - 0.05):
        for z, s in ((z0 + 0.05, -1), (z1 - 0.05, 1)):
            path(m, [(x + (0.02 if x > -6 else -0.02), F, z + s * 0.015), (x, F + 0.35, z), (x, top - 0.045, z)], 0.02, 0.032, BEAM)
    m.box(x1 - 0.48, x1 - 0.08, top - 0.18, top - 0.045, z0 + 0.04, z1 - 0.05, BEAM, bev)
    m.box(x1 - 0.31, x1 - 0.25, top - 0.12, top - 0.10, z0 + 0.02, z0 + 0.04, BRASS, 0)
    # the open sketchbook: two pages rising from the fold, with drawings
    cx, cz, y = -6.02, 0.66, top + 0.006
    m.box(cx - 0.215, cx + 0.215, top, y, cz - 0.15, cz + 0.15, RUST, 0.003 if fine else 0)
    for s in (-1, 1):
        page = [(cx, y + 0.006, cz - 0.14), (cx + s * 0.06, y + 0.028, cz - 0.14), (cx + s * 0.20, y + 0.010, cz - 0.14)]
        for a, b in zip(page, page[1:]):
            m.face([a, b, (b[0], b[1], cz + 0.14), (a[0], a[1], cz + 0.14)], PAPER, "Solid", (cx, 0, cz))
    if fine:
        for u, v, col in ((-0.15, -0.02, GREEN), (-0.12, -0.02, GREEN), (0.08, 0.02, ORANGE), (0.13, -0.06, BARK), (0.10, -0.06, BARK)):
            m.face([(cx + u - 0.025, y + 0.036, cz + v - 0.04), (cx + u + 0.025, y + 0.036, cz + v - 0.04), (cx + u, y + 0.036, cz + v + 0.05)], col, "Solid", (cx, 0, cz))
        m.beam((cx + 0.23, top + 0.012, cz - 0.10), (cx + 0.30, top + 0.012, cz + 0.07), 0.012, 0.012, BLUE_D, 0)
    book_stack(m, -6.55, top, 0.80, 4, 0.2)
    mug(m, -5.72, top, 0.55, BLUE)
    # a bent desk lamp
    m.lathe((-5.55, top, 0.82), [(0.075, 0.0), (0.06, 0.025)], BRASS, 8 if fine else 5)
    m.tube([(-5.55, top + 0.02, 0.82), (-5.50, top + 0.27, 0.86), (-5.66, top + 0.40, 0.76)], 0.011, BRASS)
    m.lathe((-5.70, top + 0.31, 0.73), [(0.09, 0.0), (0.07, 0.065), (0.025, 0.11)], (0.05, 0.14, 0.09), 9 if fine else 6)
    m.lathe((-5.70, top + 0.295, 0.73), [(0.04, 0.0), (0.05, 0.014)], WARM, 7, "Glow")
    # the map, pinned a little askew
    wz = Z1 - T - 0.006
    mx, my = -6.15, F + 1.33

    def P(u, v):
        return (mx + u - v * 0.04, my + v + u * 0.04, wz)

    def flat(pts, col, d):
        m.face([(p[0], p[1], wz - d) for p in (P(*q) for q in pts)], col, "Solid", (mx, my, wz + 1))

    flat([(-0.46, -0.30), (0.0, -0.32), (0.46, -0.29), (0.45, 0.30), (-0.02, 0.29), (-0.46, 0.31)], PAPER, 0.0)
    flat([(-0.22, -0.08), (-0.06, 0.08), (0.14, 0.05), (0.22, -0.09), (0.04, -0.15), (-0.12, -0.19)], (0.06, 0.18, 0.28), 0.004)
    for u, v in ((-0.32, 0.12), (-0.25, 0.18), (-0.16, 0.14), (0.28, 0.14), (0.34, 0.06), (0.25, -0.20), (-0.34, -0.16)):
        flat([(u - 0.035, v - 0.035), (u + 0.035, v - 0.035), (u, v + 0.045)], GREEN, 0.005)
    for i, (u, v) in enumerate(((-0.36, -0.24), (-0.28, -0.18), (-0.18, -0.22), (-0.08, -0.24), (0.04, -0.22))):
        flat([(u, v), (u + 0.045, v + 0.012), (u + 0.04, v + 0.028), (u - 0.005, v + 0.016)], RUST, 0.006)
    for u, v in ((-0.43, 0.27), (0.42, 0.26), (-0.42, -0.27), (0.42, -0.25)):
        bulb_at = P(u, v)
        clod(m, bulb_at[0], bulb_at[1], wz - 0.015, 0.016, RUST)


def desk_chair(m, fine):
    at = turned(-6.05, 0.22, 0.15)
    bev = 0.01 if fine else 0
    prism(m, [(at(x, 0, z)[0], at(x, 0, z)[2]) for x, z in ((-0.2, -0.17), (0.2, -0.17), (0.22, 0.19), (-0.22, 0.19))], F + 0.43, F + 0.48, shade(BEAM, 0.2))
    for x in (-0.17, 0.17):
        path(m, [at(x * 1.15, 0, 0.18), at(x, 0.43, 0.15)], 0.019, 0.024, FRAME)
        path(m, [at(x * 1.15, 0, -0.21), at(x, 0.44, -0.14), at(x * 1.05, 0.92, -0.20)], 0.022, 0.022, FRAME)
    m.beam(at(-0.22, 0.90, -0.20), at(0.22, 0.90, -0.20), 0.035, 0.085, WOOD, bev)
    m.beam(at(-0.18, 0.66, -0.165), at(0.18, 0.66, -0.165), 0.02, 0.05, WOOD, bev)
    m.pillow(at(0, 0.50, 0.01), (0.36, 0.05, 0.32), ORANGE, yaw=0.15, n=3 if fine else 2)


def bookshelf(m, x0, x1, levels, tops, fine):
    """Against the back wall. tops(x) gives each bay's height."""
    bev = 0.01 if fine else 0
    zb, zf = Z0 + T + 0.005, Z0 + T + 0.34
    bays = max(2, round((x1 - x0) / 0.82))
    w = (x1 - x0) / bays
    for i in range(bays + 1):
        x = x0 + i * w
        h = max(tops(max(x0, x - w / 2)), tops(min(x1, x + w / 2)))
        m.box(x - 0.022, x + 0.022, F, h, zb, zf, BEAM, bev)
    for i in range(bays):
        a, b = x0 + i * w + 0.022, x0 + (i + 1) * w - 0.022
        h = tops(a)
        m.box(a, b, F, h - 0.02, zb, zb + 0.012, (0.09, 0.045, 0.022), 0)
        ys = [y for y in levels if y < h - 0.2]
        for k, y in enumerate(ys):
            m.box(a, b, y - 0.028, y, zb + 0.012, zf - 0.005, WOOD, bev * 0.6)
            room = (ys[k + 1] - 0.028 if k + 1 < len(ys) else h - 0.03) - y
            if (i + k) % 5 == 3:
                book_stack(m, a + 0.18, y, zf - 0.14, 3, 0.1)
                pot(m, b - 0.17, y, zf - 0.15, 0.07, fine)
                leaves(m, (b - 0.17, y + 0.16, zf - 0.13), 9 if fine else 3, 0.04, 0.11, LEAF, 0.7)
            else:
                books_row(m, a + 0.01, b - 0.01, y, zf - 0.27, 0.23, min(0.34, room - 0.02), 1, fine)
        m.box(a - 0.03, b + 0.03, h - 0.03, h + 0.025, zb, zf + 0.035, FRAME, bev)


def ladder(m, fine):
    """A library ladder hooked on a brass rail."""
    y, zr = 2.42, Z0 + T + 0.42
    m.beam((-7.08, y, zr), (-4.08, y, zr), 0.028, 0.028, BRASS, 0)
    for x in (-7.0, -5.85, -4.95, -4.14):
        m.beam((x, y, zr), (x, y, zr - 0.09), 0.02, 0.02, BRASS, 0)
    foot, top = Z0 + T + 0.80, zr + 0.02
    for x in (-5.42, -5.02):
        m.beam((x, F + 0.06, foot), (x, y + 0.06, top), 0.04, 0.06, WOOD, 0.008 if fine else 0)
        m.lathe((x, F, foot), [(0.035, 0.0), (0.035, 0.06)], METAL, 6)
        m.tube([(x, y + 0.04, top), (x, y + 0.09, zr), (x, y + 0.03, zr - 0.05)], 0.012, BRASS)
    for i in range(1, 7):
        t = i / 7.2
        m.beam((-5.40, F + 0.06 + (y - F) * t, foot + (top - foot) * t), (-5.04, F + 0.06 + (y - F) * t, foot + (top - foot) * t), 0.09, 0.025, shade(WOOD, 0.2), 0.006 if fine else 0)


def telescope(m, fine):
    x, z = -7.38, -2.12
    n = 9 if fine else 6
    head = (x, F + 0.93, z)
    for i in range(3):
        a = i * 2.094 + 0.2
        m.beam((x + 0.17 * math.cos(a), SEAT_TOP + 0.04, z + 0.17 * math.sin(a)), head, 0.028, 0.028, BEAM, 0.006 if fine else 0)
    m.lathe((x, F + 0.90, z), [(0.04, 0.0), (0.035, 0.10)], BRASS, n)
    # a tube pointing out of the window, up into the evening
    d = (-0.94, 0.33, 0.08)
    c = (x, F + 1.05, z)

    def ring(t, r):
        u = (0.33, 0.944, 0.0)
        v = (d[1] * u[2] - d[2] * u[1], d[2] * u[0] - d[0] * u[2], d[0] * u[1] - d[1] * u[0])
        return [(c[0] + d[0] * t + r * (u[0] * math.cos(a) + v[0] * math.sin(a)), c[1] + d[1] * t + r * (u[1] * math.cos(a) + v[1] * math.sin(a)),
                 c[2] + d[2] * t + r * (u[2] * math.cos(a) + v[2] * math.sin(a))) for a in (6.283 * i / n for i in range(n))]
    for t0, t1, r0, r1, col in ((-0.34, -0.28, 0.022, 0.022, FRAME), (-0.28, -0.16, 0.03, 0.03, BRASS), (-0.16, 0.30, 0.048, 0.055, (0.30, 0.10, 0.04)), (0.30, 0.34, 0.066, 0.066, BRASS), (0.34, 0.52, 0.062, 0.068, (0.30, 0.10, 0.04)), (0.52, 0.56, 0.082, 0.082, BRASS)):
        a, b = ring(t0, r0), ring(t1, r1)
        mid = (c[0] + d[0] * (t0 + t1) / 2, c[1] + d[1] * (t0 + t1) / 2, c[2] + d[2] * (t0 + t1) / 2)
        for i in range(n):
            j = (i + 1) % n
            m.face([a[i], a[j], b[j], b[i]], col, "Solid", mid)
        m.face(a, col, "Solid", mid)
        m.face(b, col if r1 < 0.08 else (0.04, 0.07, 0.12), "Solid", mid)


def globe(m, x, z, fine):
    n, rows = (12, 8) if fine else (8, 4)
    cy, r = F + 0.86, 0.21
    m.lathe((x, F, z), [(0.18, 0.0), (0.14, 0.03), (0.035, 0.07), (0.05, 0.30), (0.025, 0.55), (0.04, 0.60)], BEAM, 8 if fine else 5)
    land = (0.16, 0.20, 0.06)

    def pt(i, k):
        lat = math.pi * (k / rows - 0.5)
        lon = 6.283 * i / n
        return (x + r * math.cos(lat) * math.cos(lon), cy + r * math.sin(lat), z + r * math.cos(lat) * math.sin(lon))
    for k in range(rows):
        for i in range(n):
            isle = rng.random() < 0.38 and 0 < k < rows - 1
            m.face([pt(i, k), pt(i + 1, k), pt(i + 1, k + 1), pt(i, k + 1)], shade(land if isle else (0.04, 0.13, 0.24), 0.2), "Solid", (x, cy, z))
    arc = [(x + (r + 0.035) * math.cos(a), cy + (r + 0.035) * math.sin(a), z) for a in (-1.57 + i * 0.393 for i in range(9))]
    m.tube(arc, 0.011, BRASS)
    m.beam((x, F + 0.59, z), (x, cy - r - 0.03, z), 0.03, 0.03, BRASS, 0)


def record_player(m, fine):
    bev = 0.012 if fine else 0
    x0, x1, z0, z1 = -5.22, -4.50, 0.60, 1.00
    top = F + 0.56
    m.box(x0, x1, F + 0.13, top, z0, z1, BEAM, bev)
    for x in (x0 + 0.06, x1 - 0.06):
        for z in (z0 + 0.06, z1 - 0.06):
            path(m, [(x + (-0.03 if x < -5 else 0.03), F, z), (x, F + 0.13, z)], 0.014, 0.024, FRAME)
    x = x0 + 0.06
    while fine and x < x1 - 0.07:   # records standing in the open front
        m.box(x, x + 0.022, F + 0.19, F + 0.19 + rng.uniform(0.27, 0.31), z0 - 0.008, z0 + 0.02, rng.choice(BOOKS), 0)
        x += 0.034 if fine else 0.1
    m.box(x0 + 0.08, x1 - 0.08, top, top + 0.085, z0 + 0.03, z1 - 0.04, WOOD, bev)
    n = 14 if fine else 8
    c = (-4.93, top + 0.085, 0.79)
    m.lathe(c, [(0.145, 0.0), (0.145, 0.014)], (0.006, 0.006, 0.008), n)
    m.lathe((c[0], c[1] + 0.014, c[2]), [(0.045, 0.0), (0.045, 0.004)], ORANGE, 8)
    m.tube([(-4.67, top + 0.09, 0.90), (-4.69, top + 0.15, 0.86), (-4.84, top + 0.105, 0.77)], 0.008, STEEL)
    # a fluted brass horn
    stem = [(-4.66, top + 0.085, 0.92), (-4.62, top + 0.20, 0.93), (-4.66, top + 0.31, 0.90)]
    m.tube(stem, 0.016, BRASS)
    a0, k = stem[-1], 10 if fine else 6
    mouth = [(a0[0] - 0.16 + 0.05 * math.cos(6.283 * i / k), a0[1] + 0.12 + (0.16 + 0.025 * (i % 2)) * math.sin(6.283 * i / k), a0[2] - 0.14 + (0.15 + 0.022 * (i % 2)) * math.cos(6.283 * i / k)) for i in range(k)]
    for i in range(k):
        j = (i + 1) % k
        m.face([a0, mouth[i], mouth[j]], shade(BRASS, 0.3), "Solid", (a0[0], a0[1] + 0.3, a0[2] - 0.3))
        m.face([(a0[0] + 0.006, a0[1] - 0.006, a0[2] + 0.006), (mouth[i][0] + 0.006, mouth[i][1], mouth[i][2] + 0.004), (mouth[j][0] + 0.006, mouth[j][1], mouth[j][2] + 0.004)], BRASS, "Solid", (a0[0] - 0.3, a0[1] - 0.1, a0[2] + 0.3))


def side_table(m, x, z, fine):
    top = F + 0.52
    m.lathe((x, top - 0.035, z), [(0.21, 0.0), (0.235, 0.035)], WOOD, 8, turn=0.3)
    for i in range(3):
        a = i * 2.094 + 1.0
        path(m, [(x + 0.19 * math.cos(a), F, z + 0.19 * math.sin(a)), (x + 0.05 * math.cos(a), F + 0.2, z + 0.05 * math.sin(a)), (x + 0.09 * math.cos(a), top - 0.035, z + 0.09 * math.sin(a))], 0.018, 0.022, BEAM)
    mug(m, x + 0.09, top, z + 0.04, ORANGE)
    book_stack(m, x - 0.06, top, z - 0.05, 2, 1.0)


def build_step(step, lod=0):
    rng.seed(70 + step)
    m = Model("Reading%d" % step)
    fine = lod == 0
    if step == 1:
        armchair(m, -6.15, -1.55, 1.15, (0.17, 0.085, 0.050), fine, worn=True)
        crate(m, -5.45, -1.75, 0.25, fine)
        mug(m, -5.33, F + 0.457, -1.71, BLUE)
        book_stack(m, -5.55, F + 0.457, -1.79, 3, 0.4)
        floor_lamp(m, -6.75, -2.45, fine, h=1.5, shade_col=(0.45, 0.30, 0.13), lean=0.25)
        # a plank on two crates for the books
        for x in (-5.55, -4.72):
            crate(m, x, -2.52, 0.0, fine)
        m.beam((-5.90, F + 0.475, -2.53), (-4.38, F + 0.495, -2.50), 0.30, 0.03, OLD, 0.008 if fine else 0)
        books_row(m, -5.75, -4.95, F + 0.50, -2.64, 0.22, 0.29, 1, fine)
        book_stack(m, -4.60, F + 0.51, -2.52, 4, 0.3)
        book_stack(m, -6.20, F, -0.85, 5, 0.2)
        book_stack(m, -5.98, F, -0.72, 2, 1.1)
    if step == 2:
        rug(m, -5.85, -1.05, 2.0, 1.45, fine)
        bookshelf(m, -6.95, -5.05, [F + 0.10, F + 0.50, F + 0.90, F + 1.30], lambda x: F + 1.68, fine)
        stove(m, -4.39, -2.32, -0.6, fine)
        desk(m, fine)
        desk_chair(m, fine)
        armchair(m, -6.20, -1.48, 1.05, (0.17, 0.050, 0.020), fine)
        side_table(m, -5.45, -1.30, fine)
        floor_lamp(m, -7.00, 0.76, fine)
        for x, yy, art in ((-4.95, 1.55, "fish"), (-4.55, 1.30, "plant")):
            picture(m, lambda u, v, d, x=x, yy=yy: (x - u, F + yy + v, Z1 - T - d), 0.28, 0.36, art, fine)
    if step == 3:
        rug(m, -5.80, -1.15, 2.3, 1.75, fine)
        bookshelf(m, -7.06, -4.07, [F + 0.10, F + 0.48, F + 0.86, F + 1.24, F + 1.62, F + 2.02], lambda x: ceil_y(x) - 0.10, fine)
        ladder(m, fine)
        desk(m, fine)
        desk_chair(m, fine)
        telescope(m, fine)
        globe(m, -7.02, 0.70, fine)
        record_player(m, fine)
        stove(m, -4.38, -0.95, -1.5708, fine)
        armchair(m, -6.10, -1.20, 0.85, (0.17, 0.050, 0.020), fine)
        armchair(m, -5.05, -1.55, -0.75, BLUE, fine)
        side_table(m, -5.60, -1.40, fine)
        floor_lamp(m, -4.22, 0.78, fine, lean=-0.14)
        floor_lamp(m, -4.45, -0.80 - 0.9, fine, h=1.35, shade_col=ORANGE, lean=-0.14)
        for x, yy, w, h, art in ((-7.30, 1.55, 0.34, 0.44, "plant"), (-5.20, 1.55, 0.50, 0.38, "deer"), (-4.60, 1.62, 0.34, 0.34, "fox"), (-5.15, 1.95, 0.30, 0.24, "fish"), (-6.15, 1.92, 0.42, 0.26, "fish"), (-4.55, 2.08, 0.28, 0.34, "plant")):
            picture(m, lambda u, v, d, x=x, yy=yy: (x - u, F + yy + v, Z1 - T - d), w, h, art, fine)
        for z, yy, art in ((-1.55, 1.55, "deer"), (-2.15, 1.65, "fox")):
            picture(m, lambda u, v, d, z=z, yy=yy: (X1 - 0.005 - d, F + yy + v, z + u), 0.40, 0.32, art, fine)
    return m


def plan():
    walls_ = [box_dict("wall_back", X0, X1, 0, 3.3, Z0, Z0 + T), box_dict("wall_front", X0, X1, 0, 3.3, Z1 - T, Z1),
              box_dict("wall_west", X0, X0 + T, 0, 3.3, Z0, Z1),
              box_dict("wall_house_a", X1, -3.85, 0, 3.3, Z0, DOOR[0]), box_dict("wall_house_b", X1, -3.85, 0, 3.3, DOOR[1], Z1)]
    floors = [{"name": "reading", "x0": X0 + T, "x1": X1, "z0": round(Z0 + T, 3), "z1": round(Z1 - T, 3), "y": F},
              {"name": "reading_door", "x0": -4.15, "x1": -3.75, "z0": DOOR[0], "z1": DOOR[1], "y": F}]
    furniture = [box_dict("window_seat", X0 + T, SEAT_X, F, SEAT_TOP + 0.05, WIN[0] - 0.22, WIN[1] + 0.22),
                 box_dict("flower_box", X0 - 0.22, X0, 0.84, 1.15, WIN[0] + 0.15, WIN[1] - 0.15)]

    def f(step, name, x0, x1, z0, z1, h):
        furniture.append(box_dict(name, x0, x1, F, F + h, z0, z1, step))

    f(1, "armchair", -6.55, -5.75, -1.95, -1.15, 1.08)
    f(1, "crate_table", -5.75, -5.15, -2.01, -1.51, 0.56)
    f(1, "lamp", -6.89, -6.61, -2.59, -2.31, 1.5)
    f(1, "crate_shelf", -5.90, -4.38, -2.74, -2.32, 0.8)
    f(1, "books_floor", -6.34, -5.86, -0.98, -0.60, 0.22)
    f(2, "bookshelf", -6.98, -5.02, Z0 + T, -2.40, 1.7)
    f(2, "stove", -4.69, -4.09, -2.62, -2.02, 0.75)
    f(2, "armchair", -6.60, -5.80, -1.88, -1.08, 1.08)
    f(2, "side_table", -5.69, -5.21, -1.54, -1.06, 0.55)
    f(2, "lamp", -7.14, -6.86, 0.62, 0.90, 1.55)
    for s in (2, 3):
        f(s, "desk", -6.75, -5.40, 0.45, 1.02, 0.8)
        f(s, "desk_chair", -6.27, -5.83, 0.02, 0.44, 0.92)
    f(3, "bookshelf", -7.09, -4.05, Z0 + T, -2.40, 2.4)
    f(3, "ladder", -5.45, -4.99, -2.40, -1.96, 1.8)
    f(3, "globe", -7.24, -6.80, 0.48, 0.92, 1.1)
    f(3, "record_player", -5.22, -4.50, 0.60, 1.02, 0.66)
    f(3, "stove", -4.68, -4.08, -1.25, -0.65, 0.75)
    f(3, "armchair_a", -6.50, -5.70, -1.60, -0.80, 1.08)
    f(3, "armchair_b", -5.45, -4.65, -1.95, -1.15, 1.08)
    f(3, "side_table", -5.84, -5.36, -1.64, -1.16, 0.55)
    f(3, "lamp", -4.36, -4.08, 0.64, 0.92, 1.55)
    f(3, "lamp_corner", -4.59, -4.31, -1.84, -1.56, 1.35)

    def chair_sit(name, cx, cz, yaw, step):
        return place(name, cx + 0.05 * math.sin(yaw), F + 0.44, cz + 0.05 * math.cos(yaw), round(math.degrees(yaw)), step)

    sit = [place("window_seat_a", -7.45, SEAT_TOP + 0.05, -1.15, 90), place("window_seat_b", -7.45, SEAT_TOP + 0.05, 0.05, 90),
           chair_sit("armchair_worn", -6.15, -1.55, 1.15, 1), chair_sit("armchair", -6.20, -1.48, 1.05, 2),
           chair_sit("armchair_a", -6.10, -1.20, 0.85, 3), chair_sit("armchair_b", -5.05, -1.55, -0.75, 3),
           place("desk_chair", -6.05, F + 0.50, 0.22, 9, 2), place("desk_chair", -6.05, F + 0.50, 0.22, 9, 3)]
    stations = [place("armchair", -5.35, F, -1.10, -119, 1, kind="read"), place("book_crates", -4.75, F, -2.0, 180, 1, kind="store"),
                place("desk", -5.55, F, -0.02, -20, 2, kind="read"), place("bookshelf", -5.48, F, -2.08, 180, 2, kind="store"),
                place("desk", -5.55, F, -0.02, -20, 3, kind="read"), place("bookshelf", -6.15, F, -2.08, 180, 3, kind="store")]
    door = (-4.05, F + 1.3, 0.55)
    lamps = [lamp_dict("reading_lamp", (-6.50, F + 1.20, -2.45), (-6.75, F + 0.9, -2.45), 1),
             lamp_dict("reading_lamp", (-6.72, F + 1.25, 0.76), (-7.00, F + 0.9, 0.76), 2),
             lamp_dict("reading_stove", (-4.62, F + 0.4, -2.12), (-4.62, F + 0.4, -2.12), 2),
             lamp_dict("desk_lamp", (-5.70, F + 1.04, 0.73), (-5.55, F + 0.8, 0.82), 2),
             lamp_dict("desk_lamp", (-5.70, F + 1.04, 0.73), (-5.55, F + 0.8, 0.82), 3),
             lamp_dict("reading_lamp", (-4.36, F + 1.25, 0.78), (-4.22, F + 0.9, 0.78), 3),
             lamp_dict("reading_corner_lamp", (-4.59, F + 1.06, -1.70), (-4.45, F + 0.8, -1.70), 3),
             lamp_dict("reading_stove", (-4.62, F + 0.4, -0.95), (-4.62, F + 0.4, -0.95), 3)]
    return {"space": "Unity axes, metres, origin of the cabin: x right, y up, z forward to the lake",
            "walker": {"eye": 1.65, "radius": 0.3, "maxStep": 0.42},
            "floors": floors, "walls": walls_, "furniture": furniture, "lamps": lamps, "sit": sit,
            "openings": [box_dict("to_house", X1, -3.80, F, 2.7, DOOR[0], DOOR[1])], "plugs": [], "stations": stations}
