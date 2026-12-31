"""The ruins. Each build_<x>(lod) returns a Model; PLANS holds the walking plans."""
import math

from geo import Model, rng, ru, add, sub, mul, norm, cross, lerp, shade
from kit import *


def fl(name, x0, x1, z0, z1, y):
    return {"name": name, "x0": round(x0, 3), "x1": round(x1, 3), "z0": round(z0, 3), "z1": round(z1, 3), "y": round(y, 3)}


def bx(name, x0, x1, y0, y1, z0, z1):
    return {"name": name, "x0": round(x0, 3), "x1": round(x1, 3), "y0": round(y0, 3), "y1": round(y1, 3), "z0": round(z0, 3), "z1": round(z1, 3)}


def spot(kind, x, y, z, yaw=0):
    return {"kind": kind, "x": round(x, 3), "y": round(y, 3), "z": round(z, 3), "yaw": yaw}


# ---------------------------------------------------------------- chapel

def chapel_walls():
    """x -4..4, z -6..6. The tall window stands at -z, the door at +z."""
    back = Wall((-4.3, -6.0), (4.3, -6.0), 0.65,
                [(0, 4.2), (0.9, 6.4), (2.2, 8.0), (4.3, 11.2), (5.4, 10.0), (6.0, 7.9), (6.6, 8.3), (7.7, 4.6), (8.6, 3.6)],
                [(4.3, 1.45, 1.4, 6.0, 8.8)])
    front = Wall((-4.3, 6.0), (4.3, 6.0), 0.6,
                 [(0, 4.6), (1.4, 5.2), (2.6, 4.2), (4.3, 4.6), (5.6, 3.9), (6.2, 2.2), (8.6, 1.1)],
                 [(4.3, 0.95, 0.0, 2.3, 3.5)])
    left = Wall((-4.0, -5.7), (-4.0, 5.7), 0.55,
                [(0, 4.8), (2.0, 4.9), (4.4, 4.0), (5.2, 4.6), (7.4, 4.7), (8.2, 2.6), (9.4, 3.4), (11.4, 4.4)],
                [(2.6, 0.55, 1.2, 2.8, 3.8), (6.3, 0.55, 1.2, 2.8, 3.8)])
    right = Wall((4.0, -5.7), (4.0, 5.7), 0.55,
                 [(0, 3.6), (1.6, 3.9), (2.8, 1.6), (4.6, 0.7), (6.0, 0.5), (7.0, 1.5), (8.4, 1.1), (9.6, 2.4), (11.4, 1.0)],
                 [])
    return back, front, left, right


def build_chapel(lod):
    m = Model()
    walls = chapel_walls()
    back, front, left, right = walls
    if lod == 3:
        for w in walls:
            pr = [(0, w.profile[0][1])] + w.profile[1:-1] + [(w.len, w.profile[-1][1])]
            holes = [h for h in w.holes if h[1] > 0.6]
            cuts = [(holes[0][0] - holes[0][1], holes[0][0] + holes[0][1])] if holes else []
            us = sorted(set([u for u, _ in pr] + [c for cut in cuts for c in cut]))
            for a, b in zip(us, us[1:]):
                mid = (a + b) / 2
                lows = [(0.0, None)]
                if cuts and cuts[0][0] < mid < cuts[0][1]:
                    h = holes[0]
                    lows = [(h[4] - 0.4, None)] + ([(0.0, h[2])] if h[2] > 0.3 else [])
                for lo, hi in lows:
                    ta, tb = (w.top(a), w.top(b)) if hi is None else (hi, hi)
                    if max(ta, tb) <= lo:
                        continue
                    pts = [w.at(a, lo), w.at(b, lo), w.at(b, max(lo, tb)), w.at(a, max(lo, ta))]
                    for side in (1, -1):
                        m.face(pts, STONE, inside=add(w.at(mid, 3, 0), (-w.n[0] * side, 0, -w.n[1] * side)))
        tree(m, (-1.9, 0, -0.9), 10.5, 3, lean=(-1.0, 0.4), crown=0.95)
        return m
    for w in walls:
        w.build(m, lod, 0.2)
        for h in w.holes:
            w.arch_ring(m, h, lod)
    # window tracery: one mullion that still holds, with its two little arches
    if lod < 2:
        for a, b in (((0, 1.4), (0, 5.8)), ((0, 5.8), (-0.83, 7.0)), ((0, 5.8), (0.83, 7.0)), ((-0.83, 7.0), (0, 8.2)), ((0.83, 7.0), (0.52, 7.5))):
            m.beam((a[0], a[1], -6.0), (b[0], b[1], -6.0), 0.17, 0.2, shade(STONE_W))
    # stepped buttresses
    for x, z, dx, dz in ((-4.3, -6, -1, 0), (4.3, -6, 1, 0), (-4, -2.2, -1, 0), (-4, 2.2, -1, 0), (-4.3, 6, -1, 0), (-2.3, -6.2, 0, -1), (2.3, -6.2, 0, -1)):
        y = 0.0
        for depth, hh in ((0.95, 1.5), (0.68, 1.1), (0.42, 0.8)):
            cx, cz = x + dx * (depth / 2 + 0.15), z + dz * (depth / 2 + 0.15)
            sx, sz = (depth, 0.6) if dx else (0.6, depth)
            m.box(cx - sx / 2, cx + sx / 2, y, y + hh, cz - sz / 2, cz + sz / 2, stone_col(), 0.05)
            y += hh
    # floor: broken flags, an altar, two pews and fallen beams
    step = 1.15 if lod == 0 else 2.3
    if lod < 2:
        z = -5.6
        while z < 5.4:
            x = -3.6
            while x < 3.4:
                if rng.random() < 0.55 and not (-2.9 < x + step / 2 < -0.9 and -1.9 < z + step / 2 < 0.1):
                    m.box(x + 0.05, x + step * ru(0.75, 0.97), -0.05, ru(0.03, 0.07), z + 0.05, z + step * ru(0.75, 0.97), shade(STONE_D, 0.25), 0.07, skip=((1, 0),))
                x += step
            z += step
    m.box(-1.2, 1.2, 0, 0.3, -5.5, -4.4, stone_col(), 0.04)
    m.box(-0.75, 0.75, 0.3, 1.0, -5.35, -4.7, stone_col(), 0.04)
    m.box(-0.98, 0.95, 1.0, 1.18, -5.45, -4.6, shade(STONE_W), 0.04)
    m.box(-2.9, -1.0, 0.36, 0.46, 0.6, 1.0, shade(GREY_WOOD), 0.02)
    for x in (-2.75, -1.15):
        m.box(x - 0.08, x + 0.08, 0, 0.36, 0.65, 0.95, shade(TIMBER))
    m.beam((0.7, 0.2, 2.6), (3.3, 0.45, 2.0), 0.14, 0.4, shade(GREY_WOOD))
    m.beam((3.6, 2.3, 0.4), (0.6, 0.15, 3.9), 0.24, 0.24, shade(TIMBER))
    for c, s, n in (((3.6, 0, -0.5), 1.0, 14), ((4.9, 0, 0.5), 0.9, 11), ((2.8, 0, 6.6), 0.8, 8), ((-3.2, 0, -5.0), 0.6, 6)):
        rubble(m, c, s, n, lod, 0.3)
    tree(m, (-1.9, 0, -0.9), 10.5, lod, lean=(-1.0, 0.4), crown=0.95)
    for wall, u, h, side in ((back, 1.3, 6.8, 1), (back, 2.6, 4.0, -1), (back, 7.4, 4.4, 1), (back, 6.4, 6.5, -1), (left, 4.4, 4.0, -1),
                             (left, 9.8, 4.2, -1), (left, 8.4, 2.6, 1), (front, 1.4, 4.6, 1), (front, 6.8, 2.0, -1), (right, 1.0, 3.4, 1)):
        wall.ivy(m, u, h, side, lod, 0.7)
    overgrow(m, [(-3.3, 0, -5.3, 0.9), (3.2, 0, -5.2, 0.8), (-3.4, 0, 5.3, 0.7), (-3.4, 0, -1.0, 0.6), (3.3, 0, 4.9, 0.9), (-4.8, 0, 3.0, 0.8),
                 (4.8, 0, -4.0, 0.9), (-1.2, 0, -1.5, 0.7), (-2.0, 0, 6.8, 0.7)], lod)
    return m


def plan_chapel():
    walls = chapel_walls()
    boxes = [b for w, n in zip(walls, ("back", "front", "left", "right")) for b in w.boxes(n)]
    return {"floors": [fl("flags", -3.7, 3.7, -5.7, 5.7, 0.05)],
            "walls": boxes,
            "furniture": [bx("altar", -1.2, 1.2, 0, 1.18, -5.5, -4.4), bx("pew", -2.9, -1.0, 0, 0.46, 0.6, 1.0), bx("tree", -2.35, -1.5, 0, 4.0, -1.3, -0.5)],
            "lamps": [], "sit": [{"name": "pew", "x": -1.95, "y": 0.46, "z": 0.8, "yaw": 180}],
            "spots": [spot("sit", -1.95, 0.05, 1.45, 180), spot("find", 0.0, 0.05, -4.0, 180), spot("find", 2.4, 0.05, -4.6, 135), spot("light", -1.9, 0.05, -5.0, 180)]}


# ---------------------------------------------------------------- house

STAIR_N, CELLAR_Y = 9, -2.25


