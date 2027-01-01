"""Pier1..3: each complete. Deck height 0.56, from the front edge of the cabin's deck (z 6.8) out to the lake."""
import math
from geo import Model, rng, shade, add, sub, mul, norm
from kit import *

D = 0.56
Z0 = 6.81
DEEP = -4.0
NET = (0.10, 0.12, 0.11)
SAIL = (0.62, 0.45, 0.24)
GLOW_W = (1.0, 0.55, 0.16)


def deck(m, x0, x1, z0, z1, fine, bev, w=0.21):
    """Cross planks with split ends on two stringers."""
    n = max(1, round((z1 - z0) / (w if fine else 1.6)))
    step = (z1 - z0) / n
    for i in range(n):
        plank(m, x0, x1, D, z0 + i * step, z0 + (i + 1) * step, shade(DECK, 0.3 if fine else 0), fine=fine)
    if fine:
        for x in (x0 + 0.2, x1 - 0.2):
            m.box(x - 0.06, x + 0.06, D - 0.19, D - 0.053, z0 + 0.03, z1 - 0.03, FRAME, bev)


def pile(m, x, z, fine, top=D - 0.05, r=0.095):
    log(m, x, z, DEEP, top, r if fine else r * 0.9, shade(PILE, 0.2), 6 if fine else 4, knots=fine,
        lean=(rng.uniform(-0.02, 0.02), rng.uniform(-0.02, 0.02)), taper=0.9)


def piles(m, xs, zs, fine, bev):
    for z in zs:
        for x in xs:
            pile(m, x, z, fine)
        m.box(xs[0] - 0.14, xs[-1] + 0.14, D - 0.22, D - 0.09, z - 0.06, z + 0.06, FRAME, bev)
        if fine:  # a cross brace above the water
            a, b = xs[0], xs[-1]
            m.beam((a, D - 0.55, z), (b, D - 0.22, z), 0.05, 0.08, PILE, bev)


def post(m, name, x, z, h, fine, r=0.075):
    """A head of a pile that stands up through the deck."""
    pile(m, x, z, fine, D + h, r)


def rope_wrap(m, x, z, y, r):
    for k in range(3):
        for i in range(6):
            a, b = i * 1.047 + k * 0.3, (i + 1) * 1.047 + k * 0.3
            m.beam((x + r * math.cos(a), y + k * 0.028, z + r * math.sin(a)), (x + r * math.cos(b), y + k * 0.028 + 0.005, z + r * math.sin(b)), 0.022, 0.022, ROPE, 0.0)


def rail(m, name, pts, fine, bev):
    """Posts along `pts` with a crooked top timber and a sagging rope."""
    for i, (x, z) in enumerate(pts):
        post(m, name, x, z, 0.92, fine, 0.065)
        if fine and i % 2 == 0:
            rope_wrap(m, x, z, D + 0.55, 0.075)
    for i, (a, b) in enumerate(zip(pts, pts[1:])):
        m.begin()
        m.beam((a[0], D + 0.84 + rng.uniform(-0.02, 0.02), a[1]), (b[0], D + 0.84 + rng.uniform(-0.02, 0.02), b[1]), 0.075, 0.065, BEAM, bev)
        if fine:
            cord(m, (a[0], D + 0.52, a[1]), (b[0], D + 0.52, b[1]), 0.09, 0.014, ROPE, 5)
        x0, x1, z0, z1 = min(a[0], b[0]), max(a[0], b[0]), min(a[1], b[1]), max(a[1], b[1])
        block("%s_%d" % (name, i), [x0 - 0.05, x1 + 0.05, D, D + 0.95, z0 - 0.05, z1 + 0.05])


