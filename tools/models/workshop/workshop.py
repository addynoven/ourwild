"""WorkshopShell, Workshop1..3 and PlanWorkshop.json (docs/adventure-parts.md, chapter 1).
The cabin's origin; Unity axes. Plain Python: python3 -B tools/models/workshop/workshop.py writes and walks the plan.
house.py is a copy of the cabin's shell.py (board walls, frames, and the house behind the previews)."""
import json
import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from geo import Model, rng, shade
from house import (F, TIMBER, TRIM, LIGHT, FLOOR, BEAM, FRAME, METAL, ROOF, PLINTH, cuts, slab, frame, pane,
                   vertical_boards, lining)

BLUE = (0.028, 0.060, 0.135)
ORANGE = (0.55, 0.16, 0.025)
RUST = (0.27, 0.060, 0.018)
WOOD = (0.31, 0.155, 0.062)
RAW = (0.50, 0.31, 0.14)
ROPE = (0.42, 0.31, 0.15)
STEEL = (0.22, 0.24, 0.28)
STONE = (0.080, 0.085, 0.105)
WARM = (1.0, 0.60, 0.24)

X0, X1, Z0, Z1 = 1.0, 5.5, -7.0, -3.03
CEIL, TOP = 2.70, 2.85
# walls, floor and ceiling run on behind each other, into the Kitchen's wall (x = 1) and the house (z = -3),
# so that no night shows at a joint
LAP, INTO_KITCHEN, INTO_HOUSE = 0.06, 0.90, -2.97
IN_X, IN_Z0, IN_Z1 = 5.30, -6.80, -3.23  # inner faces of the right, back and front walls
RIGHT_WIN = (-6.00, -4.10, 1.55, 2.45)
FRONT_WIN = (4.35, 5.05, 1.50, 2.40)

blocks, lamps, sits = [], [], []


def block(step, name, b):
    blocks.append(dict(zip(("name", "x0", "x1", "y0", "y1", "z0", "z1"), (name, *b)), step=step))


def lamp(step, name, pos, switch):
    e = {"name": name, "x": pos[0], "y": pos[1], "z": pos[2], "switch": {"x": switch[0], "y": switch[1], "z": switch[2]}}
    if step:
        e["step"] = step
    lamps.append(e)


def back(u, v, w): return (u, v, Z0 + 0.035 + w * 0.825)
def right(u, v, w): return (X1 - 0.035 - w * 0.825, v, u)
def front(u, v, w): return (u, v, Z1 - 0.035 - w * 0.825)