def house_walls():
    """x -3.5..3.5, z -2.6..2.6, door at +z, chimney on the -x gable."""
    back = Wall((-3.5, -2.6), (3.5, -2.6), 0.45, [(0, 3.1), (1.6, 2.8), (2.4, 1.5), (3.6, 1.0), (4.4, 2.1), (5.4, 2.7), (7, 2.5)], [(1.4, 0.45, 1.0, 2.0, 2.0)])
    front = Wall((-3.5, 2.6), (3.5, 2.6), 0.45, [(0, 3.0), (2.4, 2.9), (4.3, 2.8), (5.2, 1.7), (6.0, 1.9), (7, 0.9)],
                 [(1.5, 0.5, 0.95, 1.95, 1.95), (3.6, 0.55, 0.0, 2.15, 2.15)])
    left = Wall((-3.5, -2.35), (-3.5, 2.35), 0.5, [(0, 3.2), (1.2, 4.1), (2.35, 5.0), (3.4, 4.0), (4.7, 3.0)], [])
    right = Wall((3.5, -2.35), (3.5, 2.35), 0.45, [(0, 2.5), (1.4, 3.2), (2.0, 2.0), (3.0, 1.2), (4.7, 0.8)], [(1.1, 0.4, 1.0, 1.9, 1.9)])
    return back, front, left, right


def build_house(lod):
    m = Model()
    walls = house_walls()
    back, front, left, right = walls
    for w in walls:
        w.build(m, lod)
        if lod < 2:
            for h in w.holes:
                uc, hw, sill, spring, _ = h
                if w.top(uc) > spring + 0.2:
                    m.beam(w.at(uc - hw - 0.3, spring + 0.11), w.at(uc + hw + 0.3, spring + 0.11), w.t + 0.14, 0.22, shade(TIMBER))
                if sill > 0:
                    m.beam(w.at(uc - hw - 0.1, sill - 0.06), w.at(uc + hw + 0.1, sill - 0.06), w.t + 0.16, 0.12, shade(TIMBER))
    # half a chimney: broad at the hearth, narrowing, snapped on the slant
    y = 0.0
    step = (0.36, 0.7, 1.4)[lod]
    while y < 7.0:
        hw = 0.95 if y < 1.6 else max(0.48, 0.95 - (y - 1.6) * 0.3)
        zs = (-hw, ru(-.2, .2), hw)
        for a, b in zip(zs, zs[1:]):
            top = 6.9 if a < -0.1 else 5.9
            if y < top:
                m.box(-4.25, -3.72 + ru(-.03, .03), y, y + step + ru(-.02, .08), a, b, stone_col(), 0.035)
        y += step
    m.box(-4.18, -3.82, y - 0.1, y + 0.28, -0.42, -0.14, shade(RUST, 0.25), 0.03)
    if lod < 2:
        m.box(-3.26, -2.75, 0, 0.12, -0.9, 0.9, shade(STONE_D))
        for z in (-0.75, 0.55):
            m.box(-3.26, -2.9, 0.12, 1.1, z, z + 0.22, stone_col(), 0.02)
        m.box(-3.3, -2.75, 1.1, 1.32, -0.9, 0.9, shade(TIMBER), 0.02)
        m.box(-3.22, -2.95, 0.12, 0.2, -0.4, 0.4, BLACK, 0.03)
    # what is left of the roof: a ridge pole resting on the chimney, a few rafters, some shingles
    m.beam((-3.7, 4.55, 0.05), (0.9, 3.55, -0.15), 0.2, 0.22, shade(TIMBER))
    for x, side, full in ((-3.0, -1, 1), (-3.0, 1, 1), (-1.9, -1, 1), (-1.9, 1, 0.55), (-0.7, -1, 0.7), (0.4, -1, 1)):
        yr = 4.55 - (x + 3.7) * 0.217
        a = (x, yr, 0.0)
        b = (x + ru(-.1, .1), yr + (2.65 - yr) * full, side * 2.85 * full)
        m.beam(a, b, 0.11, 0.15, shade(TIMBER))
    if lod < 2:
        for row in range(5):
            t = 0.45 + row * 0.13
            for i in range(9):
                x = -3.2 + i * 0.28
                if rng.random() < 0.3 + 0.08 * (i + (4 - row) * 0.5):
                    continue
                yr = 4.55 - (x + 3.7) * 0.217
                c = (x, yr + (2.65 - yr) * t + 0.11, -2.85 * t)
                m.beam(add(c, (0, 0.11, 0.19)), add(c, (ru(-.04, .04), -0.11, -0.2)), 0.27, 0.035, shade((0.030, 0.038, 0.055), 0.35))
    m.beam((0.4, 3.5, -0.1), (2.7, 0.12, 0.9), 0.18, 0.18, shade(TIMBER))
    # the door, hanging by one hinge
    for i in range(4):
        x = -0.45 + i * 0.22
        m.beam((x + 0.1, 0.05, 3.0 + i * 0.05), (x + 0.38, 1.85 - i * 0.04, 2.9), 0.05, 0.23, shade(GREY_WOOD, 0.25))
    for y in (0.45, 1.4):
        m.beam((-0.42, y, 3.07), (0.62, y + 0.18, 3.02), 0.05, 0.14, shade(TIMBER))
    # floor boards round the stair hole, and the cellar below
    planks(m, -3.25, 3.25, 0.05, -1.1, 2.38, "x", lod=min(lod, 1))
    planks(m, -3.25, -0.4, 0.05, -2.38, -1.1, "x", lod=min(lod, 1))
    planks(m, 1.85, 3.25, 0.05, -2.38, -1.1, "x", lod=min(lod, 1))
    if lod < 2:
        rise = -CELLAR_Y / STAIR_N
        for i in range(STAIR_N):
            x1 = 1.85 - i * 0.25
            y1 = -(i + 1) * rise
            m.box(x1 - 0.27, x1, y1 - rise - 0.02, y1, -2.35, -1.12, stone_col(), 0.012)
        m.box(1.85, 1.95, -0.32, -0.01, -2.35, -1.08, EARTH)
        m.box(-0.25, 1.95, -0.22, -0.12, -1.0, 0.5, EARTH)
        for w in (Wall((-3.3, -2.5), (2.0, -2.5), 0.3, -0.02, y0=CELLAR_Y), Wall((-3.3, 0.45), (-0.3, 0.45), 0.3, -0.06, y0=CELLAR_Y),
                  Wall((-3.45, -2.4), (-3.45, 0.35), 0.3, -0.02, y0=CELLAR_Y), Wall((-0.25, -1.0), (-0.25, 0.4), 0.2, -0.06, y0=CELLAR_Y),
                  Wall((-0.3, -1.0), (1.9, -1.0), 0.16, -0.06, y0=CELLAR_Y)):
            w.build(m, 1 if lod else 0, moss=0)
        planks(m, -3.3, -0.3, CELLAR_Y, -2.4, 0.35, "x", EARTH, 0.6, lod=1)
        m.box(-0.3, 1.9, CELLAR_Y - 0.1, CELLAR_Y - 0.02, -2.35, -1.1, EARTH)
        # shelves with jars, a barrel, a chest
        for y in (-1.55, -0.9):
            m.box(-3.3, -2.95, y, y + 0.06, -2.0, -0.2, shade(WOOD))
            for i in range(5):
                z = -1.85 + i * 0.36 + ru(-.05, .05)
                h = ru(0.16, 0.28)
                m.limb([(-3.1, y + 0.06, z), (-3.1, y + 0.06 + h * 0.8, z), (-3.1, y + 0.06 + h, z)], [0.09, 0.1, 0.05], shade((0.09, 0.14, 0.12), 0.4), 5)
        m.limb([(-2.85, CELLAR_Y, 0.0), (-2.85, CELLAR_Y + 0.35, 0.0), (-2.85, CELLAR_Y + 0.7, 0.0)], [0.25, 0.33, 0.25], shade(WOOD), 7)
        m.box(-2.2, -1.4, CELLAR_Y, CELLAR_Y + 0.4, -2.35, -1.95, shade(WOOD), 0.02)
        m.box(-2.24, -1.36, CELLAR_Y + 0.4, CELLAR_Y + 0.52, -2.37, -1.93, shade(TIMBER), 0.02)
        m.box(-1.86, -1.74, CELLAR_Y + 0.27, CELLAR_Y + 0.45, -1.95, -1.91, RUST)
    for c, s, n in (((0.3, 0, -3.3), 1.2, 16), ((4.2, 0, 1.3), 0.8, 12), ((2.4, 0.05, 1.5), 0.6, 8)):
        rubble(m, c, s, n, lod, 0.25)
    for wall, u, h, side in ((left, 0.8, 3.8, -1), (left, 3.8, 2.6, -1), (front, 0.5, 2.9, 1), (front, 5.3, 1.7, 1), (back, 6.3, 2.6, -1), (back, 0.6, 2.9, 1), (right, 1.8, 2.2, 1)):
        wall.ivy(m, u, h, side, lod)
    overgrow(m, [(-2.8, 0.05, 1.9, 0.6), (2.7, 0.05, 1.8, 0.7), (-4.2, 0, 2.6, 0.9), (3.9, 0, -2.6, 0.9), (-1.6, 0, -3.3, 0.8), (1.6, 0, 3.4, 0.6), (4.0, 0, 2.7, 0.7)], lod)
    return m


