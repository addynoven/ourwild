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
WOOD = (0.36, 0.20, 0.085)
NEEDLE = (0.028, 0.092, 0.084)
NEEDLE_2 = (0.044, 0.112, 0.072)
YOUNG = (0.050, 0.132, 0.070)
BIRCH_BARK = (0.56, 0.55, 0.50)
BIRCH_MARK = (0.025, 0.022, 0.025)
BIRCH_LEAF = (0.34, 0.26, 0.035)
LARCH = (0.30, 0.145, 0.022)
MOSS = (0.050, 0.092, 0.018)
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


def basis(d):
    d = d.normalized()
    a = d.orthogonal().normalized()
    return a, d.cross(a).normalized()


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
            if len(hi) == 1:
                m.face([lo[k], lo[j], hi[0]], colour)
            else:
                m.face([lo[k], lo[j], hi[j], hi[k]], colour)
    if cap and len(rings[-1]) > 1:
        c = m.v(points[-1] + (points[-1] - points[-2]).normalized() * radii[-1] * 1.6, wind[-1])
        for k in range(sides):
            m.face([rings[-1][k], rings[-1][(k + 1) % sides], c], shade(WOOD, 0.45))


class Trunk:
    """Centre line and width of a standing trunk."""

    def __init__(self, rng, height, radius, lean, wobble):
        self.h, self.r = height, radius
        a = rng.uniform(0, math.tau)
        self.lean = Vector((math.cos(a), math.sin(a), 0)) * lean * height
        self.wobble = wobble
        self.phase = [rng.uniform(0, math.tau) for _ in range(4)]

    def at(self, z):
        t = max(z, 0.0) / self.h
        p = self.phase
        w = self.wobble * min(1.0, t * 4)
        return Vector((self.lean.x * t ** 1.5 + w * math.sin(t * 9 + p[0]) + w * 0.5 * math.sin(t * 23 + p[1]),
                       self.lean.y * t ** 1.5 + w * math.sin(t * 8 + p[2]) + w * 0.5 * math.sin(t * 19 + p[3]),
                       z))

    def radius(self, z):
        return self.r * max(0.06, 1 - z / self.h) ** 0.8

    def wind(self, z):
        return 0.30 * (z / self.h) ** 2


def trunk_mesh(m, rng, tr, top, levels, sides, colour_at, ridges=True, roots=5, splinter=0.0):
    """Lofted trunk with a root flare and ridges of bark near the ground."""
    zs = [-0.35 if top > 3 else -0.15]
    low = min(3.2, top * 0.35)
    near = max(2, int(levels * 0.5))
    zs += [low * (i / near) ** 1.5 for i in range(near + 1)]
    far = max(2, levels - near)
    zs += [low + (top - low) * i / far for i in range(1, far + 1)]
    phase = rng.uniform(0, math.tau)
    lobe = [rng.uniform(0.5, 1.4) for _ in range(sides)]
    depth = [rng.uniform(0.75, 0.90) for _ in range(sides)]
    rings = []
    for n, z in enumerate(zs):
        c = tr.at(z)
        r = tr.radius(max(z, 0))
        flare = max(0.0, 1 - max(z, 0) / (tr.r * 3.2)) ** 2
        ring = []
        for k in range(sides):
            a = k * math.tau / sides + 0.10 * math.sin(z * 0.9 + k * 2.1)
            root = max(0.0, math.cos(roots * a / 1.0 + phase)) ** 2
            rr = r * (1 + flare * (0.25 + 1.25 * root * lobe[k]))
            groove = ridges and k % 2 == 1 and z < top * 0.5
            if groove:
                rr *= depth[k] + 0.10 * math.sin(z * 2.3 + k)
            elif ridges and z < low * 1.6:
                rr *= rng.uniform(0.92, 1.10)
            p = c + Vector((math.cos(a) * rr, math.sin(a) * rr, 0))
            if n == len(zs) - 1 and splinter:
                p.z += rng.uniform(0.0, splinter) * (1.0 if k % 2 == 0 else 0.15)
            ring.append(m.v(p, tr.wind(max(z, 0))))
        rings.append(ring)
    for n in range(len(rings) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            z = max(0.0, zs[n])
            col = colour_at(z, k)
            if ridges and z < top * 0.5:
                edge = mix(col, GROOVE, 0.7)
                odd_lo = [col, edge] if k % 2 == 0 else [edge, col]
                m.face([rings[n][k], rings[n][j], rings[n + 1][j], rings[n + 1][k]],
                       [odd_lo[0], odd_lo[1], odd_lo[1], odd_lo[0]])
            else:
                m.face([rings[n][k], rings[n][j], rings[n + 1][j], rings[n + 1][k]], col)
    last = rings[-1]
    mid = m.v(tr.at(top) + Vector((0, 0, -splinter * 0.25 if splinter else 0.05)), tr.wind(top))
    for k in range(sides):
        m.face([last[k], last[(k + 1) % sides], mid], shade(WOOD, 0.55 + 0.45 * (k % 3 == 0)))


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


def card(m, grid, cell, colour, winds, vspan=(0.0, 1.0), tone=None, ustart=0.0):
    """A bent card: grid[i][j] points, i along the branch, j across it."""
    u0, v0, s = CELLS[cell]
    n, w = len(grid) - 1, len(grid[0]) - 1
    ids = [[m.v(p, winds[i]) for p in row] for i, row in enumerate(grid)]
    for i in range(n):
        for j in range(w):
            corners = ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))
            uv = [(u0 + s * (0.004 + 0.992 * (ustart + (1 - ustart) * a / n)),
                   v0 + s * (vspan[0] + (vspan[1] - vspan[0]) * b / w)) for a, b in corners]
            cols = [shade(colour, tone[a]) if tone else colour for a, b in corners]
            m.face([ids[a][b] for a, b in corners], cols, LEAF, uv)


