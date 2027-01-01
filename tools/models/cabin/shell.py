"""CabinShell, CabinDeck and CabinDoor. lod=1 builds the same shapes with whole slabs instead of boards."""
import math
import sys
import fine as finer
from geo import Model, rng, shade

# Colours, linear. Deep blue-black outside, warm wood inside.
TIMBER = (0.072, 0.043, 0.034)
TRIM = (0.42, 0.25, 0.115)
SHUTTER = (0.050, 0.135, 0.165)
PLINTH = (0.115, 0.120, 0.150)
IVY = (0.040, 0.125, 0.045)
FRAME = (0.008, 0.008, 0.010)
ROOF = (0.012, 0.016, 0.026)
METAL = (0.010, 0.010, 0.012)
LIGHT = (0.46, 0.27, 0.12)
FLOOR = (0.25, 0.135, 0.060)
BEAM = (0.20, 0.095, 0.038)
DECK = (0.145, 0.085, 0.048)
STONE = (0.060, 0.062, 0.075)
GLASS = (0.16, 0.24, 0.32)

F = 0.60            # floor
LOFT = F + 2.30     # top of the loft floor
DECK_Y = 0.56
EAVE = F + 3.15
# where rooms join (docs/adventure-parts.md): name, wall, u0, u1, v0, v1; u is x on the back wall, z on the left
OPENINGS = [("kitchen", "back", -1.95, -1.00, F, 2.70), ("reading", "left", -0.55, 0.40, F, 2.70),
            ("bedroom", "back", -0.45, 0.45, F + 2.30, 4.75)]
PLUG_NAMES = {"kitchen": "CabinPlugBack", "reading": "CabinPlugLeft", "bedroom": "CabinPlugLoft"}
DOOR = {"z0": 1.50, "z1": 2.45, "h": 2.10}
RIGHT_WIN = (-2.10, -0.90, F + 1.15, F + 2.00)
LEFT_WIN = (1.95, 2.60, F + 0.90, F + 2.25)
BACK_WIN = (1.40, 2.40, F + 2.70, F + 3.35)
LOFT_WIN = (-3.62, -3.14, F + 2.55, F + 3.02)


def ceil_y(x):
    return F + 4.35 - 0.30 * abs(x)


def cuts(a, b, extra, step):
    pts = {round(a, 4), round(b, 4)}
    pts.update(round(e, 4) for e in extra if a < e < b)
    x = a + step
    while x < b - step * 0.3:
        if all(abs(x - p) > step * 0.3 for p in pts):
            pts.add(round(x, 4))
        x += step
    return sorted(pts)


def slab(m, P, u0, u1, va, vta, vtb, w0, w1, col, bevel, skip=()):
    """A piece of wall from u0..u1, standing on va, its top going from vta to vtb, w0..w1 deep."""
    c = {}
    for i, (u, vt) in enumerate(((u0, vta), (u1, vtb))):
        for j, v in enumerate((va, max(vt, va + 0.004))):
            for k, w in enumerate((w0, w1)):
                c[(i, j, k)] = P(u, v, w)
    m.hexa(c, col, bevel, skip=skip)


def uneven(pts, keep):
    """Boards of differing width: every joint moves a little, but not one an opening stands on."""
    fixed = {round(e, 4) for e in keep} | {pts[0], pts[-1]}
    return [p if p in fixed else p + finer.noise(p, 7.0) * 0.035 for p in pts]


def vertical_boards(m, P, a, b, top, openings, col, step, bevel, proud=True):
    """Outside skin: upright boards, every other one standing a little proud."""
    edges = [e for o in openings for e in o[:2]] + [0.0]
    pts = cuts(a, b, edges, step)
    if m.fine:
        pts = uneven(pts, edges)
    for n, (u0, u1) in enumerate(zip(pts, pts[1:])):
        foot = F - 0.18 + (finer.noise(u0, 3.0) * 0.035 if m.fine else 0.0)
        spans = [(foot, None)]
        for o0, o1, v0, v1 in openings:
            if o0 - 1e-3 <= u0 and u1 <= o1 + 1e-3:
                spans = [(foot, v0), (v1, None)]
        out = (-0.032, -0.004, -0.018)[n % 3] if proud else 0.0
        c = shade(col, 0.32 if proud else 0.0)
        for va, vb in spans:
            ta, tb = (top(u0), top(u1)) if vb is None else (vb, vb)
            if min(ta, tb) - va > 0.03:
                slab(m, P, u0, u1, va, ta, tb, out, 0.10, c, bevel, ((2, 1),))


def lining(m, P, a, b, top, openings, col, row, bevel, kinks=()):
    """Inside skin: level boards of light wood."""
    v = F
    peak = max(top(a), top(b), top(min(max(0.0, a), b)))
    while v < peak - 0.02:
        vb = v + row
        extra = [e for o in openings for e in o[:2]] + [0.0]
        for level in (v, vb):
            for s in (-1, 1):
                extra += [s * k for k in kinks(level)] if kinks else []
        if kinks:
            extra.append(rng.uniform(a + 0.6, b - 0.6))  # a board joint
        pts = sorted({round(a, 4), round(b, 4), *[round(e, 4) for e in extra if a < e < b]})
        c = shade(col, 0.13 if row < 1 else 0.0)
        for u0, u1 in zip(pts, pts[1:]):
            spans = [(v, vb)]
            for o0, o1, v0, v1 in openings:
                if o0 - 1e-3 <= u0 and u1 <= o1 + 1e-3:
                    spans = [(s0, s1) for s0, s1 in ((v, min(vb, v0)), (max(v, v1), vb)) if s1 - s0 > 0.02]
            for s0, s1 in spans:
                ta, tb = min(s1, top(u0)), min(s1, top(u1))
                if max(ta, tb) > s0 + 0.02:
                    slab(m, P, u0, u1, s0, ta, tb, 0.10, 0.20, c, bevel, ((2, 0),))
        v = vb