def plan_house():
    walls = house_walls()
    boxes = [b for w, n in zip(walls, ("back", "front", "left", "right")) for b in w.boxes(n)]
    boxes += [bx("cellar_front", -3.3, -0.3, CELLAR_Y, -0.06, 0.3, 0.6), bx("cellar_left", -3.6, -3.3, CELLAR_Y, -0.02, -2.4, 0.35),
              bx("cellar_back", -3.3, 2.0, CELLAR_Y, -0.02, -2.65, -2.35), bx("cellar_side", -0.35, -0.15, CELLAR_Y, -0.06, -1.0, 0.4),
              bx("stair_side", -0.3, 1.9, CELLAR_Y, -0.06, -1.08, -0.92), bx("stair_guard", -0.35, 1.9, 0.05, 1.0, -1.12, -1.08)]
    rise = -CELLAR_Y / STAIR_N
    floors = [fl("boards", -3.25, 3.25, -1.1, 2.38, 0.05), fl("boards_left", -3.25, -0.4, -2.38, -1.1, 0.05), fl("boards_right", 1.85, 3.25, -2.38, -1.1, 0.05),
              fl("doorway", -0.45, 0.65, 2.3, 2.9, 0.05)]
    floors += [fl("cellar_stair_%d" % (i + 1), 1.6 - i * 0.25, 1.85 - i * 0.25, -2.35, -1.08, -(i + 1) * rise) for i in range(STAIR_N)]
    floors.append(fl("cellar", -3.3, -0.4, -2.35, 0.3, CELLAR_Y))
    return {"floors": floors, "walls": boxes,
            "hole": {"x0": -3.45, "x1": 1.85, "z0": -2.45, "z1": 0.45},
            "furniture": [bx("hearth", -3.3, -2.75, 0, 1.32, -0.9, 0.9), bx("barrel", -3.18, -2.52, CELLAR_Y, CELLAR_Y + 0.7, -0.33, 0.33),
                          bx("chest", -2.24, -1.36, CELLAR_Y, CELLAR_Y + 0.52, -2.37, -1.93)],
            "lamps": [], "sit": [],
            "spots": [spot("find", -1.8, CELLAR_Y, -1.3, 180), spot("light", -0.9, CELLAR_Y, -0.3, 270), spot("sit", -2.0, 0.05, 0.3, 270),
                      spot("find", 2.4, 0.05, -1.8, 180)]}


# ---------------------------------------------------------------- wall and arch

def build_wall(lod):
    m = Model()
    w = Wall((-4.6, 0.0), (4.6, 0.0), 0.6, [(0, 0.45), (1.1, 1.3), (1.9, 2.9), (3.0, 3.5), (4.3, 3.2), (5.0, 1.9), (5.9, 2.1), (6.6, 1.2), (8.0, 1.0), (9.2, 0.35)],
             [(3.1, 0.45, 1.2, 2.0, 2.7)])
    w.build(m, lod, 0.75)
    w.arch_ring(m, w.holes[0], lod)
    for x, h in ((2.6, 1.0), (-4.3, 0.55)):
        m.box(x - 0.4, x + 0.4, 0, h, -0.62, 0.6, stone_col(), 0.07)
    rubble(m, (1.6, 0, 1.1), 1.1, 16, lod, 0.3)
    rubble(m, (4.6, 0, -0.5), 0.8, 8, lod, 0.3)
    for u, h, side in ((1.9, 2.8, 1), (4.3, 3.1, -1), (6.2, 1.9, 1), (2.2, 2.5, -1)):
        w.ivy(m, u, h, side, lod, 0.6)
    overgrow(m, [(-3.0, 0, 0.75, 0.8), (-0.4, 0, -0.8, 0.7), (2.9, 0, 0.9, 0.6), (3.8, 0, -0.8, 0.9)], lod)
    return m


def build_arch(lod):
    m = Model()
    hole = (2.6, 1.3, 0.0, 2.3, 4.0)
    w = Wall((-2.6, 0.0), (2.6, 0.0), 0.75, [(0, 1.6), (0.5, 3.4), (1.4, 4.3), (2.6, 4.75), (3.5, 4.5), (4.3, 3.0), (5.2, 2.7)], [hole])
    w.build(m, lod, 0.8)
    w.arch_ring(m, hole, lod, 0.46)
    if lod < 2:
        m.box(-0.22, 0.22, 3.85, 4.5, -0.5, 0.5, shade(STONE_W), 0.05)
        for x in (-1.32, 1.32):
            m.box(x - 0.3, x + 0.3, 2.15, 2.36, -0.52, 0.52, shade(STONE_W), 0.03)
    stub = Wall((-4.4, 0.05), (-2.55, 0.0), 0.55, [(0, 0.35), (0.8, 0.9), (1.85, 2.2)])
    stub.build(m, lod, 0.7)
    rubble(m, (2.9, 0, 0.9), 0.8, 12, lod, 0.3)
    for u, h, side in ((0.6, 3.6, 1), (1.6, 4.2, -1), (4.6, 2.7, 1)):
        w.ivy(m, u, h, side, lod, 0.45)
    if lod == 0:  # strands hanging into the opening
        for x, n in ((-0.5, 5), (0.15, 3), (0.65, 6)):
            top = 3.75 - abs(x) * 0.8
            for i in range(n):
                card(m, (x + ru(-.08, .08), top - i * 0.22, ru(-.25, .25)), (ru(-.4, .4), 0, 1), 0.34 - i * 0.02, C_IVY, shade(IVY, 0.4), 0.2 + i * 0.1)
    overgrow(m, [(-2.4, 0, 0.8, 0.8), (2.3, 0, -0.8, 0.7), (-3.6, 0, -0.6, 0.6), (3.0, 0, 0.4, 0.8)], lod)
    return m


# ---------------------------------------------------------------- radio tower

LEVEL, LEVELS = 3.1, 10
TOP = LEVEL * LEVELS  # 31 m: the radio room floor


def leg_half(y):
    return 4.3 - (4.3 - 2.25) * min(1.0, y / TOP)