def build_shell(lod=0):
    rng.seed(31)
    m = Model("WorkshopShell")
    fine = lod == 0
    bev = 0.012 if fine else 0.0
    step = 0.21 if fine else 9.0
    top = lambda u: CEIL
    for P, a, b, inner, holes in ((back, INTO_KITCHEN, X1, (INTO_KITCHEN, IN_X + LAP), []),
                                 (right, Z0 + LAP, Z1, (IN_Z0 - LAP, IN_Z1 + LAP), [RIGHT_WIN]),
                                 (front, 4.03, IN_X + 0.1, (4.03, IN_X + LAP), [FRONT_WIN])):
        vertical_boards(m, P, a, b, top, holes, TIMBER, step, bev, fine)
        if fine:
            lining(m, P, *inner, top, holes, LIGHT, 0.21, bev)
        else:
            lining(m, P, *inner, top, holes, LIGHT, 9.0, 0.0)
        for o in holes:
            frame(m, P, o, TRIM, bars=((o[0] + o[1]) / 2,) if fine else ())
            pane(m, P, o)
    # corner posts, wholly behind the inner faces
    for x0, x1, z0, z1 in ((IN_X + 0.02, X1, Z0, IN_Z0 - 0.02), (IN_X + 0.02, X1, IN_Z1 + 0.02, Z1), (X0, X0 + 0.2, Z0, IN_Z0 - 0.02)):
        m.box(x0, x1, F - 0.18, CEIL, z0, z1, FRAME, bev)
    m.box(4.03, 4.10, F - 0.18, CEIL, -3.09, Z1, TIMBER, 0)  # between the front wall and the house's corner
    # floor, and a stone plinth under it
    zs = cuts(IN_Z0, Z1, [], 0.20 if fine else 9)
    for a, b in zip(zs, zs[1:]):
        m.box(X0, IN_X + LAP, F - 0.08, F, a - (LAP if a == zs[0] else 0), b, shade(FLOOR, 0.18), bev * 0.6, skip=((1, 0),))
    # under the joints, a few mm below the floors they meet: towards the Kitchen and into the house
    m.box(0.80, X0 + LAP, F - 0.09, F - 0.004, IN_Z0 - LAP, INTO_HOUSE, FLOOR, 0)
    m.box(X0 + LAP, 4.06, F - 0.09, F - 0.006, -3.10, INTO_HOUSE, FLOOR, 0)
    for axis, fixed, a, b in (("x", Z0 + 0.10, X0, X1), ("z", X1 - 0.10, Z0 + 0.2, Z1)):
        u = a
        while u < b - 0.05:
            v = min(b, u + (rng.uniform(0.36, 0.66) if fine else 9))
            h = rng.uniform(0.30, 0.46)
            if axis == "x":
                m.box(u + 0.01, v - 0.01, 0.0, h, fixed - 0.09, fixed + 0.07, shade(PLINTH, 0.3), bev * 3, jit=0.015 * fine, skip=((1, 0),))
            else:
                m.box(fixed - 0.07, fixed + 0.09, 0.0, h, u + 0.01, v - 0.01, shade(PLINTH, 0.3), bev * 3, jit=0.015 * fine, skip=((1, 0),))
            u = v
    # ceiling boards, beams, flat roof with a dark metal edge
    xs = cuts(X0, IN_X, [], 0.30 if fine else 9)
    for a, b in zip(xs, xs[1:]):
        a, b = INTO_KITCHEN if a == xs[0] else a, b + (LAP if b == xs[-1] else 0)
        m.box(a, b, CEIL, CEIL + 0.04, IN_Z0 - LAP, IN_Z1 + LAP, shade(LIGHT, 0.10), bev * 0.5, skip=((1, 1),))
    m.box(INTO_KITCHEN, 4.06, CEIL, CEIL + 0.04, IN_Z1 + LAP, INTO_HOUSE, LIGHT, 0, skip=((1, 1),))  # along the house
    if fine:
        for x in (2.1, 3.6, 4.9):
            m.box(x - 0.06, x + 0.06, CEIL - 0.07, CEIL, IN_Z0 - LAP, INTO_HOUSE if x < 4 else IN_Z1 + LAP, BEAM, bev)
    m.box(X0, X1, CEIL + 0.04, TOP - 0.03, Z0, Z1, ROOF, bev)
    for b in ((X0, X1, Z0, Z0 + 0.09), (X1 - 0.09, X1, Z0 + 0.09, Z1), (4.03, X1 - 0.09, Z1 - 0.09, Z1)):
        m.box(b[0], b[1], TOP - 0.05, TOP, b[2], b[3], METAL, bev)
    # a warm lamp on the front, towards the deck walk
    m.box(5.14, 5.24, 2.05, 2.30, -3.03, -2.97, METAL, 0.008)
    m.box(5.155, 5.225, 2.09, 2.24, -2.97, -2.93, WARM, 0.008, "Glow")
    return m


# ---------------------------------------------------------------- furniture

def hang(m, x, z, y, fine, shaded=True):
    m.box(x - 0.006, x + 0.006, y + 0.10, CEIL, z - 0.006, z + 0.006, METAL, 0)
    n = 9 if fine else 6
    if shaded:
        m.lathe((x, y, z), [(0.17, 0.0), (0.12, 0.08), (0.035, 0.13)], METAL, n)
    m.lathe((x, y - 0.05, z), [(0.035, 0.0), (0.05, 0.035), (0.02, 0.07)], WARM, n, "Glow")


def hammer(m, x, y, z, s=1.0, wall=True):
    d = (0, -0.26 * s, 0) if wall else (0.26 * s, 0, 0)
    end = (x + d[0], y + d[1], z + d[2])
    m.beam((x, y, z), end, 0.028, 0.028, RAW, 0.006)
    m.box(x - (0.075 if wall else 0.035), x + (0.075 if wall else 0.035), y - 0.035, y + 0.035, z - (0.025 if wall else 0.075), z + (0.025 if wall else 0.075), STEEL, 0.008)