def strip(m, P, along, a, b, lo, hi, w_back, w_face, col, d, ends=None, soft=(True, True)):
    """A board with its long edges bevelled on the seen face and both ends square, so that a board cut in two
    shows no joint. along="v": upright, from height a to b, lo..hi across; along="u": level, from u=a to b,
    lo..hi in height, `ends` giving the top at each end."""
    s = 1 if w_face > w_back else -1
    d = min(d * (2.2 if m.fine else 1), (hi - lo) * 0.3)
    rings = []
    for i, t in enumerate((a, b)):
        top = ends[i] if ends else hi
        dl, dh = (d if soft[0] else 0.0), (d if soft[1] else 0.0)
        top = max(lo + d, top)
        sec = [(lo, w_back), (lo, w_face - s * dl), (lo + dl, w_face), (top - dh, w_face), (top, w_face - s * dh), (top, w_back)]
        rings.append([P(c, t, w) if along == "v" else P(t, c, w) for c, w in sec])
    mid = tuple(sum(p[k] for r in rings for p in r) / 12 for k in range(3))
    for k in range(5):  # the hidden back is left out
        m.face([rings[0][k], rings[0][k + 1], rings[1][k + 1], rings[1][k]], col, "Solid", mid)
    for r in rings:
        m.face(r, col, "Solid", mid)


def steady(col, key, spread):
    """A shade that depends only on `key`, so a plug gets the same as the wall around it."""
    k = 1.0 + ((int(round(key * 100)) * 37) % 5 - 2) / 2 * spread
    return (col[0] * k, col[1] * k, col[2] * k)


ROW = 0.22


def jointless_wall(m, P, a, b, top, holes, fine, only=None):
    """The back and left walls. `holes` are left open; with `only` (one hole) just that part is built: a plug."""
    edges = [e for o in holes for e in o[:2]] + [0.0]
    boards = cuts(a, b, edges, 0.21 if fine else 0.95)
    if m.fine:
        boards = uneven(boards, edges)
    for n, (u0, u1) in enumerate(zip(boards, boards[1:])):
        if only and not (only[0] - 1e-3 <= u0 and u1 <= only[1] + 1e-3):
            continue
        spans = [(F - 0.18, None)]
        for o0, o1, v0, v1 in holes:
            if o0 - 1e-3 <= u0 and u1 <= o1 + 1e-3:
                spans = [s for va, vb in spans for s in ((va, v0), (v1, vb)) if s[1] is None or s[1] - s[0] > 0.02]
        if only:
            spans = [(only[2], only[3])]
        face = (-0.03, -0.004, -0.017)[n % 3] if fine else 0.0
        col = steady(TIMBER, u0, 0.3 if fine else 0.0)
        for va, vb in spans:
            vt = min(top(u0), top(u1)) if vb is None else vb
            if vt - va > 0.02:
                strip(m, P, "v", va, vt, u0, u1, 0.10, face, col, 0.012 if fine else 0.0)
    row = ROW
    v = F
    peak = max(top(a), top(b), top(min(max(0.0, a), b)))
    while v < peak - 0.02:
        vb = v + row
        extra = [e for o in holes for e in o[:2]] + [0.0]
        extra += [s * (F + 4.35 - level) / 0.30 for level in (v, vb) for s in (-1, 1)]
        pts = sorted({round(a, 4), round(b, 4), *[round(e, 4) for e in extra if a < e < b]})
        col = steady(LIGHT, v, 0.13)
        for u0, u1 in zip(pts, pts[1:]):
            if only and not (only[0] - 1e-3 <= u0 and u1 <= only[1] + 1e-3):
                continue
            spans = [(v, vb)]
            for o0, o1, v0, v1 in holes:
                if o0 - 1e-3 <= u0 and u1 <= o1 + 1e-3:
                    spans = [s for s0, s1 in spans for s in ((s0, min(s1, v0)), (max(s0, v1), s1)) if s[1] - s[0] > 0.005]
            if only:
                spans = [(max(v, only[2]), min(vb, only[3]))]
            for s0, s1 in spans:
                ta, tb = min(s1, top(u0)), min(s1, top(u1))
                if s1 - s0 > 0.005 and max(ta, tb) > s0 + 0.005:
                    strip(m, P, "u", u0, u1, s0, s1, 0.10, 0.20, col, 0.012 if fine else 0.0, (ta, tb), (abs(s0 - v) < 1e-6, abs(s1 - vb) < 1e-6))
        v = vb


def holes_of(wall):
    own = {"back": [BACK_WIN, LOFT_WIN], "left": [LEFT_WIN]}[wall]
    return own + [tuple(o[2:]) for o in OPENINGS if o[1] == wall]


# boxes of what stands behind the house: name, x0, x1, top, z0 (the wall's face is z = -3.03)
BEHIND = [("woodstack", -3.72, -2.06, 1.62, -3.50), ("barrel", 2.98, 3.66, 1.05, -3.72)]


