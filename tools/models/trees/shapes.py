"""The trees themselves, as plain lists of points. Z is up here (Blender); the export turns it."""
import math
import random

from mathutils import Vector

from leaves import CELLS

SOLID, LEAF = 0, 1

# linear colours; needle and leaf colours are multiplied with the picture
BARK = (0.060, 0.040, 0.036)
BARK_HIGH = (0.135, 0.060, 0.032)
GROOVE = (0.018, 0.014, 0.018)
DEAD = (0.085, 0.072, 0.068)
WOOD = (0.30, 0.17, 0.072)
NEEDLE = (0.028, 0.092, 0.084)
NEEDLE_2 = (0.044, 0.112, 0.072)
YOUNG = (0.050, 0.132, 0.070)
BIRCH_BARK = (0.50, 0.50, 0.46)
BIRCH_MARK = (0.025, 0.022, 0.025)
BIRCH_LEAF = (0.34, 0.26, 0.035)
LARCH = (0.30, 0.145, 0.022)
MOSS = (0.046, 0.082, 0.016)
SOIL = (0.040, 0.024, 0.018)

UP = Vector((0, 0, 1))


class Mesh:
    def __init__(self):
        self.verts, self.wind, self.faces = [], [], []

    def v(self, p, wind):
        self.verts.append(Vector(p))
        self.wind.append(max(0.0, min(1.0, wind)))
        return len(self.verts) - 1

    def face(self, idx, colour, mat=SOLID, uv=None):
        cols = colour if isinstance(colour, list) else [colour] * len(idx)
        self.faces.append((list(idx), cols, uv or [(0.0, 0.0)] * len(idx), mat))

    def tris(self):
        return sum(len(f[0]) - 2 for f in self.faces)


def shade(c, k):
    return tuple(x * k for x in c)


def mix(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def radial(a):
    return Vector((math.cos(a), math.sin(a), 0))


def tube(m, points, radii, sides, colour, wind, cap=True):
    """A tapered, bent limb. Ends in a point when the last radius is 0."""
    rings = []
    a = None
    for i, (p, r) in enumerate(zip(points, radii)):
        d = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
        a = d.orthogonal().normalized() if a is None else (a - d * a.dot(d)).normalized()
        b = d.cross(a)
        if r <= 0:
            rings.append([m.v(p, wind[i])])
        else:
            rings.append([m.v(p + (a * math.cos(k * math.tau / sides) + b * math.sin(k * math.tau / sides)) * r, wind[i])
                          for k in range(sides)])
    for i in range(len(rings) - 1):
        lo, hi = rings[i], rings[i + 1]
        for k in range(sides):
            j = (k + 1) % sides
            m.face([lo[k], lo[j], hi[0]] if len(hi) == 1 else [lo[k], lo[j], hi[j], hi[k]], colour)
    if cap and len(rings[-1]) > 1:
        c = m.v(points[-1] + (points[-1] - points[-2]).normalized() * radii[-1] * 0.5, wind[-1])
        for k in range(sides):
            m.face([rings[-1][k], rings[-1][(k + 1) % sides], c], shade(WOOD, 0.45))


class Trunk:
    """Centre line and width of a standing trunk."""

    def __init__(self, rng, height, radius, lean, wobble, roots=5):
        self.h, self.r, self.roots = height, radius, roots
        a = rng.uniform(0, math.tau)
        self.lean = radial(a) * lean * height
        self.wobble = wobble
        self.phase = [rng.uniform(0, math.tau) for _ in range(5)]

    def at(self, z):
        t = max(z, 0.0) / self.h
        p = self.phase
        w = self.wobble * min(1.0, t * 4)
        return Vector((self.lean.x * t ** 1.5 + w * math.sin(t * 9 + p[0]) + w * 0.5 * math.sin(t * 23 + p[1]),
                       self.lean.y * t ** 1.5 + w * math.sin(t * 8 + p[2]) + w * 0.5 * math.sin(t * 19 + p[3]),
                       z))

    def radius(self, z):
        return self.r * max(0.05, 1 - z / self.h) ** 0.8

    def skin(self, z, a):
        """Width at this height and side, root flare included."""
        flare = max(0.0, 1 - max(z, 0) / (self.r * 3.2)) ** 2
        root = max(0.0, math.cos(self.roots * a + self.phase[4])) ** 2
        return self.radius(max(z, 0)) * (1 + flare * (0.25 + (1.1 + 0.4 * math.sin(a * 2 + self.phase[0])) * root))

    def on(self, z, a, out=1.0):
        return self.at(z) + radial(a) * self.skin(z, a) * out

    def wind(self, z):
        return 0.30 * (z / self.h) ** 2


def trunk_mesh(m, tr, top, levels, sides, colour_at):
    """The smooth core of a trunk; its bark is laid on top of it."""
    zs = [-0.35 if top > 3 else -0.15]
    low = min(3.2, top * 0.35)
    near = max(2, int(levels * 0.4))
    zs += [low * (i / near) ** 1.5 for i in range(near + 1)]
    far = max(2, levels - near)
    zs += [low + (top - low) * i / far for i in range(1, far + 1)]
    rings = [[m.v(tr.on(z, k * math.tau / sides), tr.wind(max(z, 0))) for k in range(sides)] for z in zs]
    for n in range(len(rings) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            m.face([rings[n][k], rings[n][j], rings[n + 1][j], rings[n + 1][k]],
                   [colour_at(max(0.0, zs[i])) for i in (n, n, n + 1, n + 1)])
    last = rings[-1]
    mid = m.v(tr.at(top) + Vector((0, 0, 0.05)), tr.wind(top))
    for k in range(sides):
        m.face([last[k], last[(k + 1) % sides], mid], colour_at(top))


def plate(m, surf, s0, s1, a0, a1, width, colour, wind):
    """One broken plate of bark: slanted ends, a low ridge down its middle, edges sunk into the wood.
    surf(along, around, out) gives the point."""
    mid, am = (s0 + s1) / 2, (a0 + a1) / 2
    slant = (s1 - s0) * 0.16
    ids = [m.v(surf(*p), wind) for p in (
        (s0, a0, 1.0), (s0 + slant, a0 + width, 1.0), (mid + slant, am + width * 1.15, 1.0),
        (s1, a1 + width * 0.7, 1.0), (s1 - slant * 1.6, a1 - width * 0.7, 1.0), (mid - slant, am - width, 1.0),
        (s0 + (s1 - s0) * 0.22, a0 * 0.8 + am * 0.2, 1.09), (s1 - (s1 - s0) * 0.25, a1 * 0.8 + am * 0.2, 1.09))]
    a, b, c, d, e, f, lo, hi = ids
    for idx, k in (((a, b, lo), 0.86), ((b, c, hi, lo), 1.08), ((c, d, hi), 1.08), ((d, e, hi), 0.94),
                   ((e, f, lo, hi), 0.88), ((f, a, lo), 0.88)):
        m.face(list(idx), shade(colour, k))


def bark(m, rng, surf, start, end, girth, lanes, length, colour_at, wind_at):
    """Plates in staggered lanes that drift sideways, so the furrows between them split and join."""
    step = math.tau / lanes
    for lane in range(lanes):
        s = start + rng.uniform(0, length)
        a = lane * step + rng.uniform(-.2, .2) * step
        while s < end - length * 0.4:
            ln = min(length * rng.uniform(0.6, 1.5), end - s)
            a1 = lane * step + rng.uniform(-.55, .55) * step
            plate(m, surf, s, s + ln, a, a1, step * rng.uniform(0.30, 0.52), shade(colour_at(s), rng.uniform(0.92, 1.1)),
                  wind_at(s))
            s += ln + girth * rng.uniform(0.05, 0.4)
            a = a1 + rng.uniform(-.3, .3) * step


def dead_twig(m, rng, base, az, length, radius, wind, detail):
    """A dry, bent stick with a broken end, sometimes forked."""
    d = Vector((math.cos(az), math.sin(az), rng.uniform(-0.25, 0.25)))
    pts, p = [base], base
    segs = 3 if detail else 1
    for i in range(segs):
        d = (d + Vector((rng.uniform(-.4, .4), rng.uniform(-.4, .4), rng.uniform(-.55, .25)))).normalized()
        p = p + d * (length / segs)
        pts.append(p)
    radii = [radius * (1 - 0.7 * i / segs) for i in range(segs)] + [0]
    tube(m, pts, radii, 3, DEAD, [wind] * len(pts), cap=False)
    if detail and rng.random() < 0.65:
        s = pts[rng.choice((1, 2))]
        f = (d + Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-.3, .9)))).normalized()
        e = s + f * length * 0.35
        tube(m, [s, s.lerp(e, 0.55) + Vector((0, 0, -0.08)), e], [radius * 0.4, radius * 0.25, 0], 3, DEAD,
             [wind] * 3, cap=False)