def lerp_path(path, u):
    x = u * (len(path) - 1)
    i = min(int(x), len(path) - 2)
    return path[i].lerp(path[i + 1], x - i)


def bough(m, rng, b, seg, wide=1.0, fin=True, wood=False, tuft=False):
    """One live branch: a roofed card along it, a hanging card below it, and its wood."""
    L, hw = b["len"], b["len"] * b["wide"] * wide
    out = Vector((math.cos(b["az"]), math.sin(b["az"]), 0))
    side = Vector((-out.y, out.x, 0))
    rise, droop, lift = b["rise"], b["droop"], b["lift"]

    def path(u):
        return b["base"] + out * (L * u) + Vector((0, 0, L * (rise * u - droop * u * u + lift * max(0, u - 0.6) ** 2 * 4)))

    w0 = b["wind"]
    winds = [w0 + 0.45 * (i / seg) for i in range(seg + 1)]
    roll = b["roll"]
    across = (side * math.cos(roll) + UP * math.sin(roll)).normalized()
    jag = random.Random(b["seed"])
    grid, under = [], []
    for i in range(seg + 1):
        u = i / seg
        p = path(u)
        h = hw * (0.55 + 0.45 * math.sin(math.pi * min(1.0, u * 0.9 + 0.1)))
        row = []
        for s in (-1, 0, 1):
            q = p + across * (s * h) + Vector((0, 0, -abs(s) * h * b["roof"] + jag.uniform(-.06, .06) * L * abs(s)))
            row.append(q)
        grid.append(row)
        under.append([p + Vector((0, 0, -h * 0.80)) - across * (h * 0.22), p])
    tone = [0.70 + 0.45 * (i / seg) for i in range(seg + 1)]
    card(m, grid, b["cell"], b["colour"], winds, tone=tone)
    if fin:
        card(m, under, b["cell"] ^ (1 if b["cell"] < 2 else 0), shade(b["colour"], 0.72), winds, (0.04, 0.5), tone)
    if wood:
        pts = [path(u) for u in (0.0, 0.3, 0.68)]
        r = L * 0.028
        tube(m, pts, [r, r * 0.65, 0], 3, b["bark"], [w0, w0 + 0.1, w0 + 0.3], cap=False)
    if tuft:
        a = path(rng.uniform(0.3, 0.55))
        sgn = rng.choice((-1, 1))
        d = (out * 0.8 + side * sgn * 0.7 + Vector((0, 0, rng.uniform(-.15, .35)))).normalized()
        lat = d.cross(UP).normalized()
        ln = L * 0.55
        g = []
        for i in range(3):
            u = i / 2
            p = a + d * ln * u + Vector((0, 0, -ln * 0.35 * u * u))
            h = ln * 0.34
            tilt = (lat + UP * 0.7 * sgn).normalized()
            g.append([p - tilt * h, p + tilt * h])
        card(m, g, b["cell"], shade(b["colour"], 0.9), [w0 + 0.2, w0 + 0.35, w0 + 0.55])