def log(m, x, y, z, r, z_wall, sides):
    turn = rng.uniform(0, 1)
    ring = [(x + r * math.cos(turn + 6.283 * k / sides), y + r * math.sin(turn + 6.283 * k / sides)) for k in range(sides)]
    bark = shade((0.085, 0.048, 0.028), 0.3)
    for k in range(sides):
        p, q = ring[k], ring[(k + 1) % sides]
        m.face([(p[0], p[1], z), (p[0], p[1], z_wall), (q[0], q[1], z_wall), (q[0], q[1], z)], bark, "Solid", (x, y, z + 0.1))
    m.face([(p[0], p[1], z) for p in ring], shade((0.55, 0.33, 0.14), 0.22), "Solid", (x, y, z + 0.1))


def behind_the_house(m, fine):
    rng.seed(91)
    wall = -3.05
    # split wood under the eave, between two posts, under a board against the rain
    _, x0, x1, top, z0 = BEHIND[0]
    for x in (x0 + 0.04, x1 - 0.04):
        m.box(x - 0.035, x + 0.035, -0.35, top - 0.03, z0, z0 + 0.07, FRAME, 0)
    m.box(x0, x1, -0.35, 0.07, z0 + 0.05, wall, FRAME, 0)
    step = 0.21 if fine else 0.5
    cols = int((x1 - x0 - 0.14) / step)
    rows = 7 if fine else 3
    for row in range(rows):
        for i in range(cols - (row % 2) - (2 if row == rows - 1 else 0)):
            x = x0 + 0.07 + step / 2 + i * step + (row % 2) * step / 2
            log(m, x, 0.07 + step / 2 + row * step * 0.87, z0 + 0.03 + rng.uniform(-0.01, 0.05), step / 2 * rng.uniform(0.92, 1.06), wall, 12 if m.fine else 5 if fine else 4)
    m.box(x0 - 0.04, x1 + 0.04, top - 0.04, top, z0 - 0.04, wall, BEAM, 0)
    # a rain barrel at the corner, fed from the downpipe
    n = 8 if fine else 6
    bx, bz = 3.32, -3.40
    m.box(bx - 0.30, bx + 0.30, -0.35, 0.08, bz - 0.28, bz + 0.28, (0.115, 0.120, 0.150), 0)
    m.lathe((bx, 0.08, bz), [(0.26, 0.0), (0.33, 0.45), (0.28, 0.92)], (0.19, 0.10, 0.045), n, cap_top=(0.025, 0.055, 0.085))
    for y, r in ((0.20, 0.292), (0.80, 0.305)):
        m.lathe((bx, y, bz), [(r, 0.0), (r, 0.045)], METAL, n)
    m.tube([(4.09, 1.42, -2.99), (3.72, 1.30, -3.20), (3.42, 1.12, -3.38)], 0.032, METAL)
    # a ladder on two hooks
    for y in (1.72, 2.06):
        m.box(-0.10, 2.45, y, y + 0.06, wall - 0.08, wall - 0.02, (0.36, 0.20, 0.085), 0)
    for i in range(7 if fine else 4):
        x = 0.05 + i * (0.38 if fine else 0.76)
        m.box(x, x + 0.045, 1.78, 2.06, wall - 0.07, wall - 0.03, (0.42, 0.25, 0.11), 0)
    for x in (0.30, 2.05):
        m.box(x, x + 0.05, 1.66, 1.72, wall - 0.13, wall, METAL, 0)
        m.box(x, x + 0.05, 1.66, 1.82, wall - 0.13, wall - 0.10, METAL, 0)
    # tools on pegs: a bow saw, a spade and an axe
    m.box(-1.85, -0.45, 2.02, 2.10, wall - 0.04, wall, BEAM, 0)
    z = wall - 0.07
    m.tube([(-1.72, 1.93, z), (-1.76, 1.55, z), (-1.36, 1.48, z), (-1.34, 1.93, z)], 0.018, (0.55, 0.16, 0.025))
    m.tube([(-1.73, 1.88, z), (-1.34, 1.88, z)], 0.007, (0.25, 0.28, 0.32))
    m.tube([(-1.55, 1.93, z), (-1.55, 2.06, z)], 0.008, METAL)
    m.beam((-1.05, 2.04, z), (-1.05, 1.10, z), 0.045, 0.045, (0.42, 0.25, 0.11), 0)
    m.box(-1.16, -0.94, 0.82, 1.12, z - 0.015, z + 0.015, (0.20, 0.23, 0.28), 0.008 if fine else 0)
    m.beam((-0.70, 2.04, z), (-0.62, 1.38, z), 0.045, 0.045, (0.42, 0.25, 0.11), 0)
    m.box(-0.66, -0.46, 1.40, 1.54, z - 0.02, z + 0.02, (0.20, 0.23, 0.28), 0.008 if fine else 0)


def build_plug(room, lod=0):
    m = Model(PLUG_NAMES[room])
    _, wall, *o = next(o for o in OPENINGS if o[0] == room)
    if wall == "back":
        jointless_wall(m, back, -3.8, 3.8, ceil_y, holes_of("back"), lod == 0, tuple(o))
        if room == "kitchen":
            behind_the_house(m, lod == 0)
    else:
        jointless_wall(m, left, -3.0, 2.8, lambda u: EAVE, holes_of("left"), lod == 0, tuple(o))
    return m