def card(m, grid, cell, colour, winds, us, vspan=(0.0, 1.0), tone=None):
    """A bent card: grid[i][j] points, i along the branch (at us[i]), j across it."""
    u0, v0, s = CELLS[cell]
    n, w = len(grid) - 1, len(grid[0]) - 1
    ids = [[m.v(p, winds[i]) for p in row] for i, row in enumerate(grid)]
    for i in range(n):
        for j in range(w):
            corners = ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))
            uv = [(u0 + s * (0.004 + 0.992 * us[a]), v0 + s * (vspan[0] + (vspan[1] - vspan[0]) * b / w)) for a, b in corners]
            cols = [shade(colour, tone[a]) if tone else colour for a, b in corners]
            m.face([ids[a][b] for a, b in corners], cols, LEAF, uv)


# where a branch card bends: at the crest near the trunk, in the hanging part, at the raised tip
BENDS = {2: (0.0, 0.62, 1.0), 3: (0.0, 0.3, 0.68, 1.0), 4: (0.0, 0.26, 0.5, 0.74, 1.0),
         5: (0.0, 0.2, 0.4, 0.6, 0.8, 1.0), 6: (0.0, 0.16, 0.32, 0.5, 0.66, 0.83, 1.0)}


def bough(m, rng, b, seg, wide=1.0, fin=True, wood=False, tuft=False):
    """One live branch: a roofed card along it, a hanging card below it, and its wood."""
    L, hw = b["len"], b["len"] * b["wide"] * wide
    out = radial(b["az"])
    side = Vector((-out.y, out.x, 0))
    rise, droop, lift = b["rise"], b["droop"], b["lift"]

    def path(u):
        return b["base"] + out * (L * u) + Vector((0, 0, L * (rise * u - droop * u * u + lift * max(0, u - 0.55) ** 2)))

    w0 = b["wind"]
    us = BENDS[seg]
    winds = [w0 + 0.45 * u for u in us]
    roll = b["roll"]
    across = (side * math.cos(roll) + UP * math.sin(roll)).normalized()
    jag = random.Random(b["seed"])
    grid, under = [], []
    for u in us:
        p = path(u)
        h = hw * (0.55 + 0.45 * math.sin(math.pi * min(1.0, u * 0.9 + 0.1)))
        grid.append([p + across * (s * h) + Vector((0, 0, -abs(s) * h * b["roof"] + jag.uniform(-.06, .06) * L * abs(s)))
                     for s in (-1, 0, 1)])
        under.append([p + Vector((0, 0, -h * 0.75)) - across * (h * 0.22), p])
    tone = [0.70 + 0.45 * u for u in us]
    card(m, grid, b["cell"], b["colour"], winds, us, tone=tone)
    if fin:
        card(m, under, b["cell"] ^ (1 if b["cell"] < 2 else 0), shade(b["colour"], 0.72), winds, us, (0.04, 0.5), tone)
    if wood:
        pts = [path(u) for u in (0.0, 0.3, 0.68)]
        r = L * 0.026
        tube(m, pts, [r, r * 0.65, 0], 3, b["bark"], [w0, w0 + 0.1, w0 + 0.3], cap=False)
    if tuft:
        a = path(rng.uniform(0.3, 0.55))
        sgn = rng.choice((-1, 1))
        d = (out * 0.8 + side * sgn * 0.7 + Vector((0, 0, rng.uniform(-.15, .35)))).normalized()
        lat = d.cross(UP).normalized()
        ln = L * 0.5
        g = []
        for u in BENDS[2]:
            p = a + d * ln * u + Vector((0, 0, ln * (0.1 * u - 0.45 * u * u)))
            tilt = (lat + UP * 0.7 * sgn).normalized()
            g.append([p - tilt * ln * 0.34, p + tilt * ln * 0.34])
        card(m, g, b["cell"], shade(b["colour"], 0.9), [w0 + 0.2, w0 + 0.35, w0 + 0.55], BENDS[2])