def crown_tip(m, base, height, width, cell, colour, wind, seg=2, planes=3):
    """The pointed top: upright cards around the leader."""
    for k in range(planes):
        a = k * math.pi / planes + 0.3
        side = Vector((math.cos(a), math.sin(a), 0))
        g = []
        for i in range(seg + 1):
            u = i / seg
            p = base + Vector((0, 0, height * u))
            h = width * (1 - 0.55 * u)
            bend = Vector((-side.y, side.x, 0)) * width * 0.25 * math.sin(math.pi * u)
            g.append([p - side * h + bend, p + bend, p + side * h + bend])
        card(m, g, cell, colour, [wind + 0.3 * i / seg for i in range(seg + 1)], ustart=0.08)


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


# ---------------------------------------------------------------- conifers

PINES = {
    #           seed height radius lean  crown_from reach  step  per  gap   dead  colour
    "PineTallA": dict(seed=3, h=38.0, r=0.58, lean=0.025, start=0.27, reach=5.2, step=0.62, per=4, gap=0.12, twigs=30, col=NEEDLE, rag=0.30),
    "PineTallB": dict(seed=19, h=33.0, r=0.50, lean=0.055, start=0.30, reach=4.3, step=0.55, per=3, gap=0.20, twigs=26, col=NEEDLE_2, rag=0.45),
    "PineTallC": dict(seed=41, h=29.0, r=0.54, lean=0.040, start=0.25, reach=5.6, step=0.66, per=4, gap=0.26, twigs=24, col=NEEDLE, rag=0.55),
    "PineThin": dict(seed=7, h=27.0, r=0.34, lean=0.070, start=0.38, reach=3.2, step=1.0, per=3, gap=0.42, twigs=54, col=NEEDLE_2, rag=0.65),
    "PineYoungA": dict(seed=13, h=4.6, r=0.11, lean=0.03, start=0.08, reach=1.45, step=0.20, per=4, gap=0.08, twigs=3, col=YOUNG, rag=0.30),
    "PineYoungB": dict(seed=29, h=2.4, r=0.07, lean=0.06, start=0.10, reach=0.95, step=0.14, per=4, gap=0.10, twigs=2, col=YOUNG, rag=0.45),
    "Larch": dict(seed=23, h=27.0, r=0.42, lean=0.035, start=0.24, reach=4.6, step=0.58, per=4, gap=0.14, twigs=16, col=LARCH, rag=0.35),
}