def frame(m, P, o, col, t=0.07, depth=(-0.05, 0.23), sill=True, bars=()):
    """A window or door frame around the opening o = (u0,u1,v0,v1)."""
    u0, u1, v0, v1 = o
    w0, w1 = depth
    for a, b in ((u0 - t, u0 + 0.015), (u1 - 0.015, u1 + t)):
        slab(m, P, a, b, v0, v1, v1, w0, w1, col, 0.01)
    slab(m, P, u0 - t - 0.03, u1 + t + 0.03, v1 - 0.015, v1 + t, v1 + t, w0 - 0.015, w1, col, 0.01)
    if sill:
        slab(m, P, u0 - t - 0.05, u1 + t + 0.05, v0 - t, v0 + 0.02, v0 + 0.02, w0 - 0.05, w1 + 0.03, col, 0.01)
    for u in bars:
        slab(m, P, u - 0.022, u + 0.022, v0, v1, v1, 0.06, 0.12, col, 0.006)


def pane(m, P, o, w=0.09):
    u0, u1, v0, v1 = o
    pts = [P(u0, v0, w), P(u1, v0, w), P(u1, v1, w), P(u0, v1, w)]
    m.face(pts, GLASS, "Glass", P((u0 + u1) / 2, (v0 + v1) / 2, w + 1))


def back(u, v, w): return (u, v, -3.0 + w)
def right(u, v, w): return (4.0 - w, v, u)
def left(u, v, w): return (-4.0 + w, v, u)