def leaf_blade(m, b, wide):
    """The far step of a branch: one tilted card, four triangles, so nearly every branch can stay."""
    L, hw = b["len"], b["len"] * b["wide"] * wide
    out = radial(b["az"])
    side = Vector((-out.y, out.x, 0))
    tilt = 0.95 if b["seed"] % 2 else -0.95
    across = side * math.cos(tilt) + UP * math.sin(tilt)
    grid = []
    for u in BENDS[2]:
        p = b["base"] + out * (L * u) + Vector((0, 0, L * (b["rise"] * u - b["droop"] * u * u + b["lift"] * max(0, u - 0.55) ** 2)))
        h = hw * (0.55 + 0.45 * math.sin(math.pi * min(1.0, u * 0.9 + 0.1)))
        grid.append([p - across * h, p + across * h])
    card(m, grid, b["cell"], b["colour"], [b["wind"] + 0.45 * u for u in BENDS[2]], BENDS[2],
         tone=[0.70 + 0.45 * u for u in BENDS[2]])


def thin_out(items, keep):
    """Keep about `keep` branches spread over height and around the trunk, longest first."""
    items = sorted(items, key=lambda b: b["base"].z)
    out = []
    for n in range(keep):
        group = items[n * len(items) // keep:(n + 1) * len(items) // keep]
        if not group:
            continue
        target = n * 2.4
        out.append(max(group, key=lambda b: b["len"] * (1.6 + math.cos(b["az"] - target))))
    return out


def widened(b, widen, limit):
    """Width factor for a far step: small branches grow to fill, long ones never become big fans."""
    return max(1.0, min(widen, limit / (b["len"] * b["wide"])))


# ---------------------------------------------------------------- conifers

PINES = {
    #           seed height radius lean  crown_from reach  step  per  gap   dead  colour
    "PineTallA": dict(seed=3, h=38.0, r=0.58, lean=0.025, start=0.27, reach=5.2, step=0.66, per=4, gap=0.08, twigs=30, col=NEEDLE, rag=0.30, holes=2, asym=0.22),
    "PineTallB": dict(seed=19, h=33.0, r=0.50, lean=0.055, start=0.30, reach=4.4, step=0.60, per=3, gap=0.12, twigs=26, col=NEEDLE_2, rag=0.45, holes=3, asym=0.30),
    "PineTallC": dict(seed=41, h=30.0, r=0.54, lean=0.040, start=0.26, reach=5.3, step=0.66, per=4, gap=0.14, twigs=24, col=NEEDLE, rag=0.45, holes=3, asym=0.34),
    "PineThin": dict(seed=7, h=28.0, r=0.34, lean=0.070, start=0.38, reach=3.2, step=1.0, per=3, gap=0.36, twigs=54, col=NEEDLE_2, rag=0.60, holes=2, asym=0.35),
    "PineYoungA": dict(seed=13, h=4.6, r=0.11, lean=0.03, start=0.08, reach=1.45, step=0.20, per=4, gap=0.06, twigs=3, col=YOUNG, rag=0.30, holes=0, asym=0.15),
    "PineYoungB": dict(seed=29, h=2.4, r=0.07, lean=0.06, start=0.10, reach=0.95, step=0.14, per=4, gap=0.08, twigs=2, col=YOUNG, rag=0.45, holes=0, asym=0.20),
    "Larch": dict(seed=23, h=27.0, r=0.42, lean=0.035, start=0.24, reach=4.6, step=0.60, per=4, gap=0.10, twigs=16, col=LARCH, rag=0.35, holes=2, asym=0.20),
}


def conifer(name, cut=None, budget=None):
    """With `cut` the same tree as it lies once it is down: from that height up, at most `budget` triangles."""
    p = PINES[name]
    rng = random.Random(p["seed"])
    H = p["h"]
    young, larch, thin = "Young" in name, name == "Larch", name == "PineThin"
    tr = Trunk(rng, H, p["r"], p["lean"], 0.0 if young else (0.28 if thin else 0.18))
    leader = min(0.8, H * 0.07)  # the one bare shoot at the very top
    top = H - leader
    branches = []
    z0 = H * p["start"]
    z = z0
    az = rng.uniform(0, math.tau)
    heavy = rng.uniform(0, math.tau)  # the side that carries more
    # real gaps: at these heights most of one side is missing
    holes = [(0.14 + 0.62 * (i + rng.uniform(.2, .8)) / max(1, p["holes"]), heavy + math.pi + rng.uniform(-1.6, 1.6))
             for i in range(p["holes"])]
    while z < top - 0.04:
        s = (z - z0) / (top - z0)
        profile = (1 - s) ** 0.85 * (0.62 + 0.38 * min(1.0, s * 3.5))
        for k in range(p["per"]):
            az += 2.4 + rng.uniform(-0.35, 0.35)
            torn = any(abs(s - hs) < 0.055 and math.cos(az - ha) > -0.2 for hs, ha in holes)
            if s < 0.78 and (torn or rng.random() < p["gap"]):
                continue
            zz = min(top - 0.03, max(z0 * 0.96, z + rng.uniform(-0.45, 0.45) * p["step"] * (1 - 0.6 * s)))
            lop = 1 + p["asym"] * math.cos(az - heavy - s * 2.0)
            length = p["reach"] * profile * lop * rng.uniform(1 - p["rag"] * (1 - s * 0.7), 1.08)
            length = max(length, min(p["reach"] * 0.2, 0.22 + 1.3 * (1 - s)) * rng.uniform(.8, 1.2))
            base = tr.at(zz) + radial(az) * tr.radius(zz) * 0.5
            if young:
                rise, droop, lift = 0.55 - 0.1 * (1 - s), 0.45, 0.55
            elif larch:
                rise, droop, lift = 0.35 + 0.25 * s, 0.85 - 0.45 * s, 1.1
            else:
                rise, droop, lift = 0.50 + 0.20 * s, 1.05 - 0.60 * s, 1.15
            branches.append(dict(
                base=base, az=az, len=length, wide=rng.uniform(0.33, 0.44) + 0.16 * s * s,
                rise=rise + rng.uniform(-.08, .1), droop=droop + rng.uniform(-.1, .1), lift=lift,
                roll=rng.uniform(-.35, .35), roof=rng.uniform(0.35, 0.65),
                cell=3 if larch else rng.choice((0, 1)), colour=shade(p["col"], rng.uniform(0.82, 1.18)),
                bark=BARK, wind=tr.wind(zz) + 0.05, seed=rng.randrange(1 << 30)))
        z += p["step"] * rng.uniform(0.8, 1.2) * (1.0 - 0.68 * s)

    def colour_at(z):
        return mix(mix(BARK, GROOVE, 0.3), BARK_HIGH, max(0.0, min(1.0, (z / H - 0.3) * 1.8)))

    def plate_colour(z):
        return mix(shade(BARK, 1.2), BARK_HIGH, max(0.0, min(1.0, (z / H - 0.3) * 1.8)))

    twigs = []
    for i in range(p["twigs"]):
        lo, hi = (0.05, 0.75) if thin else (0.06, p["start"] + 0.12)
        zz = H * (lo + (hi - lo) * (i + rng.random()) / p["twigs"])
        a = rng.uniform(0, math.tau)
        twigs.append(dict(base=tr.at(zz) + radial(a) * tr.radius(zz) * 0.8, az=a,
                          len=rng.uniform(0.3, 1.0) * p["reach"] * (0.55 if thin else 0.36),
                          r=tr.radius(zz) * rng.uniform(0.14, 0.24), wind=tr.wind(zz), seed=rng.randrange(1 << 30)))

    lods = []
    for lod in range(3):
        m = Mesh()
        levels, sides = ((8, 9) if young else (22, 14), (9, 7), (4, 5))[lod]
        trunk_mesh(m, tr, top, levels, sides, colour_at)
        if not young and lod == 0:
            bark(m, random.Random(p["seed"] + 100), tr.on, 0.25, min(H * 0.34, 11.0), tr.r,
                 8 if thin else 10, 1.15, plate_colour, tr.wind)
        if cut is not None:
            m = end_cut(m, tr, cut, levels, sides, shade(BARK, 1.6), name if lod == 0 else None)
        tip = tr.at(H) + Vector((0.04, 0.02, 0))
        tube(m, [tr.at(top - 0.05), tip], [tr.radius(top) * (1, 1.2, 1.6)[lod], 0], 3, shade(p["col"], 0.8), [0.35, 0.55], cap=False)
        step = (1, 2, 6)[lod]
        for i, t in enumerate(twigs):
            # felled: half the dry sticks lie under the trunk, and their triangles buy needles
            if cut is not None and (t["base"].z < cut or i % (4 if thin else 2)):
                continue
            if i % step == 0 or (thin and i % max(1, step // 2) == 0):
                dead_twig(m, random.Random(t["seed"]), t["base"], t["az"], t["len"], t["r"] * (1, 1.3, 1.8)[lod],
                          t["wind"], lod == 0)
        live = branches if cut is None else [b for b in branches if b["base"].z >= cut]
        if lod == 0 and cut is not None:
            fewer(m, live, budget, lambda to, b: bough(to, random.Random(b["seed"]), b, 2 if b["len"] < p["reach"] * 0.3 else 3))
        elif lod == 0:
            small = [b for b in branches if b["len"] < p["reach"] * 0.3]
            large = [b for b in branches if b["len"] >= p["reach"] * 0.3]
            for b in small:
                bough(m, random.Random(b["seed"]), b, 2)
            per = (8900 - m.tris()) / max(1, len(large))
            tuft, wood = per >= 37, per >= 33
            seg = 6 if per >= 52 else 5 if per >= 44 else 4 if per >= 30 else 3
            if per < 18:
                large = thin_out(large, int((8900 - m.tris()) / 18))
            for b in large:
                bough(m, random.Random(b["seed"]), b, seg, 1.0, True, wood, tuft)
        elif lod == 1:
            # a felled young tree has lost its lowest branches: this step must stay under the first
            room = 2450 if cut is None else min(2450, int(lods[0].tris() * 0.7))
            keep = min(len(live), max(8, int((room - m.tris()) / 18)))
            widen = max(1.05, (len(live) / keep) ** 0.6 * 1.05)
            for b in thin_out(live, keep):
                bough(m, random.Random(b["seed"]), b, 3, widened(b, widen, p["reach"] * 0.46))
        else:
            keep = min(len(live), max(6, int((498 - m.tris()) / 4)))
            widen = max(1.1, (len(live) / keep) ** 0.5)
            for b in thin_out(live, keep):
                leaf_blade(m, b, widened(b, widen, p["reach"] * 0.46))
        lods.append(m)
    return lods


# ---------------------------------------------------------------- birch

def cross_mark(m, rng, tr, z, a, span, height, wind):
    """A thin curved dash round a birch trunk, pointed at both ends."""
    sag = rng.uniform(-1.2, 1.2) * height
    rows = []
    for i, (t, h) in enumerate(((0, 0.0), (0.3, 1.0), (0.7, 0.8), (1, 0.0))):
        zz, aa = z + sag * math.sin(math.pi * t), a + span * (t - 0.5)
        if h:
            rows.append([m.v(tr.on(zz - height * h / 2, aa, 1.035), wind), m.v(tr.on(zz + height * h / 2, aa, 1.035), wind)])
        else:
            rows.append([m.v(tr.on(zz, aa, 1.02), wind)])
    for lo, hi in zip(rows, rows[1:]):
        if len(lo) == 1:
            m.face([lo[0], hi[0], hi[1]], BIRCH_MARK)
        elif len(hi) == 1:
            m.face([lo[0], hi[0], lo[1]], BIRCH_MARK)
        else:
            m.face([lo[0], hi[0], hi[1], lo[1]], BIRCH_MARK)


def birch(cut=None, budget=None):
    rng = random.Random(31)
    H = 19.0
    tr = Trunk(rng, H, 0.27, 0.07, 0.11, roots=4)

    def colour_at(z):
        return mix(BIRCH_MARK, shade(BIRCH_BARK, 0.9 + 0.1 * math.sin(z * 1.7)), max(0.0, min(1.0, (z - 0.45) * 1.6)))

    limbs, twigs, clumps = [], [], []
    az = 0.0

    def clump(q, a, s, z):
        clumps.append(dict(
            base=q, az=a, len=rng.uniform(0.55, 0.95) * (1 - 0.2 * s), wide=rng.uniform(0.42, 0.55),
            rise=rng.uniform(-.1, .35), droop=rng.uniform(.6, 1.1), lift=0.0, roll=rng.uniform(-.9, .9),
            roof=rng.uniform(.3, .7), cell=2, colour=shade(BIRCH_LEAF, rng.uniform(.75, 1.3)), bark=BARK,
            wind=tr.wind(z) + 0.2, seed=rng.randrange(1 << 30)))

    for i in range(19):
        z = H * (0.34 + 0.60 * i / 19) + rng.uniform(-.4, .4)
        az += 2.4 + rng.uniform(-.5, .5)
        s = (z / H - 0.34) / 0.66
        length = 4.6 * (1 - s * 0.7) * rng.uniform(0.6, 1.1)
        d = radial(az)
        a = tr.at(z)
        pts = [a, a + d * length * 0.4 + Vector((0, 0, length * 0.45)),
               a + d * length * 0.75 + Vector((rng.uniform(-.3, .3), rng.uniform(-.3, .3), length * 0.65)),
               a + d * length + Vector((0, 0, length * 0.55))]
        limbs.append((pts, tr.radius(z) * 0.55, tr.wind(z)))
        for k in range(11):
            x = (0.3 + 0.7 * k / 10) * 3
            j = min(int(x), 2)
            root = pts[j].lerp(pts[j + 1], x - j)
            end = root + Vector((rng.uniform(-.75, .75), rng.uniform(-.75, .75), rng.uniform(-.25, .5)))
            if k == 10:
                end = pts[3]
            twigs.append((root, end, tr.wind(z) + 0.15))
            clump(end, math.atan2(end.y - root.y, end.x - root.x) if k < 10 else az, s, z)
    for k in range(12):  # the crown closes round the leader
        z = H * (0.86 + 0.125 * k / 12)
        a = k * 2.4
        end = tr.at(z) + radial(a) * (0.85 * (1 - k / 14)) + Vector((0, 0, 0.3))
        twigs.append((tr.at(z - 0.3), end, 0.4))
        clump(end, a, 0.9, z)

    lods = []
    for lod in range(3):
        m = Mesh()
        r2 = random.Random(32)
        trunk_mesh(m, tr, H * 0.955, (26, 9, 4)[lod], (12, 7, 5)[lod], colour_at)
        tube(m, [tr.at(H * 0.95), tr.at(H + 0.2)], [tr.radius(H * 0.955), 0], 3, shade(BIRCH_BARK, 0.5), [0.35, 0.5], cap=False)
        if lod == 0:
            # the cracked dark foot
            bark(m, random.Random(33), tr.on, 0.02, 1.35, tr.r, 9, 0.55, lambda z: mix(GROOVE, DEAD, 0.25 + z * 0.4), tr.wind)
        if cut is not None:
            m = end_cut(m, tr, cut, (26, 9, 4)[lod], (12, 7, 5)[lod], shade(BIRCH_BARK, 0.8), "Birch" if lod == 0 else None)
        for _ in range((90, 30, 0)[lod]):
            z = r2.uniform(1.3, H * 0.8)
            cross_mark(m, r2, tr, z, r2.uniform(0, math.tau), r2.uniform(0.7, 2.6), r2.uniform(0.045, 0.11) * (1, 1.4, 1)[lod], tr.wind(z))
        for i, (pts, r, w) in enumerate(limbs):
            if lod == 2 and i % 2:
                continue
            q = pts if lod == 0 else [pts[0], pts[2], pts[3]]
            tube(m, q, [r * (1 - k / (len(q) - 1)) for k in range(len(q))], (5, 3, 3)[lod], shade(BIRCH_BARK, 0.4),
                 [w + 0.1 * k for k in range(len(q))], cap=False)
        if lod == 0 and cut is not None:
            def twig_and_leaves(to, pair):
                (root, end, w), b = pair
                tube(to, [root, end], [0.025, 0], 3, DEAD, [w, w + 0.15], cap=False)
                bough(to, random.Random(b["seed"]), b, 3)
            fewer(m, list(zip(twigs, clumps)), budget, twig_and_leaves, lambda items, n: [
                items[i] for i in sorted(clumps.index(b) for b in thin_out(clumps, n))])
        elif lod == 0:
            for root, end, w in twigs:
                tube(m, [root, end], [0.025, 0], 3, DEAD, [w, w + 0.15], cap=False)
            for b in clumps:
                bough(m, random.Random(b["seed"]), b, 3)
        else:
            keep = min(len(clumps), (2450 - m.tris()) // 12 if lod == 1 else (498 - m.tris()) // 12)
            widen = max(1.05, (len(clumps) / keep) ** 0.5)
            for b in thin_out(clumps, keep):
                bough(m, random.Random(b["seed"]), b, 2, widen)
        lods.append(m)
    return lods


# ---------------------------------------------------------------- dead wood

def moss_patch(m, surf, s0, s1, around, half, rows, cols, seed):
    """A sheet of moss with a clear, torn edge, lying just on the wood."""
    rng = random.Random(seed)
    grid = []
    for i in range(rows + 1):
        s = s0 + (s1 - s0) * i / rows
        w = half * (0.25 if i in (0, rows) else rng.uniform(0.55, 1.35))
        off = around + rng.uniform(-.15, .15)
        grid.append([m.v(surf(s, off + w * (2 * j / cols - 1), 1.11 if 0 < j < cols and 0 < i < rows else 1.02), 0.0)
                     for j in range(cols + 1)])
    for i in range(rows):
        for j in range(cols):
            m.face([grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j]],
                   shade(MOSS, 1.0 if 0 < j < cols - 1 else 0.75))


def roots_at(m, rng, radius, count, reach, lod):
    """Roots leave the foot and dive into the ground."""
    for k in range(count):
        a = k * math.tau / count + rng.uniform(-.35, .35)
        d, side = radial(a), radial(a + math.pi / 2)
        far = radius + reach * rng.uniform(.7, 1.2)
        pts = [d * radius * 0.6 + Vector((0, 0, radius * 0.6)),
               d * (radius + reach * 0.35) + side * rng.uniform(-.15, .15) + Vector((0, 0, radius * 0.16)),
               d * far + side * rng.uniform(-.3, .3) + Vector((0, 0, -0.45))]
        tube(m, pts, [radius * 0.40, radius * 0.26, 0], (6, 4, 3)[lod], shade(BARK, 1.15), [0, 0, 0], cap=False)


def broken():
    rng = random.Random(53)
    tr = Trunk(rng, 30.0, 0.55, 0.05, 0.14, roots=6)
    cut = 11.5
    twigs = [(z, rng.uniform(0, math.tau), rng.uniform(0.6, 2.4), rng.randrange(1 << 30))
             for z in [2.5 + 8.2 * i / 17 for i in range(18)]]

    def colour_at(z):
        return mix(mix(BARK, GROOVE, 0.3), DEAD, z / cut * 0.5)

    lods = []
    for lod in range(3):
        m = Mesh()
        r2 = random.Random(54)
        trunk_mesh(m, tr, cut, (22, 9, 4)[lod], (14, 8, 6)[lod], colour_at)
        if lod == 0:
            bark(m, random.Random(57), tr.on, 0.25, cut - 0.6, tr.r, 10, 1.1, lambda z: mix(shade(BARK, 1.2), DEAD, z / cut * 0.6), tr.wind)
        for k in range((11, 8, 5)[lod]):  # long shards where it snapped, tall on one side
            a = k * math.tau / (11, 8, 5)[lod]
            base = tr.at(cut - 0.15) + radial(a) * tr.radius(cut) * 0.75
            tall = 0.25 + 2.3 * max(0.0, math.cos(a - 1.0)) ** 2 * r2.uniform(.6, 1.1) + r2.uniform(0, .4)
            tube(m, [base, base + radial(a) * 0.05 + Vector((0, 0, tall))], [tr.radius(cut) * 0.42, 0], 3,
                 shade(WOOD, r2.uniform(.5, 1.0)), [0.03, 0.05], cap=False)
        for i, (z, a, ln, seed) in enumerate(twigs):
            if i % (1, 1, 2)[lod] == 0:
                base = tr.at(z) + radial(a) * tr.radius(z) * 0.8
                dead_twig(m, random.Random(seed), base, a, ln, 0.09 * (1, 1.2, 1.5)[lod], 0.02, lod == 0)
        roots_at(m, random.Random(55), tr.r, 6, 0.9, lod)
        moss_patch(m, tr.on, 0.1, 3.6, 2.3, 0.7, (9, 5, 2)[lod], (4, 3, 2)[lod], 56)
        lods.append(m)
    return lods


CUT = 1.0  # where the axe goes through: DeadTree.CutHeight in the game


def clip(m, floor, core):
    """The mesh without anything below this height. Also the new corners of its first `core` faces, on the cut."""
    out, kept, made, rim = Mesh(), {}, {}, set()

    def keep(i):
        if i not in kept:
            kept[i] = out.v(m.verts[i], m.wind[i])
        return kept[i]

    for n, (idx, cols, uvs, mat) in enumerate(m.faces):
        poly = []
        for k, a in enumerate(idx):
            j = (k + 1) % len(idx)
            b = idx[j]
            za, zb = m.verts[a].z, m.verts[b].z
            if za >= floor:
                poly.append((keep(a), cols[k], uvs[k]))
            if (za >= floor) != (zb >= floor):
                t = (floor - za) / (zb - za)
                key = (min(a, b), max(a, b))
                if key not in made:
                    p = m.verts[a].lerp(m.verts[b], t)
                    p.z = floor
                    made[key] = out.v(p, m.wind[a] + (m.wind[b] - m.wind[a]) * t)
                if n < core:
                    rim.add(made[key])
                poly.append((made[key], mix(cols[k], cols[j], t), tuple(x + (y - x) * t for x, y in zip(uvs[k], uvs[j]))))
        if len(poly) > 2:
            out.faces.append(([p[0] for p in poly], [p[1] for p in poly], [p[2] for p in poly], mat))
    return out, sorted(rim)


# The cut end nearly always lies in its own shade: painted like the stump's sunlit top it was a black hole.
FRESH = 2.6


def fewer(m, items, budget, draw, pick=thin_out):
    """Adds as many of the branches as the budget holds, spread over height and around the trunk."""
    keep = len(items)
    while True:
        trial = Mesh()
        for item in pick(items, keep):
            draw(trial, item)
        if m.tris() + trial.tris() <= budget or keep <= 1:
            break
        keep = min(keep - 1, int(keep * max(0.5, (budget - m.tris()) / trial.tris())))
    for item in pick(items, keep):
        draw(m, item)


# how thick each felled trunk is where the axe went through: name -> 72 radii, the table Bark of DeadCut.cs
BARKS = {}


def bark_round(m, cut):
    """How far the mesh reaches out at that height, every 5 degrees as the game counts them."""
    cuts = []
    for idx, _, _, _ in m.faces:
        ends = []
        for a, b in zip(idx, idx[1:] + idx[:1]):
            p, q = m.verts[a], m.verts[b]
            if (p.z >= cut) != (q.z >= cut):
                ends.append(p.lerp(q, (cut - p.z) / (q.z - p.z)))
        cuts += zip(ends[::2], ends[1::2])
    out = []
    for k in range(72):
        a = math.radians(k * 5)
        dx, dy = -math.sin(a), -math.cos(a)  # Unity's x and z are this file's -x and -y
        far = 0.0
        for p, q in cuts:
            ex, ey = q.x - p.x, q.y - p.y
            det = ex * dy - ey * dx
            if abs(det) < 1e-12:
                continue
            u = (dx * p.y - dy * p.x) / det
            t = (ex * p.y - ey * p.x) / det
            if -1e-6 <= u <= 1 + 1e-6:
                far = max(far, t)
        out.append(far)
    return out


def end_cut(whole, tr, cut, levels, sides, rim_colour, name=None):
    """The trunk from the cut up, closed underneath with light wood. `whole` begins with trunk_mesh."""
    if name:
        BARKS[name] = bark_round(whole, cut)
    m, rim = clip(whole, cut, sides * (levels + 1))  # the faces of trunk_mesh, its top cap aside
    hub = tr.at(cut)
    rim.sort(key=lambda i: math.atan2(m.verts[i].y - hub.y, m.verts[i].x - hub.x))
    n = len(rim)
    assert n == sides, (name, n, sides)
    deep = min(1.0, tr.radius(cut) / 0.52)  # a thin trunk gets a flatter face
    rng = random.Random(91)
    outer = list(rim)
    # the cut, seen from below: a bark rim, then year rings, rising unevenly into the wood
    for ring, (frac, up, k_col) in enumerate(((0.88, .07, None), (0.66, .12, 1.0), (0.60, .14, 0.62),
                                              (0.40, .15, 0.95), (0.34, .17, 0.62), (0.14, .18, 0.9))):
        inner = []
        for k in range(n):
            p = hub + (m.verts[rim[k]] - hub) * frac
            p.z = cut + deep * (up + 0.025 * math.sin(k * math.tau / n * 3 + ring) + rng.uniform(-.008, .008))
            inner.append(m.v(p, 0))
        for k in range(n):
            j = (k + 1) % n
            m.face([outer[j], outer[k], inner[k], inner[j]], rim_colour if k_col is None else shade(WOOD, FRESH * k_col))
        outer = inner
    mid = m.v(hub + Vector((0.02 * deep, 0, .19 * deep)), 0)
    for k in range(n):
        m.face([outer[(k + 1) % n], outer[k], mid], shade(WOOD, FRESH * 0.6))
    return m


def felled():
    """PineBroken as it lies once it is down: the same tree from the cut up."""
    tr = Trunk(random.Random(53), 30.0, 0.55, 0.05, 0.14, roots=6)  # as broken() makes it
    return [end_cut(whole, tr, CUT, (22, 9, 4)[lod], (14, 8, 6)[lod], shade(BARK, 1.6))
            for lod, whole in enumerate(broken())]


# the living trees that fall, and where each is cut: the smallest is no trunk any more at the axe's height
FELLED = {"PineTallA": CUT, "PineTallB": CUT, "PineTallC": CUT, "PineThin": CUT, "PineYoungA": CUT,
          "PineYoungB": 0.5, "Birch": CUT, "Larch": CUT}


def felled_of(name, budget):
    return birch(FELLED[name], budget) if name == "Birch" else conifer(name, FELLED[name], budget)


def fallen():
    def centre(x):
        t = (x + 6.5) / 13.5
        r = 0.64 * (1 - 0.40 * t)
        return Vector((x, 0.45 * math.sin(t * 4.2) + 0.10 * math.sin(t * 13), r * 0.74 + 0.18 * max(0.0, math.sin(t * 9 - 1)))), r

    def surf(x, a, out=1.0):
        """a = 0 points to the side, a quarter turn is straight up."""
        c, r = centre(x)
        return c + Vector((0, math.cos(a), math.sin(a))) * r * out * (1 + 0.04 * math.sin(x * 2.3 + a * 3))

    lods = []
    for lod in range(3):
        m = Mesh()
        rng = random.Random(61)
        sides, n = (16, 10, 7)[lod], (22, 10, 5)[lod]
        rings = [[m.v(surf(-6.5 + 13.5 * i / n, k * math.tau / sides), 0) for k in range(sides)] for i in range(n + 1)]
        for i in range(n):
            for k in range(sides):
                j = (k + 1) % sides
                m.face([rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]], mix(BARK, GROOVE, 0.25))
        # the far end snapped: a wood face with a few short splinters
        c, r = centre(7.0)
        mid = m.v(c + Vector((-0.05, 0, 0)), 0)
        for k in range(sides):
            a, b = rings[n][k], rings[n][(k + 1) % sides]
            m.face([a, b, mid], shade(WOOD, 0.85 if k % 2 else 0.7))
        for k in range((5, 4, 2)[lod]):
            a = 0.5 + k * 1.25
            base = surf(6.95, a, 0.7)
            tube(m, [base, base + Vector((rng.uniform(.18, .38), 0, 0.02))], [r * 0.24, 0], 3, shade(WOOD, 0.9), [0, 0], cap=False)
        if lod < 2:
            bark(m, random.Random(63), surf, -6.3, 6.85, 0.6, (11, 7)[lod], (1.2, 2.6)[lod], lambda x: shade(BARK, 1.2), lambda x: 0.0)
        # the plate of torn earth: thick, ragged, stones of soil on it
        hub = Vector((-6.55, 0.05, 0.55))
        count = (16, 11, 8)[lod]
        front, back = [], []
        for k in range(count):
            a = k * math.tau / count
            rad = rng.uniform(0.65, 1.15)
            y, z = math.cos(a) * rad * 1.15, max(-0.75, math.sin(a) * rad)
            front.append(m.v(hub + Vector((rng.uniform(-.1, .1), y, z)), 0))
            back.append(m.v(hub + Vector((-rng.uniform(.2, .35), y * 0.82, z * 0.82)), 0))
        near = m.v(hub + Vector((0.25, 0, 0)), 0)
        far = m.v(hub + Vector((-0.75, 0, 0)), 0)
        for k in range(count):
            j = (k + 1) % count
            m.face([front[j], front[k], near], shade(SOIL, rng.uniform(.7, 1.3)))
            m.face([front[k], front[j], back[j], back[k]], shade(SOIL, rng.uniform(.8, 1.6)))
            m.face([back[k], back[j], far], shade(SOIL, rng.uniform(.6, 1.2)))
        # roots torn off: thick, crooked, blunt
        for k in range((11, 7, 5)[lod]):
            a = k * math.tau / (11, 7, 5)[lod] + rng.uniform(-.2, .2)
            d = Vector((0, math.cos(a), math.sin(a)))
            p0 = hub + Vector((-0.3, 0, 0)) + d * 0.35
            p1 = hub + Vector((-rng.uniform(.3, .6), 0, 0)) + d * rng.uniform(1.1, 1.45)
            p2 = p1 + d * rng.uniform(.4, .85) + Vector((rng.uniform(-.5, .1), rng.uniform(-.3, .3), -rng.uniform(.1, .45)))
            for p in (p1, p2):
                p.z = max(p.z, -0.2)
            tube(m, [p0, p1, p2], [0.18, 0.09, 0], (5, 4, 3)[lod], mix(BARK, SOIL, 0.3), [0] * 3, cap=False)
        for k in range((8, 5, 2)[lod]):  # short broken branch stubs
            r2 = random.Random(700 + k)
            x, a = r2.uniform(-4.5, 5.5), r2.choice((r2.uniform(-0.2, 0.7), r2.uniform(2.4, 3.3)))
            p = surf(x, a, 0.8)
            d = (surf(x, a, 2.0) - p).normalized() + Vector((r2.uniform(.2, .6), 0, 0))
            tube(m, [p, p + d * r2.uniform(.4, .9)], [0.12, 0.05], (5, 4, 3)[lod], DEAD, [0] * 2)
        for i, (s0, s1) in enumerate(((-4.9, -1.4), (0.2, 2.1), (3.4, 5.9))):
            moss_patch(m, surf, s0, s1, math.pi / 2, 0.75, (8, 5, 2)[lod], (5, 4, 2)[lod], 80 + i)
        lods.append(m)
    return lods


def stump():
    tr = Trunk(random.Random(71), 9.0, 0.48, 0.0, 0.0, roots=5)

    def top_z(a):
        return 0.74 + 0.07 * math.cos(a - 2.0) + 0.02 * math.sin(a * 5)

    lods = []
    for lod in range(3):
        m = Mesh()
        sides = (22, 12, 8)[lod]
        angles = [k * math.tau / sides for k in range(sides)]
        zs = (-0.2, 0.05, 0.2, 0.42, None) if lod == 0 else (-0.2, 0.2, None)
        rings = [[m.v(tr.on(top_z(a) if z is None else z, a), 0) for a in angles] for z in zs]
        for lo, hi in zip(rings, rings[1:]):
            for k in range(sides):
                j = (k + 1) % sides
                m.face([lo[k], lo[j], hi[j], hi[k]], mix(BARK, GROOVE, 0.25))
        # the cut face: bark rim, then year rings in two near shades
        outer = rings[-1]
        for n, (frac, k_col) in enumerate(((0.90, None), (0.70, 1.0), (0.64, 0.62), (0.42, 0.95), (0.36, 0.62), (0.14, 0.9))):
            inner = [m.v(Vector((math.cos(a) * tr.radius(0.7) * frac * (1 + 0.05 * math.sin(a * 3 + n)),
                                 math.sin(a) * tr.radius(0.7) * frac, top_z(a) * frac + 0.74 * (1 - frac) + 0.004 * n)), 0)
                     for a in angles]
            for k in range(sides):
                j = (k + 1) % sides
                m.face([outer[k], outer[j], inner[j], inner[k]], shade(BARK, 1.6) if k_col is None else shade(WOOD, k_col))
            outer = inner
        mid = m.v(Vector((0.02, 0, 0.745)), 0)
        for k in range(sides):
            m.face([outer[k], outer[(k + 1) % sides], mid], shade(WOOD, 0.6))
        # where it tore off before the saw was through: a short jagged lip on one side
        for k in range((6, 4, 3)[lod]):
            a = 1.5 + k * (1.3 / (6, 4, 3)[lod])
            base = tr.on(top_z(a) - 0.05, a, 0.86)
            tube(m, [base, base + Vector((0, 0, 0.09 + 0.19 * math.sin(math.pi * (k + 0.5) / (6, 4, 3)[lod])))], [0.11, 0], 3,
                 shade(WOOD, 0.75 + 0.12 * (k % 2)), [0, 0], cap=False)
        if lod == 0:
            bark(m, random.Random(72), tr.on, 0.0, 0.70, tr.r, 11, 0.45, lambda z: shade(BARK, 1.25), lambda z: 0.0)
        roots_at(m, random.Random(74), 0.52, 5, 0.85, lod)
        moss_patch(m, tr.on, 0.02, 0.45, 4.3, 0.5, (5, 3, 2)[lod], (5, 3, 2)[lod], 75)
        lods.append(m)
    return lods


def all_models():
    out = {name: (lambda n=name: conifer(n)) for name in PINES}
    out.update(Birch=birch, PineBroken=broken, PineFallen=fallen, Stump=stump)
    return out


# these get no flat far picture: they lie low and a cross of pictures would not fit them
NO_FAR = ("PineFallen", "Stump")
