"""Triangles with colours, and the pieces of rock, crystal, mushroom, root and bone made of them. Plain Python with numpy."""
import math
import random

import numpy as np


def unit(v):
    v = np.asarray(v, float)
    return v / max(1e-9, np.linalg.norm(v))


def frame(d):
    """Two directions across d."""
    d = unit(d)
    a = unit(np.cross(d, (0, 0, 1) if abs(d[2]) < .9 else (1, 0, 0)))
    return a, np.cross(d, a)


class Part:
    def __init__(self, seed=1):
        self.pts, self.col, self.mat = [], [], []
        self.r = random.Random(seed)

    def tri(self, a, b, c, col, mat="Solid", wind=(0, 0, 0)):
        self.pts.append((tuple(a), tuple(b), tuple(c)))
        cols = col if isinstance(col[0], (tuple, list, np.ndarray)) else (col, col, col)
        self.col.append(tuple((float(k[0]), float(k[1]), float(k[2]), float(w)) for k, w in zip(cols, wind)))
        self.mat.append(mat)

    def poly(self, pts, col, mat="Solid", inside=None, wind=None):
        pts = [np.asarray(p, float) for p in pts]
        if inside is not None:
            n = sum((np.cross(pts[i] - pts[0], pts[i + 1] - pts[0]) for i in range(1, len(pts) - 1)), np.zeros(3))
            if n @ (sum(pts) / len(pts) - np.asarray(inside)) < 0:
                pts = pts[::-1]
                wind = wind[::-1] if wind else None
        for i in range(1, len(pts) - 1):
            self.tri(pts[0], pts[i], pts[i + 1], col, mat, (wind[0], wind[i], wind[i + 1]) if wind else (0, 0, 0))

    def add(self, other):
        self.pts += other.pts
        self.col += other.col
        self.mat += other.mat

    def moved(self, at, yaw=0.0, size=1.0):
        c, s = math.cos(yaw) * size, math.sin(yaw) * size
        out = Part()
        out.pts = [tuple((p[0] * c + p[2] * s + at[0], p[1] * size + at[1], -p[0] * s + p[2] * c + at[2]) for p in t) for t in self.pts]
        out.col, out.mat = list(self.col), list(self.mat)
        return out

    def shade(self, col, spread=.12):
        k = 1 + self.r.choice((-1, -.4, 0, .4, 1)) * spread
        return (col[0] * k, col[1] * k, col[2] * k)

    # ---- pieces
    def limb(self, path, radii, col, n=5, mat="Solid", tip=None, uneven=.18, close=(True, True), wind=0.0, flute=0.0):
        """A many-sided, uneven limb along a path; `tip` is the colour it changes to. Each side is one flat face."""
        path = [np.asarray(p, float) for p in path]
        turn = self.r.uniform(0, 6)
        sides = [1 + self.r.uniform(-uneven, uneven) - (flute if i % 2 else 0) for i in range(n)]
        rings = []
        a = None
        for k, p in enumerate(path):
            d = unit(path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)])
            if a is None:
                a, b = frame(d)
            else:
                a = unit(a - d * (a @ d))
                b = np.cross(d, a)
            rings.append([p + (a * math.cos(turn + 6.2832 * i / n) + b * math.sin(turn + 6.2832 * i / n)) * radii[k] * sides[i]
                          * (1 + self.r.uniform(-.5, .5) * uneven) for i in range(n)])
        last = len(path) - 1
        for k in range(last):
            t0, t1 = k / last, (k + 1) / last
            mix = lambda t: col if tip is None else tuple(c + (e - c) * t for c, e in zip(col, tip))
            for i in range(n):
                j = (i + 1) % n
                s = self.shade((1, 1, 1), .13)
                c0, c1 = tuple(np.multiply(mix(t0), s)), tuple(np.multiply(mix(t1), s))
                mid = (path[k] + path[k + 1]) / 2
                q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
                m = np.cross(q[1] - q[0], q[3] - q[0]) + np.cross(q[2] - q[1], q[3] - q[1])
                flip = m @ (sum(q) / 4 - mid) < 0
                cs, ws = [c0, c0, c1, c1], [wind * t0, wind * t0, wind * t1, wind * t1]
                if flip:
                    q, cs, ws = q[::-1], cs[::-1], ws[::-1]
                self.tri(q[0], q[1], q[2], cs[:3], mat, ws[:3])
                if radii[k + 1] > .004 or radii[k] > .004:
                    self.tri(q[0], q[2], q[3], (cs[0], cs[2], cs[3]), mat, (ws[0], ws[2], ws[3]))
        for k, on, t in ((0, close[0], 0), (last, close[1], 1)):
            if on and radii[k] > .004:
                self.poly(rings[k], col if tip is None or not t else tip, mat, path[1] if k == 0 else path[-2], [wind * t] * n)

    def rock(self, centre, size, col, cuts=9, top=None, yaw=0.0, flat=.75):
        """A broken block: a box with its corners and edges struck off by planes."""
        from itertools import combinations
        r = self.r
        planes = [(unit((a, r.uniform(-.1, .38), b)), .5 + r.uniform(-.06, .04)) for a, b in ((1, r.uniform(-.25, .25)), (-1, r.uniform(-.25, .25)),
                  (r.uniform(-.25, .25), 1), (r.uniform(-.25, .25), -1))]
        planes += [(unit((r.uniform(-.34, .34), 1, r.uniform(-.34, .34))), .47), (np.array((0, -1.0, 0)), .5)]
        for _ in range(cuts - 6):
            d = unit((r.uniform(-1, 1), r.uniform(-.1, 1), r.uniform(-1, 1)))
            planes.append((d, r.uniform(.50, .60)))
        pts = [[] for _ in planes]
        for i, j, k in combinations(range(len(planes)), 3):
            m = np.array([planes[i][0], planes[j][0], planes[k][0]])
            if abs(np.linalg.det(m)) < 1e-3:
                continue
            p = np.linalg.solve(m, [planes[i][1], planes[j][1], planes[k][1]])
            if all(n @ p <= d + 1e-6 for n, d in planes):
                for f in (i, j, k):
                    pts[f].append(p)
        cy, sy = math.cos(yaw), math.sin(yaw)

        def put(p):
            x, y, z = p[0] * size[0], p[1] * size[1], p[2] * size[2]
            return (x * cy + z * sy + centre[0], y + centre[1], -x * sy + z * cy + centre[2])

        for (n, d), ps in zip(planes, pts):
            if len(ps) < 3 or n[1] < -.9:
                continue
            a, b = frame(n)
            c = sum(ps) / len(ps)
            ps = sorted(ps, key=lambda p: math.atan2((p - c) @ b, (p - c) @ a))
            clean = [p for i, p in enumerate(ps) if np.linalg.norm(p - ps[i - 1]) > 1e-4]
            if len(clean) < 3:
                continue
            base = top if top is not None and n[1] > flat else col
            k = .72 + .38 * max(0, n[1]) + .1 * n[0]
            self.poly([put(p) for p in clean], self.shade(tuple(v * k for v in base), .09), "Solid", centre)

    def crystal(self, foot, d, length, radius, col, core, n=6):
        """A six-sided crystal with an uneven point. Every side has its own step of light."""
        d = unit(d)
        a, b = frame(d)
        foot = np.asarray(foot, float)
        r = self.r
        turn = r.uniform(0, 6)
        wide = [radius * r.uniform(.78, 1.2) for _ in range(n)]
        ring = lambda h, k: [foot + d * h + (a * math.cos(turn + 6.2832 * i / n) + b * math.sin(turn + 6.2832 * i / n)) * wide[i] * k for i in range(n)]
        low = ring(0, .82)
        high = [p + d * r.uniform(-.09, .05) * length for p in ring(length * .74, 1)]
        tip = foot + d * length + (a * r.uniform(-.5, .5) + b * r.uniform(-.5, .5)) * radius
        axis = foot + d * length * .4
        for i in range(n):
            j = (i + 1) % n
            k = (.42, .95, .60, 1.25, .50, .80)[i % 6]
            side = tuple(c * k for c in col)
            deep = tuple(c * k * .35 for c in col)
            q, cs = [low[i], low[j], high[j], high[i]], [deep, deep, side, side]
            if np.cross(q[1] - q[0], q[3] - q[0]) @ (sum(q) / 4 - axis) < 0:
                q, cs = q[::-1], cs[::-1]
            self.tri(q[0], q[1], q[2], cs[:3], "Glow")
            self.tri(q[0], q[2], q[3], (cs[0], cs[2], cs[3]), "Glow")
            self.poly([high[i], high[j], tip], tuple(c * (.55 + .5 * k) for c in core), "Glow", axis)

    def mushroom(self, foot, height, wide, lean, cap, under, stem, n=9):
        """A bell with an uneven rim, light from below."""
        r = self.r
        foot = np.asarray(foot, float)
        top = foot + np.array([lean[0], height, lean[1]])
        mid = foot + np.array([lean[0] * .25 + r.uniform(-.01, .01), height * .55, lean[1] * .25])
        self.limb([foot - (0, .02, 0), mid, top - (0, wide * .10, 0)], [wide * .15, wide * .085, wide * .10], tuple(c * .4 for c in stem), 5, "Glow", stem, close=(False, False))
        tilt = np.array([lean[0], 0, lean[1]]) * .55
        rings = []
        for rad, y in ((1.0, -.32), (.86, .02), (.52, .30), (.0, .42)):
            if rad == 0:
                rings.append([top + (0, y * wide, 0)])
                continue
            ring = []
            for i in range(n):
                t = 6.2832 * i / n
                k = rad * wide * (1 + .10 * math.sin(3 * t + foot[0] * 9) + r.uniform(-.05, .05))
                off = np.array([math.cos(t) * k, 0, math.sin(t) * k])
                ring.append(top + off + (0, y * wide - off @ tilt + (r.uniform(-.05, .05) * wide if rad == 1 else 0), 0))
            rings.append(ring)
        inner = top - (0, wide * .02, 0)
        for k in range(3):
            for i in range(n):
                j = (i + 1) % n
                q = [rings[k][i], rings[k][j], rings[k + 1][j % len(rings[k + 1])], rings[k + 1][i % len(rings[k + 1])]]
                q = q[:3] if len(rings[k + 1]) == 1 else q
                lum = (1.25, .62, .34)[k] * (1.12 if i % 2 else .92)
                self.poly(q, tuple(c * lum for c in cap), "Glow", top - (0, wide * .3, 0))
        for i in range(n):
            j = (i + 1) % n
            self.poly([rings[0][i], rings[0][j], inner], tuple(c * (1.15 if i % 2 else .7) for c in under), "Glow", top + (0, wide, 0))

    def bracket(self, p, out, wide, col, n=5):
        """A shelf mushroom on a wall."""
        p, out = np.asarray(p, float), np.asarray(out, float)
        flat = unit((out[0], .15, out[2]))
        side = unit(np.cross((0, 1, 0), flat))
        back = p - flat * wide * .4
        rim = [p + side * math.cos(t) * wide + flat * (math.sin(t) * wide * self.r.uniform(.8, 1.05)) + (0, self.r.uniform(-.1, .1) * wide, 0)
               for t in np.linspace(math.pi, 0, n + 1)]
        up, low = back + (0, wide * .45, 0), back - (0, wide * .35, 0)
        for i in range(n):
            self.poly([rim[i], rim[i + 1], up], tuple(c * (.5 if i % 2 else .38) for c in col), "Glow", p - (0, wide, 0))
            self.poly([rim[i], rim[i + 1], low], tuple(c * (1.2 if i % 2 else .95) for c in col), "Glow", p + (0, wide, 0))

    def root(self, start, points, thick, col, twigs=2, n=4, wind=.12):
        """A root that hangs and thins out, with side roots."""
        r = self.r
        path = [np.asarray(start, float)] + [np.asarray(p, float) for p in points]
        radii = [thick * (1 - .88 * k / (len(path) - 1)) for k in range(len(path))]
        self.limb(path, radii, col, n, "Solid", tuple(c * 1.35 for c in col), .3, (False, False), wind)
        for _ in range(twigs):
            k = r.randrange(1, len(path) - 1) if len(path) > 2 else 0
            p = path[k]
            d = np.array([r.uniform(-1, 1), r.uniform(-1.6, -.5), r.uniform(-1, 1)]) * r.uniform(.12, .3)
            self.limb([p, p + d * .5 + (r.uniform(-.03, .03), 0, 0), p + d], [radii[k] * .55, radii[k] * .35, .003], col, 3, "Solid", None, .2, (False, False), wind)

    def fern(self, foot, up, fronds, length, col, pairs=7):
        """Arching fronds of pointed leaflets, seen from both sides."""
        r = self.r
        foot = np.asarray(foot, float)
        for f in range(fronds):
            t = 6.2832 * f / fronds + r.uniform(-.35, .35)
            L = length * r.uniform(.7, 1.1)
            d = np.array([math.cos(t), 0, math.sin(t)])
            side = np.array([-d[2], 0, d[0]])
            spine = lambda s: foot + d * (L * .92 * s) + np.asarray(up) * (L * (.95 * s - .95 * s * s))
            c = self.shade(col, .22)
            for k in range(pairs):
                s0, s1 = .12 + .84 * k / pairs, .12 + .84 * (k + .8) / pairs
                w = L * .30 * math.sin(math.pi * min(1, .18 + .82 * s0)) ** .8
                a, b = spine(s0), spine(s1)
                for sgn in (-1, 1):
                    tip = (a + b) / 2 + side * sgn * w + d * w * .45 - (0, w * .30, 0)
                    cc = tuple(v * (1.0 if sgn > 0 else .72) for v in c)
                    self.tri(a, tip, b, (cc, tuple(v * 1.35 for v in cc), cc), "Solid", (s0 * .5, s0 * .5 + .12, s1 * .5))