def saw(m, x, y, z):
    """Hangs flat on the back wall."""
    pts = [(x - 0.03, y - 0.02, z), (x + 0.07, y - 0.02, z)]
    for i in range(7):
        pts.append((x + 0.075 - i * 0.008, y - 0.10 - i * 0.06, z))
        pts.append((x + 0.095 - i * 0.008, y - 0.13 - i * 0.06, z))
    pts += [(x + 0.01, y - 0.52, z), (x - 0.03, y - 0.50, z)]
    m.face(pts, STEEL, "Solid", (x, y - 0.25, z - 1))
    m.box(x - 0.06, x + 0.10, y - 0.02, y + 0.09, z - 0.015, z + 0.02, WOOD, 0.012)


def toolbox(m, x, z, fine):
    m.box(x - 0.30, x + 0.30, F, F + 0.03, z - 0.16, z + 0.16, RUST, 0.008)
    for dz in (-0.16, 0.14):
        m.box(x - 0.30, x + 0.30, F + 0.03, F + 0.22, z + dz, z + dz + 0.02, shade(RUST, 0.2), 0.008)
    for dx in (-0.30, 0.28):
        m.box(x + dx, x + dx + 0.02, F + 0.03, F + 0.32, z - 0.14, z + 0.14, shade(RUST, 0.2), 0.008)
    m.box(x - 0.29, x + 0.29, F + 0.28, F + 0.31, z - 0.015, z + 0.015, RAW, 0.008)
    hammer(m, x - 0.18, F + 0.17, z - 0.05, 1.3, False)
    m.beam((x - 0.2, F + 0.08, z + 0.06), (x + 0.22, F + 0.33, z + 0.08), 0.03, 0.03, STEEL, 0.006)
    m.beam((x + 0.10, F + 0.06, z - 0.08), (x + 0.20, F + 0.30, z - 0.10), 0.05, 0.02, WOOD, 0.006)


def chopping_block(m, x, z, fine):
    n = 11 if fine else 7
    m.lathe((x, F, z), [(0.28, 0.0), (0.24, 0.08), (0.23, 0.46)], (0.085, 0.048, 0.028), n, cap_top=RAW, wob=0.05)
    m.beam((x + 0.04, F + 0.50, z), (x + 0.36, F + 0.80, z + 0.10), 0.038, 0.05, RAW, 0.01)
    m.obox((x + 0.03, F + 0.52, z - 0.005), (0.09, 0.14, 0.032), STEEL, -0.3, 0.008, tilt=0.0)
    for i in range(5 if fine else 2):
        a = i * 1.3
        m.obox((x + 0.33 * math.cos(a), F + 0.045, z + 0.33 * math.sin(a)), (0.24, 0.085, 0.10), shade(RAW, 0.25), a, 0.02)


def rough_bench(m, fine):
    bev = 0.012 if fine else 0.0
    for i, z in enumerate((-6.74, -6.54, -6.34)):
        m.box(2.30 + rng.uniform(-0.06, 0.06), 3.70 + rng.uniform(-0.08, 0.1), F + 0.80, F + 0.855 - i * 0.008, z, z + 0.18, shade((0.22, 0.13, 0.065), 0.3), bev, jit=0.008)
    for x in (2.42, 3.55):
        for z in (-6.70, -6.24):
            m.beam((x + rng.uniform(-0.05, 0.05), F, z), (x, F + 0.80, z), 0.08, 0.08, BEAM, bev)
    m.beam((2.42, F + 0.2, -6.24), (3.55, F + 0.62, -6.24), 0.03, 0.08, BEAM, bev)


def workbench(m, fine):
    bev = 0.014 if fine else 0.0
    for z in (-6.78, -6.56, -6.34):
        m.box(2.05, 3.95, F + 0.80, F + 0.89, z, z + 0.215, shade(WOOD, 0.14), bev)
    for x in (2.15, 3.85):
        for z in (-6.70, -6.22):
            m.box(x - 0.06, x + 0.06, F, F + 0.80, z - 0.06, z + 0.06, BEAM, bev)
        m.box(x - 0.03, x + 0.03, F + 0.14, F + 0.22, -6.70, -6.22, BEAM, bev)
    m.box(2.15, 3.85, F + 0.20, F + 0.24, -6.74, -6.20, WOOD, bev)
    m.box(2.15, 3.85, F + 0.66, F + 0.80, -6.72, -6.66, BEAM, bev)
    # the vice at the front left
    for z in (-6.12, -6.02):
        m.box(2.22, 2.50, F + 0.74, F + 0.93, z, z + 0.055, STEEL, 0.012)
    m.beam((2.36, F + 0.80, -6.12), (2.36, F + 0.80, -5.92), 0.045, 0.045, METAL, 0.008)
    m.beam((2.25, F + 0.84, -5.93), (2.47, F + 0.76, -5.93), 0.02, 0.02, STEEL, 0.004)
    # work left on top
    m.obox((3.10, F + 0.915, -6.38), (0.70, 0.05, 0.14), RAW, 0.12, bev)
    m.obox((3.55, F + 0.93, -6.55), (0.22, 0.08, 0.09), STEEL, -0.3, 0.012)
    hammer(m, 2.75, F + 0.915, -6.62, 1.0, False)
    for i in range(6 if fine else 0):
        m.obox((2.6 + i * 0.19, F + 0.005, -5.95 + rng.uniform(-0.15, 0.1)), (0.09, 0.008, 0.035), RAW, rng.uniform(0, 3), 0)


