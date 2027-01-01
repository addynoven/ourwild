"""KitchenShell and the two plugs. Walls, floor and flat roof behind the main house (-z), same origin."""
from geo import Model, rng, shade
from house import (F, TIMBER, FRAME, ROOF, LIGHT, FLOOR, BEAM, METAL, STONE, cuts, slab, vertical_boards, frame, pane)

X0, X1, Z0, Z1 = -4.0, 1.0, -7.0, -3.03     # outer box
IX0, IX1, IZ0 = -3.80, 0.80, -6.75          # inner faces of the walls
CEIL, TOP = 2.70, 2.85
WINDOW = (-2.45, 0.45, 1.66, 2.46)          # over the worktop: x0, x1, y0, y1
SIDE_DOOR = (-5.50, -4.55, F, 2.70)         # in both side walls: z0, z1, y0, y1
WALL_EDGE = (0.50, 0.30, 0.13)
ROW = 0.21
# walls, floor and ceiling run on behind each other and into the house (z = -3), so that no night shows at a joint
INTO_HOUSE = -2.97
LAP = 0.06
# fixed shade for each row of lining, so that a plug carries the same boards as the wall around it
ROWS = (1.0, 0.91, 1.07, 0.95, 1.1, 0.88, 1.02, 0.93, 1.05, 0.97, 1.09)


def back(u, v, w): return (u, v, -6.93 + 0.85 * w)
def left(u, v, w): return (-3.97 + 0.85 * w, v, u)
def right(u, v, w): return (0.97 - 0.85 * w, v, u)


def lining(m, P, a, b, openings, bevel, row=ROW):
    """Inside skin: level boards of light wood, F to the ceiling."""
    v, n = F, 0
    while v < CEIL - 0.02:
        vb = min(v + row, CEIL)
        k = ROWS[n % len(ROWS)] if row < 1 else 1.0
        col = (LIGHT[0] * k, LIGHT[1] * k, LIGHT[2] * k)
        pts = sorted({round(a, 4), round(b, 4), *[round(e, 4) for o in openings for e in o[:2] if a < e < b]})
        for u0, u1 in zip(pts, pts[1:]):
            spans = [(v, vb)]
            for o0, o1, v0, v1 in openings:
                if o0 - 1e-3 <= u0 and u1 <= o1 + 1e-3:
                    spans = [(s0, s1) for s0, s1 in ((v, min(vb, v0)), (max(v, v1), vb)) if s1 - s0 > 0.02]
            for s0, s1 in spans:
                slab(m, P, u0, u1, s0, s1, s1, 0.10, 0.20, col, bevel, ((2, 0),))
        v, n = vb, n + 1