def conifer(name):
    p = PINES[name]
    rng = random.Random(p["seed"])
    H = p["h"]
    young, larch, thin = "Young" in name, name == "Larch", name == "PineThin"
    tr = Trunk(rng, H, p["r"], p["lean"], 0.0 if young else (0.28 if thin else 0.18))
    branches = []
    z0 = H * p["start"]
    z = z0
    az = rng.uniform(0, math.tau)
    # one side of the crown is torn open somewhere
    holes = [(rng.uniform(0.15, 0.85), rng.uniform(0, math.tau)) for _ in range(3)]
    while z < H * 0.965:
        s = (z - z0) / (H - z0)
        profile = (1 - s) ** 0.75 * (0.62 + 0.38 * min(1.0, s * 3.5)) + 0.08
        for k in range(p["per"]):
            az += 2.4 + rng.uniform(-0.35, 0.35)
            if rng.random() < p["gap"] or any(abs(s - hs) < 0.07 and math.cos(az - ha) > 0.35 for hs, ha in holes):
                continue
            zz = z + rng.uniform(-0.5, 0.5) * p["step"]
            length = p["reach"] * profile * rng.uniform(1 - p["rag"], 1.12)
            base = tr.at(zz) + Vector((math.cos(az), math.sin(az), 0)) * tr.radius(zz) * 0.5
            if young:
                rise, droop, lift = 0.45 - 0.2 * (1 - s), 0.25, 0.14
            elif larch:
                rise, droop, lift = 0.05 + 0.3 * s, 0.50 - 0.2 * s, 0.30
            else:
                rise, droop, lift = -0.05 + 0.35 * s, 0.55 - 0.25 * s, 0.16
            branches.append(dict(
                base=base, az=az, len=max(length, p["reach"] * 0.24), wide=rng.uniform(0.34, 0.46),
                rise=rise + rng.uniform(-.1, .1), droop=droop + rng.uniform(-.1, .12), lift=lift,
                roll=rng.uniform(-.35, .35), roof=rng.uniform(0.35, 0.65),
                cell=3 if larch else rng.choice((0, 1)), colour=shade(p["col"], rng.uniform(0.82, 1.18)),
                bark=BARK, wind=tr.wind(zz) + 0.05, seed=rng.randrange(1 << 30)))
        z += p["step"] * rng.uniform(0.75, 1.3) * (1.0 - 0.35 * s)

    def colour_at(z, k):
        c = mix(BARK, BARK_HIGH, max(0.0, min(1.0, (z / H - 0.3) * 1.8)))
        return shade(c, 1.0 + 0.16 * math.sin(k * 3.7))

    twigs = []
    for i in range(p["twigs"]):
        lo, hi = (0.05, 0.75) if thin else (0.06, p["start"] + 0.12)
        zz = H * (lo + (hi - lo) * (i + rng.random()) / p["twigs"])
        a = rng.uniform(0, math.tau)
        twigs.append(dict(base=tr.at(zz) + Vector((math.cos(a), math.sin(a), 0)) * tr.radius(zz) * 0.8, az=a,
                          len=rng.uniform(0.3, 1.0) * p["reach"] * (0.55 if thin else 0.36),
                          r=tr.radius(zz) * rng.uniform(0.14, 0.24), wind=tr.wind(zz), seed=rng.randrange(1 << 30)))

    cell = 3 if larch else 0
    lods = []
    for lod in range(3):
        m = Mesh()
        r2 = random.Random(p["seed"] * 7 + 1)
        if lod == 0:
            levels, sides = (8, 10) if young else (30, 18)
            trunk_mesh(m, r2, tr, H * 0.95, levels, sides, colour_at, ridges=not young)
        else:
            trunk_mesh(m, r2, tr, H * 0.95, (8, 4)[lod - 1], (7, 5)[lod - 1], colour_at, ridges=False)
        step = (1, 2, 6)[lod]
        for i, t in enumerate(twigs):
            if i % step == 0 or (thin and i % max(1, step // 2) == 0):
                dead_twig(m, random.Random(t["seed"]), t["base"], t["az"], t["len"], t["r"] * (1, 1.3, 1.8)[lod],
                          t["wind"], lod == 0)
        top = tr.at(H * 0.91)
        crown_tip(m, top, H * 0.09 + (0.3 if young else 0.8), p["reach"] * 0.30, 3, shade(p["col"], 1.1),
                  tr.wind(H * 0.9), 2 if lod == 0 else 1, 3 if lod < 2 else 2)
        if lod == 0:
            per = (9000 - m.tris() - 60) / max(1, len(branches))
            tuft, wood = per >= 37, per >= 33
            seg = 6 if per >= 52 else 5 if per >= 44 else 4 if per >= 24 else 3
            chosen = branches if per >= 24 else thin_out(branches, int((9000 - m.tris()) / 24))
            for b in chosen:
                bough(m, random.Random(b["seed"]), b, seg, 1.0, True, wood, tuft)
        elif lod == 1:
            keep = min(len(branches), max(8, int((2450 - m.tris()) / 12)))
            widen = max(1.05, (len(branches) / keep) ** 0.6 * 1.05)
            for b in thin_out(branches, keep):
                bough(m, random.Random(b["seed"]), b, 2, widen)
        else:
            keep = min(len(branches), max(6, int((500 - m.tris()) / 12)))
            widen = min(2.4, max(1.15, (len(branches) / keep) ** 0.6))
            for b in thin_out(branches, keep):
                bough(m, random.Random(b["seed"]), b, 2, widen)
        lods.append(m)
    return lods


# ---------------------------------------------------------------- birch

def birch():
    rng = random.Random(31)
    H = 19.0
    tr = Trunk(rng, H, 0.27, 0.07, 0.11)
    marks = [rng.random() for _ in range(400)]

    def colour_at(z, k):
        i = int(z * 3.1 + k * 0.37) * 7 + k
        if z < 1.1:
            return mix(BIRCH_MARK, BIRCH_BARK, 0.12 + 0.3 * (marks[i % 400] > 0.6))
        return BIRCH_MARK if marks[i % 400] > 0.80 else shade(BIRCH_BARK, 0.82 + 0.25 * marks[(i + 3) % 400])

    limbs, clumps = [], []
    az = 0.0
    for i in range(19):
        z = H * (0.34 + 0.60 * i / 19) + rng.uniform(-.4, .4)
        az += 2.4 + rng.uniform(-.5, .5)
        s = (z / H - 0.34) / 0.66
        length = 4.6 * (1 - s * 0.7) * rng.uniform(0.6, 1.1)
        d = Vector((math.cos(az), math.sin(az), 0))
        a = tr.at(z)
        pts = [a, a + d * length * 0.4 + Vector((0, 0, length * 0.45)),
               a + d * length * 0.75 + Vector((rng.uniform(-.3, .3), rng.uniform(-.3, .3), length * 0.65)),
               a + d * length + Vector((0, 0, length * 0.55))]
        limbs.append((pts, tr.radius(z) * 0.55, tr.wind(z)))
        for k in range(8):
            q = lerp_path(pts, 0.35 + 0.65 * (k / 7)) + Vector((rng.uniform(-.5, .5), rng.uniform(-.5, .5), rng.uniform(-.3, .4)))
            clumps.append(dict(
                base=q, az=az + rng.uniform(-1.6, 1.6), len=rng.uniform(0.9, 1.7) * (1 - 0.25 * s), wide=rng.uniform(0.40, 0.52),
                rise=rng.uniform(-.2, .25), droop=rng.uniform(.6, 1.1), lift=0.0, roll=rng.uniform(-.9, .9),
                roof=rng.uniform(.3, .7), cell=2, colour=shade(BIRCH_LEAF, rng.uniform(.75, 1.3)), bark=BARK,
                wind=tr.wind(z) + 0.2, seed=rng.randrange(1 << 30)))
    lods = []
    for lod in range(3):
        m = Mesh()
        r2 = random.Random(32)
        trunk_mesh(m, r2, tr, H * 0.93, (26, 9, 4)[lod], (14, 7, 5)[lod], colour_at, ridges=False, roots=4)
        for i, (pts, r, w) in enumerate(limbs):
            if lod == 2 and i % 2:
                continue
            p = pts if lod == 0 else [pts[0], pts[2], pts[3]]
            tube(m, p, [r * (1 - k / (len(p) - 1)) for k in range(len(p))], (5, 3, 3)[lod], shade(BIRCH_BARK, 0.45),
                 [w + 0.1 * k for k in range(len(p))], cap=False)
        crown_tip(m, tr.at(H * 0.88), H * 0.12, 0.8, 2, BIRCH_LEAF, 0.4, 2 if lod == 0 else 1, 3 if lod < 2 else 2)
        if lod == 0:
            for b in clumps:
                bough(m, random.Random(b["seed"]), b, 4, 1.0, True, True, True)
        else:
            keep = min(len(clumps), (2450 - m.tris()) // 12 if lod == 1 else (500 - m.tris()) // 12)
            widen = max(1.05, (len(clumps) / keep) ** 0.5)
            for b in thin_out(clumps, keep):
                bough(m, random.Random(b["seed"]), b, 2, widen)
        lods.append(m)
    return lods


# ---------------------------------------------------------------- dead wood

def mossy(m, rng, amount):
    """Moss settles in patches on wood that looks up, shaded from point to point so it never follows the quads."""
    up = [Vector() for _ in m.verts]
    for idx, _, _, mat in m.faces:
        if mat == SOLID:
            a, b, c = (m.verts[i] for i in idx[:3])
            normal = (b - a).cross(c - a)
            for i in idx:
                up[i] += normal
    share = []
    for p, normal in zip(m.verts, up):
        facing = normal.normalized().z if normal.length else 0.0
        patch = math.sin(p.x * 1.3 + 0.7) + math.sin(p.x * 0.53 + p.y * 3.1 + p.z * 2.0)
        share.append(max(0.0, min(1.0, (facing - 0.15) * 2.5)) * max(0.0, min(1.0, (2.4 * amount - 0.8 - patch) * 1.5)))
    for n, (idx, cols, uv, mat) in enumerate(m.faces):
        if mat == SOLID:
            m.faces[n] = (idx, [mix(col, MOSS, share[i]) for i, col in zip(idx, cols)], uv, mat)


def moss_tuft(m, rng, p, size):
    """A torn rag of moss hanging over an edge."""
    a = rng.uniform(0, math.tau)
    out = Vector((math.cos(a), math.sin(a), 0))
    side = Vector((-out.y, out.x, 0))
    g = []
    for i in range(3):
        u = i / 2
        q = p + out * size * u * 0.6 + Vector((0, 0, size * (0.25 * u - 0.7 * u * u)))
        g.append([q - side * size * 0.4, q + Vector((0, 0, size * 0.12)), q + side * size * 0.4])
    card(m, g, 2, shade(MOSS, rng.uniform(0.8, 1.3)), [0.0, 0.03, 0.08])


def roots_at(m, rng, centre, radius, count, length, lod):
    for k in range(count):
        a = k * math.tau / count + rng.uniform(-.3, .3)
        d = Vector((math.cos(a), math.sin(a), 0))
        start = centre + d * radius * 0.7 + Vector((0, 0, radius * 0.5))
        mid = centre + d * (radius + length * 0.45) + Vector((0, 0, radius * 0.25))
        end = centre + d * (radius + length) * rng.uniform(.8, 1.15) + Vector((0, 0, -0.18))
        tube(m, [start, mid, end], [radius * 0.42, radius * 0.24, 0], (6, 4, 3)[lod], BARK, [0, 0, 0], cap=False)


def broken():
    rng = random.Random(53)
    tr = Trunk(rng, 30.0, 0.55, 0.05, 0.14)
    cut = 11.5
    twigs = [(H, rng.uniform(0, math.tau), rng.uniform(0.6, 2.4), rng.randrange(1 << 30))
             for H in [2.5 + 8.2 * i / 17 for i in range(18)]]
    lods = []
    for lod in range(3):
        m = Mesh()
        r2 = random.Random(54)
        trunk_mesh(m, r2, tr, cut, (24, 9, 4)[lod], (18, 8, 6)[lod], lambda z, k: shade(mix(BARK, DEAD, z / cut * 0.6), 1 + 0.2 * math.sin(k * 2.3)),
                   ridges=lod == 0, splinter=1.7)
        # long shards where it snapped
        for k in range(7 if lod < 2 else 4):
            a = k * 2.4
            d = Vector((math.cos(a), math.sin(a), 0))
            base = tr.at(cut - 0.3) + d * tr.radius(cut) * 0.7
            tip = base + d * r2.uniform(0, .25) + Vector((0, 0, r2.uniform(0.9, 2.8)))
            tube(m, [base, tip], [0.13, 0], 3, shade(WOOD, r2.uniform(.5, 1.0)), [0.03, 0.05], cap=False)
        for i, (z, a, ln, seed) in enumerate(twigs):
            if i % (1, 1, 2)[lod] == 0:
                base = tr.at(z) + Vector((math.cos(a), math.sin(a), 0)) * tr.radius(z) * 0.8
                dead_twig(m, random.Random(seed), base, a, ln, 0.09 * (1, 1.2, 1.5)[lod], 0.02, lod == 0)
        roots_at(m, random.Random(55), Vector((0, 0, 0)), tr.r, 6, 0.9, lod)
        if lod < 2:
            r3 = random.Random(56)
            mossy(m, r3, 0.6)
            for _ in range(40 if lod == 0 else 12):
                z, a = r3.uniform(0.2, 4.5), r3.uniform(1.2, 3.4)
                moss_tuft(m, r3, tr.at(z) + Vector((math.cos(a), math.sin(a), 0)) * tr.radius(z) * 1.05, r3.uniform(.3, .6))
        lods.append(m)
    return lods


def fallen():
    lods = []
    for lod in range(3):
        m = Mesh()
        rng = random.Random(61)
        sides, n = (18, 9, 6)[lod], (30, 10, 5)[lod]
        rings = []
        for i in range(n + 1):
            t = i / n
            x = -6.5 + 13.5 * t
            r = 0.66 * (1 - 0.45 * t)
            c = Vector((x, 0.55 * math.sin(t * 4.2) + 0.18 * math.sin(t * 13), r * 0.72 + 0.22 * max(0.0, math.sin(t * 9 - 1))))
            ring = []
            for k in range(sides):
                a = k * math.tau / sides
                rr = r * (1 + 0.35 * max(0, 1 - t * 6)) * (0.89 if k % 2 and lod == 0 else 1.0) * (1 + 0.07 * math.sin(i * 1.7 + k * 3))
                extra = rng.uniform(0, 1.3) * (1 if k % 2 == 0 else 0.15) if i == n else 0
                ring.append(m.v(c + Vector((extra, math.cos(a) * rr, math.sin(a) * rr)), 0))
            rings.append(ring)
        for i in range(n):
            for k in range(sides):
                j = (k + 1) % sides
                col = shade(BARK, (0.65 if k % 2 and lod == 0 else 1.05) + 0.14 * math.sin(k * 2.9))
                m.face([rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]], col)
        for end, i, depth in ((0, 0, 0.0), (n, n, -0.4)):
            ring = rings[i]
            c = sum((m.verts[v] for v in ring), Vector()) / len(ring)
            if end:
                c.x = 7.0 + depth
            mid = m.v(c, 0)
            for k in range(sides):
                a, b = ring[k], ring[(k + 1) % sides]
                m.face([a, b, mid] if end else [b, a, mid], shade(WOOD, 0.5 + 0.5 * (k % 3 == 0)) if end else SOIL)
        # torn roots and the plate of earth they pulled out
        base = Vector((-6.5, 0.0, 0.5))
        for k in range((13, 9, 6)[lod]):
            a = k * math.tau / (13, 9, 6)[lod] + rng.uniform(-.2, .2)
            d = Vector((-0.25, math.cos(a), math.sin(a)))
            ln = rng.uniform(0.9, 2.0)
            p1 = base + d * 0.55
            p2 = base + d * ln * 0.8 + Vector((rng.uniform(-.7, .2), rng.uniform(-.25, .25), rng.uniform(-.25, .25)))
            p3 = p2 + Vector((rng.uniform(-.6, .3), d.y * .45, d.z * .45 - 0.15))
            for p in (p2, p3):
                p.z = max(p.z, -0.15)
            tube(m, [base, p1, p2, p3], [0.24, 0.17, 0.08, 0], (6, 4, 3)[lod], mix(BARK, SOIL, 0.5), [0] * 4, cap=False)
            if lod == 0:
                q = p2 + Vector((rng.uniform(-.4, .4), rng.uniform(-.5, .5), rng.uniform(-.1, .5)))
                tube(m, [p2, q], [0.05, 0], 3, SOIL, [0, 0], cap=False)
        hub = m.v(base + Vector((-0.45, 0, 0)), 0)
        back = m.v(base + Vector((0.35, 0, 0)), 0)
        rim = []
        for k in range(14):
            a = k * math.tau / 14
            r = rng.uniform(0.6, 1.25)
            rim.append(m.v(base + Vector((rng.uniform(-.2, .2), math.cos(a) * r, max(-0.65, math.sin(a) * r))), 0))
        for k in range(14):
            a, b = rim[k], rim[(k + 1) % 14]
            m.face([b, a, hub], shade(SOIL, rng.uniform(.6, 1.4)))
            m.face([a, b, back], shade(SOIL, rng.uniform(.6, 1.4)))
        for k in range((11, 6, 3)[lod]):
            r2 = random.Random(700 + k)
            x = r2.uniform(-4.5, 5.5)
            a = r2.uniform(-0.3, 3.4)
            p = Vector((x, math.cos(a) * 0.3, 0.45 + math.sin(a) * 0.3))
            e = p + Vector((r2.uniform(.1, .7), math.cos(a) * r2.uniform(.4, 1.3), max(-0.3, math.sin(a)) * r2.uniform(.4, 1.4)))
            tube(m, [p, p.lerp(e, .6) + Vector((r2.uniform(-.2, .2), 0, 0.12)), e], [0.10, 0.06, 0], (4, 3, 3)[lod], DEAD, [0] * 3, cap=False)
        r3 = random.Random(62)
        mossy(m, r3, 0.75)
        for _ in range((90, 24, 8)[lod]):
            x = r3.uniform(-5.2, 4.8)
            t = (x + 6.5) / 13.5
            r = 0.66 * (1 - 0.45 * t)
            p = Vector((x, 0.55 * math.sin(t * 4.2) + 0.18 * math.sin(t * 13) + r3.uniform(-.6, .6) * r, r * 1.62))
            moss_tuft(m, r3, p, r3.uniform(.35, .75) * (1, 1.4, 1.9)[lod])
        lods.append(m)
    return lods


def stump():
    lods = []
    for lod in range(3):
        m = Mesh()
        rng = random.Random(71)
        tr = Trunk(rng, 9.0, 0.48, 0.0, 0.0)
        trunk_mesh(m, random.Random(72), tr, 0.85, (10, 4, 2)[lod], (22, 12, 7)[lod], lambda z, k: shade(BARK, 1.1 + 0.25 * math.sin(k * 2.9)),
                   ridges=lod == 0, splinter=0.22)
        for k, (a, tall, thick) in enumerate(((1.3, 0.95, 0.17), (1.75, 0.62, 0.15), (2.2, 0.34, 0.13), (5.0, 0.22, 0.09))[:(4, 3, 2)[lod]]):
            base = tr.at(0.72) + Vector((math.cos(a), math.sin(a), 0)) * 0.32
            tube(m, [base, base + Vector((0.05 * k, -0.04, tall * 0.6)), base + Vector((0.12 - 0.06 * k, -0.02, tall))],
                 [thick, thick * 0.6, 0], 3, shade(WOOD, 0.62 - 0.08 * k), [0] * 3, cap=False)
        roots_at(m, random.Random(74), Vector((0, 0, 0)), 0.55, 6, 0.95, lod)
        r3 = random.Random(75)
        mossy(m, r3, 0.55)
        for _ in range((30, 10, 4)[lod]):
            a, z = r3.uniform(0, math.tau), r3.uniform(0.15, 0.75)
            moss_tuft(m, r3, tr.at(z) + Vector((math.cos(a), math.sin(a), 0)) * tr.radius(z) * 1.1, r3.uniform(.2, .42) * (1, 1.3, 1.7)[lod])
        lods.append(m)
    return lods


def all_models():
    out = {name: (lambda n=name: conifer(n)) for name in PINES}
    out.update(Birch=birch, PineBroken=broken, PineFallen=fallen, Stump=stump)
    return out


# these get no flat far picture: they lie low and a cross of pictures would not fit them
NO_FAR = ("PineFallen", "Stump")
