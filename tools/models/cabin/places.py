"""The four swappable place models and the stool.

A place has its origin on the floor in the middle of its footprint, its length along x (head end at -x)
and its open side towards +z. All four have the same frame, so the same outer size."""
import math
from geo import Model, rng, shade
from room import (BLUE, BLUE_D, ORANGE, RUST, CREAM, WOOD, BARK, CLAY, GREEN, STEEL, WARM, books, mug, plant)
from shell import BEAM, FRAME, METAL

SIZE = (2.0, 1.0, 0.9)  # length, height, depth
LAMP = (-0.82, 0.775, -0.29)
SWITCH = (-0.82, 0.70, -0.19)
PILLOW_END = -0.66
TOP = 0.40  # where one lies


def frame(m, fine, bev):
    for x in (-0.93, 0.0, 0.93):
        for z in (-0.38, 0.38):
            m.box(x - 0.05, x + 0.05, 0.0, 0.07, z - 0.05, z + 0.05, FRAME, bev)
    m.box(-0.96, 0.96, 0.07, 0.24, -0.45, 0.43, BEAM, bev)
    for x in (-0.94, 0.02):  # two drawers
        m.box(x, x + 0.92, 0.09, 0.22, 0.43, 0.45, shade(WOOD, 0.12), bev)
        m.box(x + 0.38, x + 0.54, 0.165, 0.185, 0.432, 0.45, METAL, 0.004)
    for x0, x1, high, slats in ((-1.0, -0.96, 1.0, (-0.22, 0.02, 0.24)), (0.96, 1.0, 0.62, (-0.15, 0.13))):
        for z in (-0.45, 0.39):
            m.box(x0, x1, 0.0, high - 0.04, z, z + 0.06, BEAM, bev)
        m.box(x0, x1, high - 0.09, high, -0.45, 0.45, WOOD, bev)
        m.box(x0, x1, 0.22, 0.44, -0.40, 0.40, shade(WOOD, 0.1), bev)
        for z in slats:
            m.box(x0 + 0.008, x1 - 0.008, 0.43, high - 0.08, z - 0.045, z + 0.045, shade(WOOD, 0.2), bev * 0.5)
    m.box(-0.96, 0.96, 0.46, 0.55, -0.45, -0.42, shade(WOOD, 0.1), bev)
    # the shelf with its small lamp, the same in every version
    m.box(-0.96, -0.68, 0.64, 0.67, -0.44, -0.14, BEAM, bev)
    n = 9 if fine else 6
    m.lathe((LAMP[0], 0.67, LAMP[2]), [(0.045, 0.0), (0.02, 0.07)], METAL, n)
    m.lathe((LAMP[0], 0.735, LAMP[2]), [(0.05, 0.0), (0.06, 0.018)], WARM, n, "Glow")
    m.lathe((LAMP[0], 0.753, LAMP[2]), [(0.095, 0.0), (0.055, 0.10)], ORANGE, n)
    # hook for a coat at the foot end
    m.box(0.93, 0.96, 0.47, 0.53, 0.20, 0.34, FRAME, bev * 0.5)
    for z in (0.23, 0.31):
        m.tube([(0.93, 0.50, z), (0.90, 0.49, z), (0.89, 0.53, z)], 0.008, METAL)


def bed(m, fine, bev):
    n = 6 if fine else 2
    m.box(-0.95, 0.95, 0.23, TOP, -0.41, 0.42, CREAM, 0.05)
    m.pillow((0.22, 0.43, 0.02), (1.44, 0.16, 0.86), BLUE, yaw=0.012, n=9 if fine else 3, puff=0.35, lump=0.018)
    m.pillow((-0.40, 0.49, 0.0), (0.24, 0.07, 0.84), CREAM, yaw=-0.03, n=n)
    m.pillow((0.62, 0.505, 0.02), (0.40, 0.08, 0.85), ORANGE, yaw=0.08, n=n, lump=0.016)
    m.pillow((PILLOW_END, 0.47, -0.02), (0.34, 0.17, 0.62), CREAM, yaw=0.09, tilt=0.05, n=n)


def reading(m, fine, bev):
    n = 5 if fine else 2
    for x in (-0.475, 0.475):
        m.pillow((x, 0.30, 0.0), (0.93, 0.13, 0.84), RUST, n=n, puff=0.3)
    for x, col, w, yaw in ((-0.55, BLUE, 0.46, 0.06), (-0.08, ORANGE, 0.42, -0.1), (0.36, CREAM, 0.38, 0.12)):
        m.pillow((x, 0.55, -0.28), (w, 0.15, 0.38), col, yaw=yaw, tilt=1.30, n=n)
    m.pillow((-0.70, 0.45, 0.08), (0.36, 0.16, 0.42), BLUE_D, yaw=1.3, tilt=0.5, n=n)
    books(m, 0.72, 0.36, -0.20, 5, 0.3)
    books(m, 0.60, 0.36, 0.22, 2, -0.5)
    for s in (-1, 1):  # an open book, left lying
        m.obox((0.05 + s * 0.085, 0.385, 0.12), (0.17, 0.018, 0.23), CREAM, 0.25, 0.004)
        m.obox((0.05 + s * 0.09, 0.372, 0.12), (0.18, 0.008, 0.245), BLUE_D, 0.25, 0)
    mug(m, 0.36, 0.365, 0.24, ORANGE, 9 if fine else 6)
    m.box(-0.90, 0.90, 0.86, 0.885, -0.45, -0.28, BEAM, bev)
    x = -0.55
    while x < 0.80:
        w, h = rng.uniform(0.03, 0.065), rng.uniform(0.07, 0.11)
        m.box(x, x + w, 0.885, 0.885 + h, -0.43, -0.31, rng.choice((BLUE, RUST, GREEN, CREAM, ORANGE)), bev * 0.4)
        x += w + rng.choice((0.004, 0.004, 0.09))