def build_tower(lod):
    m = Model()
    steel = lambda: shade((0.050, 0.042, 0.045), 0.2)
    rust = lambda: shade(RUST, 0.3)
    corners = ((-1, -1), (1, -1), (1, 1), (-1, 1))

    def leg(c, y):
        return (c[0] * leg_half(y), y, c[1] * leg_half(y))

    thick = (1.0, 1.25, 1.8, 2.4)[lod]
    for c in corners:
        m.beam(leg(c, 0), leg(c, TOP), 0.24 * thick, 0.24 * thick, steel(), w1=0.16 * thick, h1=0.16 * thick)
        if lod < 3:
            x, z = c[0] * 4.3, c[1] * 4.3
            m.box(x - 0.45, x + 0.45, -0.1, 0.4, z - 0.45, z + 0.45, stone_col(), 0.05)
    # braces: rings and crosses in bays that shorten as they climb
    bays = [0.0, 5.0, 9.6, 14.0, 18.0, 21.8, 25.2, 28.3, TOP]
    if lod == 3:
        bays = [0.0, 9.6, 18.0, 25.2, TOP]
    for k, (a, b) in enumerate(zip(bays, bays[1:])):
        for i in range(4):
            c, d = corners[i], corners[(i + 1) % 4]
            col = rust() if (k + i) % 4 == 0 else steel()
            w = 0.09 * thick
            if lod < 3:
                m.beam(leg(c, b), leg(d, b), w, w, col)
            if not (k == 0 and i == 0):  # the way in stays free
                m.beam(leg(c, a), leg(d, b), w, w, col)
                if lod < 2 and not (k == 3 and i == 2):
                    m.beam(leg(d, a), leg(c, b), w, w, col)
    if lod == 0:  # one brace has come loose and swings
        m.beam(leg((1, 1), 18.0), (0.9, 14.6, leg_half(15) + 0.5), 0.09, 0.09, rust())
    # stairs in flights: two lanes, up and back
    if lod < 3:
        for i in range(LEVELS):
            lane = i % 2
            x0, x1 = (-1.0, -0.05) if lane == 0 else (0.05, 1.0)
            x = (x0 + x1) / 2
            sgn = 1 if lane == 0 else -1
            za, zb = -1.2 * sgn, 1.2 * sgn
            y0, y1 = i * LEVEL, (i + 1) * LEVEL
            if lod == 0:
                for s in range(10):
                    z = za + sgn * (s * 0.24 + 0.12)
                    y = y0 + (s + 1) * LEVEL / 10
                    m.box(x0 + 0.03, x1 - 0.03, y - 0.05, y, z - 0.14, z + 0.14, shade(GREY_WOOD, 0.25))
            else:
                m.beam((x, y0, za), (x, y1, zb), 0.9, 0.08, shade(GREY_WOOD))
            for side in (x0 + 0.02, x1 - 0.02):
                m.beam((side, y0 - 0.02, za), (side, y1 - 0.02, zb), 0.06, 0.18, steel())
            outer = x0 + 0.02 if lane == 0 else x1 - 0.02
            if lod < 2:
                m.beam((outer, y0 + 1.0, za), (outer, y1 + 1.0, zb), 0.05, 0.06, rust())
                if lod == 0:
                    for s in (0.0, 0.5, 1.0):
                        p = lerp((outer, y0, za), (outer, y1, zb), s)
                        m.beam(p, add(p, (0, 1.0, 0)), 0.045, 0.045, steel())
            if i < LEVELS - 1:  # landing at the far end, carried out to the legs
                ze = 1.2 * sgn
                z_a, z_b = sorted((ze, ze + 0.85 * sgn))
                planks(m, -1.05, 1.05, y1, z_a, z_b, "x", GREY_WOOD, 0.28, lod=1 if lod else 0)
                h = leg_half(y1)
                if lod < 2:
                    for side in (-1, 1):
                        m.beam((side * 1.02, y1 - 0.1, ze), (side * h, y1 - 0.1, sgn * h), 0.09, 0.09, steel())
                        m.beam((side * 1.02, y1, z_b if sgn > 0 else z_a), (side * 1.02, y1 + 1.0, z_b if sgn > 0 else z_a), 0.05, 0.05, steel())
                    zz = z_b if sgn > 0 else z_a
                    m.beam((-1.02, y1 + 1.0, zz), (1.02, y1 + 1.0, zz), 0.05, 0.06, rust())
    # the radio room
    R = 2.55
    if lod == 3:
        for side in ((-1, -1, 1, -1), (1, -1, 1, 1), (1, 1, -1, 1), (-1, 1, -1, -1)):
            ax, az, bx_, bz = [v * R for v in side]
            for y0, y1, col, mat in ((TOP - 0.3, TOP + 1.0, TIMBER, "Solid"), (TOP + 1.0, TOP + 2.3, GLOW, "Glow")):
                m.face([(ax, y0, az), (bx_, y0, bz), (bx_, y1, bz), (ax, y1, az)], col, mat, (0, TOP + 1, 0))
        m.loft([[(x * 3.0, TOP + 2.3, z * 3.0) for x, z in corners], [(x * 0.3, TOP + 3.8, z * 0.3) for x, z in corners]], (0.035, 0.022, 0.025))
        m.beam((0, TOP + 3.6, 0), (0, TOP + 7.0, 0), 0.25, 0.25, IRON)
        m.box(-0.35, 0.35, TOP + 6.9, TOP + 7.6, -0.35, 0.35, RED, mat="Glow")
        return m
    # floor with the stair opening
    planks(m, -R, 0.03, TOP, -R, R, "z", GREY_WOOD, 0.34, lod=min(lod, 1), thick=0.09)
    planks(m, 1.02, R, TOP, -R, R, "z", GREY_WOOD, 0.34, lod=min(lod, 1), thick=0.09)
    m.box(0.02, 1.03, TOP - 0.09, TOP, -R, -1.2, shade(GREY_WOOD))
    m.box(0.02, 1.03, TOP - 0.09, TOP, 1.2, R, shade(GREY_WOOD))
    for x, z in corners:
        m.beam((x * R, TOP - 0.25, z * R), (x * R, TOP + 2.4, z * R), 0.2, 0.2, shade(TIMBER))
    for i in range(4):
        c, d = corners[i], corners[(i + 1) % 4]
        a, b = (c[0] * R, 0, c[1] * R), (d[0] * R, 0, d[1] * R)
        for y, h in ((-0.18, 0.24), (1.0, 0.12), (2.35, 0.2)):
            m.beam(add(a, (0, TOP + y, 0)), add(b, (0, TOP + y, 0)), 0.16, h, shade(TIMBER))
        inside = (0, TOP + 0.5, 0)
        n = 7 if lod == 0 else 2
        for k in range(n):  # board cladding under the window band
            p, q = lerp(a, b, k / n), lerp(a, b, (k + 0.94) / n)
            col = shade(WOOD, 0.3)
            for out in (1.0, 0.975):
                pts = [(p[0] * out, TOP, p[2] * out), (q[0] * out, TOP, q[2] * out), (q[0] * out, TOP + 0.95, q[2] * out), (p[0] * out, TOP + 0.95, p[2] * out)]
                m.face(pts, col, inside=inside if out == 1.0 else mul(add(a, b), 0.6))
        for k in (1, 2):
            p = lerp(a, b, k / 3)
            m.beam(add(p, (0, TOP + 1.0, 0)), add(p, (0, TOP + 2.35, 0)), 0.09, 0.09, shade(TIMBER))
        if lod == 0 and i != 1:
            m.face([add(a, (0, TOP + 1.07, 0)), add(b, (0, TOP + 1.07, 0)), add(b, (0, TOP + 2.25, 0)), add(a, (0, TOP + 2.25, 0))],
                   (0.16, 0.24, 0.32), "Glass", inside)
    # a wide low roof, ridge skirt, mast, dish and the beacon
    m.loft([[(x * 3.15, TOP + 2.42, z * 3.15) for x, z in corners], [(x * 1.5, TOP + 3.15, z * 1.5) for x, z in corners],
            [(x * 0.28, TOP + 3.75, z * 0.28) for x, z in corners]], (0.035, 0.022, 0.025))
    for x, z in corners:
        m.beam((x * 3.2, TOP + 2.4, z * 3.2), (x * 0.25, TOP + 3.8, z * 0.25), 0.11, 0.11, rust())
    m.beam((0, TOP + 3.6, 0), (0, TOP + 7.0, 0), 0.18, 0.18, IRON, w1=0.07, h1=0.07)
    for y, w in ((4.6, 1.1), (5.4, 0.8), (6.1, 0.5)):
        m.beam((-w, TOP + y, 0), (w, TOP + y, 0), 0.05, 0.05, IRON)
        for x in (-w, w):
            m.beam((x, TOP + y - 0.2, 0), (x, TOP + y + 0.2, 0), 0.04, 0.04, IRON)
    m.box(-0.17, 0.17, TOP + 7.0, TOP + 7.35, -0.17, 0.17, RED, 0.04, mat="Glow")
    for x, z in ((1.6, 0.0), (-1.2, 1.2)):
        m.beam((x * 0.4, TOP + 3.5, z * 0.4), (x, TOP + 4.1, z), 0.05, 0.05, IRON)
        rim = [(x + 0.12 + math.cos(a) * 0.1, TOP + 4.1 + math.sin(a) * 0.55, z + math.cos(a) * 0.55) for a in [i * 6.283 / 8 for i in range(8)]]
        for i in range(8):
            for side in (-1, 1):
                m.face([(x - 0.06, TOP + 4.1, z), rim[i], rim[(i + 1) % 8]], shade(CANVAS), inside=(x + side, TOP + 4.1, z))
    for x, z in ((2.85, 2.85), (-2.85, 2.85)):
        m.beam((x, TOP + 2.4, z), (x, TOP + 2.05, z), 0.03, 0.03, IRON)
        m.box(x - 0.16, x + 0.16, TOP + 1.65, TOP + 2.05, z - 0.16, z + 0.16, GLOW, 0.03, mat="Glow")
    # inside: desk, radio, chair, hanging lamp
    if lod < 2:
        m.box(-2.4, -1.65, TOP + 0.72, TOP + 0.8, -1.4, 0.4, shade(WOOD), 0.01)
        for z in (-1.3, 0.3):
            m.box(-2.3, -1.75, TOP, TOP + 0.72, z - 0.05, z + 0.05, shade(TIMBER))
        m.box(-2.38, -1.98, TOP + 0.8, TOP + 1.18, -1.05, -0.3, shade((0.045, 0.085, 0.075)), 0.015)
        for z in (-0.93, -0.72):
            m.box(-1.98, -1.955, TOP + 0.95, TOP + 1.09, z, z + 0.13, GLOW, mat="Glow")
        m.beam((-2.2, TOP + 1.18, -0.4), (-2.3, TOP + 1.9, -0.25), 0.015, 0.015, IRON)
        m.box(-1.45, -1.0, TOP + 0.42, TOP + 0.48, -0.75, -0.3, shade(WOOD), 0.02)
        m.box(-1.05, -0.99, TOP + 0.48, TOP + 1.0, -0.75, -0.3, shade(WOOD), 0.02)
        for x, z in ((-1.42, -0.72), (-1.04, -0.72), (-1.42, -0.33), (-1.04, -0.33)):
            m.beam((x, TOP, z), (x, TOP + 0.42, z), 0.04, 0.04, shade(TIMBER))
        for y0, y1, r0, r1, col, mat in ((2.3, 2.05, 0.02, 0.02, IRON, "Solid"), (2.05, 1.85, 0.07, 0.2, IRON, "Solid"), (1.85, 1.66, 0.15, 0.1, GLOW, "Glow")):
            m.limb([(-1.3, TOP + y0, -1.3), (-1.3, TOP + y1, -1.3)], [r0, r1], col, 6, mat=mat, caps=(True, True))
    else:
        m.box(-1.6, -1.0, TOP + 1.6, TOP + 2.2, -1.6, -1.0, GLOW, mat="Glow")
    if lod < 2:
        for c, y in (((-1, -1), 7.0), ((1, -1), 4.0), ((-1, 1), 5.5)):
            p = leg(c, 0)
            for i in range(int(y / (0.2 if lod == 0 else 0.6))):
                yy = 0.2 + i * (0.2 if lod == 0 else 0.6)
                q = leg(c, yy)
                card(m, (q[0] + ru(-.22, .22), yy, q[2] + ru(-.22, .22)), (c[0], 0.2, c[1] * ru(0.3, 1.0)),
                     ru(0.3, 0.55) * (1 - yy / 10) + 0.1 + lod * 0.3, C_IVY, shade(IVY, 0.35), 0.15)
        overgrow(m, [(-3.8, 0, -3.5, 0.8), (3.8, 0, 3.6, 0.9), (3.6, 0, -3.8, 0.7), (-3.7, 0, 3.7, 0.6), (1.8, 0, 2.4, 0.5)], lod)
    return m


