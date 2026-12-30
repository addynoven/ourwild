"""Geometry kit for the ruins (from tools/models/cabin/geo.py, with wind and leaf UVs).
Pure Python, Unity space: x right, y up, z forward, metres."""
import math
import random

rng = random.Random(11)


def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def length(a): return math.sqrt(dot(a, a))
def lerp(a, b, t): return add(a, mul(sub(b, a), t))


def norm(a):
    n = length(a) or 1.0
    return (a[0] / n, a[1] / n, a[2] / n)


def ru(a, b): return rng.uniform(a, b)


def shade(col, spread=0.16):
    """One flat step of shade, the same for a whole piece."""
    k = 1.0 + rng.choice((-1.0, -0.45, 0.0, 0.45, 1.0)) * spread
    return (col[0] * k, col[1] * k, col[2] * k)


class Model:
    def __init__(self):
        self.faces = []  # (points, colour, material, winds, uvs)

    def face(self, pts, col, mat="Solid", inside=None, wind=0.0, uv=None):
        """Adds one face, turned away from the point `inside`."""
        winds = list(wind) if isinstance(wind, (list, tuple)) else [wind] * len(pts)
        uvs = list(uv) if uv else [(0.0, 0.0)] * len(pts)
        clean = []
        for p, w, t in zip(pts, winds, uvs):
            if not clean or length(sub(p, clean[-1][0])) > 1e-4:
                clean.append((p, w, t))
        if len(clean) > 2 and length(sub(clean[0][0], clean[-1][0])) <= 1e-4:
            clean.pop()
        if len(clean) < 3:
            return
        n = (0.0, 0.0, 0.0)
        for i in range(len(clean)):
            n = add(n, cross(clean[i][0], clean[(i + 1) % len(clean)][0]))
        if length(n) < 1e-6:
            return
        if inside is not None:
            c = mul(tuple(map(sum, zip(*[v[0] for v in clean]))), 1.0 / len(clean))
            if dot(n, sub(c, inside)) < 0:
                clean.reverse()
        self.faces.append(([v[0] for v in clean], col, mat, [v[1] for v in clean], [v[2] for v in clean]))

    def tris(self):
        return sum(len(f[0]) - 2 for f in self.faces)

    def hexa(self, c, col, mat="Solid", skip=(), wind=0.0):
        """A six-sided solid. c[(i,j,k)] is its corner, i/j/k being 0 or 1. `skip` drops faces (axis, side)."""
        centre = mul(tuple(map(sum, zip(*c.values()))), 1.0 / 8)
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
                    pts.append(c[tuple(key)])
                self.face(pts, col, mat, centre, wind)

    def box(self, x0, x1, y0, y1, z0, z1, col, jit=0.0, mat="Solid", skip=()):
        c = {}
        for i, x in enumerate((x0, x1)):
            for j, y in enumerate((y0, y1)):
                for k, z in enumerate((z0, z1)):
                    c[(i, j, k)] = (x + ru(-jit, jit), y + ru(-jit, jit) * 0.5, z + ru(-jit, jit))
        self.hexa(c, col, mat, skip)

    def beam(self, a, b, w, h, col, mat="Solid", w1=None, h1=None, skip=()):
        """A square timber from a to b, tapering to w1 x h1."""
        d = norm(sub(b, a))
        up = (0, 1, 0) if abs(d[1]) < 0.95 else (1, 0, 0)
        s = norm(cross(up, d))
        t = cross(d, s)
        c = {}
        for i, e in enumerate((a, b)):
            ww, hh = (w, h) if i == 0 else (w if w1 is None else w1, h if h1 is None else h1)
            for j in (0, 1):
                for k in (0, 1):
                    c[(i, j, k)] = add(e, add(mul(t, (j - .5) * hh), mul(s, (k - .5) * ww)))
        self.hexa(c, col, mat, skip)

    def loft(self, rings, col, mat="Solid", caps=(True, True), wind=0.0):
        """Skins rings of equal size (lists of points)."""
        n = len(rings[0])
        cen = [mul(tuple(map(sum, zip(*r))), 1.0 / n) for r in rings]
        for k in range(len(rings) - 1):
            mid = lerp(cen[k], cen[k + 1], 0.5)
            for i in range(n):
                j = (i + 1) % n
                a, b, c, d = rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]
                self.face([a, b, c], col, mat, mid, wind)
                self.face([a, c, d], col, mat, mid, wind)
        whole = mul(tuple(map(sum, zip(*cen))), 1.0 / len(cen))
        if caps[0]:
            self.face(rings[0], col, mat, whole, wind)
        if caps[1]:
            self.face(rings[-1], col, mat, whole, wind)

    def limb(self, path, radii, col, n=5, wind=0.0, mat="Solid", caps=(False, True)):
        """A gnarled, tapering branch or post along `path`."""
        rings = []
        turn = ru(0, 6)
        for i, (p, r) in enumerate(zip(path, radii)):
            d = norm(sub(path[min(i + 1, len(path) - 1)], path[max(i - 1, 0)]))
            s = norm(cross((0, 0, 1) if abs(d[2]) < 0.9 else (1, 0, 0), d))
            t = cross(d, s)
            ring = []
            for k in range(n):
                a = turn + 2 * math.pi * k / n
                rr = r * ru(0.78, 1.22)
                ring.append(add(p, add(mul(s, math.cos(a) * rr), mul(t, math.sin(a) * rr))))
            rings.append(ring)
        self.loft(rings, col, mat, caps, wind)
