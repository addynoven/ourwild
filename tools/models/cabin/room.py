"""CabinRoom (furniture, stairs, lamps) and the plan the game builds its walking rules from."""
import math
import sys
import fine as finer
from geo import Model, rng, shade, add
from shell import (BEHIND, DOOR_BENCH, WOOD_PILE, OPENINGS, PLUG_NAMES, F, LOFT, DECK_Y, DECK_STEPS, LIGHT, BEAM, METAL, FRAME, DOOR, DOOR_HINGE, ceil_y)

BLUE = (0.028, 0.060, 0.135)
BLUE_D = (0.015, 0.028, 0.070)
ORANGE = (0.55, 0.16, 0.025)
RUST = (0.27, 0.060, 0.018)
CREAM = (0.66, 0.55, 0.38)
WOOD = (0.31, 0.155, 0.062)
BARK = (0.085, 0.048, 0.028)
STONE = (0.055, 0.060, 0.075)
CLAY = (0.36, 0.12, 0.055)
GREEN = (0.045, 0.135, 0.052)
STEEL = (0.20, 0.22, 0.25)
FIRE = (1.0, 0.34, 0.04)
FIRE_HI = (1.0, 0.72, 0.20)
WARM = (1.0, 0.60, 0.24)

# the four sleeping places: name, floor, x, z, turn (degrees about y)
PLACES = [("loft_left", F + 2.30, -2.10, -1.70, 90), ("loft_right", F + 2.30, 2.10, -1.70, -90),
          ("alcove_left", F, -3.34, -1.70, 90), ("alcove_right", F, 3.34, -1.10, -90)]
STOOLS = [(-0.35, 2.36), (0.66, -2.45)]

# treads climb towards -x beside the loft edge: (x0, x1, top)
TREADS = [(3.45 - 0.25 * (i + 1), 3.45 - 0.25 * i, round(F + 0.23 * (i + 1), 3)) for i in range(9)]
LANDING = (0.35, 1.20, 0.0, 0.87)

blocks, lamps = [], []


def block(name, b):
    blocks.append(dict(zip(("name", "x0", "x1", "y0", "y1", "z0", "z1"), (name, *b))))


def lamp(name, pos, switch):
    lamps.append({"name": name, "x": pos[0], "y": pos[1], "z": pos[2],
                  "switch": {"x": switch[0], "y": switch[1], "z": switch[2]}})


def hanging(m, x, z, top, y, r, name, switch, fine):
    """A cord, a metal shade and a warm bulb under it."""
    m.box(x - 0.006, x + 0.006, y + 0.17, top, z - 0.006, z + 0.006, METAL, 0)
    n = 9 if fine else 6
    m.lathe((x, y, z), [(r, 0.0), (r * 0.8, 0.09), (r * 0.25, 0.17), (r * 0.18, 0.2)], METAL, n)
    m.lathe((x, y - 0.035, z), [(r * 0.55, 0.0), (r * 0.62, 0.035)], WARM, n, "Glow")
    lamp(name, (x, round(y - 0.05, 3), z), switch)


def mug(m, x, y, z, col, n):
    m.lathe((x, y, z), [(0.036, 0.0), (0.045, 0.095)], col, n, cap_top=(0.05, 0.022, 0.012))
    m.tube([(x + 0.04, y + 0.075, z), (x + 0.075, y + 0.065, z), (x + 0.068, y + 0.03, z), (x + 0.04, y + 0.022, z)], 0.008, col)


def books(m, x, y, z, count, yaw=0.0):
    for i in range(count):
        h = rng.uniform(0.028, 0.05)
        w, d = rng.uniform(0.2, 0.28), rng.uniform(0.14, 0.19)
        col = rng.choice((BLUE, RUST, GREEN, CREAM, ORANGE))
        a = yaw + rng.uniform(-0.25, 0.25)
        m.obox((x, y + h / 2, z), (w, h, d), col, a, 0.006)
        m.obox((x, y + h / 2, z), (w - 0.012, h - 0.014, d + 0.008), (0.6, 0.52, 0.38), a, 0.0)
        y += h
    return y