def plan_tower():
    floors, walls = [], []
    for i in range(LEVELS):
        lane = i % 2
        x0, x1 = (-1.0, -0.05) if lane == 0 else (0.05, 1.0)
        sgn = 1 if lane == 0 else -1
        for s in range(10):
            a, b = sorted((-1.2 * sgn + sgn * s * 0.24, -1.2 * sgn + sgn * (s + 1) * 0.24))
            floors.append(fl("flight_%d_%d" % (i + 1, s + 1), x0, x1, a, b, i * LEVEL + (s + 1) * LEVEL / 10))
        if i < LEVELS - 1:
            y = (i + 1) * LEVEL
            a, b = sorted((1.2 * sgn, 2.05 * sgn))
            floors.append(fl("landing_%d" % (i + 1), -1.05, 1.05, a, b, y))
            za, zb = sorted((2.0 * sgn, 2.07 * sgn))
            walls.append(bx("landing_rail_%d" % (i + 1), -1.05, 1.05, y, y + 1.0, za, zb))
    walls += [bx("rail_left", -1.07, -1.0, 1.6, TOP - 0.5, -2.05, 2.05), bx("rail_right", 1.0, 1.07, 1.6, TOP - 0.5, -2.05, 2.05),
              bx("divider", -0.03, 0.03, 0.0, TOP - 1.6, -1.15, 1.15)]
    for x, z in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        walls.append(bx("foot_%d%d" % (x, z), x * 4.3 - 0.45, x * 4.3 + 0.45, -0.1, 3.0, z * 4.3 - 0.45, z * 4.3 + 0.45))
    R = 2.45
    floors += [fl("room_west", -R, 0.03, -R, R, TOP), fl("room_east", 1.02, R, -R, R, TOP), fl("room_south", 0.02, 1.03, -R, -1.2, TOP),
               fl("room_north", 0.02, 1.03, 1.2, R, TOP)]
    y0, y1 = TOP, TOP + 2.4
    walls += [bx("room_w", -2.62, -2.45, y0, y1, -2.62, 2.62), bx("room_e", 2.45, 2.62, y0, y1, -2.62, 2.62),
              bx("room_s", -2.62, 2.62, y0, y1, -2.62, -2.45), bx("room_n", -2.62, 2.62, y0, y1, 2.45, 2.62),
              bx("hole_rail_e", 1.02, 1.07, y0, y0 + 1.0, -1.2, 1.2), bx("hole_rail_w", -0.03, 0.03, y0, y0 + 1.0, -1.2, 1.2),
              bx("hole_rail_n", 0.03, 1.02, y0, y0 + 1.0, 1.2, 1.25)]
    return {"floors": floors, "walls": walls,
            "furniture": [bx("desk", -2.4, -1.65, TOP, TOP + 0.8, -1.4, 0.4), bx("chair", -1.45, -0.99, TOP, TOP + 1.0, -0.75, -0.3)],
            "lamps": [{"name": "radio_lamp", "x": -1.3, "y": TOP + 1.75, "z": -1.3}, {"name": "beacon", "x": 0, "y": TOP + 7.2, "z": 0}],
            "sit": [{"name": "radio_chair", "x": -1.22, "y": TOP + 0.48, "z": -0.52, "yaw": 270}],
            "spots": [spot("find", -1.6, TOP, 0.9, 270), spot("sit", -0.6, TOP, -0.5, 270), spot("light", -1.3, TOP, -1.9, 270), spot("sit", 1.7, TOP, 1.6, 45)]}


# ---------------------------------------------------------------- old camp

def build_camp(lod):
    m = Model()
    # the collapsed tent: one pole still up, the other broken, canvas sagging between
    nx, nz = (8, 6) if lod == 0 else (4, 3) if lod == 1 else (2, 2)
    grid = []
    for i in range(nx + 1):
        u = i / nx
        row = []
        for k in range(nz + 1):
            v = k / nz * 2 - 1
            ridge = 1.55 * max(0.0, 1 - u * 2.4) + 0.55 * math.exp(-((u - 0.68) / 0.14) ** 2) + 0.17
            y = ridge * (1 - abs(v) ** 1.3) + 0.03
            if 0 < i < nx and 0 < k < nz:
                y += ru(-0.08, 0.1)
            row.append((-2.6 + u * 2.6 + ru(-.05, .05), max(0.02, y), v * (0.85 + 0.45 * u) + ru(-.05, .05) - 0.6))
        grid.append(row)
    for i in range(nx):
        for k in range(nz):
            a, b, c, d = grid[i][k], grid[i + 1][k], grid[i + 1][k + 1], grid[i][k + 1]
            col = shade(CANVAS, 0.3)
            for tri in ((a, b, c), (a, c, d)):
                m.face(list(tri), col, inside=(tri[0][0], -5, tri[0][2]))
                m.face([add(p, (0, -0.012, 0)) for p in tri], mul(col, 0.5), inside=(tri[0][0], 5, tri[0][2]))
    m.limb([(-2.65, 0, -0.6), (-2.62, 0.9, -0.62), (-2.55, 1.85, -0.58)], [0.05, 0.045, 0.035], shade(BARK), 5)
    m.limb([(-0.9, 0, -0.55), (-0.82, 0.75, -0.5), (-0.55, 1.15, -0.38)], [0.05, 0.04, 0.015], shade(BARK), 5)
    m.beam((-1.5, 0.12, -0.4), (0.3, 0.06, -0.1), 0.06, 0.06, shade(WOOD))
    if lod < 2:
        for a, b in (((-2.57, 1.75, -0.58), (-3.5, 0.0, -0.4)), ((-2.57, 1.75, -0.58), (-3.0, 0.0, -1.7))):
            m.beam(a, b, 0.018, 0.018, ROPE)
    m.face([(-2.55, 1.82, -0.58), (-1.75, 1.6, -0.5), (-2.05, 1.45, -0.55), (-1.9, 1.2, -0.55), (-2.57, 1.4, -0.58)], shade(RUST), inside=(-2, 1.5, -3), wind=[0, .8, .6, .9, 0])
    m.face([(-2.55, 1.82, -0.585), (-1.75, 1.6, -0.505), (-2.05, 1.45, -0.555), (-1.9, 1.2, -0.555), (-2.57, 1.4, -0.585)], shade(RUST), inside=(-2, 1.5, 3), wind=[0, .8, .6, .9, 0])
    # the cold fire: stones, ash, charred logs, a tripod with a pot
    fx, fz = 0.7, 0.9
    for i in range(9):
        a = i * 0.7 + ru(-.1, .1)
        if i != 6:
            rock(m, (fx + math.cos(a) * 0.55, 0, fz + math.sin(a) * 0.55), ru(0.13, 0.2), squash=0.55, lod=min(lod, 1))
    m.loft([[(fx + math.cos(i * 0.9) * r * ru(.8, 1.2), h, fz + math.sin(i * 0.9) * r * ru(.8, 1.2)) for i in range(7)] for r, h in ((0.46, 0.0), (0.22, 0.09))], ASH, caps=(False, True))
    for a in (0.4, 1.9, 3.5, 5.0):
        m.limb([(fx + math.cos(a) * 0.5, 0.06, fz + math.sin(a) * 0.5), (fx + math.cos(a + .3) * 0.04, 0.17, fz + math.sin(a + .3) * 0.04)], [0.075, 0.045], BLACK, 5, caps=(True, True))
    for a in (0.5, 2.6, 4.7):
        m.limb([(fx + math.cos(a) * 0.72, 0, fz + math.sin(a) * 0.72), (fx, 1.25, fz), (fx - math.cos(a) * 0.12, 1.42, fz - math.sin(a) * 0.12)], [0.035, 0.028, 0.015], shade(BARK), 4)
    m.beam((fx, 1.25, fz), (fx, 0.75, fz), 0.015, 0.015, IRON)
    m.limb([(fx, 0.45, fz), (fx, 0.52, fz), (fx, 0.7, fz), (fx, 0.76, fz)], [0.1, 0.19, 0.18, 0.14], IRON, 7, caps=(True, True))

    # crates: two standing askew, one broken open
    def crate(cx, y, cz, s, yaw, open_=False):
        cy, sy = math.cos(yaw), math.sin(yaw)

        def p(x, yy, z):
            return (cx + (x * cy + z * sy) * s, y + yy * s, cz + (-x * sy + z * cy) * s)

        inner = 0.44
        if lod == 0:
            for j in range(3):
                h0, h1 = j / 3 * 0.9 + 0.01, (j + 1) / 3 * 0.9 - 0.015
                for side in range(4):
                    if open_ and side == 1 and j > 0:
                        continue
                    a, b = [(-1, -1), (1, -1), (1, 1), (-1, 1)][side], [(1, -1), (1, 1), (-1, 1), (-1, -1)][side]
                    mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
                    m.beam(p(a[0] * 0.5 - mid[0] * 0.03, (h0 + h1) / 2, a[1] * 0.5 - mid[1] * 0.03), p(b[0] * 0.5 - mid[0] * 0.03, (h0 + h1) / 2, b[1] * 0.5 - mid[1] * 0.03), 0.05 * s, (h1 - h0) * s, shade(WOOD, 0.3))
        else:
            c = {(i, j, k): p((i - .5), j * 0.9, (k - .5)) for i in (0, 1) for j in (0, 1) for k in (0, 1)}
            m.hexa(c, shade(WOOD), skip=((1, 0),))
        for x, z in ((-.5, -.5), (.5, -.5), (.5, .5), (-.5, .5)):
            m.beam(p(x, 0, z), p(x, 0.95, z), 0.09 * s, 0.09 * s, shade(TIMBER))
        if not open_:
            for j in range(3):
                z = -0.34 + j * 0.34
                m.beam(p(-0.54, 0.93, z), p(0.54, 0.93, z), 0.32 * s, 0.06 * s, shade(GREY_WOOD))
        else:
            m.beam(p(0.6, 0.03, -0.2), p(1.35, 0.03, 0.35), 0.3 * s, 0.05 * s, shade(GREY_WOOD))
            m.box(cx - inner * s, cx + inner * s * 0.4, y, y + 0.08, cz - inner * s * 0.6, cz + inner * s * 0.6, EARTH, 0.05)

    crate(1.7, 0, -0.9, 0.75, 0.3)
    crate(1.75, 0.7, -0.92, 0.55, -0.25)
    crate(2.35, 0, 0.1, 0.6, 1.1, True)
    # the rucksack, leaning against a log
    m.limb([(-1.3, 0.2, 1.6), (0.0, 0.24, 2.0), (0.5, 0.17, 2.05)], [0.2, 0.19, 0.16], shade(BARK), 7, caps=(True, True))
    green = shade((0.040, 0.085, 0.050))

    def ring(cx, y, cz, w, d):
        return [(cx + x * w, y, cz + z * d) for x, z in ((-1, -.55), (-.55, -1), (.55, -1), (1, -.55), (1, .55), (.55, 1), (-.55, 1), (-1, .55))]

    m.loft([ring(-0.55, 0.0, 1.38, .22, .14), ring(-0.55, 0.14, 1.36, .29, .19), ring(-0.55, 0.42, 1.43, .26, .17), ring(-0.55, 0.62, 1.53, .2, .12)], green)
    m.loft([ring(-0.55, 0.50, 1.44, .25, .19), ring(-0.55, 0.65, 1.50, .23, .16), ring(-0.55, 0.69, 1.56, .14, .08)], shade(RUST))
    m.loft([ring(-0.55, 0.08, 1.18, .17, .06), ring(-0.55, 0.3, 1.19, .18, .07)], mul(green, 0.75))
    m.limb([(-0.88, 0.68, 1.55), (-0.55, 0.75, 1.55), (-0.2, 0.67, 1.55)], [0.09, 0.1, 0.09], shade(CANVAS), 7, caps=(True, True))
    if lod == 0:
        for x in (-0.68, -0.42):
            m.beam((x, 0.66, 1.3), (x, 0.3, 1.11), 0.04, 0.02, ROPE)
    rubble(m, (2.2, 0, 1.6), 0.8, 6, lod, 0.14)
    overgrow(m, [(-2.9, 0, 0.6, 0.7), (-0.6, 0, -1.9, 0.8), (2.7, 0, -1.1, 0.6), (-1.9, 0, 1.9, 0.5), (1.1, 0, -1.5, 0.45)], lod)
    for _ in range(14 if lod == 0 else 0):
        card(m, (ru(-2.4, -0.5), ru(0.12, 0.35), ru(-1.7, -1.2)), (ru(-.3, .3), 1, ru(-.8, 0)), ru(.3, .5), C_IVY, shade(IVY, .35), 0.15)
    return m