def build_shell(lod=0):
    m = Model("CabinShell")
    fine = lod == 0
    bev = 0.012 if fine else 0.0
    step = 0.21 if fine else 9.0
    row = 0.22 if fine else 9.0
    door = (DOOR["z0"], DOOR["z1"], F, F + DOOR["h"])
    side_top = lambda u: EAVE

    # walls
    vertical_boards(m, right, -3.0, 2.8, side_top, [RIGHT_WIN, door], TIMBER, step, bev, fine)
    lining(m, right, -2.8, 2.8, side_top, [RIGHT_WIN, door], LIGHT, row, bev)
    jointless_wall(m, back, -3.8, 3.8, ceil_y, holes_of("back"), fine)
    jointless_wall(m, left, -3.0, 2.8, side_top, holes_of("left"), fine)
    for name, wall, u0, u1, v0, v1 in OPENINGS:  # door frames, a little inside the wall so a plug hides them
        P = back if wall == "back" else left
        for a, b in ((u0, u0 + 0.05), (u1 - 0.05, u1)):
            slab(m, P, a, b, v0, v1, v1, 0.012, 0.188, BEAM, bev * 0.5)
        slab(m, P, u0 + 0.05, u1 - 0.05, v1 - 0.06, v1, v1, 0.012, 0.188, BEAM, bev * 0.5)
        slab(m, P, u0 + 0.05, u1 - 0.05, v0 - 0.06, v0 - 0.002, v0 - 0.002, 0.012, 0.198, FLOOR, 0)

    # windows in the closed walls
    for P, o in ((back, BACK_WIN), (back, LOFT_WIN), (right, RIGHT_WIN), (left, LEFT_WIN)):
        frame(m, P, o, TRIM, bars=((o[0] + o[1]) / 2,) if fine and o != LOFT_WIN else ())
        pane(m, P, o)
    frame(m, right, door, TRIM, sill=False)
    m.box(3.80, 4.06, F - 0.05, F + 0.015, DOOR["z0"], DOOR["z1"], FRAME, bev)  # threshold

    for s in (-1, 1):  # back corner posts close the joint of the two walls
        m.box(*sorted((s * 3.78, s * 4.03)), F - 0.18, EAVE + 0.02, -3.03, -2.79, FRAME, bev)

    # window wall to the lake
    front = lambda u, v, w: (u, v, 3.0 - w)
    posts = [-3.87, -2.45, -0.82, 0.82, 2.45, 3.87]
    for s in (-1, 1):  # corner posts
        m.box(*sorted((s * 3.78, s * 4.03)), F - 0.18, EAVE + 0.08, 2.79, 3.03, FRAME, bev)
    for u in posts[1:-1]:
        slab(m, front, u - 0.05, u + 0.05, F, ceil_y(u - 0.05), ceil_y(u + 0.05), -0.03, 0.17, BEAM, bev)
    slab(m, front, -3.8, 3.8, F - 0.18, F + 0.07, F + 0.07, -0.03, 0.20, FRAME, bev)
    slab(m, front, -3.8, 3.8, F + 2.38, F + 2.50, F + 2.50, -0.02, 0.15, BEAM, bev)
    for a, b in zip(posts, posts[1:]):
        a2, b2 = a + 0.05, b - 0.05
        pane(m, front, (a2, b2, F + 0.07, F + 2.38), 0.07)
        pts = sorted({a2, b2} | ({0.0} if a2 < 0 < b2 else set()))
        m.face([front(a2, F + 2.50, 0.07), front(b2, F + 2.50, 0.07)] + [front(u, ceil_y(u), 0.07) for u in reversed(pts)],
               GLASS, "Glass", (0, 3.5, 2.0))
    for s in (-1, 1):  # head timbers along the slope
        m.beam((0.0, ceil_y(0) - 0.05, 2.91), (s * 3.9, ceil_y(3.9) - 0.05, 2.91), 0.22, 0.13, FRAME, bev)

    # floor
    pts = cuts(-3.8, 3.8, [], 0.19 if fine else 9)
    for a, b in zip(pts, pts[1:]):
        m.box(a, b, F - 0.08, F, -2.8, 2.8, shade(FLOOR, 0.16 if fine else 0), bev * 0.6, skip=((1, 0),))
    m.box(3.78, 4.0, F - 0.08, F, DOOR["z0"], DOOR["z1"], FLOOR, 0)

    # loft floor, its joists and posts
    pts = cuts(-3.8, 3.8, [0.35, 1.20], 0.21 if fine else 9)
    for a, b in zip(pts, pts[1:]):
        m.box(a, b, LOFT - 0.06, LOFT, -2.8, 0.0, shade(LIGHT, 0.14 if fine else 0), bev * 0.6)
    m.box(-3.8, 3.8, LOFT - 0.24, LOFT - 0.06, -0.16, -0.001, BEAM, bev)
    for z in (-2.79, -1.45):
        if fine or z < -2:
            m.box(-3.8, 3.8, LOFT - 0.20, LOFT - 0.06, z, z + 0.12, BEAM, bev)
    for x in (0.36,):
        m.box(x - 0.07, x + 0.07, F, LOFT - 0.24, -0.16, -0.02, BEAM, bev)

    # roof: two shallow slopes, wide overhang, most of it towards the lake
    Z0, Z1 = -3.45, 4.15
    for s in (-1, 1):
        def at(x, y, z, s=s): return (s * x, y, z)
        xs = [0.0, 4.65]
        # ceiling boards and the outer covering
        zs = cuts(-2.8, 2.8, [], 0.28 if fine else 9)
        for a, b in zip(zs, zs[1:]):
            col = shade(LIGHT, 0.10 if fine else 0)
            c = {(i, j, k): at(x, ceil_y(x) + j * 0.06, z) for i, x in enumerate((0.0, 3.85)) for j in (0, 1) for k, z in enumerate((a, b))}
            m.hexa(c, col, bev * 0.5, skip=((1, 1),))
        c = {(i, j, k): at(x, ceil_y(x) + 0.06 + j * 0.17, z) for i, x in enumerate(xs) for j in (0, 1) for k, z in enumerate((Z0, Z1))}
        m.hexa(c, ROOF, bev * 2)
        if fine:  # standing seams (the fine roof has shingles: drawn aside there, for the same random numbers)
            z = Z0 + 0.25
            seams = Model("seams") if m.fine else m
            while z < Z1 - 0.1:
                seams.beam(at(0.02, ceil_y(0) + 0.25, z), at(4.63, ceil_y(4.63) + 0.25, z), 0.045, 0.05, METAL, 0.0)
                z += 0.52 + rng.uniform(-0.01, 0.01)
        # barge boards at both gable ends
        for z in (Z0 - 0.02, Z1 + 0.02):
            m.beam(at(0.0, ceil_y(0) + 0.13, z), at(4.67, ceil_y(4.67) + 0.13, z), 0.06, 0.25, METAL, bev)
        # soffit beams carrying the overhang, and rafters inside
        for x in (0.12, 2.3, 3.86):
            m.beam(at(x, ceil_y(x) - 0.03, 2.82), at(x, ceil_y(x) - 0.03, Z1 - 0.08), 0.10, 0.16, BEAM, bev)
            if fine:
                m.beam(at(x, ceil_y(x) - 0.03, -3.38), at(x, ceil_y(x) - 0.03, -3.0), 0.10, 0.16, BEAM, bev)
        for z in (-2.72, -0.9, 0.95, 2.72):
            if fine:
                m.beam(at(0.05, ceil_y(0.05) - 0.045, z), at(3.8, ceil_y(3.8) - 0.045, z), 0.11, 0.10, BEAM, bev)
        # gutter and downpipe
        gx, gy = 4.72, ceil_y(4.65) + 0.05
        for dx, dy, w, h in ((-0.055, 0.03, 0.02, 0.09), (0.0, -0.02, 0.12, 0.02), (0.055, 0.03, 0.02, 0.09)):
            x = s * gx + s * dx
            m.box(x - w / 2, x + w / 2, gy + dy - h / 2, gy + dy + h / 2, Z0, Z1, METAL, 0.004 if fine else 0)
        if fine:
            zp = -2.95 if s > 0 else 2.97
            m.tube([(s * gx, gy - 0.02, zp), (s * 4.09, gy - 0.38, zp), (s * 4.09, 0.18, zp), (s * 4.25, 0.05, zp)], 0.035, METAL)
    m.box(-0.11, 0.11, ceil_y(0) - 0.19, ceil_y(0) - 0.01, -2.8, 2.8, BEAM, bev)  # ridge beam
    m.box(-0.16, 0.16, ceil_y(0) + 0.20, ceil_y(0) + 0.29, Z0 - 0.04, Z1 + 0.04, METAL, bev * 2)

    # slim black chimney above the stove
    n = 10 if fine else 6
    cx, cz = -3.15, 1.30
    base = ceil_y(cx) + 0.10
    m.lathe((cx, base, cz), [(0.19, 0.0), (0.17, 0.22), (0.12, 0.26)], METAL, n)
    m.lathe((cx, base + 0.2, cz), [(0.105, 0.0), (0.105, 1.55)], METAL, n)
    if fine:
        m.lathe((cx, base + 1.22, cz), [(0.125, 0.0), (0.125, 0.06)], METAL, n)
    m.lathe((cx, base + 1.84, cz), [(0.17, 0.0), (0.19, 0.03), (0.03, 0.13)], METAL, n)
    for dx in (-0.08, 0.08):
        m.box(cx + dx - 0.012, cx + dx + 0.012, base + 1.74, base + 1.85, cz - 0.012, cz + 0.012, METAL, 0)

    # posts, footing stones and floor beams
    for z in (-2.85, 2.85):
        m.box(-3.98, 3.98, F - 0.30, F - 0.08, z - 0.09, z + 0.09, FRAME, bev)
    for x in (-3.86, -1.3, 1.3, 3.86):
        for z in (-2.85, 0.0, 2.85):
            if not fine and abs(x) < 2:
                continue
            m.box(x - 0.09, x + 0.09, -0.35, F - 0.08 if z == 0 else F - 0.30, z - 0.09, z + 0.09, shade(TIMBER, 0.2), bev)
    for x in (-3.86, 3.86):
        m.box(x - 0.08, x + 0.08, F - 0.22, F - 0.08, -2.76, 2.76, FRAME, bev)

    if fine:  # warm lamp beside the door
        m.box(4.02, 4.10, F + 1.75, F + 2.02, 1.22, 1.34, METAL, 0.01)
        m.box(4.10, 4.16, F + 1.79, F + 1.95, 1.235, 1.325, (1.0, 0.55, 0.18), 0.01, "Glow")
        m.box(4.02, 4.20, F + 1.98, F + 2.01, 1.21, 1.35, METAL, 0.006)
    outside(m, fine)
    if m.fine:
        finer.outside(m, sys.modules[__name__])
        finer.sag(m, ceil_y)
    return m


