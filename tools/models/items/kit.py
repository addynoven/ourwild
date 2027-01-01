"""Shape kit for hand items. Pure Python. Unity space: x right, y up, z forward, metres.
A Model is a list of parts; a part welds its own corners and is smooth or hard as a whole."""
import math
import random

rng = random.Random(11)
TAU = math.tau


def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def length(a): return math.sqrt(dot(a, a))
def norm(a):
    n = length(a) or 1.0
    return (a[0] / n, a[1] / n, a[2] / n)
def lerp(a, b, t): return tuple(a[i] + (b[i] - a[i]) * t for i in range(len(a)))


def rgb(h, k=1.0):
    """'#rrggbb' as seen on screen, to linear."""
    def lin(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return tuple(min(1.0, lin(int(h[i:i + 2], 16) / 255) * k) for i in (1, 3, 5))


def step(col, spread=0.1):
    """One small flat step of shade."""
    k = 1.0 + rng.choice((-1.0, -0.5, 0.0, 0.5, 1.0)) * spread
    return (col[0] * k, col[1] * k, col[2] * k)


def basis(d):
    """Two unit directions across `d`."""
    d = norm(d)
    u = norm(cross((0, 1, 0) if abs(d[1]) < 0.9 else (1, 0, 0), d))
    return u, cross(d, u)


class Model:
    def __init__(self, name):
        self.name = name
        self.parts = []  # (faces[(points, colour)], material, smooth)

    def part(self, faces, mat="Solid", smooth=False):
        if faces:
            self.parts.append((faces, mat, smooth))

    def tris(self):
        return sum(len(p) - 2 for fs, _, _ in self.parts for p, _ in fs)

    def points(self):
        return [p for fs, _, _ in self.parts for f, _ in fs for p in f]

    # ---- moving what was added since mark()
    def mark(self):
        return len(self.parts)

    def move(self, start, at=(0, 0, 0), yaw=0.0, pitch=0.0, roll=0.0, scale=1.0):
        """Scale, then roll about z, pitch about x, yaw about y, then move. Degrees."""
        cr, sr = math.cos(math.radians(roll)), math.sin(math.radians(roll))
        cp, sp = math.cos(math.radians(pitch)), math.sin(math.radians(pitch))
        cy, sy = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))

        def t(p):
            x, y, z = p[0] * scale, p[1] * scale, p[2] * scale
            x, y = x * cr - y * sr, x * sr + y * cr
            y, z = y * cp - z * sp, y * sp + z * cp
            x, z = x * cy + z * sy, -x * sy + z * cy
            return (x + at[0], y + at[1], z + at[2])

        for i in range(start, len(self.parts)):
            fs, mat, sm = self.parts[i]
            self.parts[i] = ([([t(p) for p in pts], c) for pts, c in fs], mat, sm)

    # ---- solids
    def rings(self, rings, col, mat="Solid", smooth=False, caps=(True, True), spread=0.05, cap_col=(None, None)):
        """Joins rings of points (all the same count) into a closed skin; a ring of equal points is a tip.
        `col` is a colour or a function (ring, side) -> colour. Faces are turned outward."""
        n = len(rings[0])
        cf = col if callable(col) else (lambda k, i: step(col, spread))
        faces = []
        for k in range(len(rings) - 1):
            for i in range(n):
                j = (i + 1) % n
                faces.append(([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], cf(k, i)))
        for end, k in ((0, 0), (1, len(rings) - 1)):
            if caps[end]:
                pts = list(rings[k]) if end else list(reversed(rings[k]))
                faces.append((pts, cap_col[end] or cf(min(k, len(rings) - 2), 0)))
        # signed volume says which way the skin looks
        o = rings[0][0]
        vol = 0.0
        for pts, _ in faces:
            for a, b in zip(pts[1:], pts[2:]):
                vol += dot(sub(pts[0], o), cross(sub(a, o), sub(b, o)))
        if vol < 0:
            faces = [(list(reversed(p)), c) for p, c in faces]
        self.part(clean(faces), mat, smooth)

    def lathe(self, profile, col, n=10, at=(0, 0, 0), mat="Solid", smooth=False, wob=0.0, shape=None,
              caps=(True, True), spread=0.05, cap_col=(None, None), squash=1.0):
        """Rings of (radius, height) about the upright axis. `shape(k, i, a)` scales one radius."""
        ph = rng.uniform(0, TAU)
        rings = []
        for k, (r, h) in enumerate(profile):
            ring = []
            for i in range(n):
                a = TAU * i / n
                s = 1 + wob * (math.sin(2 * a + ph) * .6 + math.sin(3 * a + ph * 2 + k) * .4)
                if shape:
                    s *= shape(k, i, a)
                ring.append((at[0] + r * s * math.cos(a), at[1] + h, at[2] + r * s * math.sin(a) * squash))
            rings.append(ring)
        self.rings(rings, col, mat, smooth, caps, spread, cap_col)

    def sweep(self, path, radii, col, n=6, mat="Solid", smooth=False, flat=1.0, twist=0.0, spread=0.06, cap_col=(None, None)):
        """A skin along `path` with one radius for each point; radius 0 ends in a tip."""
        rings = []
        u = None
        for k, p in enumerate(path):
            d = norm(sub(path[min(k + 1, len(path) - 1)], path[max(k - 1, 0)]))
            if u is None:
                u, _ = basis(d)
            u = norm(sub(u, mul(d, dot(u, d))))  # carried along, so the skin does not wring
            v = cross(d, u)
            r = radii[k] if isinstance(radii, (list, tuple)) else radii
            rings.append([add(p, add(mul(u, r * math.cos(TAU * i / n + twist * k)), mul(v, r * flat * math.sin(TAU * i / n + twist * k))))
                          for i in range(n)])
        self.rings(rings, col, mat, smooth, (True, True), spread, cap_col)

    def blob(self, centre, size, col, lumps=0.12, detail=1, mat="Solid", smooth=False, spread=0.08, paint=None, dents=()):
        """A lumpy, faceted body from an icosahedron cut finer `detail` times. `size` is the half extents."""
        t = (1 + 5 ** .5) / 2
        v = [norm(p) for p in [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t),
                               (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]]
        f = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
             (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
        mids = {}

        def mid(a, b):
            k = (min(a, b), max(a, b))
            if k not in mids:
                mids[k] = len(v)
                v.append(norm(add(v[a], v[b])))
            return mids[k]

        for _ in range(detail):
            f = [t3 for a, b, c in f for ab, bc, ca in [(mid(a, b), mid(b, c), mid(c, a))]
                 for t3 in ((a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca))]
        out = []
        for d in v:
            k = 1 + rng.uniform(-lumps, lumps)
            for dd, depth, width in dents:
                c = dot(d, norm(dd))
                if c > width:
                    k *= 1 - depth * (c - width) / (1 - width)
            out.append(tuple(centre[i] + d[i] * size[i] * k for i in range(3)))
        faces = []
        for a, b, c in f:
            d = norm(add(add(v[a], v[b]), v[c]))
            faces.append(([out[a], out[b], out[c]], paint(d) if paint else step(col, spread)))
        if dot(cross(sub(faces[0][0][1], faces[0][0][0]), sub(faces[0][0][2], faces[0][0][0])),
               sub(faces[0][0][0], centre)) < 0:
            faces = [(list(reversed(p)), c) for p, c in faces]
        self.part(faces, mat, smooth)

    def prism(self, outline, y0, y1, col, mat="Solid", bevel=0.0, side=None, spread=0.04, inset=None):
        """An outline of (x, z) points given a thickness; the top edge can be chamfered."""
        cx = sum(p[0] for p in outline) / len(outline)
        cz = sum(p[1] for p in outline) / len(outline)

        def ring(y, k):
            return [(cx + (x - cx) * k, y, cz + (z - cz) * k) for x, z in outline]

        rings = [ring(y0, 1.0), ring(y1 - bevel, 1.0)]
        if bevel:
            size = max(max(abs(x - cx), abs(z - cz)) for x, z in outline)
            rings.append(ring(y1, 1 - (inset or bevel) / size))
        sc = side or col
        top = len(rings) - 2
        self.rings(rings, lambda k, i: step(col if bevel and k == top else sc, spread), mat, False, (True, True), spread,
                   (step(sc, spread), col))

    def box(self, x0, x1, y0, y1, z0, z1, col, mat="Solid", bevel=0.0, jit=0.0):
        j = lambda: rng.uniform(-jit, jit)
        self.prism([(x0 + j(), z0 + j()), (x1 + j(), z0 + j()), (x1 + j(), z1 + j()), (x0 + j(), z1 + j())],
                   y0, y1, col, mat, bevel)

    def patch(self, pts, col, mat="Solid", up=(0, 1, 0)):
        """One flat face seen from `up` only: paint lying on a surface."""
        n = (0, 0, 0)
        for i in range(len(pts)):
            n = add(n, cross(pts[i], pts[(i + 1) % len(pts)]))
        if dot(n, up) < 0:
            pts = list(reversed(pts))
        self.part([(list(pts), col)], mat)

    def line(self, pts, width, col, up=(0, 1, 0), mat="Solid"):
        """A painted stroke along points on a surface."""
        for a, b in zip(pts, pts[1:]):
            s = mul(norm(cross(sub(b, a), up)), width / 2)
            self.patch([add(a, s), add(b, s), sub(b, s), sub(a, s)], col, mat, up)

    def leaf(self, base, tip, width, col, up=(0, 1, 0), teeth=0, fold=0.22, curl=0.12, back=None, mat="Solid"):
        """A folded, pointed leaf or petal with a midrib, seen from both sides."""
        d = sub(tip, base)
        ln = length(d)
        s = norm(cross(d, up))
        n = norm(cross(s, d))
        if dot(n, up) < 0:
            n = mul(n, -1)
        stations = 3 if not teeth else teeth
        spine = [base]
        left, right = [], []
        for i in range(1, stations + 1):
            t = i / (stations + 1)
            w = width / 2 * math.sin(math.pi * t ** 0.8) ** 0.8
            c = add(add(base, mul(d, t)), mul(n, ln * curl * math.sin(math.pi * t)))
            spine.append(c)
            saw = 0.035 * ln if teeth else 0.0
            for lst, sign in ((left, 1), (right, -1)):
                p = add(add(c, mul(s, sign * w)), mul(n, width * fold))
                lst.append(add(p, mul(norm(d), saw)))
        spine.append(tip)
        faces = []
        for side in (left, right):
            edge = [base] + side + [tip]
            c = step(col, 0.1)
            for i in range(len(spine) - 1):
                q = [spine[i], edge[i], edge[i + 1], spine[i + 1]]
                q = [p for k, p in enumerate(q) if p not in q[:k]]
                if len(q) < 3:
                    continue
                if dot(cross(sub(q[1], q[0]), sub(q[2], q[0])), n) < 0:
                    q.reverse()
                faces.append((q, c))
        under = [([add(p, mul(n, -0.0004)) for p in reversed(q)], back or (c[0] * .7, c[1] * .7, c[2] * .7)) for q, c in faces]
        self.part(faces, mat)
        self.part(under, mat)


def clean(faces):
    """Drops doubled corners, so tips become triangles."""
    out = []
    for pts, c in faces:
        q = []
        for p in pts:
            if not q or length(sub(p, q[-1])) > 2e-5:
                q.append(p)
        if len(q) > 2 and length(sub(q[0], q[-1])) <= 2e-5:
            q.pop()
        if len(q) >= 3:
            out.append((q, c))
    return out


def bezier(p0, p1, p2, n):
    return [lerp(lerp(p0, p1, i / n), lerp(p1, p2, i / n), i / n) for i in range(n + 1)]