# ---------------------------------------------------------------- rowboat and oar

def build_rowboat(lod):
    m = Model()
    stations = [-2.0, -1.45, -0.7, 0.1, 0.9, 1.55, 2.05]
    half = [0.46, 0.64, 0.76, 0.74, 0.58, 0.32, 0.02]
    keel = [0.14, 0.03, 0.0, 0.0, 0.04, 0.16, 0.40]
    sheer = [0.66, 0.57, 0.52, 0.53, 0.60, 0.72, 0.90]
    if lod:
        keep = [0, 2, 4, 6] if lod == 2 else [0, 1, 3, 5, 6]
        stations, half, keel, sheer = [[v[i] for i in keep] for v in (stations, half, keel, sheer)]
    strakes = [(0.0, 0.0), (0.55, 0.08), (0.90, 0.38), (1.0, 0.70), (1.06, 1.0)]  # (width, height) as fractions

    def pt(i, s, side, inset=0.0, lap=0.0):
        w, h = strakes[s]
        return (side * max(0.0, half[i] * w - inset + lap), keel[i] + (sheer[i] - keel[i]) * h + inset * (0.9 if s < 2 else 0), stations[i])

    hull = shade((0.035, 0.085, 0.125))
    for side in (-1, 1):
        for s in range(4):
            col = shade((0.30, 0.26, 0.20) if s == 3 else (0.040, 0.090, 0.130), 0.22)
            for i in range(len(stations) - 1):
                for inset, inner in ((0.0, False), (0.05, True)):
                    lap = 0.022 if s > 0 and not inner else 0.0
                    q = [pt(i, s, side, inset, lap), pt(i + 1, s, side, inset, lap), pt(i + 1, s + 1, side, inset), pt(i, s + 1, side, inset)]
                    ref = (0.0 if inner else side * 9, 5.0 if inner else -1.0, (stations[i] + stations[i + 1]) / 2)
                    c = shade(GREY_WOOD, 0.3) if inner else col
                    if s == 0 and not inner:
                        ref = (side * 0.3, -9, ref[2])
                    for tri in ((q[0], q[1], q[2]), (q[0], q[2], q[3])):
                        if inner:
                            m.face(list(tri), c, inside=(side * 4, keel[i] - 4, tri[0][2]))
                        else:
                            m.face(list(tri), c, inside=(0, 3, (stations[i] + stations[i + 1]) / 2))
        for i in range(len(stations) - 1):  # gunwale
            m.beam(add(pt(i, 4, side, 0.02), (0, 0.02, 0)), add(pt(i + 1, 4, side, 0.02), (0, 0.02, 0)), 0.09, 0.07, shade(WOOD))
    for inset in (0.0, 0.05):  # transom
        pts = [pt(0, s, -1, inset) for s in range(4, -1, -1)] + [pt(0, s, 1, inset) for s in range(1, 5)]
        m.face(pts, shade(WOOD), inside=(0, 0.4, stations[0] + (5 if inset == 0 else -5)))
    for i in range(len(stations) - 1):  # keel and stem
        m.beam((0, keel[i] - 0.02, stations[i]), (0, keel[i + 1] - 0.02, stations[i + 1]), 0.07, 0.07, shade(TIMBER))
    m.beam((0, keel[-1] - 0.04, stations[-1]), (0, sheer[-1] + 0.14, stations[-1] + 0.09), 0.09, 0.11, shade(TIMBER))
    if lod < 2:
        for z, w in ((-1.45, 0.60), (-0.15, 0.73), (1.05, 0.52)):
            m.box(-w, w, 0.34, 0.39, z - 0.13, z + 0.13, shade(WOOD, 0.2), 0.012)
        for side in (-1, 1):
            for z, w in ((-0.55, 0.78), (0.3, 0.76)):
                m.beam((side * w, 0.55, z), (side * w, 0.68, z), 0.05, 0.05, IRON)
            if lod == 0:
                for i in (1, 2, 3, 4):
                    for s in range(3):
                        m.beam(pt(i, s, side, 0.07), pt(i, s + 1, side, 0.07), 0.06, 0.035, shade(TIMBER))
        m.limb([(0, 0.86, 2.07), (0.12, 0.55, 2.22), (0.35, 0.08, 2.35), (0.8, 0.04, 2.4)], [0.022] * 4, ROPE, 4)
        planks(m, -0.3, 0.3, 0.13, -1.2, 0.9, "z", GREY_WOOD, 0.19, lod=lod, thick=0.04)
    return m


def build_oar(lod):
    """2.3 m along z, grip at -z, lying on the ground."""
    m = Model()
    n = 6 if lod == 0 else 4
    y = 0.045
    m.limb([(0, y, -1.15), (0, y, -0.9)], [0.024, 0.024], shade(TIMBER), n, caps=(True, True))
    m.limb([(0, y, -0.9), (0.004, y, -0.2), (0, y, 0.55)], [0.038, 0.033, 0.028], shade(WOOD), n, caps=(True, True))
    if lod < 2:
        m.limb([(0, y, -0.28), (0, y, -0.1)], [0.044, 0.044], IRON, n, caps=(True, True))
    outline = [(0.028, 0.5), (0.075, 0.68), (0.098, 0.92), (0.092, 1.1), (0.035, 1.15), (0.0, 1.11), (-0.05, 1.15), (-0.094, 1.08), (-0.098, 0.9), (-0.072, 0.68), (-0.028, 0.5)]
    if lod == 2:
        outline = outline[::2]
    top = [(x, y + 0.016, z) for x, z in outline]
    bot = [(x, y - 0.016, z) for x, z in outline]
    m.loft([bot, top], shade(WOOD, 0.1))
    if lod == 0:
        band = [(-0.096, 0.93), (0.096, 0.93), (0.094, 1.04), (-0.094, 1.04)]
        m.face([(x, y + 0.018, z) for x, z in band], RUST, inside=(0, -1, 1))
        m.face([(x, y - 0.018, z) for x, z in band], RUST, inside=(0, 1, 1))
    return m


# ---------------------------------------------------------------- signpost, well