# what stands against the house outside; the plan blocks the same boxes
DOOR_BENCH = (4.05, 4.43, 0.66, 1.38)
WOOD_PILE = (4.04, 4.46, -2.62, -0.70)


def outside(m, fine):
    bev = 0.012 if fine else 0.0
    # a plinth of field stones under the walls
    for side in ("right", "left", "back"):
        u = -3.0 if side != "back" else -3.9
        end = 3.0 if side != "back" else 3.9
        while u < end - 0.05:
            w = rng.uniform(0.34, 0.62) if fine else 3.0
            v = min(end, u + w)
            high, proud = rng.uniform(0.21, 0.48), rng.uniform(0.0, 0.07)
            a, b = u + 0.012, v - 0.012
            col = shade(PLINTH, 0.3)
            if side == "back":
                m.box(a, b, -0.35, high, -3.03, -2.86, col, bev * 3, jit=0.018 * fine, skip=((1, 0), (2, 1)))
            else:
                s = 1 if side == "right" else -1
                x0, x1 = sorted((s * 3.86, s * (3.98 + proud)))
                m.box(x0, x1, -0.35, high, a, b, col, bev * 3, jit=0.018 * fine, skip=((1, 0), (0, 0 if s > 0 else 1)))
            u = v
    # dark boards behind the stones, all round and under the deck side: nobody looks under the house
    for wall, half, depth in ((0, 3.74, -2.74), (1, 3.74, 2.74), (2, 2.74, -3.74), (3, 2.74, 3.74)):
        n = int(half * 2 / 0.34) + 1
        for i in range(n):
            u0, u1 = -half + 2 * half * i / n, -half + 2 * half * (i + 1) / n
            col = shade((0.016, 0.012, 0.013), 0.4)
            if wall < 2:
                pts = [(u0, -0.5, depth), (u1, -0.5, depth), (u1, F - 0.07, depth), (u0, F - 0.07, depth)]
                inside = (0.0, 0.0, 0.0)
            else:
                pts = [(depth, -0.5, u0), (depth, -0.5, u1), (depth, F - 0.07, u1), (depth, F - 0.07, u0)]
                inside = (0.0, 0.0, 0.0)
            m.face(pts, col, "Solid", inside)
    # shutters, folded back beside two windows
    for s, z0, z1, win in ((1, -0.82, -0.24, RIGHT_WIN), (-1, 1.30, 1.86, LEFT_WIN)):
        y0, y1 = win[2], win[3]
        def x(a, b, s=s): return sorted((s * a, s * b))
        for i in range(3):
            w = (z1 - z0) / 3
            m.box(*x(4.035, 4.07), y0, y1, z0 + i * w + 0.006, z0 + (i + 1) * w - 0.006, shade(SHUTTER, 0.18), bev * 0.7)
        for y in (y0 + 0.10, y1 - 0.16):
            m.box(*x(4.07, 4.095), y, y + 0.07, z0 + 0.02, z1 - 0.02, shade(SHUTTER, 0.1), bev * 0.7)
        m.beam((s * 4.082, y0 + 0.19, z0 + 0.06), (s * 4.082, y1 - 0.18, z1 - 0.06), 0.022, 0.055, SHUTTER, bev * 0.5)
    # a bench by the door
    x0, x1, z0, z1 = DOOR_BENCH
    for dx in (0.06, 0.19, 0.32):
        m.box(x0 + dx - 0.055, x0 + dx + 0.055, DECK_Y + 0.42, DECK_Y + 0.47, z0, z1, shade(BEAM, 0.25), bev)
    for y in (0.64, 0.80):
        m.box(x0, x0 + 0.035, DECK_Y + y, DECK_Y + y + 0.11, z0, z1, shade(BEAM, 0.25), bev)
    for z in (z0 + 0.08, z1 - 0.08):
        m.box(x0, x0 + 0.05, DECK_Y, DECK_Y + 0.93, z - 0.03, z + 0.03, FRAME, bev)
        m.box(x1 - 0.07, x1 - 0.02, DECK_Y, DECK_Y + 0.42, z - 0.03, z + 0.03, FRAME, bev)
    # split wood stacked under the eave, ends out
    x0, x1, z0, z1 = WOOD_PILE
    m.box(x0, x1, 0.0, 0.08, z0, z1, FRAME, bev)
    for z in (z0 + 0.15, z1 - 0.15):  # sleeper stones, sunk so the pile never floats
        m.box(x0 + 0.03, x1 - 0.03, -0.35, 0.02, z - 0.12, z + 0.12, PLINTH, bev)
    for z in (z0 + 0.03, z1 - 0.03):
        m.box(x1 - 0.09, x1 - 0.03, 0.08, 0.92, z - 0.03, z + 0.03, FRAME, bev)
    sides = 12 if m.fine else 6 if fine else 4
    for row, count in enumerate((12, 11, 12, 11, 9, 6) if fine else (4, 4)):
        step = 0.148 if fine else 0.44
        for i in range(count):
            r = step / 2 * rng.uniform(0.9, 1.08)
            z = z0 + 0.15 + i * step + (row % 2) * step / 2
            y = 0.08 + step / 2 + row * step * 0.86
            end = x1 + rng.uniform(-0.05, 0.01)
            turn = rng.uniform(0, 1)
            ring = [(y + r * math.sin(turn + 6.283 * k / sides), z + r * math.cos(turn + 6.283 * k / sides)) for k in range(sides)]
            bark = shade((0.085, 0.048, 0.028), 0.3)
            for k in range(sides):
                p, q = ring[k], ring[(k + 1) % sides]
                m.face([(x0, p[0], p[1]), (end, p[0], p[1]), (end, q[0], q[1]), (x0, q[0], q[1])], bark, "Solid", (4.2, y, z))
            m.face([(end, p[0], p[1]) for p in ring], shade((0.55, 0.33, 0.14), 0.22), "Solid", (4.2, y, z))
    m.box(x0, x1 + 0.03, 0.93, 0.965, z0, z1, BEAM, bev)
    # ivy up the corner nearest the reading side of the lake
    for stem in ((2.86, 0.0), (2.62, 0.3), (2.95, 0.6)):
        path = [(-4.055, 0.0, stem[0])]
        for k in range(1, 6 if stem[1] < 0.5 else 4):
            path.append((-4.06, k * 0.55 + rng.uniform(-0.1, 0.1), stem[0] + rng.uniform(-0.17, 0.12)))
        m.tube(path, 0.011, (0.070, 0.045, 0.028))
        for a, b in zip(path, path[1:]):
            for i in range(11 if fine else 2):
                t = rng.random()
                base = (-4.065, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t)
                tip = (base[0] - rng.uniform(0.02, 0.07), base[1] + rng.uniform(-0.15, 0.08), min(3.05, base[2] + rng.uniform(-0.17, 0.17)))
                m.leaf(base, tip, rng.uniform(0.13, 0.20) * (1 if fine else 2), shade(IVY, 0.45))
    for i in range(48 if fine else 8):  # round the corner onto the front
        y = rng.random() ** 1.4 * 2.4
        base = (rng.uniform(-4.02, -3.82), y + 0.1, 3.04)
        tip = (base[0] + rng.uniform(-0.13, 0.13), base[1] + rng.uniform(-0.14, 0.07), 3.04 + rng.uniform(0.02, 0.07))
        m.leaf(base, tip, rng.uniform(0.12, 0.18), shade(IVY, 0.45))