def tool_wall(m, fine):
    z = IN_Z0
    m.box(2.05, 3.95, F + 1.05, F + 1.86, z, z + 0.025, shade(BEAM), 0.008)
    for y in (F + 1.80, F + 1.36):
        m.box(2.10, 3.90, y, y + 0.03, z + 0.025, z + 0.05, FRAME, 0.004)
    f = z + 0.055
    for i, x in enumerate((2.20, 2.44, 2.68)):
        hammer(m, x, F + 1.77, f, 1.0 - i * 0.16)
    saw(m, 2.93, F + 1.72, f)
    saw(m, 3.18, F + 1.72, f)
    if not fine:
        return
    for i in range(5):
        x, l = 3.42 + i * 0.11, 0.13 + i * 0.018
        m.box(x - 0.018, x + 0.018, F + 1.68, F + 1.78, f - 0.015, f + 0.015, (RUST, ORANGE)[i % 2], 0.008)
        m.box(x - 0.009, x + 0.009, F + 1.68 - l, F + 1.68, f - 0.008, f + 0.008, STEEL, 0.003)
    for i in range(6):  # spanners, smallest last
        x, l = 2.20 + i * 0.13, 0.24 - i * 0.022
        m.box(x - 0.012, x + 0.012, F + 1.32 - l, F + 1.32, f - 0.008, f + 0.008, STEEL, 0.004)
        for y in (F + 1.32, F + 1.32 - l):
            m.box(x - 0.03, x + 0.03, y - 0.016, y + 0.016, f - 0.008, f + 0.008, STEEL, 0.006)
    for i in range(4):  # clamps
        x = 3.12 + i * 0.2
        m.tube([(x + 0.07, F + 1.32, f), (x, F + 1.32, f), (x, F + 1.10, f), (x + 0.07, F + 1.10, f)], 0.011, ORANGE)


def coil(m, x, y, z, r, fine):
    n = 12 if fine else 7
    for k in range(3 if fine else 1):
        rr = r - k * 0.022
        m.tube([(x + rr * math.cos(6.283 * i / n), y + k * 0.022, z + rr * math.sin(6.283 * i / n)) for i in range(n + 1)], 0.014, shade(ROPE, 0.15))


