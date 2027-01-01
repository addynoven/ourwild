"""Small geometry kit for the cabin. Pure Python, no bpy, so plan.json can be made on any machine.
All points are Unity space: x right, y up, z forward (towards the lake), metres."""
import math
import random

import fine as finer

FINE = False  # the PC's finer build (fine.py); walk.py and plan.json always use the plain one
rng = random.Random(7)


def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def length(a): return math.sqrt(dot(a, a))
def norm(a):
    n = length(a) or 1.0
    return (a[0] / n, a[1] / n, a[2] / n)


def shade(col, spread=0.1):
    """One flat step of shade, the same for a whole piece."""
    k = 1.0 + rng.choice((-1.0, -0.45, 0.0, 0.45, 1.0)) * spread
    return (col[0] * k, col[1] * k, col[2] * k)


class Model:
    def __init__(self, name):
        self.name = name
        self.faces = []  # (points, colour or a colour per point, material)
        self.fine = FINE
        self._open = []

    def face(self, pts, col, mat="Solid", inside=None):
        """Adds one face, turned away from the point `inside`."""
        clean = []
        for p in pts:
            if not clean or length(sub(p, clean[-1])) > 1e-5:
                clean.append(p)
        if len(clean) > 2 and length(sub(clean[0], clean[-1])) <= 1e-5:
            clean.pop()
        if len(clean) < 3:
            return
        n = (0.0, 0.0, 0.0)
        for i in range(len(clean)):
            n = add(n, cross(clean[i], clean[(i + 1) % len(clean)]))
        if length(n) < 1e-7:
            return
        if inside is not None:
            c = mul(tuple(map(sum, zip(*clean))), 1.0 / len(clean))
            if dot(n, sub(c, inside)) < 0:
                clean.reverse()
        if callable(col):
            col = [col(p) for p in clean]
        self.faces.append((clean, col, mat))

    def tris(self):
        return sum(len(p) - 2 for p, _, _ in self.faces)

    # ---- named groups, so the plan's boxes come from the real meshes
    def begin(self):
        self._open.append(len(self.faces))

    def end(self):
        start = self._open.pop()
        pts = [p for f in self.faces[start:] for p in f[0]]
        lo = [min(p[i] for p in pts) for i in range(3)]
        hi = [max(p[i] for p in pts) for i in range(3)]
        return [round(v, 3) for v in (lo[0], hi[0], lo[1], hi[1], lo[2], hi[2])]

    # ---- solids
    def hexa(self, c, col, bevel=0.012, mat="Solid", skip=()):
        """A six-sided solid. c[(i,j,k)] is its corner, i/j/k being 0 or 1. `skip` drops faces (axis, side)."""
        if self.fine and finer.solid(self, c, col, bevel, mat):
            return
        centre = mul(tuple(map(sum, zip(*c.values()))), 1.0 / 8)
        sizes = []
        for key, p in c.items():
            for a in range(3):
                if key[a] == 0:
                    q = tuple(1 if i == a else key[i] for i in range(3))
                    sizes.append(length(sub(c[q], p)))
        real = [s for s in sizes if s > 0.004]
        d = min(bevel, min(real) * 0.3) if real else 0
        if d < 0.003 or len(real) < 12:
            d = 0.0

        def vert(key, axis):
            """The corner's point that lies on the face across `axis`."""
            p = c[key]
            if not d:
                return p
            out = p
            for a in range(3):
                if a != axis:
                    q = tuple(1 - key[i] if i == a else key[i] for i in range(3))
                    out = add(out, mul(norm(sub(c[q], p)), d))
            return out

        ring = ((0, 0), (1, 0), (1, 1), (0, 1))
        for axis in range(3):
            others = [a for a in range(3) if a != axis]
            for side in (0, 1):
                if (axis, side) in skip:
                    continue
                pts = []
                for u, v in ring:
                    key = [0, 0, 0]
                    key[axis], key[others[0]], key[others[1]] = side, u, v
                    pts.append(vert(tuple(key), axis))
                self.face(pts, col, mat, centre)
        if not d:
            return
        for along in range(3):
            a, b = [x for x in range(3) if x != along]
            for u, v in ring:
                if (a, u) in skip or (b, v) in skip:
                    continue
                k0 = [0, 0, 0]
                k0[a], k0[b] = u, v
                k1 = list(k0)
                k1[along] = 1
                k0, k1 = tuple(k0), tuple(k1)
                self.face([vert(k0, a), vert(k1, a), vert(k1, b), vert(k0, b)], col, mat, centre)
        for key in c:
            if any(key[a] == s for a, s in skip):
                continue
            self.face([vert(key, 0), vert(key, 1), vert(key, 2)], col, mat, centre)

    def box(self, x0, x1, y0, y1, z0, z1, col, bevel=0.012, mat="Solid", jit=0.0, skip=()):
        c = {}
        for i, x in enumerate((x0, x1)):
            for j, y in enumerate((y0, y1)):
                for k, z in enumerate((z0, z1)):
                    c[(i, j, k)] = (x + rng.uniform(-jit, jit), y + rng.uniform(-jit, jit) * 0.3, z + rng.uniform(-jit, jit))
        self.hexa(c, col, bevel, mat, skip)

    def obox(self, centre, size, col, yaw=0.0, bevel=0.012, mat="Solid", tilt=0.0):
        """A box turned by `yaw` around y and leaned by `tilt` around its own x."""
        cy, sy = math.cos(yaw), math.sin(yaw)
        ct, st = math.cos(tilt), math.sin(tilt)
        c = {}
        for i in (0, 1):
            for j in (0, 1):
                for k in (0, 1):
                    x, y, z = (i - .5) * size[0], (j - .5) * size[1], (k - .5) * size[2]
                    y, z = y * ct - z * st, y * st + z * ct
                    x, z = x * cy + z * sy, -x * sy + z * cy
                    c[(i, j, k)] = add(centre, (x, y, z))
        self.hexa(c, col, bevel, mat)

    def beam(self, a, b, w, h, col, bevel=0.012, mat="Solid"):
        """A square timber from a to b."""
        d = norm(sub(b, a))
        up = (0, 1, 0) if abs(d[1]) < 0.95 else (1, 0, 0)
        s = norm(cross(up, d))
        t = cross(d, s)
        c = {}
        for i, e in enumerate((a, b)):
            for j in (0, 1):
                for k in (0, 1):
                    c[(i, j, k)] = add(e, add(mul(t, (j - .5) * h), mul(s, (k - .5) * w)))
        self.hexa(c, col, bevel, mat)

    def tube(self, path, r, col, mat="Solid", n=4):
        if self.fine:
            return finer.tube(self, path, r, col, mat)
        for a, b in zip(path, path[1:]):
            self.beam(a, b, r * 2, r * 2, col, 0.0, mat)

    def lathe(self, centre, profile, col, n=10, mat="Solid", cap_top=None, wob=0.0, turn=0.0):
        """Rings of (radius, height) around the upright axis at `centre`, closed at both ends."""
        rings = []
        ph = rng.uniform(0, 6)
        if self.fine and n > 4:
            profile, n = finer.lathe_rings(profile), min(24, max(12, n * 2))
        for r, h in profile:
            rings.append([(centre[0] + r * (1 + wob * math.sin(3 * a + ph)) * math.cos(a), centre[1] + h,
                           centre[2] + r * (1 + wob * math.sin(3 * a + ph)) * math.sin(a))
                          for a in (turn + 2 * math.pi * i / n for i in range(n))])
        for k in range(len(rings) - 1):
            mid = (centre[0], centre[1] + (profile[k][1] + profile[k + 1][1]) / 2, centre[2])
            for i in range(n):
                j = (i + 1) % n
                q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
                self.face(q, col, mat, mid)
        mean = centre[1] + sum(h for _, h in profile) / len(profile)
        self.face(rings[0], col, mat, (centre[0], mean, centre[2]))
        self.face(rings[-1], cap_top or col, mat, (centre[0], mean, centre[2]))

    def pillow(self, centre, size, col, yaw=0.0, tilt=0.0, n=4, puff=0.55, lump=0.012):
        """A soft cushion, thin at the seams and full in the middle; `size` is (width, thickness, depth)."""
        if self.fine:
            return finer.pillow(self, rng, centre, size, col, yaw, tilt, n, puff, lump)
        cy, sy = math.cos(yaw), math.sin(yaw)
        ct, st = math.cos(tilt), math.sin(tilt)

        def place(x, y, z):
            y, z = y * ct - z * st, y * st + z * ct
            x, z = x * cy + z * sy, -x * sy + z * cy
            return add(centre, (x, y, z))

        grids = {}
        for side in (-1, 1):
            g = []
            for i in range(n + 1):
                row = []
                for k in range(n + 1):
                    u, v = i / n * 2 - 1, k / n * 2 - 1
                    full = max(0.0, (1 - u * u) * (1 - v * v)) ** 0.35
                    t = side * size[1] / 2 * (1 - puff + puff * full)
                    x = u * size[0] / 2 * (1 - 0.06 * (1 - abs(v)) * (abs(u) == 1) * -1)
                    z = v * size[2] / 2
                    j = rng.uniform(-lump, lump) if 0 < i < n and 0 < k < n else 0
                    row.append(place(x, t + j, z))
                g.append(row)
            grids[side] = g
        for side, g in grids.items():
            for i in range(n):
                for k in range(n):
                    q = [g[i][k], g[i + 1][k], g[i + 1][k + 1], g[i][k + 1]]
                    self.face(q[:3], col, "Solid", centre)
                    self.face([q[0], q[2], q[3]], col, "Solid", centre)
        a, b = grids[-1], grids[1]
        edge = [(i, 0) for i in range(n)] + [(n, k) for k in range(n)] + [(i, n) for i in range(n, 0, -1)] + [(0, k) for k in range(n, 0, -1)]
        for e, (i, k) in enumerate(edge):
            i2, k2 = edge[(e + 1) % len(edge)]
            self.face([a[i][k], a[i2][k2], b[i2][k2], b[i][k]], col, "Solid", centre)

    def leaf(self, base, tip, width, col):
        """A pointed, folded leaf seen from both sides."""
        d = sub(tip, base)
        if self.fine and finer.LEVEL < 3:  # a rounded blade, not a diamond
            s = norm(cross(d, (0, 1, 0)) if abs(norm(d)[1]) < 0.95 else (1, 0, 0))
            spine = [add(add(base, mul(d, t)), (0, width * 0.35 * math.sin(math.pi * t), 0)) for t in (0, .18, .4, .65, .85, 1)]
            for side in (1, -1):
                edge = [add(p, mul(s, side * width / 2 * w)) for p, w in zip(spine, (0, .72, 1, .86, .5, 0))]
                for i in range(5):
                    q = [spine[i], edge[i], edge[i + 1], spine[i + 1]]
                    self.face(q, col, "Solid", add(spine[i], (0, -1, 0)))
                    self.face([add(p, (0, -0.002, 0)) for p in q], col, "Solid", add(spine[i], (0, 1, 0)))
            return
        s = norm(cross(d, (0, 1, 0)) if abs(norm(d)[1]) < 0.95 else (1, 0, 0))
        mid = add(add(base, mul(d, 0.45)), (0, width * 0.35, 0))
        l, r = add(mid, mul(s, width / 2)), add(mid, mul(s, -width / 2))
        for tri in ((base, l, tip), (base, tip, r)):
            self.face(list(tri), col, "Solid", add(mid, (0, -1, 0)))
            self.face([add(p, (0, -0.002, 0)) for p in tri], col, "Solid", add(mid, (0, 1, 0)))