DECK_STEPS = [(4.0, 5.4, 0.30, 0.60, 0.373), (4.0, 5.4, 0.0, 0.30, 0.187)]


def build_deck(lod=0):
    m = Model("CabinDeck")
    fine = lod == 0
    bev = 0.012 if fine else 0.0
    t = 0.05
    # planks of the front deck (reaching over the water) and the walk to the door
    zs = cuts(3.04, 6.8, [], 0.19 if fine else 9)
    for n, (a, b) in enumerate(zip(zs, zs[1:])):
        joint = rng.uniform(-1.5, 3.0)
        ends = [-4.2, joint, 5.4] if fine else [-4.2, 5.4]
        for i, (u0, u1) in enumerate(zip(ends, ends[1:])):
            over = rng.uniform(-0.04, 0.05) if fine else 0
            x0 = u0 - (over if i == 0 else -0.006)
            x1 = u1 + (over if u1 == 5.4 else -0.006)
            m.box(x0, x1, DECK_Y - t, DECK_Y - rng.uniform(0, 0.006 * fine), a + 0.006 * fine, b - 0.006 * fine, shade(DECK, 0.22 if fine else 0), bev * 0.7)
    zs = cuts(0.60, 3.04, [], 0.19 if fine else 9)
    for a, b in zip(zs, zs[1:]):
        m.box(4.04, 5.4 + (rng.uniform(-0.03, 0.04) if fine else 0), DECK_Y - t, DECK_Y, a + 0.006 * fine, b - 0.006 * fine, shade(DECK, 0.22 if fine else 0), bev * 0.7)
    for x0, x1, z0, z1, y in DECK_STEPS:
        m.box(x0, x1, y - t, y, z0, z1 - 0.012, shade(DECK, 0.15), bev)
    for x in (4.10, 5.30):  # step stringers
        m.beam((x, 0.0, 0.05), (x, 0.44, 0.66), 0.07, 0.16, FRAME, bev)
    if m.fine:
        finer.steps(m, sys.modules[__name__])
    # frame and posts, down into the water
    for z in (3.12, 4.9, 6.68):
        m.box(-4.14, 5.34, DECK_Y - 0.21, DECK_Y - t, z - 0.07, z + 0.07, FRAME, bev)
    for x in (4.12, 5.28):
        m.box(x - 0.06, x + 0.06, DECK_Y - 0.19, DECK_Y - t, 0.64, 3.05, FRAME, bev)
    for x in (-4.05, -1.0, 2.0, 5.25):
        for z in (4.9, 6.68):
            m.box(x - 0.09, x + 0.09, -0.95, DECK_Y - 0.21, z - 0.09, z + 0.09, shade(TIMBER, 0.25), bev * 2, jit=0.012 * fine)
    for x, z in ((-4.05, 3.12), (2.0, 3.12), (5.25, 3.12), (5.25, 0.75)):
        m.box(x - 0.09, x + 0.09, -0.4, DECK_Y - 0.19, z - 0.09, z + 0.09, shade(TIMBER, 0.25), bev * 2)
    # railing on the left side only
    for z in (3.12, 4.35, 5.55, 6.72):
        m.box(-4.20, -4.10, DECK_Y - 0.1, DECK_Y + 0.98, z - 0.05, z + 0.05, FRAME, bev, jit=0.006 * fine)
    m.box(-4.23, -4.07, DECK_Y + 0.98, DECK_Y + 1.05, 3.04, 6.82, BEAM, bev)
    for y in (0.36, 0.66) if fine else (0.66,):
        m.tube([(-4.15, DECK_Y + y, 3.12), (-4.15, DECK_Y + y - 0.012, 4.95), (-4.15, DECK_Y + y, 6.72)], 0.012, METAL)
    # bench, facing the water, a little askew
    yaw = 0.07
    cx, cz = -2.6, 3.9
    def at(x, y, z):
        return (cx + x * math.cos(yaw) + z * math.sin(yaw), DECK_Y + y, cz - x * math.sin(yaw) + z * math.cos(yaw))
    for dz in (-0.14, 0.0, 0.14):
        m.obox(at(0, 0.45, dz), (1.7, 0.05, 0.125), shade(BEAM, 0.2), yaw, bev)
    for dy in (0.68, 0.84):
        m.obox(at(0, dy, -0.25 - (dy - 0.68) * 0.2), (1.7, 0.12, 0.04), shade(BEAM, 0.2), yaw, bev, tilt=-0.2)
    for x in (-0.72, 0.72):
        m.obox(at(x, 0.215, 0.14), (0.07, 0.43, 0.07), FRAME, yaw, bev)
        m.beam(at(x, 0.0, -0.17), at(x, 0.95, -0.31), 0.07, 0.07, FRAME, bev)
        m.obox(at(x, 0.39, 0.0), (0.06, 0.07, 0.36), FRAME, yaw, bev)
    if fine:  # a lantern at the far corner
        m.box(5.02, 5.22, DECK_Y, DECK_Y + 0.04, 6.35, 6.55, METAL, 0.008)
        m.box(5.05, 5.19, DECK_Y + 0.04, DECK_Y + 0.25, 6.38, 6.52, (1.0, 0.5, 0.14), 0.01, "Glow")
        for x in (5.04, 5.20):
            for z in (6.37, 6.53):
                m.box(x - 0.009, x + 0.009, DECK_Y, DECK_Y + 0.27, z - 0.009, z + 0.009, METAL, 0)
        m.lathe((5.12, DECK_Y + 0.25, 6.45), [(0.14, 0.0), (0.05, 0.07)], METAL, 4, turn=math.pi / 4)
    return m