def build_signpost(lod):
    m = Model()
    m.limb([(0.02, -0.1, 0), (-0.03, 0.9, 0.02), (0.07, 1.8, -0.02), (0.13, 2.75, 0.0)], [0.15, 0.115, 0.105, 0.085], shade(BARK), 7 if lod == 0 else 4, caps=(False, True))
    m.loft([[(0.13 + math.cos(i * 1.571 + .4) * 0.17, 2.68, math.sin(i * 1.571 + .4) * 0.17) for i in range(4)], [(0.16 + math.cos(i * 1.571) * 0.01, 2.98, 0) for i in range(4)]], shade(TIMBER))

    def arrow(y, yaw, ln, tilt, col, broken=False):
        d = (math.cos(yaw), tilt, math.sin(yaw))
        s = norm((-d[2], 0, d[0]))
        base = (0.06, y, 0.0)
        shape = [(-0.22, -0.13), (ln * 0.78, -0.15), (ln, 0.01), (ln * 0.8, 0.14), (-0.2, 0.15), (-0.12, 0.02)]
        if broken:
            shape = [(-0.2, -0.13), (ln * 0.55, -0.14), (ln * 0.42, -0.03), (ln * 0.63, 0.04), (ln * 0.45, 0.13), (-0.2, 0.15)]
        front = [add(add(base, mul(d, u)), add((0, v, 0), mul(s, 0.14))) for u, v in shape]
        back = [add(p, mul(s, -0.05)) for p in front]
        m.loft([back, front], col)
        if lod == 0:  # weathered writing: a few short scratches, no words
            for k in range(3 if broken else 5):
                u = 0.12 + k * ln * 0.11
                a = add(add(base, mul(d, u)), add((0, ru(-.02, .02), 0), mul(s, 0.146)))
                b = add(a, add(mul(d, ru(.04, .09)), (0, ru(-.04, .04), 0)))
                m.face([a, b, add(b, (0, 0.035, 0)), add(a, (0, 0.045, 0))], BLACK, inside=sub(a, s))

    arrow(2.38, 0.15, 1.15, 0.03, shade(WOOD, 0.2))
    arrow(2.02, 3.0, 0.95, -0.06, shade(GREY_WOOD, 0.2))
    arrow(1.64, 1.45, 1.0, -0.16, shade(WOOD, 0.2), True)
    for a, r, h in ((0.3, 0.32, 0.0), (1.5, 0.36, 0.0), (2.9, 0.3, 0.0), (4.2, 0.38, 0.0), (5.4, 0.3, 0.0), (0.9, 0.2, 0.2), (3.6, 0.19, 0.22)):
        rock(m, (math.cos(a) * r, h, math.sin(a) * r), ru(0.17, 0.25), lod=min(lod, 1))
    for i in range(16 if lod == 0 else 5 if lod == 1 else 0):
        a = i * 0.8
        y = 0.25 + i * (0.09 if lod == 0 else 0.29)
        card(m, (math.cos(a) * 0.14, y, math.sin(a) * 0.14), (math.cos(a), 0.2, math.sin(a)), 0.27 if lod == 0 else 0.45, C_IVY, shade(IVY, .35), 0.15)
    overgrow(m, [(-0.5, 0, 0.3, 0.55), (0.45, 0, -0.4, 0.45)], lod)
    return m


def build_well(lod):
    m = Model()
    n = (13, 9, 7)[lod]
    for course, (y0, y1) in enumerate(((0.0, 0.34), (0.34, 0.65), (0.65, 0.92)) if lod == 0 else ((0.0, 0.92),)):
        off = course * 0.23
        for i in range(n):
            a0, a1 = off + i * 6.283 / n, off + (i + 1) * 6.283 / n
            c = {}
            for ii, a in enumerate((a0, a1)):
                for j, y in enumerate((y0, y1)):
                    for k, r in enumerate((0.78, 1.08)):
                        rr = r + ru(-.04, .05)
                        c[(ii, j, k)] = (math.cos(a) * rr, y + ru(-.025, .025), math.sin(a) * rr)
            m.hexa(c, stone_col(), skip=((1, 0),))
    disk = [(math.cos(i * 6.283 / 9) * 0.82, 0.12, math.sin(i * 6.283 / 9) * 0.82) for i in range(9)]
    m.face(disk, (0.004, 0.010, 0.020), inside=(0, -1, 0))
    for x, top in ((-0.95, 2.35), (0.95, 2.28)):
        m.limb([(x, 0.0, 0.02), (x * 1.04, 1.2, -0.03), (x * 0.98, top, 0.0)], [0.11, 0.09, 0.085], shade(TIMBER), 6 if lod == 0 else 4, caps=(False, True))
    m.beam((-1.25, 1.75, 0), (1.2, 1.72, 0), 0.13, 0.13, shade(WOOD))
    for a, b in (((1.2, 1.72, 0), (1.34, 1.72, 0)), ((1.34, 1.72, 0), (1.34, 1.42, 0.05)), ((1.34, 1.42, 0.05), (1.55, 1.42, 0.05))):
        m.beam(a, b, 0.04, 0.04, IRON)
    m.beam((0.05, 1.72, 0.08), (0.08, 1.05, 0.12), 0.025, 0.025, ROPE)
    m.limb([(0.08, 0.72, 0.12), (0.08, 1.02, 0.12)], [0.12, 0.17], shade(WOOD), 8, caps=(True, False))
    m.limb([(0.08, 0.93, 0.12), (0.08, 0.98, 0.12)], [0.17, 0.175], IRON, 8, caps=(False, False))
    # a crooked shingled roof with a gap in one side
    m.beam((-1.35, 2.93, 0), (1.3, 2.84, 0), 0.11, 0.12, shade(TIMBER))
    for x in (-0.95, 0.95):
        for side in (-1, 1):
            m.beam((x, 2.9, 0), (x, 2.2, side * 0.95), 0.08, 0.09, shade(TIMBER))
        m.beam((x, 2.25, 0), (x, 2.9, 0), 0.09, 0.09, shade(TIMBER))
    cols = 8 if lod == 0 else 3
    rows = 4 if lod == 0 else 1
    for side in (-1, 1):
        for r in range(rows):
            for i in range(cols):
                if lod == 0 and side > 0 and (i, r) in ((5, 1), (6, 1), (5, 2), (7, 3)):
                    continue
                x = -1.3 + (i + 0.5) * 2.6 / cols
                t0, t1 = r / rows, (r + 1.15) / rows
                a = (x + ru(-.05, .05), 2.98 - 0.8 * t0 + 0.02 - x * 0.033 + ru(-.03, .04), side * 1.05 * t0)
                b = (x + ru(-.03, .03), 2.98 - 0.8 * t1 + 0.07 - x * 0.033 + ru(-.03, .03), side * 1.05 * t1)
                m.beam(a, b, 2.6 / cols - 0.015, 0.045, shade((0.085, 0.040, 0.030), 0.35))
    for i in range(30 if lod == 0 else 8 if lod == 1 else 0):
        a = ru(0.3, 3.4)
        y = ru(0.1, 0.9)
        card(m, (math.cos(a) * 1.14, y, math.sin(a) * 1.14), (math.cos(a), 0.3, math.sin(a)), ru(.25, .42) * (1 + lod), C_IVY, shade(IVY, .35), 0.12)
    if lod == 0:
        for i in range(7):
            card(m, (-0.99 + ru(-.1, .1), 0.9 + i * 0.2, ru(-.12, .12)), (-1, 0.2, ru(-1, 1)), 0.28, C_IVY, shade(IVY, .35), 0.15)
    overgrow(m, [(1.35, 0, 0.6, 0.55), (-1.2, 0, -0.8, 0.6), (-0.3, 0, 1.4, 0.45)], lod)
    return m


# ---------------------------------------------------------------- bridge

def deck_y(z):
    """Humpback: ground at the ends, 1.3 m in the middle."""
    return round(1.3 * max(0.0, math.cos(z / 4.0 * math.pi / 2)) ** 1.15, 3)