def shelves(m, fine):
    bev = 0.012 if fine else 0.0
    for x in (1.35, 2.35, 3.35):
        for z in (IN_Z1 + 0.14, -3.07):  # the main house is the wall here
            m.box(x - 0.03, x + 0.03, F, F + 1.85, z - 0.03, z + 0.03, FRAME, bev)
    for y in (F + 0.10, F + 0.72, F + 1.30, F + 1.80):
        m.box(1.30, 3.40, y, y + 0.045, -3.52, -3.05, shade(WOOD, 0.15), bev)
    for i in range(9 if fine else 3):  # planks, end on
        x = 1.45 + (i % 3) * 0.20 + rng.uniform(-0.02, 0.02)
        y = F + 0.145 + (i // 3) * 0.075
        m.box(x, x + 0.18, y, y + 0.07, -3.55 + rng.uniform(-0.03, 0.03), -3.08, shade(RAW, 0.22), bev * 0.6)
    for x, y in ((2.62, F + 0.77), (3.08, F + 0.77), (1.62, F + 1.35)):
        coil(m, x, y, -3.30, 0.17, fine)
    for x, col, w in ((1.55, BLUE, 0.30), (1.95, RUST, 0.26)):
        m.box(x - w / 2, x + w / 2, F + 0.765, F + 0.96, -3.46, -3.10, col, bev * 2)
    n = 8 if fine else 5
    for i, x in enumerate((2.15, 2.36, 2.56, 2.90, 3.14) if fine else ()):
        m.lathe((x, F + 1.345, -3.28), [(0.07, 0.0), (0.07, 0.12 + 0.02 * (i % 3)), (0.045, 0.16 + 0.02 * (i % 3))], (ORANGE, STEEL, BLUE, RUST, STEEL)[i], n)
    for i in range(5):
        m.box(1.45 + i * 0.36, 1.72 + i * 0.36, F + 1.845, F + 1.845 + rng.uniform(0.10, 0.22), -3.46, -3.10, shade(RAW if i % 2 else BEAM, 0.2), bev)


def drawers(m, fine):
    bev = 0.012 if fine else 0.0
    m.box(1.14, 1.94, F, F + 0.92, IN_Z0, -6.28, BEAM, bev)
    m.box(1.11, 1.97, F + 0.92, F + 0.97, IN_Z0, -6.24, WOOD, bev)
    for row in range(4 if fine else 0):
        for col in range(2):
            x, y = 1.16 + col * 0.39, F + 0.07 + row * 0.21
            m.box(x, x + 0.37, y, y + 0.19, -6.28, -6.255, shade(WOOD, 0.18), bev)
            m.box(x + 0.13, x + 0.24, y + 0.10, y + 0.13, -6.255, -6.232, METAL, 0.004)
    m.box(1.25, 1.62, F + 0.97, F + 1.12, -6.70, -6.45, BLUE, bev * 2)
    coil(m, 1.75, F + 0.99, -6.52, 0.12, fine)


def forge(m, fine):
    bev = 0.014 if fine else 0.0
    for i, y in enumerate((F, F + 0.24, F + 0.48)):
        x = 4.35 - (i % 2) * 0.02
        while x < 5.24:
            w = min(0.30 + rng.uniform(-0.04, 0.06), 5.28 - x)
            m.box(x, x + w - 0.012, y, y + 0.23, IN_Z0, -6.10 + rng.uniform(-0.015, 0.015), shade(STONE, 0.3), bev * 2)
            x += w
    for x0, x1, z0, z1 in ((4.33, 5.30, -6.18, -6.08), (4.33, 4.43, IN_Z0, -6.18), (5.20, 5.30, IN_Z0, -6.18)):
        m.box(x0, x1, F + 0.70, F + 0.80, z0, z1, METAL, bev)
    for i in range(34 if fine else 8):  # coals
        x, z = rng.uniform(4.50, 5.12), rng.uniform(-6.66, -6.24)
        hot = rng.random() < 0.6 and abs(x - 4.8) < 0.25
        col = rng.choice(((1.0, 0.30, 0.03), (1.0, 0.55, 0.08), (0.7, 0.10, 0.01))) if hot else (0.012, 0.010, 0.010)
        m.obox((x, F + 0.73 + (0.03 if hot else 0), z), (0.11, 0.06, 0.09), col, rng.uniform(0, 3), 0.018, "Glow" if hot else "Solid")
    for x, h in ((4.68, 0.14), (4.80, 0.20), (4.93, 0.12)):
        m.face([(x - 0.05, F + 0.77, -6.45), (x + 0.05, F + 0.77, -6.45), (x + 0.012, F + 0.77 + h, -6.46), (x - 0.02, F + 0.77 + h * 0.6, -6.45)], (1.0, 0.45, 0.05), "Glow", (x, F, -8))
    # hood and flue
    c = {}
    for i in (0, 1):
        for k in (0, 1):
            c[(i, 0, k)] = ((4.33, 5.30)[i], F + 1.32, (IN_Z0, -6.08)[k])
            c[(i, 1, k)] = ((4.66, 4.98)[i], F + 1.72, (IN_Z0, -6.48)[k])
    m.hexa(c, (0.035, 0.038, 0.048), bev)
    m.box(4.31, 5.32, F + 1.28, F + 1.34, -6.10, -6.05, METAL, bev)
    for x in (4.36, 5.27):
        m.box(x - 0.015, x + 0.015, F + 0.80, F + 1.32, -6.11, -6.08, METAL, 0)
    m.lathe((4.82, F + 1.72, -6.64), [(0.10, 0.0), (0.10, CEIL - F - 1.72)], METAL, 9 if fine else 6)
    # anvil on a stump, and the water bucket
    n = 10 if fine else 6
    m.lathe((4.85, F, -5.62), [(0.17, 0.0), (0.15, 0.42)], (0.085, 0.048, 0.028), n, cap_top=RAW, wob=0.05)
    m.box(4.75, 4.95, F + 0.42, F + 0.48, -5.72, -5.52, METAL, bev)
    m.box(4.80, 4.90, F + 0.48, F + 0.58, -5.67, -5.57, METAL, bev)
    m.box(4.72, 5.00, F + 0.58, F + 0.66, -5.71, -5.53, STEEL, bev)
    c = {(i, j, k): ((4.72, 4.53)[i], (F + 0.58 if i == 0 else F + 0.625) + j * (0.08 if i == 0 else 0.028), -5.62 + (k - 0.5) * (0.15 if i == 0 else 0.025))
         for i in (0, 1) for j in (0, 1) for k in (0, 1)}
    m.hexa(c, STEEL, 0.006)


def boat(m, fine):
    """A small rowing boat on two trestles, planked halfway up; the ribs still stand bare above."""
    bev = 0.012 if fine else 0.0
    cx, cz, base = 3.05, -4.70, F + 0.52
    for x in (cx - 0.44, cx + 0.44):
        m.box(x - 0.05, x + 0.05, F + 0.44, F + 0.52, cz - 0.34, cz + 0.34, BEAM, bev)
        for s in (-1, 1):
            for dx in (-0.14, 0.14):
                m.beam((x + dx, F, cz + s * 0.33), (x + dx * 0.15, F + 0.45, cz + s * 0.24), 0.05, 0.05, BEAM, bev * 0.6)
    n = 8 if fine else 4

    def point(t, h):
        """t from bow to stern (-1..1), h from keel to rim (0..1); half width and height."""
        full = max(0.04, 1 - abs(t) ** 2.4)
        return (cx + t * 0.78, base + 0.05 * t * t + h * (0.36 + 0.10 * t * t), 0.40 * full * math.sin(h * math.pi / 2) ** 0.8)

    for s in (-1, 1):
        for row, (h0, h1) in enumerate(((0.0, 0.22), (0.22, 0.43), (0.43, 0.62))):
            col = shade(RAW, 0.2)
            for i in range(n):
                t0, t1 = -1 + 2 * i / n, -1 + 2 * (i + 1) / n
                if row == 2 and s > 0 and t0 >= 0.0:  # the last plank is only half on
                    continue
                c = {}
                for a, t in enumerate((t0, t1)):
                    for b, h in enumerate((h0, h1)):
                        x, y, w = point(t, h)
                        for k in (0, 1):
                            c[(a, b, k)] = (x, y, cz + s * (w + k * 0.028 + row * 0.006))
                m.hexa(c, col, 0.0)
        for t in (-0.66, -0.33, 0.0, 0.33, 0.66) if fine else (-0.4, 0.4):
            path = []
            for h in (0.0, 0.3, 0.62, 1.0):
                x, y, w = point(t, h)
                path.append((x, y, cz + s * max(0.0, w - 0.018)))
            m.tube(path, 0.018, BEAM)
    m.tube([point(-1 + i / 4, 0.0)[:2] + (cz,) for i in range(9)], 0.035, BEAM)
    for t in (-1.0, 1.0):
        m.beam((point(t, 0)[0], point(t, 0)[1], cz), (cx + t * 0.84, base + 0.54, cz), 0.055, 0.055, BEAM, bev)
    m.box(cx - 0.12, cx + 0.06, base + 0.24, base + 0.28, cz - 0.38, cz + 0.38, WOOD, bev)


def side_bench(m, fine):
    bev = 0.014 if fine else 0.0
    m.box(4.68, IN_X, F + 0.82, F + 0.89, -5.20, -3.95, WOOD, bev)
    for z in (-5.12, -4.03):
        for x in (4.74, 5.22):
            m.box(x - 0.04, x + 0.04, F, F + 0.82, z - 0.04, z + 0.04, BEAM, bev)
    m.box(4.72, 5.26, F + 0.24, F + 0.28, -5.14, -4.01, WOOD, bev)
    n = 8 if fine else 5
    for i, z in enumerate((-4.95, -4.75, -4.55)):
        m.lathe((5.12, F + 0.89, z), [(0.06, 0.0), (0.065, 0.10 + 0.03 * (i % 2)), (0.05, 0.12 + 0.03 * (i % 2))], (BLUE, ORANGE, STEEL)[i], n)
        m.beam((5.12, F + 0.96, z), (5.03, F + 1.17, z + 0.03), 0.014, 0.014, RAW, 0)
    m.obox((4.92, F + 0.925, -4.22), (0.16, 0.07, 0.40), RAW, 0.25, bev * 2)
    m.box(4.80, 5.16, F + 0.28, F + 0.48, -4.90, -4.35, RUST, bev * 2)


def lumber(m, fine):
    """Boards leaning in the corner and a crate, of the first step."""
    for i in range(5):
        x = 1.18 + i * 0.13
        m.beam((x + rng.uniform(-0.02, 0.05), F, -6.45 - i * 0.02), (x, F + 1.55 + rng.uniform(-0.3, 0.2), -6.76), 0.10, 0.028, shade(RAW, 0.3), 0.008)
    for y in range(3):
        for z in (-4.05, -3.63):
            m.box(4.65, 5.22, F + 0.02 + y * 0.14, F + 0.13 + y * 0.14, z, z + 0.025, shade(BEAM, 0.3), 0.008)
        for x in (4.65, 5.195):
            m.box(x, x + 0.025, F + 0.02 + y * 0.14, F + 0.13 + y * 0.14, -4.03, -3.63, shade(BEAM, 0.3), 0.008)


def build_step(step, lod=0):
    rng.seed(40 + step)
    fine = lod == 0
    m = Model("Workshop%d" % step)

    def put(name, fn, *args):
        m.begin()
        fn(m, *args)
        block(step, name, m.end())

    mine = [b for b in blocks if b["step"] != step]
    blocks[:] = mine
    lamps[:] = [x for x in lamps if x["step"] != step]
    if step == 1:
        put("rough_bench", rough_bench, fine)
        put("lumber", lumber_boards_only, fine)
        put("crate", crate_only, fine)
        put("chopping_block", chopping_block, 4.20, -4.55, fine)
        put("sawhorse", sawhorse, fine)
        put("toolbox", toolbox, 1.95, -3.48, fine)
        hang(m, 3.0, -5.9, F + 1.80, fine, False)
        lamp(1, "bare_bulb", (3.0, F + 1.75, -5.9), (1.12, F + 1.3, -4.35))
    else:
        put("workbench", workbench, fine)
        tool_wall(m, fine)
        put("shelves", shelves, fine)
        put("chopping_block", chopping_block, 4.30, -3.72 if step == 3 else -4.3, fine)
        for i, x in enumerate((2.5, 3.5) if step == 3 else (3.0,)):
            hang(m, x, -6.25, F + 1.80, fine)
            lamp(step, "bench_lamp_%d" % (i + 1), (x, F + 1.75, -6.25), (1.12, F + 1.3, -4.35))
    if step == 3:
        put("drawers", drawers, fine)
        put("forge", forge_and_hood, fine)
        put("anvil", anvil_only, fine)
        put("boat", boat, fine)
        put("side_bench", side_bench, fine)
        lamp(3, "forge", (4.8, F + 0.95, -6.35), (4.45, F + 0.75, -6.08))
        hang(m, 4.75, -4.55, F + 1.75, fine)
        lamp(3, "side_lamp", (4.75, F + 1.70, -4.55), (1.12, F + 1.3, -4.35))
    return m


def lumber_boards_only(m, fine):
    for i in range(4):
        x = 1.22 + i * 0.19
        m.beam((x + rng.uniform(-0.02, 0.05), F, -6.45 - i * 0.02), (x, F + 1.55 + rng.uniform(-0.35, 0.2), -6.74), 0.17, 0.04, shade((0.24, 0.14, 0.07), 0.35), 0.01)


def sawhorse(m, fine):
    """A plank waiting on a trestle, and a dented bucket beside it."""
    bev = 0.012 if fine else 0.0
    m.box(2.30, 3.20, F + 0.50, F + 0.58, -4.62, -4.50, BEAM, bev)
    for x in (2.42, 3.08):
        for z in (-4.78, -4.34):
            m.beam((x, F, z), (x, F + 0.52, -4.56), 0.06, 0.06, BEAM, bev)
    m.obox((2.80, F + 0.605, -4.55), (1.25, 0.045, 0.19), (0.45, 0.28, 0.12), 0.09, bev)
    m.lathe((3.45, F, -4.40), [(0.12, 0.0), (0.16, 0.26), (0.17, 0.28)], STEEL, 9 if fine else 6, cap_top=(0.03, 0.03, 0.035), wob=0.04)


def crate_only(m, fine):
    for y in range(3):
        for z in (-3.72, -3.30):
            m.box(4.65, 5.22, F + 0.02 + y * 0.14, F + 0.13 + y * 0.14, z, z + 0.025, shade(BEAM, 0.3), 0.008)
        for x in (4.65, 5.195):
            m.box(x, x + 0.025, F + 0.02 + y * 0.14, F + 0.13 + y * 0.14, -3.70, -3.30, shade(BEAM, 0.3), 0.008)


def forge_and_hood(m, fine):
    """The forge without its anvil, which is blocked on its own."""
    whole = Model("x")
    forge(whole, fine)
    m.faces.extend(f for f in whole.faces if min(p[2] for p in f[0]) < -5.95)


def anvil_only(m, fine):
    whole = Model("x")
    forge(whole, fine)
    m.faces.extend(f for f in whole.faces if min(p[2] for p in f[0]) >= -5.95)


# ---------------------------------------------------------------- plan

def plan():
    """Call after the three steps are built."""
    def box(name, x0, x1, y0, y1, z0, z1):
        return {"name": name, "x0": x0, "x1": x1, "y0": y0, "y1": y1, "z0": z0, "z1": z1}

    return {
        "space": "Unity axes, metres, the cabin's origin",
        "walker": {"eye": 1.65, "radius": 0.3, "maxStep": 0.42},
        "floors": [{"name": "workshop", "x0": 0.85, "x1": IN_X, "z0": IN_Z0, "z1": Z1, "y": F}],
        "walls": [box("workshop_back", X0, X1, 0.0, TOP, Z0, IN_Z0), box("workshop_right", IN_X, X1, 0.0, TOP, Z0, Z1),
                  box("workshop_front", 4.03, X1, 0.0, TOP, IN_Z1, Z1)],
        "furniture": list(blocks), "lamps": list(lamps),
        "sit": [],
        "openings": [box("to_kitchen", 0.85, 1.0, F, 2.7, -5.5, -4.55)],
        "plugs": [],
        "stations": [{"name": "workbench", "kind": "craft", "x": 3.0, "y": F, "z": -5.65, "yaw": 180},
                     {"name": "supplies", "kind": "store", "x": 2.0, "y": F, "z": -3.95, "yaw": 0}],
    }


def walk(p, step, cell=0.08):
    """Every place reachable from the kitchen's doorway in this step."""
    boxes = [b for b in p["walls"] + p["furniture"] if b.get("step", step) == step]
    # the walls others own: the kitchen's with its opening, and the back of the house
    boxes += [{"x0": 0.85, "x1": 1.0, "y0": 0, "y1": 3, "z0": Z0, "z1": -5.5}, {"x0": 0.85, "x1": 1.0, "y0": 0, "y1": 3, "z0": -4.55, "z1": Z1},
              {"x0": 0.0, "x1": 4.03, "y0": 0, "y1": 3, "z0": -3.05, "z1": -3.0}]

    def free(x, z):
        if not (0.8 <= x <= IN_X and IN_Z0 <= z <= Z1):
            return False
        return all(not (b["y1"] > F + 0.42 and b["y0"] < F + 1.65 and math.hypot(x - min(max(x, b["x0"]), b["x1"]), z - min(max(z, b["z0"]), b["z1"])) < 0.3 - 1e-6) for b in boxes)

    start = (round(0.9 / cell), round(-5.0 / cell))
    seen, todo = {start}, [start]
    while todo:
        i, k = todo.pop()
        for a, b in ((i + 1, k), (i - 1, k), (i, k + 1), (i, k - 1)):
            if (a, b) not in seen and free(a * cell, b * cell):
                seen.add((a, b))
                todo.append((a, b))
    return [(i * cell, k * cell) for i, k in seen]


def main():
    sizes = {}
    for lod in (1, 0):
        sizes[lod] = [build_shell(lod).tris()] + [build_step(s, lod).tris() for s in (1, 2, 3)]
    p = plan()
    bad = []
    for step in (1, 2, 3):
        places = walk(p, step)
        for s in p["stations"]:
            if not any(math.hypot(x - s["x"], z - s["z"]) < 0.3 for x, z in places):
                bad.append((step, s["name"]))
        print("step", step, "places", len(places))
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../Assets/Wildbrush/Features/Scenery/Models/Resources/Models/PlanWorkshop.json"), "w") as out:
        json.dump(p, out, indent=1)
        out.write("\n")
    print("unreachable stations:", bad)
    print("shell, 1, 2, 3  LOD0", sizes[0], "LOD1", sizes[1])
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