def build_door(lod=0):
    """Origin at the hinge (front side of the opening, floor height, outer face); the leaf runs towards -z."""
    m = Model("CabinDoor")
    fine = lod == 0
    bev = 0.01 if fine else 0.0
    w, h = DOOR["z1"] - DOOR["z0"] - 0.03, DOOR["h"] - 0.03
    x0, x1 = -0.13, -0.06
    win = (0.30, 0.52, 0.75, 1.80)  # from the hinge: z from/to, height from/to
    pts = cuts(0.01, w, [win[0], win[1]], 0.13 if fine else 9)
    for a, b in zip(pts, pts[1:]):
        col = shade(TIMBER, 0.25 if fine else 0)
        hole = win[0] - 1e-3 <= a and b <= win[1] + 1e-3
        for y0, y1 in ((0.015, win[2]), (win[3], h)) if hole else ((0.015, h),):
            m.box(x0, x1, y0, y1, -b, -a, col, bev)
    m.face([(-0.095, win[2], -win[0]), (-0.095, win[2], -win[1]), (-0.095, win[3], -win[1]), (-0.095, win[3], -win[0])], GLASS, "Glass", (-1, 1, 0))
    for y0, y1 in ((win[2] - 0.05, win[2]), (win[3], win[3] + 0.05)):
        m.box(x0 - 0.015, x1 + 0.015, y0, y1, -win[1] - 0.05, -win[0] + 0.05, FRAME, bev)
    for z0, z1 in ((win[0] - 0.05, win[0]), (win[1], win[1] + 0.05)):
        m.box(x0 - 0.015, x1 + 0.015, win[2], win[3], -z1, -z0, FRAME, bev)
    hz = -(w - 0.10)
    for x, s in ((x0, -1), (x1, 1)):  # handles
        m.box(*sorted((x + s * 0.002, x + s * 0.02)), 0.93, 1.15, hz - 0.035, hz + 0.035, METAL, bev * 0.5)
        m.box(*sorted((x + s * 0.02, x + s * 0.07)), 1.045, 1.07, hz - 0.012, hz + 0.012, METAL, 0)
        m.box(*sorted((x + s * 0.05, x + s * 0.075)), 1.04, 1.075, hz - 0.012, hz + 0.13, METAL, bev * 0.5)
    if m.fine:
        finer.door_iron(m, w)
    return m


DOOR_HINGE = (4.0, F, DOOR["z1"] - 0.015)