def build_shell(lod=0):
    rng.seed(11)
    m = Model("KitchenShell")
    fine = lod == 0
    bev = 0.012 if fine else 0.0
    step = 0.23 if fine else 9.0
    top = lambda u: CEIL

    vertical_boards(m, back, -3.90, 0.90, top, [WINDOW], TIMBER, step, bev, fine)
    lining(m, back, IX0 - LAP, IX1 + LAP, [WINDOW], bev if fine else 0, ROW if fine else 9)
    for P in (left, right):
        vertical_boards(m, P, -6.93, INTO_HOUSE, top, [SIDE_DOOR], TIMBER, step, bev, fine)
        lining(m, P, IZ0 - 0.04, INTO_HOUSE, [SIDE_DOOR], bev if fine else 0, ROW if fine else 9)
        frame(m, P, SIDE_DOOR, WALL_EDGE, t=0.06, depth=(0.0, 0.225), sill=False)
    for x in (-3.93, 0.93):  # back corner posts
        m.box(x - 0.07, x + 0.07, F - 0.18, CEIL, -6.98, -6.84, FRAME, bev)

    # the wide window: deep wooden sill, three mullions, small top lights
    u0, u1, v0, v1 = WINDOW
    frame(m, back, WINDOW, WALL_EDGE if fine else FRAME, t=0.08, depth=(-0.05, 0.22), sill=False)
    m.box(u0 - 0.13, u1 + 0.13, v0 - 0.06, v0 + 0.012, -6.98, -6.66, WALL_EDGE, bev)
    pane(m, back, WINDOW)
    third = (u1 - u0) / 3
    for i in (1, 2):
        u = u0 + third * i
        slab(m, back, u - 0.028, u + 0.028, v0, v1, v1, 0.04, 0.14, FRAME, bev * 0.6)
    if fine:
        slab(m, back, u0, u1, v1 - 0.22, v1 - 0.185, v1 - 0.185, 0.05, 0.13, FRAME, bev * 0.5)
        # a little shutter board and a hood over the window, outside
        m.obox(((u0 + u1) / 2, v1 + 0.13, -6.95), (u1 - u0 + 0.4, 0.035, 0.11), FRAME, 0, bev, tilt=-0.35)

    # floor, its beams and feet
    pts = cuts(IX0, IX1, [], 0.21 if fine else 9)
    for a, b in zip(pts, pts[1:]):
        a, b = a - (LAP if a == pts[0] else 0), b + (LAP if b == pts[-1] else 0)
        m.box(a, b, F - 0.08, F, IZ0 - LAP, -3.03, shade(FLOOR, 0.16 if fine else 0), bev * 0.6, skip=((1, 0),))
    # thresholds through the whole side wall and a little beyond, to the next room's floor; and one into the house.
    # They lie a few mm under the floors they meet, so that nothing flickers.
    for x0, x1 in ((X0 - LAP, IX0 + 0.02), (IX1 - 0.02, X1 + 0.02)):
        m.box(x0, x1, F - 0.09, F - 0.002, SIDE_DOOR[0] - LAP, SIDE_DOOR[1] + LAP, FLOOR, 0)
    m.box(IX0 - LAP, IX1 + LAP, F - 0.09, F - 0.006, -3.08, INTO_HOUSE, FLOOR, 0)
    m.box(X0, X0 + 0.05, F - 0.18, CEIL, -3.10, -3.03, TIMBER, 0)  # closes the front corner towards the Greenhouse
    for z in (-6.84, -3.14):
        m.box(-3.96, 0.96, F - 0.28, F - 0.08, z - 0.09, z + 0.09, FRAME, bev)
    for x in (-3.86, 0.86):
        m.box(x - 0.08, x + 0.08, F - 0.22, F - 0.08, -6.75, -3.23, FRAME, bev)
    for x in (-3.82, -1.5, 0.82):
        for z in (-6.82, -3.3):
            m.box(x - 0.09, x + 0.09, 0.05, F - 0.28, z - 0.09, z + 0.09, shade(TIMBER, 0.2), bev)
            if fine:
                m.lathe((x, 0.0, z), [(0.21, 0.0), (0.17, 0.09), (0.12, 0.12)], shade(STONE, 0.2), 7, wob=0.09)

    # flat roof: ceiling boards, dark covering, thin wooden edge
    pts = cuts(-3.95, 0.95, [], 0.30 if fine else 9)
    for a, b in zip(pts, pts[1:]):
        m.box(a, b, CEIL, CEIL + 0.04, -6.93, INTO_HOUSE, shade(LIGHT, 0.12 if fine else 0), bev * 0.4, skip=((1, 1),))
    m.box(-3.96, 0.96, CEIL + 0.04, TOP - 0.03, -6.96, -3.0, ROOF, bev, skip=((1, 0),))
    for x0, x1 in (cuts_pairs(X0, X1, 1.7 if fine else 9)):
        m.box(x0 + 0.004 * fine, x1 - 0.004 * fine, CEIL - 0.015, TOP - rng.uniform(0, 0.008) * fine, Z0, Z0 + 0.05, WALL_EDGE, bev)
    for x0 in (X0, X1 - 0.05):
        m.box(x0, x0 + 0.05, CEIL - 0.015, TOP - 0.004, Z0 + 0.05, -3.04, WALL_EDGE, bev)
    if fine:
        for z in (-3.90, -5.95):  # ceiling beams
            m.box(IX0, IX1, CEIL - 0.11, CEIL, z - 0.055, z + 0.055, BEAM, bev)
        for x in (-3.2, -2.0, -0.8, 0.4):  # seams of the roof felt
            m.box(x - 0.025, x + 0.025, TOP - 0.035, TOP - 0.01, -6.9, -3.06, METAL, 0)
        # small warm lamp outside, beside the window
        m.box(-3.02, -2.90, 2.10, 2.34, -7.0, -6.95, METAL, 0.008)
        m.box(-3.0, -2.92, 2.14, 2.27, -7.02, -6.99, (1.0, 0.55, 0.18), 0.008, "Glow")
    return m


def cuts_pairs(a, b, step):
    pts = cuts(a, b, [], step)
    return list(zip(pts, pts[1:]))


def build_plug(name, P, lod):
    """Fills one side opening; looks like the wall from both sides."""
    rng.seed(23)
    m = Model(name)
    fine = lod == 0
    bev = 0.012 if fine else 0.0
    z0, z1, y0, y1 = SIDE_DOOR
    pts = cuts(z0, z1, [], 0.23 if fine else 9)
    y0 -= 0.03  # down behind the threshold
    for n, (a, b) in enumerate(zip(pts, pts[1:])):
        out = (-0.025 if n % 2 else 0.0) if fine else 0.0
        slab(m, P, a, b, y0, y1, y1, out, 0.10, shade(TIMBER, 0.22 if fine else 0), bev, ((2, 1),))
    lining(m, P, z0, z1, [], bev * 0.99, ROW if fine else 9)
    return m


def build_plug_left(lod=0): return build_plug("KitchenPlugLeft", left, lod)
def build_plug_right(lod=0): return build_plug("KitchenPlugRight", right, lod)