def build_bridge(lod):
    """8 m along z, over a stream that runs along x under the middle."""
    m = Model()
    under = lambda z: -0.9 + 1.75 * max(0.0, 1 - (z / 2.2) ** 2) ** 0.5 if abs(z) < 2.2 else -0.9
    n = (26, 14, 8)[lod]
    # the spandrels: stone slices from the arch up to the deck
    for i in range(n):
        z0, z1 = -4.0 + 8.0 * i / n, -4.0 + 8.0 * (i + 1) / n
        lo0, lo1 = (under(z0) if abs(z0) < 2.2 else -0.9), (under(z1) if abs(z1) < 2.2 else -0.9)
        hi0, hi1 = deck_y(z0) - 0.02, deck_y(z1) - 0.02
        for side in (-1, 1):
            bands = 3 if lod == 0 else 1
            for k in range(bands):
                c = {}
                for ii, (z, lo, hi) in enumerate(((z0, lo0, hi0), (z1, lo1, hi1))):
                    for j in (0, 1):
                        for kk, x in enumerate((0.75, 1.22)):
                            y = lo + (hi - lo) * (k + j) / bands
                            c[(ii, j, kk)] = (side * (x + ru(-.03, .04)), y + ru(-.02, .02), z + ru(-.02, .02))
                m.hexa(c, stone_col(), skip=((2, 0),) if side > 0 else ((2, 1),))
        inside_a = (0, 5, (z0 + z1) / 2)
        if abs((z0 + z1) / 2) < 2.3:  # the vault seen from the water
            m.face([(-0.78, lo0, z0), (0.78, lo0, z0), (0.78, lo1, z1), (-0.78, lo1, z1)], shade(STONE_D), inside=inside_a)
    # voussoirs of the arch on both faces
    k = (15, 9, 5)[lod]
    ang = [math.pi * i / k for i in range(k + 1)]
    for a, b in zip(ang, ang[1:]):
        col = shade(STONE_W, 0.25)
        c = {}
        for side in (-1, 1):
            for i, t in enumerate((a, b)):
                z, y = math.cos(t) * 2.2, -0.9 + 1.75 * math.sin(t)
                for j, out in enumerate((0.0, 0.3)):
                    for kk, x in enumerate((1.06, 1.3)):
                        c[(i, j, kk)] = (side * x, y + math.sin(t) * out, z + math.cos(t) * out)
            m.hexa(dict(c), col)
    # cobbled deck in cross strips and broken parapets
    step = (0.33, 0.62, 1.33)[lod]
    z = -4.0
    while z < 3.99:
        z1 = min(4.0, z + step)
        y0, y1 = deck_y(z), deck_y(z1)
        xs = [-0.98, ru(-.45, -.15), ru(.2, .5), 0.98] if lod == 0 else [-0.98, 0.98]
        for a, b in zip(xs, xs[1:]):
            c = {}
            d = ru(-.015, .02)
            for i, x in enumerate((a + 0.012, b - 0.012)):
                for j in (0, 1):
                    for kk, (zz, yy) in enumerate(((z + 0.01, y0), (z1 - 0.01, y1))):
                        c[(i, j, kk)] = (x, yy - 0.14 + j * 0.15 + d, zz)
            m.hexa(c, stone_col(), skip=((1, 0),))
        z = z1
    for side in (-1, 1):
        step = (0.55, 0.9, 1.6)[lod]
        z = -3.9
        while z < 3.85:
            z1 = min(3.95, z + step * ru(0.8, 1.2))
            gap = (side > 0 and 0.9 < z < 1.9) or (side < 0 and -2.6 < z < -2.0)
            if not gap:
                c = {}
                h = ru(0.45, 0.62)
                for i, zz in enumerate((z + 0.015, z1 - 0.015)):
                    for j in (0, 1):
                        for kk, x in enumerate((0.93, 1.25)):
                            c[(i, j, kk)] = (side * (x + ru(-.03, .03)), deck_y(zz) - 0.05 + j * h + ru(-.03, .03), zz)
                m.hexa(c, stone_col(), skip=((1, 0),))
                if lod == 0 and rng.random() < 0.5:
                    zm = (z + z1) / 2
                    top = deck_y(zm) - 0.05 + h
                    ridge = (side * 1.09, top + 0.11, zm)
                    q = [(side * 0.9, top, z), (side * 0.9, top - 0.08, zm), (side * 0.9, top, z1), (side * 1.29, top, z1), (side * 1.3, top - 0.18, zm), (side * 1.29, top, z)]
                    col = shade(MOSS, .3)
                    for i in range(6):
                        m.face([ridge, q[i], q[(i + 1) % 6]], col, inside=(side * 1.09, top - 0.5, zm))
            z = z1
        for z in (-3.95, 3.95):  # end posts
            m.box(side * 1.09 - 0.22, side * 1.09 + 0.22, -0.1, 0.95, z - 0.22, z + 0.22, stone_col(), 0.04)
            m.loft([[(side * 1.09 + x * .27, 0.95, z + zz * .27) for x, zz in ((-1, -1), (1, -1), (1, 1), (-1, 1))],
                    [(side * 1.09 + x * .03, 1.2, z + zz * .03) for x, zz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]], shade(STONE_W))
    for i in range(70 if lod == 0 else 16 if lod == 1 else 0):
        side = -1 if i % 3 else 1
        z = ru(-3.4, -1.0) if i % 2 else ru(1.2, 3.2)
        y = ru(under(z) + 0.1 if abs(z) < 2.2 else 0.0, deck_y(z) + 0.35)
        card(m, (side * 1.35, max(0, y), z), (side, 0.3, ru(-.5, .5)), ru(.28, .46) * (1 + lod * .8), C_IVY, shade(IVY, .35), 0.12)
    for x, z in ((-1.6, -3.2), (1.7, 2.9), (1.6, -2.7), (-1.7, 3.3), (-1.6, -2.2), (1.5, 2.2)):
        fern(m, (x, 0, z), 0.75, lod)
        tuft(m, (x, 0, z + 0.6), 0.5, lod)
    if lod < 2:
        for x, z in ((-1.7, 1.9), (1.8, -1.8), (1.5, 1.6)):
            rock(m, (x, -0.3, z), ru(.3, .45), lod=lod)
    return m


def plan_bridge():
    floors, walls = [], []
    n = 24
    for i in range(n):
        z0, z1 = -4.0 + 8.0 * i / n, -4.0 + 8.0 * (i + 1) / n
        floors.append(fl("deck_%d" % (i + 1), -0.95, 0.95, z0, z1, deck_y((z0 + z1) / 2)))
    for side, name in ((-1, "left"), (1, "right")):
        for i in range(8):
            z0, z1 = -4.0 + i, -3.0 + i
            x0, x1 = sorted((side * 0.95, side * 1.25))
            y = max(deck_y(z0), deck_y(z1), deck_y((z0 + z1) / 2))
            walls.append(bx("parapet_%s_%d" % (name, i + 1), x0, x1, min(deck_y(z0), deck_y(z1)) - 0.1, y + 0.55, z0, z1))
    return {"floors": floors, "walls": walls, "furniture": [], "lamps": [], "sit": [],
            "hole": {"x0": -6.0, "x1": 6.0, "z0": -1.9, "z1": 1.9},
            "spots": [spot("sit", -0.55, deck_y(0), 0.0, 270), spot("find", 0.5, deck_y(2.8), 2.8, 0)]}


# ---------------------------------------------------------------- stone circle

def build_circle(lod):
    m = Model()
    heights = [4.3, 3.0, 3.6, 2.5, 3.9, 2.8, 3.3]
    for i, h in enumerate(heights):
        a = i * 6.283 / 7 + 0.25 + ru(-.08, .08)
        r = 4.4 + ru(-.25, .25)
        base = (math.cos(a) * r, -0.2, math.sin(a) * r)
        t = (-math.sin(a), 0, math.cos(a))
        out = (math.cos(a), 0, math.sin(a))
        lean_o, lean_t = ru(-.28, .22), ru(-.22, .22)
        w, d = ru(0.68, 0.95), ru(0.3, 0.45)
        levels = [(0.0, 1.0, 1.0), (0.3, 1.12, 1.05), (0.62, 0.86, 0.95), (0.86, 0.92, 0.8), (1.0, 0.42, 0.5)]
        if lod == 2:
            levels = levels[::2]
        rings = []
        for k, (f, wk, dk) in enumerate(levels):
            c = add(base, add((0, h * f, 0), add(mul(out, lean_o * h * f * f), mul(t, lean_t * h * f))))
            ring = []
            for u, v in ((-1, -.6), (-.35, -1), (.6, -.9), (1, -.1), (.65, .95), (-.5, 1), (-1, .35)):
                p = add(c, add(mul(t, u * w * wk * ru(.82, 1.15)), mul(out, v * d * dk * ru(.82, 1.18))))
                if k == len(levels) - 1:
                    p = add(p, (0, u * h * 0.09 * (1 if i % 2 else -1) + ru(-.1, .08), 0))
                ring.append(p)
            rings.append(ring)
        col = stone_col()
        m.loft(rings, col, caps=(False, True))
        if lod == 0:
            # moss on the crown, and a carved spiral-less notch band
            top = rings[-1]
            cen = mul(tuple(map(sum, zip(*top))), 1 / len(top))
            moss = shade(MOSS, .3)
            lip = [add(lerp(cen, p, 1.12), (0, 0.015 - (0.22 * ru(0, 1) if j % 2 else 0), 0)) for j, p in enumerate(top)]
            for j in range(len(top)):
                m.face([add(cen, (0, 0.13, 0)), lip[j], lip[(j + 1) % len(top)]], moss, inside=add(cen, (0, -1, 0)))
        if lod < 2:
            for _ in range(9 if i % 2 else 3):
                f = ru(0.05, 0.45 if i % 2 else 0.2)
                c = add(base, add((0, h * f + 0.2, 0), add(mul(out, lean_o * h * f * f + d + 0.1), mul(t, lean_t * h * f + ru(-.4, .4)))))
                card(m, c, add(out, (0, 0.3, 0)), ru(.3, .5) * (1 + lod * .6), C_IVY, shade(IVY, .35), 0.12)
        fern(m, add(base, add(mul(out, 0.6), (ru(-.3, .3), 0.2, ru(-.3, .3)))), ru(.5, .8), lod)
        for _ in range(3):
            tuft(m, add(base, (ru(-.9, .9), 0.2, ru(-.9, .9))), ru(.3, .55), lod)
    # the fallen slab in the middle
    slab = [(-1.3, -0.45), (-0.5, -0.75), (0.9, -0.55), (1.35, 0.1), (0.7, 0.65), (-0.8, 0.6), (-1.4, 0.15)]
    m.loft([[(x * 1.06, -0.05, z * 1.06) for x, z in slab], [(x, 0.34 + x * 0.09 + ru(-.03, .03), z) for x, z in slab]], shade(STONE_W))
    rubble(m, (0.6, 0, 1.6), 0.9, 6, lod, 0.18)
    return m


BUILD = {"RuinChapel": build_chapel, "RuinHouse": build_house, "RuinWall": build_wall, "RuinArch": build_arch, "RadioTower": build_tower,
         "CampOld": build_camp, "Rowboat": build_rowboat, "Oar": build_oar, "Signpost": build_signpost, "Well": build_well,
         "BridgeSmall": build_bridge, "StoneCircle": build_circle}
LODS = {"RuinChapel": 4, "RadioTower": 4}
PLANS = {"RuinChapel": plan_chapel, "RuinHouse": plan_house, "RadioTower": plan_tower, "BridgeSmall": plan_bridge}


def model(name, lod):
    """The same model every time: the dice start anew."""
    rng.seed("%s-%d" % (name, lod if name not in ("RuinWall", "StoneCircle") else 0))
    return BUILD[name](lod)