def bench(m, name, cx, cz, yaw, fine, bev):
    """A plank seat on two split logs, facing local +z."""
    def at(x, y, z):
        return (cx + x * math.cos(yaw) + z * math.sin(yaw), D + y, cz - x * math.sin(yaw) + z * math.cos(yaw))
    m.begin()
    for x in (-0.52, 0.52):
        m.obox(at(x, 0.184, 0), (0.17, 0.392, 0.30), shade(BARK, 0.25), yaw + x * 0.1, 0.05 if fine else 0)
    for dz, col in ((-0.09, 0.2), (0.09, 0.2)):
        m.obox(at(0, 0.42, dz), (1.45, 0.065, 0.165), shade(BEAM, col), yaw + rng.uniform(-0.02, 0.02), bev)
    m.obox(at(0, 0.72, -0.248), (1.35, 0.15, 0.04), shade(BEAM, 0.2), yaw, bev, tilt=-0.18)
    for x in (-0.58, 0.58):
        m.beam(at(x, 0.0, -0.17), at(x, 0.80, -0.27), 0.06, 0.06, FRAME, bev)
    block(name, m.end())


def bucket(m, x, z, fine):
    n = 8 if fine else 6
    m.begin()
    a = [(x + 0.13 * math.cos(i * 6.283 / n), z + 0.13 * math.sin(i * 6.283 / n)) for i in range(n)]
    b = [(x + 0.175 * math.cos(i * 6.283 / n), z + 0.175 * math.sin(i * 6.283 / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        h, h2 = D + 0.30 + (i % 2) * 0.012, D + 0.30 + (j % 2) * 0.012
        q = [(a[i][0], D, a[i][1]), (a[j][0], D, a[j][1]), (b[j][0], h2, b[j][1]), (b[i][0], h, b[i][1])]
        c = shade(BEAM, 0.3)
        m.face(q, c, "Solid", (x, D + 0.15, z))
        m.face([(p[0] - (p[0] - x) * 0.1, p[1], p[2] - (p[2] - z) * 0.1) for p in q], c, "Solid", (2 * q[0][0] - x, D + 0.15, 2 * q[0][2] - z))
        for y, r in ((0.06, 0.142), (0.23, 0.166)):
            m.beam((x + r * math.cos(i * 6.283 / n), D + y, z + r * math.sin(i * 6.283 / n)),
                   (x + r * math.cos(j * 6.283 / n), D + y, z + r * math.sin(j * 6.283 / n)), 0.015, 0.03, METAL, 0.0)
    m.face([(p[0], D + 0.22, p[1]) for p in a], (0.02, 0.05, 0.10), "Solid", (x, D - 1, z))
    cord(m, (x - 0.17, D + 0.29, z), (x + 0.17, D + 0.29, z), -0.15, 0.006, METAL, 6 if fine else 2)
    block("bucket", m.end())


def lantern_post(m, name, x, z, fine, bev, side=1):
    post(m, name, x, z, 1.75, fine, 0.075)
    m.beam((x, D + 1.62, z), (x + side * 0.36, D + 1.78, z), 0.05, 0.06, FRAME, bev)
    lx, ly = x + side * 0.34, D + 1.36
    m.box(lx - 0.006, lx + 0.006, ly + 0.22, D + 1.78, z - 0.006, z + 0.006, METAL, 0)
    m.box(lx - 0.066, lx + 0.066, ly, ly + 0.17, z - 0.066, z + 0.066, GLOW_W, 0.012 if fine else 0, "Glow")
    for dx in (-0.072, 0.072):
        for dz in (-0.072, 0.072):
            m.box(lx + dx - 0.009, lx + dx + 0.009, ly - 0.01, ly + 0.18, z + dz - 0.009, z + dz + 0.009, METAL, 0)
    for y0, y1, r0, r1 in ((ly - 0.04, ly - 0.01, 0.07, 0.10), (ly + 0.18, ly + 0.27, 0.13, 0.02)):
        m.lathe((lx, y0, z), [(r0, 0.0), (r1, y1 - y0)], METAL, 4, turn=math.pi / 4)
    block(name, [min(x - 0.09, lx - 0.09), max(x + 0.09, lx + 0.09), D, D + 1.8, z - 0.09, z + 0.09])
    lamp(name, (lx, ly + 0.08, z), (x, D + 1.1, z))


def fishing_rod(m, x, z, lean_x, lean_z, fine):
    a, b = (x, D + 0.02, z), (x + lean_x, D + 1.75, z + lean_z)
    mid = add(a, mul(sub(b, a), 0.55))
    m.beam(add(a, mul(sub(b, a), -0.003)), add(a, mul(sub(b, a), 0.2)), 0.035, 0.035, WICKER, 0.0)
    m.beam(a, mid, 0.022, 0.022, BARK, 0.0)
    m.beam(mid, b, 0.012, 0.012, BARK, 0.0)
    if fine:
        cord(m, (b[0], b[1] - 0.004, b[2]), (b[0] + 0.02, D + 0.7, b[2] + 0.06), 0.0, 0.003, CREAM, 1)
        gem(m, b[0] + 0.02, D + 0.68, b[2] + 0.06, 0.025, 0.07, ORANGE, "Solid")


def net(m, a, b, drop, fine, sag=0.12, nx=9, ny=5):
    """A net hung between the points a and b: knotted diagonal twine and cork floats."""
    nx, ny = (nx, ny) if fine else (3, 2)

    def at(i, j):
        t = i / nx
        p = add(a, mul(sub(b, a), t))
        dip = sag * 4 * t * (1 - t)
        d = drop * (0.65 + 0.35 * math.sin(math.pi * (t * 1.6 + 0.2)) ** 2)
        return (p[0] + (0.02 if (i + j) % 2 else -0.02), p[1] - dip - d * j / ny, p[2] + (0.015 if i % 2 else -0.015) * (j > 0))
    col = windy(NET, 0.12)
    for i in range(nx):
        for j in range(ny):
            m.beam(at(i, j), at(i + 1, j + 1), 0.008, 0.008, col, 0.0)
            m.beam(at(i + 1, j), at(i, j + 1), 0.008, 0.008, col, 0.0)
    for i in range(nx):
        m.beam(at(i, 0), at(i + 1, 0), 0.023, 0.023, ROPE, 0.0)
        if fine and i % 2 == 0:
            p = at(i + 1, 0)
            gem(m, p[0], p[1] - 0.02, p[2], 0.045, 0.085, ORANGE, "Solid")


def rod_rack(m, x, z0, z1, fine, bev):
    m.begin()
    for z in (z0, z1):
        post(m, "rack", x, z, 1.45, fine, 0.06)
    for y in (0.75, 1.38):
        m.beam((x, D + y, z0 - 0.1), (x, D + y + 0.02, z1 + 0.1), 0.07, 0.06, BEAM, bev)
    for i in range(3):
        fishing_rod(m, x + 0.16, z0 + 0.22 + i * 0.22, -0.14, 0.03 * i, fine)
    net(m, (x - 0.07, D + 1.36, z0 + 0.45), (x - 0.07, D + 1.38, z1 + 0.05), 0.85, fine, 0.10, 7, 5)
    block("rod_rack", m.end())


def buoy(m, x, z, tie, fine):
    """Moored: it rides on the water and a rope holds it to a post."""
    n = 8 if fine else 5
    m.lathe((x, -0.42, z), [(0.04, 0.0), (0.21, 0.17), (0.23, 0.30)], RUST, n, cap_top=CREAM)
    m.lathe((x, -0.12, z), [(0.23, 0.0), (0.20, 0.09)], CREAM, n)
    m.lathe((x, -0.03, z), [(0.20, 0.0), (0.06, 0.16)], ORANGE, n)
    m.beam((x, 0.12, z), (x + 0.03, 0.55, z), 0.028, 0.028, FRAME, 0.0)
    m.face([(x + 0.03, 0.55, z), (x + 0.26, 0.49, z + 0.02), (x + 0.02, 0.40, z)], windy(ORANGE, 0.4), "Solid", (x, 0.45, z - 1))
    m.face([(x + 0.03, 0.55, z + 0.004), (x + 0.26, 0.49, z + 0.024), (x + 0.02, 0.40, z + 0.004)], windy(ORANGE, 0.4), "Solid", (x, 0.45, z + 1))
    cord(m, (x, 0.08, z), tie, 0.25, 0.013, ROPE, 8 if fine else 2)


def stone_lantern(m, x, z, fine):
    """A small stack of split stones with a glowing heart and a wide crooked cap."""
    name = "stone_lantern_%d" % len(blocks)
    j = lambda: rng.uniform(-0.012, 0.012)

    def slab(y0, y1, r, col, n=6):
        a0 = rng.uniform(0, 6)
        ring = [(x + r * rng.uniform(0.82, 1.15) * math.cos(a0 + i * 6.283 / n), z + r * rng.uniform(0.82, 1.15) * math.sin(a0 + i * 6.283 / n)) for i in range(n)]
        prism(m, ring, D + y0, D + y1, col)
        return ring
    slab(-0.012, 0.07, 0.17, shade(STONE, 0.2))
    slab(0.067, 0.30, 0.085, shade(STONE_L, 0.2), 5)
    slab(0.297, 0.36, 0.15, shade(STONE, 0.2))
    m.box(x - 0.055, x + 0.055, D + 0.354, D + 0.506, z - 0.055, z + 0.055, GLOW_W, 0.0, "Glow")
    for dx in (-0.08, 0.08):
        for dz in (-0.08, 0.08):
            cx, cz = x + dx - math.copysign(0.0035, dx), z + dz - math.copysign(0.0035, dz)  # into the glow, not flush with it
            x0, x1 = cx - 0.025 + j(), cx + 0.025 + j()
            inner = (x0 if dx > 0 else x1) - x  # never in the plane of the glow's side
            if abs(abs(inner) - 0.055) < 0.0035:
                moved = math.copysign(0.0515, dx) - inner
                x0, x1 = (x0 + moved, x1) if dx > 0 else (x0, x1 + moved)
            m.box(x0, x1, D + 0.357, D + 0.503, cz - 0.025, cz + 0.025, shade(STONE, 0.2), 0.008 if fine else 0)
    ring = slab(0.497, 0.545, 0.19, shade(STONE, 0.2), 7)
    tip = (x + j() * 2, D + 0.66, z + j() * 2)
    for i, p in enumerate(ring):
        q = ring[(i + 1) % len(ring)]
        m.face([(p[0], D + 0.545, p[1]), (q[0], D + 0.545, q[1]), tip], shade(STONE_L, 0.2), "Solid", (x, D + 0.5, z))
    block(name, [x - 0.17, x + 0.17, D, D + 0.66, z - 0.17, z + 0.17])
    lamp(name, (x, D + 0.43, z))


def crate(m, x, z, y, s, yaw, fine, bev, name="crate"):
    m.begin()
    m.obox((x, y + s / 2, z), (s - 0.044, s - 0.06, s - 0.044), shade(BARK, 0.2), yaw, 0.0)

    def at(a, b, c):
        return (x + a * math.cos(yaw) + c * math.sin(yaw), y + b, z - a * math.sin(yaw) + c * math.cos(yaw))
    h = s / 2
    for side in (-1, 1):
        for k in range(3 if fine else 1):
            yy = s * (0.18 + 0.32 * k) if fine else s / 2 + 0.002
            m.obox(at(0, yy, side * (h - 0.012)), (s, s * 0.25 if fine else s - 0.01, 0.028), shade(BEAM, 0.3), yaw, bev)
            m.obox(at(side * (h - 0.012), yy, 0), (0.028, s * 0.25 if fine else s - 0.01, s - 0.06), shade(BEAM, 0.3), yaw, bev)
        m.obox(at(0, s - 0.016, side * s * 0.244), (s - 0.008, 0.036, s * 0.46), shade(BEAM, 0.3), yaw, bev)
        for cside in (-1, 1):
            m.obox(at(cside * (h - 0.02), h - 0.002, side * (h - 0.02)), (0.06, s + 0.019, 0.06), FRAME, yaw, 0.0)
    block(name, m.end())


def fish(m, x, y, z, length, col, turn=0.0):
    """Hung by the tail: a flat pointed body, forked tail at the top."""
    c, s = math.cos(turn), math.sin(turn)
    out = [(0.0, 0.0), (0.09, 0.06), (0.012, -0.12), (0.13, -0.40), (0.11, -0.72), (0.0, -1.0), (-0.11, -0.72), (-0.13, -0.40), (-0.012, -0.12), (-0.09, 0.06)]
    pts = [(x + a * length * c, y + b * length, z + a * length * s) for a, b in out]
    mid = (x, y - length * 0.5, z)
    for side in (-1, 1):
        belly = (mid[0] - s * 0.035 * side, mid[1], mid[2] + c * 0.035 * side)
        for i in range(len(pts)):
            q = pts[(i + 1) % len(pts)]
            m.face([pts[i], q, belly], shade(col, 0.15), "Solid", mid)


def drying_rack(m, x, z0, z1, fine, bev):
    """Two crossed pairs of poles with a ridge bar of hanging fish."""
    m.begin()
    for z in (z0, z1):
        for s in (-1, 1):
            m.beam((x + s * 0.38, D, z), (x - s * 0.09, D + 1.62, z + 0.02 * s), 0.07, 0.07, shade(BARK, 0.2), bev)
        if fine:
            rope_wrap(m, x, z, D + 1.34, 0.055)
    m.beam((x, D + 1.42, z0 - 0.16), (x, D + 1.44, z1 + 0.16), 0.06, 0.06, BEAM, bev)
    n = 6
    for i in range(n):
        z = z0 + 0.12 + (z1 - z0 - 0.24) * i / (n - 1)
        cord(m, (x, D + 1.42, z), (x + 0.005, D + 1.28, z), 0.0, 0.004, ROPE, 1)
        fish(m, x, D + 1.27, z, rng.uniform(0.34, 0.5), (0.24, 0.27, 0.32) if i % 2 else (0.50, 0.20, 0.06), 1.571 + rng.uniform(-0.3, 0.3))
    block("drying_rack", m.end())


def ladder(m, x, z, side, fine, bev):
    """Down the side into the water; `side` is which way is off the pier."""
    for dz in (-0.24, 0.24):
        m.beam((x + side * 0.20, -1.15, z + dz), (x + side * 0.05, D + 0.05, z + dz), 0.07, 0.09, FRAME, bev)
        log(m, x + side * 0.05, z + dz, D - 0.3, D + 0.62 + rng.uniform(-0.04, 0.06), 0.055, BEAM, 5, knots=fine)
    for i in range(6):
        y = D - 0.14 - i * 0.26
        px = x + side * (0.05 + 0.15 * (D + 0.05 - y) / (D + 1.2))
        m.beam((px, y, z - 0.25), (px + side * 0.01, y, z + 0.25), 0.09, 0.04, BEAM, bev)


def step1(m, fine, bev):
    deck(m, -0.72, 0.92, Z0, 11.3, fine, bev)
    deck(m, -1.45, 1.65, 11.3, 13.3, fine, bev)
    piles(m, (-0.55, 0.75), (7.35, 9.35), fine, bev)
    piles(m, (-1.28, 0.1, 1.48), (11.45, 13.05), fine, bev)
    post(m, "mooring", -1.45, 13.28, 0.55, fine, 0.1)
    post(m, "mooring2", 1.65, 13.28, 0.38, fine, 0.1)
    block("mooring", [-1.55, -1.35, D, D + 0.55, 13.18, 13.38])
    block("mooring2", [1.55, 1.75, D, D + 0.38, 13.18, 13.38])
    if fine:
        rope_wrap(m, -1.45, 13.28, D + 0.28, 0.11)
    bench(m, "bench", -0.88, 12.15, math.pi / 2, fine, bev)
    bucket(m, 1.15, 12.75, fine)


def step2(m, fine, bev):
    deck(m, -0.85, 1.05, Z0, 10.4, fine, bev)
    deck(m, -2.35, 2.55, 10.4, 13.55, fine, bev)
    piles(m, (-0.68, 0.88), (7.35, 9.1), fine, bev)
    piles(m, (-2.15, 0.1, 2.35), (10.6, 12.0, 13.35), fine, bev)
    rail(m, "rail_left", [(-2.33, 13.45), (-2.33, 11.9), (-2.33, 10.45), (-0.85, 10.45)], fine, bev)
    rail(m, "rail_walk", [(1.05, 8.6), (1.05, 10.447), (2.53, 10.447)], fine, bev)
    lantern_post(m, "lantern_left", -2.33, 13.45, fine, bev, -1)
    lantern_post(m, "lantern_right", 2.53, 13.45, fine, bev, 1)
    lantern_post(m, "lantern_walk", -0.85, 8.5, fine, bev, -1)
    rod_rack(m, 2.25, 10.95, 12.55, fine, bev)
    bench(m, "bench", -1.75, 11.7, math.pi / 2, fine, bev)
    bucket(m, 0.95, 12.45, fine)
    crate(m, -1.85, 10.85, D, 0.46, 0.2, fine, bev)
    buoy(m, -2.75, 12.6, (-2.34, D + 0.35, 11.9), fine)


def canopy(m, fine, bev):
    """A little shingled roof on four posts over the corner."""
    x0, x1, z0, z1 = -2.88, -0.75, 9.72, 12.35
    for x, z in ((x0, z0), (x1, z0), (x0, z1), (x1, z1)):
        post(m, "canopy", x, z, 2.28 if x == x0 else 2.0, fine, 0.085)
        block("canopy_%d" % len(blocks), [x - 0.1, x + 0.1, D, D + 2.0, z - 0.1, z + 0.1])
    for z in (z0, z1):
        m.beam((x0 - 0.2, D + 2.30, z), (x1 + 0.2, D + 1.99, z), 0.10, 0.11, BEAM, bev)
        m.beam((x0, D + 1.75, z), (x0 + 0.4, D + 2.22, z), 0.06, 0.06, BEAM, bev)
        m.beam((x1, D + 1.55, z), (x1 - 0.4, D + 2.03, z), 0.06, 0.06, BEAM, bev)
    for x, y in ((x0, 2.30), (x1, 1.99)):
        m.beam((x, D + y, z0 - 0.15), (x, D + y, z1 + 0.15), 0.09, 0.10, BEAM, bev)
    top = lambda x: D + 2.37 - 0.146 * (x - x0)
    under = {(i, j, k): (x, top(x) - 0.085 + j * 0.085, z) for i, x in enumerate((x0 - 0.22, x1 + 0.22)) for j in (0, 1) for k, z in enumerate((z0 - 0.2, z1 + 0.2))}
    m.hexa(under, BEAM, bev)
    rows, n = 5, 10 if fine else 1
    wid = (x1 - x0 + 0.5) / rows
    for r in range(rows):
        a = x0 - 0.25 + r * wid
        span = (z1 - z0 + 0.5) / n
        for i in range(n):
            za = z0 - 0.25 + i * span
            drop = rng.uniform(-0.05, 0.09) if fine else 0
            c = shade((0.035, 0.050, 0.085), 0.3 if fine else 0)
            lift = 0.06
            pts = [(a, top(a) + lift * 0.2, za + 0.006), (a, top(a) + lift * 0.2, za + span - 0.006),
                   (a + wid + 0.05 + drop, top(a + wid + drop) + lift, za + span - 0.01),
                   (a + wid + 0.12 + drop, top(a + wid + drop) + lift, za + span / 2),
                   (a + wid + 0.05 + drop, top(a + wid + drop) + lift, za + 0.01)]
            m.face(pts, c, "Solid", (a, -5, za))
            m.face([(p[0], p[1] - 0.022, p[2]) for p in pts], c, "Solid", (a, 9, za))
            for k in range(len(pts)):
                p, q = pts[k], pts[(k + 1) % len(pts)]
                m.face([p, q, (q[0], q[1] - 0.022, q[2]), (p[0], p[1] - 0.022, p[2])], c, "Solid", (a + wid / 2, top(a + wid / 2), za + span / 2))


def hammock(m, fine):
    """Slung between the two back posts of the roof, along z at x = -2.35."""
    cx, za, zb = -2.30, 10.20, 11.90
    nz, nx = (10, 5) if fine else (3, 2)
    grid = []
    for i in range(nz + 1):
        t = i / nz
        z = za + (zb - za) * t
        sag = math.sin(math.pi * t)
        half = 0.07 + 0.36 * sag ** 0.6
        row = []
        for k in range(nx + 1):
            u = k / nx * 2 - 1
            y = D + 1.08 - 0.56 * sag + 0.20 * u * u * sag + rng.uniform(-0.008, 0.008)
            row.append((cx + u * half, y, z))
        grid.append(row)
    tones = [shade(c, 0.1) for c in (ORANGE, CREAM, RUST, CREAM, ORANGE)]
    sheet(m, grid, lambda i, k: windy(tones[k % 5], 0.02))
    for z_end, z_post, row in ((za, 9.74, grid[0]), (zb, 12.33, grid[-1])):
        knot = (cx - 0.06, D + 1.16, z_end + (-0.12 if z_end == za else 0.12))
        for p in row:
            m.beam(p, knot, 0.008, 0.008, ROPE, 0.0)
        cord(m, knot, (-2.86, D + 1.55, z_post), 0.03, 0.012, ROPE, 3 if fine else 1)
    block("hammock", [cx - 0.45, cx + 0.45, D + 0.5, D + 1.2, za, zb])
    pillow = (cx, D + 0.74, za + 0.42)
    m.pillow(pillow, (0.42, 0.13, 0.28), BLUE, tilt=-0.3, n=3 if fine else 2)


def table(m, cx, cz, fine, bev):
    m.begin()
    for i in range(3):
        m.obox((cx + (i - 1) * 0.215, D + 0.56, cz + rng.uniform(-0.02, 0.02)), (0.205, 0.055, 0.82), shade(WOOD, 0.25), rng.uniform(-0.02, 0.02), bev)
    for dz in (-0.27, 0.27):
        for s in (-1, 1):
            m.beam((cx + s * 0.27, D, cz + dz), (cx - s * 0.2, D + 0.53, cz + dz), 0.05, 0.05, FRAME, bev)
    block("table", m.end())
    y = D + 0.59
    for dx, dz, col in ((-0.17, -0.2, ORANGE), (0.14, 0.22, BLUE)):
        m.lathe((cx + dx, y, cz + dz), [(0.04, 0.0), (0.05, 0.10)], col, 7 if fine else 5, cap_top=(0.05, 0.022, 0.012))
    m.lathe((cx + 0.02, y, cz), [(0.08, 0.0), (0.13, 0.05)], CREAM, 7 if fine else 5, cap_top=RUST)
    books(m, cx + 0.18, y, cz - 0.24, 2, sink=0.003)


def awning(m, fine, bev):
    """A patched sail stretched from a tall mast to two shorter ones."""
    masts = [(3.02, 10.0, 2.75), (3.02, 12.2, 2.05), (1.45, 10.0, 2.25)]
    for x, z, h in masts:
        post(m, "mast", x, z, h, fine, 0.07)
        block("mast_%d" % len(blocks), [x - 0.09, x + 0.09, D, D + 2.0, z - 0.09, z + 0.09])
    a, b, c = [(x, D + h - 0.1, z) for x, z, h in masts]
    n = 7 if fine else 2

    def at(i, k):  # barycentric: hollow edges, a belly that hangs
        u, v = i / n, k / n
        w = 1 - u - v
        p = tuple(a[j] * w + b[j] * u + c[j] * v for j in range(3))
        pull = (u * w, u * v, v * w)
        mid = tuple((a[j] + b[j] + c[j]) / 3 for j in range(3))
        edge = (pull[0] if v == 0 else 0) + (pull[1] if w < 1e-6 else 0) + (pull[2] if u == 0 else 0)
        p = add(p, mul(sub(mid, p), edge * 0.55))
        return (p[0], p[1] - 3.2 * u * v * w * 1.8, p[2])
    cols = (SAIL, shade(SAIL, 0.2), (0.55, 0.20, 0.05))
    for i in range(n):
        for k in range(n - i):
            col = windy(cols[2 if (i == k or i + k == 3) else (i + k) % 2], 0.15 if i + k else 0.0)
            tris = [[at(i, k), at(i + 1, k), at(i, k + 1)]]
            if i + k < n - 1:
                tris.append([at(i + 1, k), at(i + 1, k + 1), at(i, k + 1)])
            for t in tris:
                m.face(t, col, "Solid", (2, -5, 11))
                m.face([(p[0], p[1] - 0.008, p[2]) for p in t], col, "Solid", (2, 9, 11))
    for p, q in ((a, b), (b, c), (c, a)):
        prev = None
        for s in range(n + 1):
            t = s / n
            cur = at(round(t * n), 0) if (p, q) == (a, b) else at(n - s, s) if (p, q) == (b, c) else at(0, n - s)
            if prev:
                m.beam(prev, cur, 0.022, 0.022, ROPE, 0.0)
            prev = cur


def step3(m, fine, bev):
    deck(m, -0.95, 1.15, Z0, 9.55, fine, bev)
    deck(m, -3.0, 3.18, 9.55, 13.92, fine, bev)
    piles(m, (-0.78, 0.98), (7.35, 8.8), fine, bev)
    piles(m, (-2.8, -0.9, 1.1, 2.98), (9.75, 12.0, 13.75), fine, bev)
    canopy(m, fine, bev)
    hammock(m, fine)
    table(m, -1.25, 11.2, fine, bev)
    bench(m, "bench", -1.25, 10.15, 0.0, fine, bev)
    awning(m, fine, bev)
    drying_rack(m, 2.45, 10.45, 11.85, fine, bev)
    for z, x in ((7.45, -0.8), (8.85, -0.8), (7.45, 1.0), (8.85, 1.0)):
        stone_lantern(m, x, z, fine)
    stone_lantern(m, -2.78, 13.68, fine)
    stone_lantern(m, 2.96, 13.68, fine)
    rail(m, "rail_left", [(-2.98, 13.0), (-2.98, 12.35)], fine, bev)
    rail(m, "rail_back", [(-2.98, 9.6), (-0.95, 9.6)], fine, bev)
    rail(m, "rail_back_right", [(1.15, 9.6), (3.16, 9.6)], fine, bev)
    ladder(m, 3.18, 12.9, 1, fine, bev)
    crate(m, 1.55, 10.05, D, 0.55, 0.12, fine, bev)
    crate(m, 2.12, 10.0, D, 0.42, -0.3, fine, bev, "crate_small")
    crate(m, 1.606, 10.05, D + 0.55, 0.36, 0.55, fine, bev, "crate_top")
    lantern_post(m, "lantern_entry", -0.98, 9.6, fine, bev, -1)
    m.begin()
    for i in range(3):
        fishing_rod(m, 2.75 - i * 0.02, 12.35 + i * 0.12, 0.3, 0.05 * i, fine)
    net(m, (3.249, D + 0.04, 9.9), (3.249, D + 0.04, 12.3), 0.8, fine, 0.04, 9, 4)
    bucket(m, 2.35, 13.0, fine)
    buoy(m, -3.0 - 0.0, 8.6, (-2.98, D + 0.4, 9.6), fine)


STEPS = {1: step1, 2: step2, 3: step3}
FISH = {1: (13.0, (-0.55, 0.65)), 2: (13.2, (-1.3, -0.25, 0.8, 1.75)), 3: (13.55, (-2.0, -0.6, 0.8, 1.9))}


def build_step(step, lod=0):
    reset(60 + step)
    m = Model("Pier%d" % step)
    STEPS[step](m, lod == 0, 0.012 if lod == 0 else 0.0)
    return m