def plant(m, x, y, z, r, leaves, reach, height, fine):
    m.lathe((x, y, z), [(r * 0.7, 0.0), (r, r * 1.5), (r * 1.12, r * 1.55), (r * 1.1, r * 1.8)], CLAY, 9 if fine else 6,
            cap_top=(0.02, 0.012, 0.008), wob=0.03)
    base = (x, y + r * 1.8, z)
    for i in range(leaves if fine else leaves // 3):
        a = i * 2.4 + rng.uniform(-0.4, 0.4)
        up = rng.uniform(0.35, 1.0) * height
        out = rng.uniform(0.35, 1.0) * reach
        mid = (x + math.cos(a) * out * 0.4, base[1] + up * 0.8, z + math.sin(a) * out * 0.4)
        m.tube([base, mid], 0.006 + r * 0.02, GREEN)
        tip = (x + math.cos(a) * out, mid[1] + rng.uniform(-0.12, 0.12) * height, z + math.sin(a) * out)
        m.leaf(mid, tip, reach * rng.uniform(0.35, 0.55), shade(GREEN, 0.4))


def picture(m, P, w, h, art):
    """A framed drawing. P(u, v, d): u along the wall, v up, d out from the wall."""
    def quad(u0, u1, v0, v1, d0, d1, col):
        c = {(i, j, k): P(u, v, d) for i, u in enumerate((u0, u1)) for j, v in enumerate((v0, v1)) for k, d in enumerate((d0, d1))}
        m.hexa(c, col, 0.006)

    def flat(pts, col, d):
        m.face([P(u, v, d) for u, v in pts], col, "Solid", P(0, 0, -1))

    hw, hh = w / 2, h / 2
    for a in ((-hw - 0.04, -hw, -hh, hh), (hw, hw + 0.04, -hh, hh), (-hw - 0.04, hw + 0.04, -hh - 0.04, -hh), (-hw - 0.04, hw + 0.04, hh, hh + 0.04)):
        quad(*a, 0.0, 0.045, METAL)
    quad(-hw, hw, -hh, hh, 0.0, 0.015, CREAM)
    if art == "lake":
        flat([(-hw, -hh * 0.2), (-hw * 0.45, hh * 0.45), (-hw * 0.15, hh * 0.1), (hw * 0.3, hh * 0.65), (hw, -hh * 0.2)], BLUE, 0.018)
        flat([(-hw, -hh * 0.2), (hw, -hh * 0.2), (hw, -hh * 0.85), (-hw, -hh * 0.85)], BLUE_D, 0.018)
        flat([(hw * 0.55 + 0.07 * math.cos(a * 0.9), hh * 0.62 + 0.07 * math.sin(a * 0.9)) for a in range(7)], ORANGE, 0.019)
        for i in range(3):
            flat([(-0.1 + i * 0.07, -hh * (0.35 + i * 0.15)), (0.12 + i * 0.05, -hh * (0.37 + i * 0.15)), (0.0 + i * 0.06, -hh * (0.42 + i * 0.15))], ORANGE, 0.019)
    elif art == "pine":
        flat([(-0.02, -hh * 0.8), (0.02, -hh * 0.8), (0.01, -hh * 0.4), (-0.01, -hh * 0.4)], BARK, 0.019)
        for i in range(4):
            y, s = -hh * 0.55 + i * h * 0.16, hw * (0.7 - i * 0.13)
            flat([(-s, y), (-s * 0.25, y + h * 0.05), (0, y + h * 0.24), (s * 0.3, y + h * 0.04), (s, y - 0.012)], GREEN, 0.018 + i * 0.001)
    else:  # fish
        flat([(-hw * 0.6, 0), (-hw * 0.1, hh * 0.35), (hw * 0.35, 0.02), (-hw * 0.1, -hh * 0.3)], RUST, 0.018)
        flat([(hw * 0.3, 0.02), (hw * 0.72, hh * 0.35), (hw * 0.55, 0.0), (hw * 0.7, -hh * 0.3)], ORANGE, 0.019)
        flat([(-hw * 0.42, 0.04), (-hw * 0.35, 0.075), (-hw * 0.28, 0.04), (-hw * 0.35, 0.01)], BLUE_D, 0.02)


def stairs(m, fine, bev):
    for x0, x1, y in TREADS:
        m.box(x0 - 0.02, x1 + 0.01, y - 0.055, y, 0.04, 0.84, shade(WOOD, 0.15), bev)
    for z in (0.045, 0.835):
        m.beam((3.47, F + 0.06, z), (1.18, LOFT - 0.16, z), 0.05, 0.22, FRAME, bev)
    m.box(LANDING[0], LANDING[1], LOFT - 0.08, LOFT, 0.0, LANDING[3], shade(LIGHT), bev)
    m.box(0.36, 0.46, F, LOFT - 0.08, 0.76, 0.86, BEAM, bev)
    block("stair_post", [0.36, 0.46, F, LOFT, 0.76, 0.86])
    # slats closing the side under the stairs
    x = 1.76
    while x < 3.0:
        top = min(y for x0, x1, y in TREADS if x0 - 1e-6 <= x < x1) - 0.06
        m.box(x, x + 0.07, F, top, 0.0, 0.035, shade(LIGHT, 0.18), bev * 0.6)
        x += 0.13 if fine else 0.39
    block("stair_side", [1.76, 2.0, F, F + 1.4, 0.0, 0.035])
    block("stair_side_low", [2.0, 2.95, F, F + 0.6, 0.0, 0.035])
    # balustrade on the open side
    m.begin()
    for x0, x1, y in TREADS[1::2]:
        m.box((x0 + x1) / 2 - 0.025, (x0 + x1) / 2 + 0.025, F if y - F < 1.0 else y - 0.1, y + 0.9, 0.87, 0.92, FRAME, bev * 0.7)
    m.beam((3.07, TREADS[1][2] + 0.91, 0.895), (1.20, LOFT + 0.93, 0.895), 0.055, 0.055, BEAM, bev)
    m.end()
    block("stair_rail_low", [2.55, 3.10, F, TREADS[3][2] + 0.95, 0.87, 0.92])
    block("stair_rail_mid", [1.90, 2.55, F, TREADS[5][2] + 0.95, 0.87, 0.92])
    block("stair_rail_high", [1.20, 1.90, F + 1.70, LOFT + 0.96, 0.87, 0.92])
    # landing and loft edge railing
    def rail(name, x0, x1, z0, z1):
        along_x = x1 - x0 > z1 - z0
        length = (x1 - x0) if along_x else (z1 - z0)
        count = max(2, int(length / (0.42 if fine else 1.2)) + 1)
        m.begin()
        for i in range(count):
            t = i / (count - 1)
            x = x0 + 0.025 + (x1 - x0 - 0.05) * t if along_x else (x0 + x1) / 2
            z = (z0 + z1) / 2 if along_x else z0 + 0.025 + (z1 - z0 - 0.05) * t
            m.box(x - 0.022, x + 0.022, LOFT, LOFT + 0.9, z - 0.022, z + 0.022, FRAME, bev * 0.6, jit=0.005 if fine else 0)
        m.box(x0, x1, LOFT + 0.9, LOFT + 0.96, z0, z1, BEAM, bev)
        block(name, m.end())
    rail("loft_rail_left", -3.78, 0.40, -0.09, -0.02)
    rail("loft_rail_right", 1.20, 3.78, -0.09, -0.02)
    rail("landing_rail_front", 0.35, 1.20, 0.87, 0.93)
    rail("landing_rail_side", 0.33, 0.40, -0.02, 0.93)


def stove(m, fine, bev):
    n = 9 if fine else 6
    m.box(-3.72, -2.72, F, F + 0.05, 0.88, 1.72, STONE, bev, jit=0.008)  # slate hearth
    m.begin()
    for x in (-3.50, -3.00):
        for z in (1.04, 1.56):
            m.beam((x, F + 0.05, z), (x + 0.015, F + 0.2, z + (0.015 if z < 1.3 else -0.015)), 0.055, 0.055, METAL, 0.008)
    m.box(-3.55, -2.95, F + 0.20, F + 0.80, 0.98, 1.62, METAL, bev * 2)
    m.box(-3.58, -2.92, F + 0.80, F + 0.85, 0.95, 1.65, METAL, bev)
    # glowing window towards the room, with flames and a grid
    m.box(-2.955, -2.938, F + 0.33, F + 0.68, 1.09, 1.51, (0.45, 0.07, 0.01), 0.0, "Glow")
    for z, h, col, x in ((1.17, 0.2, FIRE, -2.933), (1.29, 0.27, FIRE, -2.933), (1.41, 0.17, FIRE, -2.933), (1.26, 0.15, FIRE_HI, -2.929), (1.36, 0.1, FIRE_HI, -2.929)):
        m.face([(x, F + 0.34, z - 0.06), (x, F + 0.34, z + 0.06), (x, F + 0.34 + h * 0.55, z + 0.035), (x, F + 0.34 + h, z - 0.01), (x, F + 0.34 + h * 0.45, z - 0.045)], col, "Glow", (-4, F, z))
    for z0, z1, y0, y1 in ((1.05, 1.09, 0.29, 0.72), (1.51, 1.55, 0.29, 0.72), (1.09, 1.51, 0.29, 0.33), (1.09, 1.51, 0.68, 0.72), (1.292, 1.308, 0.33, 0.68)):
        m.box(-2.95, -2.915, F + y0, F + y1, z0, z1, METAL, bev * 0.5)
    m.box(-2.915, -2.88, F + 0.45, F + 0.57, 1.525, 1.545, STEEL, 0.004)
    m.lathe((-3.15, F + 0.85, 1.30), [(0.11, 0.0), (0.09, 0.05), (0.085, 0.07)], METAL, n)
    m.lathe((-3.15, F + 0.9, 1.30), [(0.075, 0.0), (0.075, ceil_y(-3.15) - F - 0.92)], METAL, n)
    block("stove", m.end())
    # an iron pot on top
    m.lathe((-3.38, F + 0.85, 1.47), [(0.07, 0.0), (0.10, 0.06), (0.085, 0.12), (0.09, 0.135)], BLUE_D, n)
    lamp("stove_fire", (-2.85, F + 0.5, 1.30), (-2.9, F + 0.5, 1.53))
    # stacked firewood, ends showing
    m.begin()
    for row, count in enumerate((6, 5, 6, 4, 3)):
        for i in range(count):
            r = rng.uniform(0.052, 0.068)
            z = 1.86 + i * 0.118 + (row % 2) * 0.05 + rng.uniform(-0.008, 0.008)
            y = F + 0.065 + row * 0.108
            x1 = -3.42 + rng.uniform(-0.05, 0.03)
            sides = 12 if m.fine else 6 if fine else 4
            a0 = rng.uniform(0, 1)
            pts = [(y + r * math.sin(a0 + 6.283 * k / sides), z + r * math.cos(a0 + 6.283 * k / sides)) for k in range(sides)]
            for k in range(sides):
                p, q = pts[k], pts[(k + 1) % sides]
                m.face([(-3.79, p[0], p[1]), (x1, p[0], p[1]), (x1, q[0], q[1]), (-3.79, q[0], q[1])], shade(BARK, 0.3), "Solid", (-3.6, y, z))
            m.face([(x1, p[0], p[1]) for p in pts], shade((0.52, 0.31, 0.13), 0.18), "Solid", (-3.6, y, z))
    block("firewood", m.end())


def sofa(m, fine, bev):
    m.begin()
    x0, x1, z0, z1 = -2.00, 0.12, -0.48, 0.48
    for x in (x0 + 0.08, x1 - 0.08):
        for z in (z0 + 0.08, z1 - 0.08):
            m.box(x - 0.03, x + 0.03, F, F + 0.11, z - 0.03, z + 0.03, BEAM, bev)
    m.box(x0, x1, F + 0.10, F + 0.28, z0, z1, BLUE_D, 0.035)
    for x in (x0, x1 - 0.17):
        m.box(x, x + 0.17, F + 0.26, F + 0.62, z0, z1, BLUE, 0.05)
    m.box(x0 + 0.17, x1 - 0.17, F + 0.28, F + 0.76, z0, z0 + 0.18, BLUE_D, 0.05)
    n = 5 if fine else 2
    mid = (x0 + x1) / 2
    for i, s in enumerate((-1, 1)):
        cx = mid + s * 0.445
        m.pillow((cx, F + 0.365, 0.08), (0.88, 0.19, 0.76), BLUE, yaw=s * 0.012, n=n, puff=0.4)
        m.pillow((cx, F + 0.66, z0 + 0.27), (0.84, 0.21, 0.46), BLUE, yaw=-s * 0.035, tilt=1.36, n=n)
    m.pillow((x0 + 0.34, F + 0.62, -0.08), (0.40, 0.16, 0.38), ORANGE, yaw=0.45, tilt=1.15, n=n)
    m.pillow((x1 - 0.36, F + 0.60, -0.06), (0.36, 0.15, 0.34), CREAM, yaw=-0.5, tilt=1.2, n=n)
    block("sofa", m.end())
    # a blanket thrown over the right arm, its edge ragged
    path = [(-0.42, 0.475), (-0.20, 0.49), (-0.08, 0.655), (0.10, 0.66), (0.17, 0.60), (0.175, 0.36)]
    cols = 6 if fine else 3
    flat = Model("throw") if m.fine else m  # drawn aside in the fine room, for the same random numbers
    grid = []
    for x, y in path:
        row = []
        for k in range(cols + 1):
            z = -0.14 + 0.62 * k / cols + rng.uniform(-0.02, 0.02)
            wave = 0.018 * math.sin(k * 2.3 + x * 9) + 0.012
            row.append((x + rng.uniform(-0.015, 0.015), F + y + wave, z))
        grid.append(row)
    for i in range(len(path) - 1):
        for k in range(cols):
            col = ORANGE if k % 3 else RUST
            q = [grid[i][k], grid[i + 1][k], grid[i + 1][k + 1], grid[i][k + 1]]
            for tri in (q[:3], [q[0], q[2], q[3]]):
                flat.face(tri, col, "Solid", (-0.1, F, 0.15))
    if m.fine:
        def throw(u, v):
            i = min(int(v * (len(path) - 1)), len(path) - 2)
            t = v * (len(path) - 1) - i
            x, y = (path[i][n] + (path[i + 1][n] - path[i][n]) * t for n in (0, 1))
            return (x + 0.008 * math.sin(u * 11), F + y + 0.014 + 0.016 * math.sin(u * 14 + v * 3) * (0.4 + v), -0.14 + 0.62 * u)
        finer.cloth(m, throw, 24, 15, ORANGE, (0, 1, 0), 0.012)


def table_and_rug(m, fine, bev):
    m.box(-2.25, 0.35, F, F + 0.012, 0.62, 2.20, RUST, 0.004)
    m.box(-2.10, 0.20, F + 0.008, F + 0.016, 0.76, 2.06, CREAM, 0.0)
    m.box(-1.98, 0.08, F + 0.012, F + 0.02, 0.86, 1.96, BLUE, 0.0)
    for i in range(22 if fine else 0):
        for x in (-2.29, 0.39):
            m.box(min(x, x + 0.01) - 0.02, x + 0.02, F, F + 0.008, 0.64 + i * 0.07, 0.665 + i * 0.07, CREAM, 0)
    m.begin()
    yaw = 0.035
    m.obox((-0.95, F + 0.43, 1.45), (1.12, 0.065, 0.56), WOOD, yaw, bev * 2)
    for x in (-1.43, -0.47):
        for z in (1.25, 1.65):
            m.beam((x, F, z), (x + (0.02 if x < -1 else -0.02), F + 0.41, z), 0.05, 0.05, METAL, 0.008)
    m.obox((-0.95, F + 0.17, 1.45), (0.92, 0.025, 0.40), WOOD, yaw, 0.008)
    block("low_table", m.end())
    y = F + 0.4625
    books(m, -1.22, y, 1.42, 3, 0.3)
    mug(m, -0.68, y, 1.55, ORANGE, 9 if fine else 6)
    books(m, -1.05, F + 0.183, 1.46, 2, -0.2)
    m.lathe((-0.66, y, 1.33), [(0.07, 0.0), (0.13, 0.05), (0.14, 0.065)], BLUE_D, 9 if fine else 6, cap_top=CREAM)
    for i, (dx, dz) in enumerate(((0.0, 0.0), (0.05, 0.03), (-0.04, 0.04))):
        m.lathe((-0.66 + dx, y + 0.05, 1.33 + dz), [(0.02, 0.0), (0.035, 0.03), (0.015, 0.062)], ORANGE if i else RUST, 6)


def chair(m, name, cx, cz, yaw, fine, bev):
    m.begin()

    def at(x, y, z):
        return (cx + x * math.cos(yaw) + z * math.sin(yaw), F + y, cz - x * math.sin(yaw) + z * math.cos(yaw))
    m.obox(at(0, 0.45, 0), (0.44, 0.05, 0.42), WOOD, yaw, bev)
    m.pillow(at(0, 0.49, 0.01), (0.38, 0.06, 0.36), RUST, yaw=yaw, n=3)
    for x in (-0.18, 0.18):
        m.beam(at(x * 1.1, 0, 0.19), at(x, 0.43, 0.16), 0.04, 0.04, FRAME, 0.008)
        m.beam(at(x * 1.1, 0, -0.21), at(x, 0.88, -0.23), 0.04, 0.04, FRAME, 0.008)
    m.obox(at(0, 0.80, -0.225), (0.44, 0.13, 0.035), WOOD, yaw, bev)
    block(name, m.end())


def desk(m, fine, bev):
    n = 9 if fine else 6
    o = -3.80  # the desk was drawn around x=2.05 and stands here
    m.begin()
    m.box(1.35 + o, 2.75 + o, F + 0.72, F + 0.775, 2.16, 2.74, WOOD, bev)
    for x in (1.40, 2.70):
        for z in (2.21, 2.69):
            m.box(x + o - 0.025, x + o + 0.025, F, F + 0.72, z - 0.025, z + 0.025, METAL, 0.008)
    m.box(2.22 + o, 2.68 + o, F + 0.56, F + 0.72, 2.20, 2.72, BEAM, bev)
    m.box(2.40 + o, 2.50 + o, F + 0.63, F + 0.65, 2.18, 2.20, METAL, 0.004)
    block("desk", m.end())
    y = F + 0.775
    m.obox((1.90 + o, y + 0.004, 2.42), (0.30, 0.008, 0.22), CREAM, 0.2, 0)
    m.obox((1.98 + o, y + 0.011, 2.40), (0.21, 0.006, 0.29), (0.72, 0.64, 0.48), -0.12, 0)
    m.beam((1.88 + o, y + 0.022, 2.33), (2.07 + o, y + 0.022, 2.43), 0.012, 0.012, BLUE_D, 0)
    books(m, 1.55 + o, y, 2.57, 4, 0.1)
    mug(m, 2.20 + o, y, 2.33, BLUE, n)
    m.lathe((2.55 + o, y, 2.56), [(0.085, 0.0), (0.08, 0.025)], METAL, n)
    m.tube([(2.55 + o, y + 0.02, 2.56), (2.62 + o, y + 0.27, 2.60), (2.47 + o, y + 0.42, 2.50)], 0.011, METAL)
    m.lathe((2.43 + o, y + 0.34, 2.47), [(0.10, 0.0), (0.075, 0.07), (0.028, 0.12)], ORANGE, n)
    m.lathe((2.43 + o, y + 0.325, 2.47), [(0.045, 0.0), (0.055, 0.016)], WARM, n, "Glow")
    lamp("desk_lamp", (2.43 + o, round(y + 0.31, 3), 2.47), (2.55 + o, round(y + 0.04, 3), 2.50))
    plant(m, 1.47 + o, y, 2.30, 0.055, 11, 0.13, 0.16, fine)
    chair(m, "chair_desk", -1.90, 1.88, 0.22, fine, bev)
    chair(m, "chair_table", -0.04, 1.52, -1.66, fine, bev)


def kitchen(m, fine, bev):
    n = 9 if fine else 6
    z0, z1, top = -2.79, -2.18, F + 0.90
    m.begin()
    m.box(0.98, 3.78, F, F + 0.09, z0, z1 - 0.08, METAL, 0.006)
    m.box(0.96, 3.79, F + 0.09, top - 0.05, z0, z1 - 0.03, BLUE_D, bev)
    for i, x in enumerate((0.98, 1.54, 2.10, 2.66, 3.22)):
        m.box(x, x + 0.545, F + 0.11, top - 0.24, z1 - 0.03, z1 - 0.008, shade(BLUE, 0.12), bev)
        m.box(x, x + 0.545, top - 0.228, top - 0.065, z1 - 0.03, z1 - 0.008, shade(BLUE, 0.12), bev)
        for y in (top - 0.30, top - 0.145):
            m.box(x + 0.20, x + 0.345, y, y + 0.016, z1 - 0.008, z1 + 0.016, STEEL, 0.004)
    m.box(0.92, 3.80, top - 0.05, top, z0, z1 + 0.02, WOOD, bev)
    block("kitchen_counter", m.end())
    # sink and tap
    m.box(1.30, 1.90, top - 0.002, top + 0.012, -2.66, -2.28, STEEL, 0.005)
    m.box(1.34, 1.86, top + 0.008, top + 0.014, -2.62, -2.32, (0.05, 0.06, 0.07), 0)
    m.tube([(1.60, top, -2.70), (1.60, top + 0.27, -2.70), (1.60, top + 0.30, -2.62), (1.60, top + 0.27, -2.52), (1.60, top + 0.21, -2.51)], 0.014, STEEL)
    # hob with kettle and a pan
    m.box(2.50, 3.12, top, top + 0.015, -2.70, -2.26, METAL, 0.006)
    for x in (2.66, 2.96):
        m.lathe((x, top + 0.014, -2.47), [(0.11, 0.0), (0.10, 0.008)], (0.06, 0.06, 0.07), n)
    kx, ky = 2.66, top + 0.022
    m.lathe((kx, ky, -2.47), [(0.085, 0.0), (0.115, 0.05), (0.095, 0.13), (0.045, 0.165)], ORANGE, n)
    m.lathe((kx, ky + 0.165, -2.47), [(0.018, 0.0), (0.025, 0.02), (0.012, 0.035)], METAL, 6)
    m.tube([(kx - 0.08, ky + 0.12, -2.47), (kx - 0.09, ky + 0.22, -2.47), (kx, ky + 0.255, -2.47), (kx + 0.09, ky + 0.22, -2.47), (kx + 0.08, ky + 0.12, -2.47)], 0.009, METAL)
    m.beam((kx + 0.09, ky + 0.06, -2.47), (kx + 0.19, ky + 0.14, -2.47), 0.028, 0.028, ORANGE, 0.008)
    m.lathe((2.96, top + 0.022, -2.47), [(0.11, 0.0), (0.135, 0.05)], METAL, n, cap_top=(0.05, 0.05, 0.06))
    m.obox((3.13, top + 0.06, -2.36), (0.22, 0.018, 0.03), METAL, -0.5, 0.005)
    # board, bread, jars and a herb
    m.obox((2.20, top + 0.012, -2.42), (0.34, 0.024, 0.24), BEAM, 0.18, 0.008)
    m.pillow((2.20, top + 0.07, -2.43), (0.23, 0.11, 0.13), (0.45, 0.22, 0.06), yaw=0.4, n=3, puff=0.7)
    plant(m, 3.55, top, -2.50, 0.075, 12, 0.14, 0.2, fine)
    # hanging pans on a rail
    ry = F + 1.38
    m.box(2.45, 3.40, ry, ry + 0.018, -2.775, -2.755, METAL, 0.004)
    for x, r in ((2.62, 0.10), (2.95, 0.13), (3.24, 0.08)):
        m.box(x - 0.012, x + 0.012, ry - 0.19, ry + 0.01, -2.775, -2.76, METAL, 0.003)
        cy = ry - 0.19 - r
        ring = [(x + r * math.cos(6.283 * i / n), cy + r * math.sin(6.283 * i / n)) for i in range(n)]
        for i in range(n):
            p, q = ring[i], ring[(i + 1) % n]
            m.face([(p[0], p[1], -2.79), (q[0], q[1], -2.79), (q[0], q[1], -2.735), (p[0], p[1], -2.735)], METAL, "Solid", (x, cy, -2.77))
        m.face([(p[0], p[1], -2.735) for p in ring], (0.16, 0.07, 0.03) if r > 0.09 else METAL, "Solid", (x, cy, -2.77))
    # two open shelves with jars, plates and cups
    for y in (F + 1.50, F + 1.82):
        m.box(1.00, 2.42 if y < F + 1.6 else 3.60, y, y + 0.035, -2.80, -2.52, WOOD, bev)
        for x in (1.12, 2.28 if y < F + 1.6 else 3.45):
            m.beam((x, y - 0.14, -2.79), (x, y, -2.58), 0.025, 0.025, METAL, 0.004)
    fills = (ORANGE, CREAM, RUST, GREEN, (0.18, 0.09, 0.03))
    for y, xs in ((F + 1.535, (1.14, 1.31, 1.47, 2.06, 2.24)), (F + 1.855, (1.18, 1.36, 2.15, 2.33, 2.50, 3.30))):
        for x in xs:
            r, h = rng.uniform(0.05, 0.072), rng.uniform(0.1, 0.19)
            m.lathe((x, y, -2.66 + rng.uniform(-0.03, 0.03)), [(r, 0.0), (r, h * 0.8), (r * 0.7, h)], rng.choice(fills), n if fine else 5)
            m.lathe((x, y + h, -2.66), [(r * 0.75, 0.0), (r * 0.75, 0.022)], BEAM, 6)
    for i in range(5):
        m.lathe((1.78, F + 1.535 + i * 0.018, -2.65), [(0.085, 0.0), (0.12, 0.016)], CREAM, n)
    for x in (2.80, 2.93, 3.06):
        mug(m, x, F + 1.855, -2.65, rng.choice((BLUE, CREAM, ORANGE)), 7)
    hanging(m, 2.20, -1.95, LOFT - 0.06, F + 1.72, 0.15, "kitchen_lamp", (3.77, F + 1.30, 1.42), fine)


def entrance(m, fine, bev):
    m.box(3.76, 3.80, F + 1.62, F + 1.72, 0.96, 1.42, BEAM, 0.008)
    for z, col, length in ((1.06, ORANGE, 0.82), (1.30, BLUE_D, 0.95)):
        m.box(3.69, 3.77, F + 1.66, F + 1.69, z - 0.012, z + 0.012, METAL, 0.004)
        top = F + 1.66

        def coat(y0, y1, w0, w1, d0, d1):
            c = {}
            for j, (y, w, d) in enumerate(((y0, w0, d0), (y1, w1, d1))):
                for i, x in enumerate((3.755 - d, 3.755)):
                    for k, s in enumerate((-1, 1)):
                        c[(i, j, k)] = (x, y, z + s * w / 2)
            m.hexa(c, col, 0.02)
        coat(top - length, top - 0.16, 0.24, 0.20, 0.11, 0.13)
        coat(top - 0.16, top, 0.20, 0.07, 0.13, 0.06)
        for s in (-1, 1):
            m.beam((3.66, top - 0.17, z + s * 0.085), (3.65, top - 0.66, z + s * 0.125), 0.05, 0.065, col, 0.018)
    m.box(3.42, 3.79, F, F + 0.012, 0.96, 1.46, (0.10, 0.07, 0.05), 0.003)
    for x, z, yaw, col in ((3.57, 1.07, 1.45, BARK), (3.58, 1.20, 1.75, BARK), (3.60, 1.35, 1.5, GREEN)):
        m.obox((x, F + 0.06, z), (0.10, 0.09, 0.26), col, yaw, 0.03)
        m.obox((x + 0.05, F + 0.19, z), (0.10, 0.19, 0.11), col, yaw, 0.025)
        m.obox((x, F + 0.02, z), (0.11, 0.02, 0.27), METAL, yaw, 0.004)
    m.begin()
    m.box(3.74, 3.80, F + 1.22, F + 1.34, 1.385, 1.455, CREAM, 0.008)  # light switch
    m.end()


def corners(m, fine, bev):
    n = 9 if fine else 6
    for name, x, z, r, leaves, reach, height in (("plant_window", -2.90, 2.48, 0.16, 22, 0.34, 0.85), ("plant_bay", -2.55, -2.52, 0.14, 16, 0.30, 0.60)):
        plant(m, x, F, z, r, leaves, reach, height, fine)
        block(name, [x - 0.2, x + 0.2, F, F + 1.1, z - 0.2, z + 0.2])
    # floor lamp by the sofa
    lx, lz = -1.95, -0.80
    m.begin()
    m.lathe((lx, F, lz), [(0.15, 0.0), (0.13, 0.03)], METAL, n)
    m.box(lx - 0.012, lx + 0.012, F + 0.03, F + 1.45, lz - 0.012, lz + 0.012, METAL, 0.004)
    m.lathe((lx, F + 1.32, lz), [(0.19, 0.0), (0.12, 0.27)], CREAM, n)
    m.lathe((lx, F + 1.30, lz), [(0.12, 0.0), (0.15, 0.022)], WARM, n, "Glow")
    block("floor_lamp", m.end())
    lamp("floor_lamp", (lx, F + 1.27, lz), (lx, F + 1.0, lz))
    hanging(m, -0.95, 1.45, ceil_y(-0.95), F + 2.05, 0.23, "table_lamp", (3.77, F + 1.28, 1.42), fine)
    # pictures: own little drawings
    picture(m, lambda u, v, d: (0.20 + u, F + 1.50 + v, -2.80 + d), 0.80, 0.55, "lake")
    picture(m, lambda u, v, d: (-0.55 + u, F + 1.38 + v + u * 0.04, -2.80 + d), 0.34, 0.46, "pine")
    picture(m, lambda u, v, d: (-2.45 + u, F + 1.60 + v - u * 0.03, -2.80 + d), 0.42, 0.30, "fish")


def alcoves(m, fine, bev):
    """The built-in frames with curtains round the two places downstairs."""
    for name, side, z0, z1 in (("alcove_left", -1, -2.70, -0.70), ("alcove_right", 1, -2.10, -0.10)):
        def bx(a, b):  # distances out from the side wall
            return sorted((side * (3.80 - a), side * (3.80 - b)))
        for tag, a, b in (("a", z0 - 0.05, z0), ("b", z1, z1 + 0.05)):
            m.begin()
            for k in range(5 if fine else 1):
                wide = 0.93 / (5 if fine else 1)
                m.box(*bx(k * wide, (k + 1) * wide), F, F + 1.78 - rng.uniform(0, 0.008), a, b, shade(WOOD, 0.22), bev)
            block("%s_side_%s" % (name, tag), m.end())
        m.box(*bx(0.86, 0.96), F + 1.72, F + 1.88, z0 - 0.06, z1 + 0.06, BEAM, bev)
        m.box(*bx(0.0, 0.94), F + 1.80, F + 1.84, z0 - 0.05, z1 + 0.05, shade(WOOD), bev)
        x = side * (3.80 - 0.97)
        m.box(x - 0.008, x + 0.008, F + 1.69, F + 1.706, z0, z1, METAL, 0.003)
        # curtains drawn back to both ends, in soft folds
        for start, step, folds in ((z0 + 0.02, 1, 9), (z1 - 0.02, -1, 6)):
            n = folds if fine else 3
            wide = 0.047 * folds / n
            rows = (F + 1.70, F + 1.0, F + 0.72, F + 0.12) if fine else (F + 1.70, F + 0.12)
            pinch = (1.0, 0.82, 0.70, 0.95) if fine else (1.0, 1.0)
            grid = [[(x + (0.035 if k % 2 else -0.02) * (0.5 if r == 2 else 1.0), y + (rng.uniform(-0.02, 0.02) if r == 3 else 0),
                      start + step * k * wide * pinch[r]) for k in range(n + 1)] for r, y in enumerate(rows)]
            col = ORANGE if side < 0 else BLUE
            flat = Model("drape") if m.fine else m
            if m.fine:
                finer.curtain(m, x, side, start, step, wide * n, rows, pinch, col, folds)
            for r in range(len(rows) - 1):
                for k in range(n):
                    q = [grid[r][k], grid[r][k + 1], grid[r + 1][k + 1], grid[r + 1][k]]
                    c = shade(col, 0.2)
                    for tri in (q[:3], [q[0], q[2], q[3]]):
                        flat.face(tri, c, "Solid", (x - side, F + 1, start))
                        flat.face([(p[0] + side * 0.004, p[1], p[2]) for p in tri], c, "Solid", (x + side, F + 1, start))


def loft(m, fine, bev):
    y = LOFT
    m.box(-0.62, 0.62, y, y + 0.012, -2.05, -0.55, RUST, 0.004)
    m.box(-0.50, 0.50, y + 0.008, y + 0.016, -1.93, -0.67, CREAM, 0)
    m.begin()
    m.box(0.65, 1.33, y, y + 0.40, -2.74, -2.30, BEAM, bev * 2)
    m.box(0.63, 1.35, y + 0.40, y + 0.46, -2.76, -2.28, WOOD, bev)
    for x in (0.78, 1.18):
        m.box(x - 0.02, x + 0.02, y + 0.02, y + 0.47, -2.77, -2.27, METAL, 0.004)
    block("chest", m.end())
    books(m, 0.90, y + 0.46, -2.52, 3, -0.3)
    plant(m, -3.20, y, -0.45, 0.09, 12, 0.18, 0.25, fine)
    plant(m, 3.25, y, -2.45, 0.09, 9, 0.16, 0.22, fine)


def build_room(lod=0):
    blocks.clear()
    lamps.clear()
    rng.seed(21)
    m = Model("CabinRoom")
    fine = lod == 0
    bev = 0.012 if fine else 0.0
    for part in (stairs, stove, sofa, table_and_rug, desk, kitchen, entrance, corners, alcoves, loft):
        part(m, fine, bev)
    if m.fine:
        finer.furnishings(m, sys.modules[__name__])
    return m


def plan():
    """Call after build_room(0): furniture boxes and lamps come from the meshes."""
    def box(name, x0, x1, y0, y1, z0, z1):
        return dict(zip(("name", "x0", "x1", "y0", "y1", "z0", "z1"), (name, x0, x1, round(y0, 3), round(y1, 3), z0, z1)))

    def floor(name, x0, x1, z0, z1, y):
        return {"name": name, "x0": round(x0, 3), "x1": round(x1, 3), "z0": z0, "z1": z1, "y": round(y, 3)}

    from places import LAMP, SWITCH, SIZE, PILLOW_END, TOP

    def turned(px, pz, yaw, p):
        c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        return (round(px + p[0] * c + p[2] * s, 3), round(pz - p[0] * s + p[2] * c, 3))

    places, extra = [], []
    for name, y, x, z, yaw in PLACES:
        ax, az = turned(x, z, yaw, (SIZE[0] / 2, 0, SIZE[2] / 2))
        bx, bz = turned(x, z, yaw, (-SIZE[0] / 2, 0, -SIZE[2] / 2))
        b = box(name, round(min(ax, bx), 3), round(max(ax, bx), 3), y, y + SIZE[1], round(min(az, bz), 3), round(max(az, bz), 3))
        lie, head, lp, sw = (turned(x, z, yaw, p) for p in ((0, 0, 0), (PILLOW_END, 0, 0), LAMP, SWITCH))
        places.append({"name": name, "x": x, "y": round(y, 3), "z": z, "yaw": yaw, "box": b,
                       "lie": {"x": lie[0], "y": round(y + TOP + 0.1, 3), "z": lie[1], "headX": head[0], "headZ": head[1]},
                       "lamp": {"x": lp[0], "y": round(y + LAMP[1], 3), "z": lp[1]},
                       "switch": {"x": sw[0], "y": round(y + SWITCH[1], 3), "z": sw[1]}})
        extra.append(b)
    stools = []
    for i, (x, z) in enumerate(STOOLS):
        stools.append({"name": "stool_%d" % (i + 1), "x": x, "y": round(F, 3), "z": z, "yaw": 0})
        extra.append(box("stool_%d" % (i + 1), round(x - 0.18, 3), round(x + 0.18, 3), F, F + 0.46, round(z - 0.18, 3), round(z + 0.18, 3)))

    low, high = 0.0, ceil_y(0)
    walls = [
        box("wall_front", -4.03, 4.03, low, high, 2.80, 3.03),
        box("wall_back_a", -4.0, -1.95, low, LOFT, -3.03, -2.80),
        box("wall_back_b", -1.0, 4.0, low, LOFT, -3.03, -2.80),
        box("wall_back_over_kitchen", -1.95, -1.0, 2.70, LOFT, -3.03, -2.80),
        box("sill_under_kitchen", -1.95, -1.0, low, 0.45, -3.03, -2.80),
        box("wall_back_loft_a", -4.0, -0.45, LOFT, high, -3.03, -2.80),
        box("wall_back_loft_b", 0.45, 4.0, LOFT, high, -3.03, -2.80),
        box("wall_back_over_bedroom", -0.45, 0.45, 4.75, high, -3.03, -2.80),
        box("wall_left_a", -4.03, -3.80, low, high, -3.0, -0.55),
        box("wall_left_b", -4.03, -3.80, low, high, 0.40, 3.0),
        box("wall_left_over_reading", -4.03, -3.80, 2.70, high, -0.55, 0.40),
        box("sill_under_reading", -4.03, -3.80, low, 0.45, -0.55, 0.40),
        box("wall_right_back", 3.80, 4.03, low, high, -3.0, DOOR["z0"]),
        box("wall_right_front", 3.80, 4.03, low, high, DOOR["z1"], 3.0),
        box("loft_low_left", -3.8, -1.50, LOFT + 1.30, high, -2.8, 0.0),
        box("loft_low_right", 1.50, 3.8, LOFT + 1.30, high, -2.8, 0.0),
        box("loft_post_mid", 0.29, 0.43, F, LOFT - 0.24, -0.16, -0.02),
        box("door_bench", DOOR_BENCH[0], DOOR_BENCH[1], DECK_Y, DECK_Y + 0.93, DOOR_BENCH[2], DOOR_BENCH[3]),
        box("wood_pile", WOOD_PILE[0], WOOD_PILE[1] + 0.03, 0.0, 0.97, WOOD_PILE[2], WOOD_PILE[3]),
        box("deck_rail", -4.23, -4.07, DECK_Y, DECK_Y + 1.05, 3.04, 6.82),
        box("bench", -3.48, -1.72, DECK_Y, DECK_Y + 0.93, 3.55, 4.11),
    ]
    floors = [floor("cabin", -3.8, 3.8, -2.8, 2.8, F), floor("doorway", 3.6, 4.1, DOOR["z0"], DOOR["z1"], F),
              floor("deck", -4.2, 5.4, 3.03, 6.8, DECK_Y), floor("deck_walk", 4.03, 5.4, 0.6, 3.03, DECK_Y)]
    floors += [floor("deck_step_%d" % (i + 1), x0, x1, z0, z1, y) for i, (x0, x1, z0, z1, y) in enumerate(reversed(DECK_STEPS))]
    floors += [floor("stair_%d" % (i + 1), x0, x1, 0.04, 0.87, y) for i, (x0, x1, y) in enumerate(TREADS)]
    floors += [floor("landing", LANDING[0], LANDING[1], -0.02, LANDING[3], LOFT), floor("loft", -3.8, 3.8, -2.8, 0.0, LOFT)]
    openings, plugs = [], []
    for name, wall, u0, u1, v0, v1 in OPENINGS:
        b = box(name, u0, u1, v0, v1, -3.03, -2.80) if wall == "back" else box(name, -4.03, -3.80, v0, v1, u0, u1)
        openings.append(b)
        plugs.append(dict(b, name=PLUG_NAMES[name], model=PLUG_NAMES[name], closes=name))
        floors.append(floor("sill_" + name, b["x0"], b["x1"], b["z0"] - 0.02, b["z1"] + 0.05 if wall == "back" else b["z1"], v0)
                      if wall == "back" else floor("sill_" + name, -4.05, -3.75, u0, u1, v0))
    for name, x0, x1, y1, z0 in BEHIND:
        plugs.append(dict(box("plug_%s_back" % name, x0, x1, 0.0, y1, z0, -3.03), model="CabinPlugBack", closes="kitchen"))
    return {
        "openings": openings, "plugs": plugs,
        "space": "Unity axes, metres, origin of CabinShell/CabinRoom/CabinDeck: x right, y up, z forward to the lake",
        "walker": {"eye": 1.65, "radius": 0.3, "maxStep": 0.42},
        "rule": "Ground is y=0. A floor or box more than maxStep above the feet and lower than the eye blocks.",
        "floors": floors, "walls": walls, "furniture": list(blocks) + extra,
        "places": places, "placeModels": ["CabinBed", "CabinNookReading", "CabinNookPlants", "CabinNookStore"],
        "stools": stools,
        "door": {"model": "CabinDoor", "x": DOOR_HINGE[0], "y": DOOR_HINGE[1], "z": DOOR_HINGE[2],
                 "width": round(DOOR["z1"] - DOOR["z0"], 3), "height": DOOR["h"], "leafRunsTowards": "-z",
                 "opens": "inwards", "openYawDegrees": -100,
                 "closedBox": box("door", 3.87, 3.94, F, F + DOOR["h"], DOOR["z0"], DOOR["z1"])},
        "stairs": {"bottom": {"x": 3.5, "y": F, "z": 0.45}, "top": {"x": 0.8, "y": round(LOFT, 3), "z": -0.4},
                   "steps": len(TREADS) + 1, "rise": 0.23, "run": 0.25, "width": 0.8},
        "sit": [{"name": "sofa_left", "x": -1.40, "y": round(F + 0.45, 3), "z": 0.10, "yaw": 0},
                {"name": "sofa_right", "x": -0.50, "y": round(F + 0.45, 3), "z": 0.10, "yaw": 0},
                {"name": "chair_desk", "x": -1.90, "y": round(F + 0.51, 3), "z": 1.88, "yaw": 13},
                {"name": "chair_table", "x": -0.04, "y": round(F + 0.51, 3), "z": 1.52, "yaw": -95}]
               + [{"name": s["name"], "x": s["x"], "y": round(F + 0.46, 3), "z": s["z"], "yaw": 0} for s in stools]
               + [{"name": "door_bench", "x": 4.24, "y": round(DECK_Y + 0.47, 3), "z": 1.02, "yaw": 90},
                  {"name": "deck_bench", "x": -2.60, "y": round(DECK_Y + 0.48, 3), "z": 3.90, "yaw": 4}],
        "lamps": list(lamps) + [
            {"name": "door_lamp", "x": 4.20, "y": round(F + 1.87, 3), "z": 1.28, "switch": {"x": 3.77, "y": round(F + 1.28, 3), "z": 1.42}},
            {"name": "deck_lantern", "x": 5.12, "y": round(DECK_Y + 0.15, 3), "z": 6.45, "switch": {"x": 5.12, "y": round(DECK_Y + 0.27, 3), "z": 6.45}}],
        "stove": {"x": -2.90, "y": round(F + 0.5, 3), "z": 1.30, "chimneyTop": [-3.15, round(ceil_y(-3.15) + 2.0, 3), 1.30]},
    }