def plants(m, fine, bev):
    for i, z in enumerate((-0.28, -0.04, 0.20, 0.38)):
        m.box(-0.95, 0.95, 0.28, 0.31, z - 0.10 if i < 3 else z - 0.05, z + 0.11 if i < 3 else z + 0.05, shade(BEAM, 0.2), bev)
    m.box(-0.95, 0.95, 0.24, 0.28, -0.40, 0.40, FRAME, 0)
    for x, z, r, leaves, reach, h in ((-0.56, -0.14, 0.12, 15, 0.27, 0.34), (-0.12, 0.14, 0.08, 11, 0.20, 0.20),
                                      (0.30, -0.15, 0.13, 17, 0.26, 0.38), (0.70, 0.12, 0.09, 12, 0.21, 0.22)):
        plant(m, x, 0.31, z, r, leaves, reach, h, fine)
    n = 9 if fine else 6
    m.lathe((-0.72, 0.31, 0.22), [(0.075, 0.0), (0.085, 0.13), (0.05, 0.15)], STEEL, n)
    m.beam((-0.66, 0.36, 0.22), (-0.48, 0.49, 0.22), 0.022, 0.022, STEEL, 0.004)
    m.tube([(-0.79, 0.43, 0.22), (-0.80, 0.52, 0.22), (-0.70, 0.52, 0.22), (-0.68, 0.45, 0.22)], 0.008, METAL)
    for x, r in ((0.02, 0.05), (0.50, 0.06)):
        m.lathe((x, 0.31, 0.30), [(r * 0.7, 0.0), (r, r * 1.6)], shade(CLAY, 0.2), n, cap_top=(0.02, 0.012, 0.008))


def store(m, fine, bev):
    n = 10 if fine else 6
    m.box(-0.95, 0.95, 0.24, 0.29, -0.42, 0.42, shade(WOOD, 0.1), bev)
    for x, col, r in ((-0.62, (0.25, 0.13, 0.04), 0.24), (-0.10, (0.17, 0.085, 0.03), 0.21)):
        m.lathe((x, 0.29, 0.08), [(r * 0.78, 0.0), (r, 0.20), (r * 0.94, 0.30), (r * 1.05, 0.34)], col, n, cap_top=BARK, wob=0.035)
        for y in (0.09, 0.20):
            m.lathe((x, 0.29 + y, 0.08), [(r * (0.91 + y * 0.45), 0.0), (r * (0.93 + y * 0.45), 0.025)], shade(col, 0.3), n)
        m.pillow((x, 0.66, 0.08), (r * 1.6, 0.14, r * 1.4), CREAM if x < -0.3 else ORANGE, yaw=0.5, n=4 if fine else 2)
    for i, col in enumerate((BLUE, CREAM, RUST, BLUE_D)):  # folded blankets
        m.obox((0.28 + rng.uniform(-0.02, 0.02), 0.335 + i * 0.09, -0.12), (0.36, 0.085, 0.46), col, rng.uniform(-0.06, 0.06), 0.035)
    for row, count in enumerate((4, 3, 3, 2)):  # firewood
        for i in range(count):
            r = rng.uniform(0.048, 0.06)
            x = 0.56 + i * 0.108 + row * 0.04
            m.lathe_z = None
            sides = 12 if m.fine else 6 if fine else 4
            y = 0.29 + 0.055 + row * 0.098
            ring = [(x + r * math.cos(6.283 * k / sides + i), y + r * math.sin(6.283 * k / sides + i)) for k in range(sides)]
            z0, z1 = -0.36 + rng.uniform(-0.02, 0.02), 0.30 + rng.uniform(-0.03, 0.04)
            col = shade(BARK, 0.3)
            for k in range(sides):
                p, q = ring[k], ring[(k + 1) % sides]
                m.face([(p[0], p[1], z0), (p[0], p[1], z1), (q[0], q[1], z1), (q[0], q[1], z0)], col, "Solid", (x, y, 0))
            end = shade((0.52, 0.31, 0.13), 0.18)
            m.face([(p[0], p[1], z1) for p in ring], end, "Solid", (x, y, 0))
            m.face([(p[0], p[1], z0) for p in ring], end, "Solid", (x, y, 0))


PLACES = {"CabinBed": bed, "CabinNookReading": reading, "CabinNookPlants": plants, "CabinNookStore": store}


def build_place(name, lod=0):
    fine = lod == 0
    bev = 0.01 if fine else 0.0
    rng.seed(sum(map(ord, name)))
    m = Model(name)
    frame(m, fine, bev)
    PLACES[name](m, fine, bev)
    return m


def build_stool(lod=0):
    fine = lod == 0
    bev = 0.012 if fine else 0.0
    rng.seed(5)
    m = Model("CabinStool")
    n = 11 if fine else 7
    m.lathe((0, 0.41, 0), [(0.155, 0.0), (0.18, 0.012), (0.175, 0.04), (0.16, 0.05)], WOOD, n, wob=0.02)
    for k in range(3):
        a = 2.094 * k + 0.3
        m.beam((0.15 * math.cos(a), 0.0, 0.15 * math.sin(a)), (0.085 * math.cos(a), 0.42, 0.085 * math.sin(a)), 0.04, 0.04, FRAME, bev)
        b = a + 2.094
        m.beam((0.125 * math.cos(a), 0.15, 0.125 * math.sin(a)), (0.125 * math.cos(b), 0.15, 0.125 * math.sin(b)), 0.02, 0.02, BEAM, 0)
    return m
