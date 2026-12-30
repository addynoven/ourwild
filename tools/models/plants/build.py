"""Plants part of the adventure: what one gathers, what grows in the greenhouse, and rocks.

Blender 5.3 (Python), run on the Mac by tools/models/mac.sh plants:
    blender --background --factory-startup --python build.py -- <out-dir>
Writes <Name>.fbx (meshes <Name>_LOD0, _LOD1 and for the big rocks _LOD2) and preview-*.png.
Everything is made here, no outside file. Only material Solid: colour in `Col`, wind in its alpha.
Built in Blender space (z up); -y is the front (Unity +z). Metres, origin on the ground.
"""
import contextlib
import math
import os
import random
import sys
import zlib

import bpy
from mathutils import Matrix, Vector

OUT = sys.argv[sys.argv.index("--") + 1]
os.makedirs(OUT, exist_ok=True)
TAU = math.tau
UP = Vector((0, 0, 1))


def mix(a, b, t):
    t = max(0.0, min(1.0, t))
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def k(c, f):
    return (c[0] * f, c[1] * f, c[2] * f)


def rgba(c, a=0.0):
    return (c[0], c[1], c[2], max(0.0, min(1.0, a)))


def polar(a, r, z=0.0):
    return Vector((r * math.cos(a), r * math.sin(a), z))


class M:
    def __init__(self, seed):
        self.rng = random.Random(seed)
        self.verts, self.index, self.faces = [], {}, []
        self.mat = Matrix.Identity(4)
        self.grp = 0

    @contextlib.contextmanager
    def at(self, x=0.0, y=0.0, z=0.0, yaw=0.0, s=1.0, tilt=0.0):
        old = self.mat
        self.mat = old @ Matrix.Translation((x, y, z)) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Rotation(tilt, 4, "Y") @ Matrix.Scale(s, 4)
        try:
            yield
        finally:
            self.mat = old

    def group(self):
        """Smooth faces only share normals inside one group."""
        self.grp += 1

    def face(self, pts, cols, want=None, smooth=False):
        """One face; `cols` is one RGBA or one per point; turned towards `want`."""
        pts = [Vector(p) for p in pts]
        cols = list(cols) if isinstance(cols[0], (tuple, list)) else [cols] * len(pts)
        n = Vector((0, 0, 0))
        for i in range(len(pts)):
            n += pts[i].cross(pts[(i + 1) % len(pts)])
        if n.length < 1e-9:
            return
        if want is not None and n.dot(Vector(want)) < 0:
            pts.reverse()
            cols.reverse()
        ids = []
        for p in pts:
            q = self.mat @ p
            key = (self.grp, round(q.x, 4), round(q.y, 4), round(q.z, 4))
            if key not in self.index:
                self.index[key] = len(self.verts)
                self.verts.append(q)
            ids.append(self.index[key])
        if len(set(ids)) == len(ids):
            self.faces.append((ids, cols, smooth))

    def two(self, pts, cols):
        """A thin thing seen from both sides."""
        pts = [Vector(p) for p in pts]
        cols = list(cols) if isinstance(cols[0], (tuple, list)) else [cols] * len(pts)
        n = Vector((0, 0, 0))
        for i in range(len(pts)):
            n += pts[i].cross(pts[(i + 1) % len(pts)])
        if n.length < 1e-9:
            return
        n.normalize()
        if n.z < 0:
            n.negate()
        self.face(pts, cols, n)
        self.face([p - n * 0.0012 for p in pts], cols, -n)


# ---------------------------------------------------------------- shared shapes
def stem(m, pts, radii, n, col, wind=(0.0, 0.0), smooth=True, tip=True):
    """A tapering stalk along a path."""
    m.group()
    pts = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        u = t.cross(UP if abs(t.z) < 0.9 else Vector((1, 0, 0))).normalized()
        v = t.cross(u)
        rings.append([p + (u * math.cos(TAU * s / n) + v * math.sin(TAU * s / n)) * radii[i] for s in range(n)])
    last = len(pts) - 1
    for i in range(last):
        a0 = wind[0] + (wind[1] - wind[0]) * i / last
        a1 = wind[0] + (wind[1] - wind[0]) * (i + 1) / last
        mid = (pts[i] + pts[i + 1]) / 2
        for s in range(n):
            s2 = (s + 1) % n
            q = [rings[i][s], rings[i][s2], rings[i + 1][s2], rings[i + 1][s]]
            m.face(q, [rgba(col, a0), rgba(col, a0), rgba(col, a1), rgba(col, a1)], sum(q, Vector()) / 4 - mid, smooth)
    if tip:
        m.face(rings[last], rgba(col, wind[1]), pts[last] - pts[last - 1])


def leaf(m, base, a, ln, w, rise, col, wind=(0.2, 0.6), droop=0.0, teeth=0, tipcol=None):
    """A pointed leaf folded along its midrib; `teeth` cuts a saw edge."""
    base = Vector(base)
    fw = polar(a, 1.0)
    sd = Vector((-fw.y, fw.x, 0))
    tipcol = tipcol or k(col, 1.35)

    def spine(t):
        return base + fw * ln * t + UP * (rise * t - droop * t * t)

    tip = spine(1.0)
    for side in (-1.0, 1.0):
        col_s = col if side < 0 else k(col, 1.18)
        if not teeth:
            e = spine(0.45) + sd * side * w * 0.5 + UP * w * 0.18
            m.two([base, e, tip], [rgba(col_s, wind[0]), rgba(col_s, (wind[0] + wind[1]) / 2), rgba(tipcol, wind[1])])
            continue
        prev = base
        for i in range(teeth):
            t0, t1 = (i + 0.5) / (teeth + 0.3), (i + 1) / (teeth + 0.3)
            width = w * 0.5 * math.sin(math.pi * min(0.95, 0.2 + 0.75 * t0))
            point = spine(t0 + 0.12) + sd * side * width + UP * w * 0.15
            notch = spine(t1) + sd * side * width * 0.55 if i < teeth - 1 else tip
            mid = spine(t0)
            m.two([prev, point, mid], rgba(col_s, wind[0]))
            m.two([mid, point, notch], rgba(mix(col_s, tipcol, t0), wind[1]))
            if i < teeth - 1:
                m.two([mid, notch, spine(t1)], rgba(col_s, wind[1]))
            prev = spine(t1)


def blades(m, n, rad, h, col, wind=0.6, w=0.014):
    """Short grass at a foot, so nothing stands on bare air."""
    for i in range(n):
        a = m.rng.uniform(0, TAU)
        b = polar(a, rad * m.rng.uniform(0.6, 1.1))
        tip = b + polar(a, h * 0.5) + UP * h * m.rng.uniform(0.7, 1.2)
        sd = polar(a + math.pi / 2, w)
        m.two([b - sd, b + sd, tip], [rgba(col, 0), rgba(col, 0), rgba(k(col, 1.6), wind)])


def octa(m, c, r, col, wind=0.0, squash=1.0, sides=4):
    """A small faceted fruit."""
    c = Vector(c)
    ring = [c + polar(i * TAU / sides + 0.4, r) for i in range(sides)]
    top, bot = c + UP * r * squash, c - UP * r * squash
    for i in range(sides):
        a, b = ring[i], ring[(i + 1) % sides]
        for p, f in ((top, 1.25), (bot, 0.6)):
            q = [a, b, p]
            m.face(q, rgba(k(col, f * (0.85 + 0.15 * (i % 2))), wind), sum(q, Vector()) / 3 - c)


def fruit(m, c, r, col, wind=0.0, squash=0.9):
    """A round fruit with a dimple on top."""
    c = Vector(c)
    m.group()
    hi = [c + polar(i * TAU / 6, r * 0.82, r * squash * 0.62) for i in range(6)]
    lo = [c + polar(i * TAU / 6, r * 0.90, -r * squash * 0.45) for i in range(6)]
    top, bot = c + UP * r * squash * 0.55, c - UP * r * squash
    for i in range(6):
        j = (i + 1) % 6
        for q, f in (([top, hi[i], hi[j]], 1.2), ([hi[i], lo[i], lo[j], hi[j]], 1.0), ([lo[i], bot, lo[j]], 0.65)):
            m.face(q, rgba(k(col, f), wind), sum(q, Vector()) / len(q) - c, True)


def star(m, c, n, r, inner, col, centre, wind, tilt=(0, 0), cup=0.3, rc=0.3):
    """A flower head: n pointed petals and a raised middle."""
    c = Vector(c)
    rot = Matrix.Rotation(tilt[0], 3, "X") @ Matrix.Rotation(tilt[1], 3, "Y")
    ph = m.rng.uniform(0, TAU)

    def p(a, rr, z):
        return c + rot @ polar(a, rr, z)

    for i in range(n):
        a = ph + TAU * i / n
        h = math.pi / n * 1.15
        m.two([p(a - h, inner, 0.002), p(a, r, r * cup), p(a + h, inner, 0.002)],
              [rgba(k(col, 0.75), wind), rgba(col, wind), rgba(k(col, 0.75), wind)])
    if rc:
        ring = [p(ph + TAU * i / 5, r * rc, 0.004) for i in range(5)]
        for i in range(5):
            m.face([ring[i], ring[(i + 1) % 5], p(0, 0, r * rc * 0.9 + 0.004)], rgba(centre, wind), rot @ UP)


# ---------------------------------------------------------------- mushrooms
def cap_stem(m, lod, H, lean, stem_prof, cap_prof, cap_cols, under_z, under_cols, stem_col, sides=16, wave=0.0, gill=0.008):
    """One mushroom at the frame's origin. stem_prof: [(t, radius)], cap_prof: [(radius, z above stem top)]
    from just outside the apex to the rim; the first z is the apex height. Returns the top point."""
    n = sides if lod == 0 else 6

    def path(t):
        return Vector((lean * t * t, 0, H * t))

    sp = stem_prof if lod == 0 else [stem_prof[0], stem_prof[-1]]
    stem(m, [path(t) for t, _ in sp], [r for _, r in sp], 6 if lod == 0 else 4, stem_col, tip=False)
    top = path(1.0)
    apex_z, prof = cap_prof[0][1], cap_prof[1:]
    if lod:
        prof = [max(prof, key=lambda p: p[0]), prof[-1]] if len(prof) > 2 else prof
        prof = prof[:1] if len(prof) > 1 and prof[0] == prof[1] else prof

    def ring(r, z, w=0.0):
        return [top + polar(TAU * i / n, r * (1 + w * math.sin(3 * TAU * i / n + H * 40)),
                            z + w * r * 0.6 * math.sin(5 * TAU * i / n)) for i in range(n)]

    rings = [ring(r, z, wave * (j + 1) / len(prof)) for j, (r, z) in enumerate(prof)]
    inner = top + Vector((0, 0, under_z - 0.03))
    m.group()
    apex = top + Vector((0, 0, apex_z))
    for i in range(n):
        i2 = (i + 1) % n
        q = [apex, rings[0][i], rings[0][i2]]
        m.face(q, rgba(cap_cols[0]), sum(q, Vector()) / 3 - inner, True)
        for j in range(len(rings) - 1):
            q = [rings[j][i], rings[j + 1][i], rings[j + 1][i2], rings[j][i2]]
            c0, c1 = cap_cols[min(j, len(cap_cols) - 1)], cap_cols[min(j + 1, len(cap_cols) - 1)]
            m.face(q, [rgba(c0), rgba(c1), rgba(c1), rgba(c0)], sum(q, Vector()) / 4 - inner, True)
    # the underside: ridges and furrows are the gills
    m.group()
    rim = rings[-1]
    hub = top + Vector((0, 0, under_z))
    nr = stem_prof[-1][1] * 1.05
    neck = [hub + polar(TAU * i / n, nr) - UP * (gill * 1.8 if i % 2 else 0.0) for i in range(n)]
    for i in range(n):
        i2 = (i + 1) % n
        m.face([rim[i], neck[i], neck[i2], rim[i2]], rgba(under_cols[i % len(under_cols)]), -UP)
    return top


def group_spots(m, lod, spots):
    """spots: (x, y, scale, lean direction, lean)."""
    for x, y, s, d, lean in (spots if lod == 0 else spots[:3]):
        with m.at(x, y, 0.0, d, s):
            yield lean


def mushroom_foot(m, lod, rad=0.17):
    if lod == 0:
        blades(m, 9, rad, 0.07, (0.035, 0.085, 0.025), 0.4, 0.009)


FIVE = [(0.0, 0.0, 1.0, 0.3, 0.015), (0.15, 0.06, 0.74, 0.4, 0.04), (-0.12, 0.09, 0.55, 2.6, 0.035),
        (-0.07, -0.13, 0.68, 4.1, 0.04), (0.1, -0.12, 0.38, 5.5, 0.02)]
FOUR = FIVE[:4]


def bolete(m, lod):
    """Fat stem like a club, thick round bun of a cap, pale pores."""
    for lean in group_spots(m, lod, FOUR):
        cap_stem(m, lod, 0.11, lean * 0.6,
                 [(0, 0.036), (0.3, 0.052), (0.7, 0.036), (1, 0.028)],
                 [(0, 0.082), (0.052, 0.072), (0.090, 0.044), (0.102, 0.012), (0.086, -0.008)],
                 [(0.40, 0.17, 0.045), (0.33, 0.13, 0.035), (0.24, 0.09, 0.025), (0.55, 0.34, 0.13)],
                 0.002, [(0.62, 0.50, 0.12), (0.55, 0.43, 0.10)], (0.55, 0.45, 0.28), 14, 0.03, 0.002)
    mushroom_foot(m, lod)


def fly_agaric(m, lod):
    """Tall white stem with a bulb and a skirt, broad red cap with white warts."""
    red = [(0.62, 0.020, 0.008), (0.55, 0.014, 0.006), (0.34, 0.006, 0.004)]
    white = (0.80, 0.76, 0.66)
    for i, lean in enumerate(group_spots(m, lod, FOUR)):
        young = i == 2
        prof = ([(0, 0.078), (0.035, 0.068), (0.056, 0.040), (0.060, 0.006), (0.048, -0.008)] if young else
                [(0, 0.052), (0.048, 0.046), (0.092, 0.024), (0.120, -0.004), (0.116, -0.012)])
        H = 0.19
        top = cap_stem(m, lod, H, lean, [(0, 0.030), (0.14, 0.036), (0.28, 0.018), (1, 0.015)], prof, red,
                       -0.002, [white, k(white, 0.62)], white, 12 if i == 0 else 10, 0.0, 0.009)
        if lod:
            continue
        m.group()
        z = H * 0.66
        cx = lean * 0.66 * 0.66
        for j in range(8):
            a, b = TAU * j / 8, TAU * (j + 1) / 8
            up = [Vector((cx, 0, z)) + polar(a, 0.017, 0.012), Vector((cx, 0, z)) + polar(b, 0.017, 0.012)]
            dn = [Vector((cx, 0, z)) + polar(a, 0.038 + 0.008 * (j % 2), -0.022 - 0.008 * (j % 2)),
                  Vector((cx, 0, z)) + polar(b, 0.038 + 0.008 * ((j + 1) % 2), -0.022 - 0.008 * ((j + 1) % 2))]
            m.face([up[0], up[1], dn[1], dn[0]], rgba(k(white, 0.9)), polar((a + b) / 2, 1.0, 0.8))
        # warts sit on the cap: interpolate height over the profile
        pts = [(0, prof[0][1])] + prof[1:4]
        for j in range(6):
            r = prof[3][0] * math.sqrt((j + 0.6) / 7.0)
            a = j * 2.4
            zz = pts[-1][1]
            for (r0, z0), (r1, z1) in zip(pts, pts[1:]):
                if r0 <= r <= r1:
                    zz = z0 + (z1 - z0) * (r - r0) / max(1e-6, r1 - r0)
                    break
            c = top + polar(a, r, zz)
            s = 0.017 * (1.0 - 0.35 * r / prof[3][0]) * m.rng.uniform(0.8, 1.25)
            base = [c + polar(a + t * TAU / 3, s, -0.002) for t in range(3)]
            tipp = c + UP * s * 0.75 + polar(a, s * 0.2)
            for t in range(3):
                q = [base[t], base[(t + 1) % 3], tipp]
                m.face(q, rgba((0.93, 0.90, 0.78)), sum(q, Vector()) / 3 - c + UP * 0.02)
    mushroom_foot(m, lod)


def chanterelle(m, lod):
    """A trumpet: stem widening into a frilled funnel, ridges running down."""
    spots = [(0.0, 0.0, 1.0, 0.3, 0.02), (0.13, 0.07, 0.8, 0.5, 0.05), (-0.11, 0.08, 0.66, 2.5, 0.05),
             (-0.06, -0.12, 0.85, 4.2, 0.045), (0.11, -0.10, 0.5, 5.6, 0.03)]
    gold, deep, pale = (0.85, 0.40, 0.015), (0.60, 0.21, 0.006), (0.95, 0.58, 0.05)
    for lean in group_spots(m, lod, spots):
        n = 12 if lod == 0 else 6
        H = 0.14

        def c(t):
            return Vector((lean * t * t, 0, H * t))

        def ring(t, r, wave, drop=0.0):
            return [c(t) + polar(TAU * i / n, r * (1 + wave * math.sin(3 * TAU * i / n + 1.0) + wave * 0.6 * math.sin(5 * TAU * i / n)),
                                 wave * r * 0.9 * math.sin(3 * TAU * i / n) + drop) for i in range(n)]

        outer = [ring(0, 0.018, 0), ring(0.42, 0.022, 0), ring(0.75, 0.046, 0.08), ring(1.0, 0.096, 0.24)]
        inner = [outer[-1], ring(1.0, 0.058, 0.12, 0.004), ring(1.0, 0.022, 0.0, -0.030)]
        if lod:
            outer, inner = [outer[0], outer[2], outer[3]], [outer[3], inner[2]]
        m.group()
        for j in range(len(outer) - 1):
            for i in range(n):
                i2 = (i + 1) % n
                q = [outer[j][i], outer[j][i2], outer[j + 1][i2], outer[j + 1][i]]
                col = (gold if i % 2 else deep) if j else gold
                mid = c(j / (len(outer) - 1))
                m.face(q, rgba(col), sum(q, Vector()) / 4 - mid - UP * 0.05)
        m.group()
        for j in range(len(inner) - 1):
            for i in range(n):
                i2 = (i + 1) % n
                q = [inner[j][i], inner[j][i2], inner[j + 1][i2], inner[j + 1][i]]
                m.face(q, rgba(pale if j == 0 else gold), UP, True)
        bottom = c(1.0) - UP * 0.038
        for i in range(n):
            m.face([inner[-1][i], inner[-1][(i + 1) % n], bottom], rgba(deep), UP, True)
    mushroom_foot(m, lod)


def morel(m, lod):
    """A pointed honeycomb on a pale stem."""
    spots = [(0.0, 0.0, 1.0, 0.3, 0.012), (0.12, 0.05, 0.72, 0.4, 0.035), (-0.10, 0.07, 0.55, 2.6, 0.03),
             (-0.04, -0.11, 0.82, 4.2, 0.03)]
    ridge, pit = (0.36, 0.23, 0.10), (0.055, 0.030, 0.014)
    for lean in group_spots(m, lod, spots):
        n, rows = (8, 4) if lod == 0 else (6, 2)
        H = 0.085
        stem(m, [(0, 0, 0), (lean * 0.3, 0, H * 0.5), (lean, 0, H * 1.1)], [0.034, 0.025, 0.028], 6 if lod == 0 else 4,
             (0.68, 0.58, 0.38), tip=False)
        base = Vector((lean, 0, H))
        prof = [0.048, 0.066, 0.061, 0.043, 0.0] if rows == 4 else [0.052, 0.064, 0.0]
        rings = []
        for j, r in enumerate(prof):
            z = 0.175 * j / rows
            rings.append([base + polar(TAU * (i + 0.5 * (j % 2)) / n, r, z) for i in range(n)])
        m.group()
        axis = lambda p: Vector((base.x, base.y, p.z - 0.02))
        for j in range(rows):
            for i in range(n):
                i2 = (i + 1) % n
                q = [rings[j][i], rings[j][i2], rings[j + 1][i2], rings[j + 1][i]]
                if j == rows - 1:
                    q = q[:3]
                centre = sum(q, Vector()) / len(q)
                out = centre - axis(centre)
                if lod:
                    m.face(q, rgba(ridge if (i + j) % 2 else mix(ridge, pit, 0.6)), out)
                    continue
                dent = centre - out.normalized() * 0.020
                for e in range(len(q)):
                    m.face([q[e], q[(e + 1) % len(q)], dent], [rgba(ridge), rgba(ridge), rgba(pit)], out)
    mushroom_foot(m, lod)


def ink_cap(m, lod):
    """A tall shaggy bell on a thin stem, its hem turning black and dripping."""
    spots = [(0.0, 0.0, 1.0, 0.3, 0.012), (0.10, 0.05, 0.8, 0.4, 0.03), (-0.09, 0.06, 0.62, 2.6, 0.03),
             (-0.03, -0.10, 0.9, 4.2, 0.025), (0.09, -0.08, 0.45, 5.6, 0.02)]
    white, buff, black = (0.82, 0.80, 0.73), (0.34, 0.20, 0.09), (0.012, 0.008, 0.010)
    for si, lean in enumerate(group_spots(m, lod, spots)):
        n = 10 if lod == 0 else 5
        H = 0.13
        stem(m, [(0, 0, 0), (lean * 0.25, 0, H * 0.5), (lean, 0, H)], [0.019, 0.013, 0.012], 5 if lod == 0 else 4, white, tip=False)
        base = Vector((lean, 0, H - 0.035))
        flare = 1.25 if si in (1, 3) else 1.0
        prof = [(0.052 * flare, 0.0), (0.045, 0.045), (0.042, 0.095), (0.031, 0.140), (0.0, 0.170)]
        cols = [black, mix(white, black, 0.45), white, white, buff]
        if lod:
            prof, cols = [prof[0], prof[2], prof[4]], [black, white, buff]
        rings = [[base + polar(TAU * i / n, r, z + (0.016 if j == 0 and i % 2 else 0.0)) for i in range(n)]
                 for j, (r, z) in enumerate(prof)]
        m.group()
        for j in range(len(prof) - 1):
            for i in range(n):
                i2 = (i + 1) % n
                q = [rings[j][i], rings[j][i2], rings[j + 1][i2], rings[j + 1][i]]
                if j == len(prof) - 2:
                    q, cc = q[:3], [cols[j], cols[j], cols[j + 1]]
                else:
                    cc = [cols[j], cols[j], cols[j + 1], cols[j + 1]]
                centre = sum(q, Vector()) / len(q)
                m.face(q, [rgba(x) for x in cc], centre - Vector((base.x, base.y, centre.z - 0.01)), True)
        # dark inside of the bell, seen from below
        hub = base + UP * 0.05
        for i in range(n):
            m.face([rings[0][i], rings[0][(i + 1) % n], hub], rgba(black), -UP)
        if lod:
            continue
        for row, (z, r) in enumerate(((0.05, 0.046), (0.085, 0.044), (0.12, 0.038))):
            for i in range(5):
                a = TAU * (i + 0.5 * row) / 5
                p0, p1 = base + polar(a - 0.33, r, z + 0.022), base + polar(a + 0.33, r, z + 0.022)
                tipp = base + polar(a, r + 0.020, z - 0.008)
                m.two([p0, p1, tipp], [rgba(white), rgba(white), rgba(mix(white, buff, 0.7))])
        for i in (1, 5):
            a = TAU * i / n
            m.two([rings[0][i - 1], rings[0][i + 1], base + polar(a, 0.052 * flare, -0.028)], rgba(black))
    mushroom_foot(m, lod, 0.14)


def mushroom_brown(m, lod):
    """Slender bonnets: pointed brown bells on thin crooked stems, in a tight bunch."""
    spots = [(0.0, 0.0, 1.0, 0.3, 0.04), (0.07, 0.03, 0.8, 0.3, 0.09), (-0.06, 0.04, 0.9, 2.7, 0.08),
             (-0.02, -0.07, 0.65, 4.5, 0.08), (0.06, -0.05, 0.5, 5.6, 0.07)]
    for lean in group_spots(m, lod, spots):
        cap_stem(m, lod, 0.20, lean, [(0, 0.014), (0.5, 0.009), (1, 0.009)],
                 [(0, 0.078), (0.018, 0.064), (0.038, 0.038), (0.062, 0.002)],
                 [(0.10, 0.045, 0.018), (0.26, 0.13, 0.05), (0.48, 0.29, 0.13)],
                 0.012, [(0.55, 0.42, 0.24), (0.26, 0.17, 0.09)], (0.34, 0.22, 0.12), 14, 0.05, 0.004)
    mushroom_foot(m, lod, 0.13)


def mushroom_red(m, lod):
    """Dished red caps with the rim turned up, on short chalk stems."""
    white = (0.78, 0.74, 0.62)
    for lean in group_spots(m, lod, FOUR):
        cap_stem(m, lod, 0.11, lean, [(0, 0.028), (0.5, 0.023), (1, 0.025)],
                 [(0, 0.012), (0.040, 0.024), (0.078, 0.030), (0.104, 0.038), (0.100, 0.022)],
                 [(0.30, 0.008, 0.012), (0.48, 0.018, 0.025), (0.66, 0.050, 0.045), (0.52, 0.03, 0.03)],
                 -0.004, [white, k(white, 0.58)], white, 16, 0.09, 0.006)
    mushroom_foot(m, lod)


# ---------------------------------------------------------------- herbs and flowers
def clump(m, n, rad):
    """Spots for the stalks of a clump: (base, direction out, share of height)."""
    out = []
    for i in range(n):
        a = i * 2.39996 + m.rng.uniform(-0.3, 0.3)
        r = rad * math.sqrt((i + 0.4) / n)
        out.append((polar(a, r), a, 1.0 - 0.4 * r / rad + m.rng.uniform(-0.1, 0.1)))
    return out


def bent(b, a, h, lean, n=3):
    return [b + polar(a, lean * (i / n) ** 2) + UP * h * i / n for i in range(n + 1)]


def herb_mint(m, lod):
    """Upright stalks with crosswise pairs of broad toothed leaves and lilac spikes."""
    green = (0.045, 0.21, 0.065)
    for i, (b, a, hs) in enumerate(clump(m, 7 if lod == 0 else 4, 0.16)):
        h = 0.34 * hs
        path = bent(b, a, h, 0.07)
        if lod == 0:
            stem(m, path, [0.007, 0.006, 0.005, 0.004], 3, (0.09, 0.16, 0.06), (0.0, 0.6))
        pairs = 3 if lod == 0 else 2
        for p in range(pairs):
            t = 0.32 + 0.62 * p / max(1, pairs - 1)
            at = b + polar(a, 0.07 * t * t) + UP * h * t
            size = 0.125 * (1.0 - 0.35 * t)
            for side in (0, 1):
                leaf(m, at, a + p * 1.57 + side * math.pi, size, size * (0.75 if lod == 0 else 0.9), 0.025,
                     mix(green, (0.12, 0.36, 0.09), t), (t * 0.4, t * 0.8), 0.02, 2 if lod == 0 and i < 3 else 0)
        if i % 3 == 0:
            top = path[-1]
            for j in range(3 if lod == 0 else 1):
                octa(m, top + UP * (0.012 + 0.022 * j), 0.019 - 0.004 * j, (0.42, 0.24, 0.55), 0.8, 0.8)


def herb_yarrow(m, lod):
    """Lacy leaves at the foot, stiff stalks carrying flat cream plates of flowers."""
    green = (0.09, 0.19, 0.08)
    for b, a, hs in clump(m, 9 if lod == 0 else 4, 0.15):
        root = b * 0.5
        side = polar(a + math.pi / 2, 1.0)
        ln = 0.17 * m.rng.uniform(0.8, 1.2)

        def sp(t):
            return root + polar(a, ln * t) + UP * (0.16 * t - 0.09 * t * t)

        for j in range(4 if lod == 0 else 1):
            t = j / 4 if lod == 0 else 0.0
            w = 0.035 * (1 - t * 0.6)
            for s in (-1, 1):
                m.two([sp(t), sp(t + 0.13) + side * s * w + UP * 0.012, sp(t + (0.25 if lod == 0 else 1.0))],
                      [rgba(green, t * 0.5), rgba(k(green, 1.4), t * 0.6), rgba(green, t * 0.5 + 0.2)])
    for i, (b, a, hs) in enumerate(clump(m, 5 if lod == 0 else 4, 0.10)):
        h = 0.48 * hs
        path = bent(b, a, h, 0.09)
        stem(m, path if lod == 0 else [path[0], path[-1]], [0.007, 0.006, 0.005, 0.004] if lod == 0 else [0.008, 0.005],
             3, (0.16, 0.20, 0.09), (0.0, 0.7), tip=False)
        top = path[-1]
        if lod:
            star(m, top + UP * 0.02, 6, 0.065, 0.04, (0.78, 0.74, 0.55), (0.7, 0.5, 0.1), 0.8, cup=0.05, rc=0)
            continue
        for j in range(4):
            aa = a + TAU * j / 3
            c = top + (polar(aa, 0.040, 0.018) if j else UP * 0.033)
            stem(m, [path[-2].lerp(top, 0.7), c], [0.003, 0.002], 3, (0.18, 0.22, 0.10), (0.6, 0.8), tip=False)
            star(m, c, 5, 0.037, 0.022, (0.80, 0.77, 0.60), (0.65, 0.46, 0.08), 0.8, (0.2 * math.sin(aa), 0.2 * math.cos(aa)), 0.1, 0.35)


def flower_blue(m, lod):
    """Arching stalks hung with blue bells."""
    green = (0.05, 0.17, 0.06)
    for b, a, hs in clump(m, 8 if lod == 0 else 4, 0.12):
        leaf(m, b * 0.6, a, 0.16, 0.045, 0.09, green, (0.0, 0.3), 0.05)
    for i, (b, a, hs) in enumerate(clump(m, 5 if lod == 0 else 3, 0.08)):
        h = 0.40 * hs
        path = [b, b + polar(a, 0.02) + UP * h * 0.6, b + polar(a, 0.07) + UP * h * 0.95, b + polar(a, 0.14) + UP * h * 0.9]
        stem(m, path, [0.006, 0.005, 0.004, 0.003], 3, (0.10, 0.20, 0.07), (0.0, 0.7), tip=False)
        hang = [path[3], path[2], path[1].lerp(path[2], 0.5)]
        for j, at in enumerate(hang[:3 if lod == 0 else 2]):
            sc = 1.0 - 0.1 * j
            aa = a + (j - 1) * 1.3
            top = at + polar(aa, 0.022 if j else 0.0) - UP * 0.004
            if lod:
                rim = [top + polar(TAU * q / 3 + aa, 0.045, -0.066) for q in range(3)]
                for q in range(3):
                    m.face([top, rim[q], rim[(q + 1) % 3]], rgba((0.16, 0.22, 0.72), 0.85), polar(TAU * (q + 0.5) / 3 + aa, 1.0, 0.3))
                continue
            n = 5
            mid = [top + polar(TAU * q / n + aa, 0.022 * sc, -0.028 * sc) for q in range(n)]
            rim = [top + polar(TAU * (q + 0.5) / n + aa, 0.040 * sc, -0.066 * sc) for q in range(n)]
            low = [top + polar(TAU * q / n + aa, 0.024 * sc, -0.048 * sc) for q in range(n)]
            for q in range(n):
                q2 = (q + 1) % n
                out = polar(TAU * (q + 0.5) / n + aa, 1.0, 0.3)
                c0, c1 = rgba((0.07, 0.09, 0.42), 0.8), rgba((0.20, 0.28, 0.85), 0.85)
                m.face([top, mid[q], mid[q2]], c0, out)
                m.face([mid[q], rim[q], mid[q2]], [c0, c1, c0], out)
                m.face([mid[q], low[q], rim[q]], [c0, c0, c1], out)
                m.face([mid[q2], rim[q], low[q2]], [c0, c1, c0], out)


def flower_white(m, lod):
    """A clump of daisies turned every which way."""
    green = (0.055, 0.19, 0.055)
    for b, a, hs in clump(m, 10 if lod == 0 else 4, 0.14):
        leaf(m, b * 0.7, a, 0.13, 0.05, 0.06, green, (0.0, 0.3), 0.03)
    for b, a, hs in clump(m, 7 if lod == 0 else 5, 0.14):
        h = 0.27 * hs
        path = bent(b, a, h, 0.06, 2)
        if lod == 0:
            stem(m, path, [0.006, 0.005, 0.004], 3, (0.10, 0.22, 0.07), (0.0, 0.7), tip=False)
        tilt = (-math.sin(a) * 0.45 + 0.25, math.cos(a) * 0.45)
        star(m, path[-1], 11 if lod == 0 else 5, 0.052, 0.014 if lod == 0 else 0.022, (0.86, 0.86, 0.80),
             (0.90, 0.55, 0.02), 0.8, tilt, 0.12, 0.32 if lod == 0 else 0)


def flower_tall(m, lod):
    """Lupine spikes: tiers of violet blooms narrowing to a point over fingered leaves."""
    green = (0.05, 0.18, 0.08)
    for b, a, hs in clump(m, 6 if lod == 0 else 3, 0.13):
        hub = b + polar(a, 0.07, 0.13 * hs)
        if lod == 0:
            stem(m, [b * 0.5, hub], [0.004, 0.003], 3, (0.09, 0.19, 0.08), (0.0, 0.3), tip=False)
        for j in range(6 if lod == 0 else 4):
            leaf(m, hub, TAU * j / (6 if lod == 0 else 4), 0.095, 0.028, 0.02, green, (0.2, 0.4), 0.02)
    for i, (b, a, hs) in enumerate(clump(m, 4 if lod == 0 else 3, 0.08)):
        h = 0.70 * hs
        path = bent(b, a, h, 0.07)
        stem(m, path if lod == 0 else [path[0], path[-1]], [0.009, 0.007, 0.006, 0.003] if lod == 0 else [0.01, 0.004],
             3, (0.11, 0.21, 0.08), (0.0, 0.9), tip=False)
        col = (0.23, 0.07, 0.55) if i != 2 else (0.48, 0.16, 0.50)
        tiers = 7 if lod == 0 else 2
        for t in range(tiers):
            f = t / tiers
            at = b + polar(a, 0.07 * (0.5 + 0.5 * f) ** 2) + UP * h * (0.52 + 0.48 * f)
            r = 0.058 * (1 - f * 0.78) * (1 if lod == 0 else 1.1)
            tall = h * 0.48 / tiers
            c = mix(col, (0.62, 0.45, 0.80), f)
            for q in range(4):
                aa = TAU * q / 4 + t * 0.8
                p = at + polar(aa, r, tall * 0.15)
                m.two([at + UP * tall * 0.9, p + polar(aa + 1.57, r * 0.55), p - UP * tall * 0.55],
                      [rgba(k(c, 0.6), f), rgba(c, f), rgba(k(c, 1.2), f)])
                if lod == 0:
                    m.two([at + UP * tall * 0.9, p - UP * tall * 0.55, p - polar(aa + 1.57, r * 0.55)],
                          [rgba(k(c, 0.6), f), rgba(k(c, 1.2), f), rgba(c, f)])


def flower_small(m, lod):
    """A low cushion of round leaves sprinkled with yellow cups."""
    green = (0.06, 0.21, 0.04)
    for i, (b, a, hs) in enumerate(clump(m, 18 if lod == 0 else 8, 0.17)):
        leaf(m, b * 0.7 + UP * 0.02, a, 0.085, 0.075, 0.05 * hs, green, (0.0, 0.35), 0.02)
    for b, a, hs in clump(m, 9 if lod == 0 else 5, 0.16):
        top = b + polar(a, 0.03, 0.16 * hs)
        if lod == 0:
            stem(m, [b, top], [0.004, 0.003], 3, (0.11, 0.23, 0.06), (0.0, 0.6), tip=False)
        star(m, top, 5, 0.040 if lod == 0 else 0.048, 0.022, (0.95, 0.66, 0.02), (0.55, 0.25, 0.01), 0.6,
             (-math.sin(a) * 0.3 + 0.2, math.cos(a) * 0.3), 0.35, 0.3 if lod == 0 else 0)


def bush_blueberry(m, lod):
    """A low twiggy shrub, small leaves in tufts and clusters of dusty blue berries."""
    wood = (0.10, 0.055, 0.035)
    green = (0.04, 0.15, 0.07)
    ends = []
    for i in range(9 if lod == 0 else 5):
        a = i * 2.39996
        r = 0.34 * math.sqrt((i + 0.5) / 9)
        h = 0.62 - r * 0.7 + m.rng.uniform(-0.06, 0.06)
        mid = polar(a + 0.4, r * 0.4, h * 0.55)
        end = polar(a, r * 1.25, h)
        pts = [polar(a, 0.03), mid, end] if lod == 0 else [polar(a, 0.03), end]
        stem(m, pts, [0.016, 0.010, 0.005][:len(pts)], 3, wood, (0.0, 0.4), tip=False)
        ends.append((end, a, mid))
    for end, a, mid in ends:
        for j in range(11 if lod == 0 else 4):
            at = end.lerp(mid, (j % 3) * 0.28)
            aa = a + j * 2.2
            leaf(m, at, aa, 0.115 if lod == 0 else 0.17, 0.065 if lod == 0 else 0.10, m.rng.uniform(0.0, 0.07),
                 mix(green, (0.13, 0.30, 0.09), m.rng.random()), (0.3, 0.6), 0.02)
    for i, (end, a, mid) in enumerate(ends[:7] if lod == 0 else ends[:3]):
        for j in range(4 if lod == 0 else 1):
            c = end + polar(a + (j - 1.5) * 0.5, 0.065, -0.035 - 0.022 * (j % 2))
            octa(m, c, 0.028 if lod == 0 else 0.04, (0.055, 0.09, 0.36), 0.45, sides=3 if lod == 0 else 4)


def moss_patch(m, lod):
    """Cushions of moss with a ragged hem and thin spore stalks."""
    deep, mid, light = (0.035, 0.085, 0.015), (0.11, 0.23, 0.025), (0.28, 0.40, 0.05)
    humps = [(0, 0, 0.27, 0.13), (0.27, 0.10, 0.17, 0.09), (-0.22, 0.14, 0.15, 0.075), (-0.08, -0.22, 0.19, 0.08),
             (0.20, -0.17, 0.11, 0.055)]
    for h, (x, y, r, hh) in enumerate(humps if lod == 0 else humps[:4]):
        n = 11 if lod == 0 else 7
        m.group()
        rad = [r * m.rng.uniform(0.8, 1.25) for _ in range(n)]
        foot = [Vector((x, y, 0.004)) + polar(TAU * i / n, rad[i] * (1.22 if i % 2 else 0.95)) for i in range(n)]
        low = [Vector((x, y, hh * 0.55)) + polar(TAU * (i + 0.5) / n, rad[i] * 0.88) for i in range(n)]
        high = [Vector((x, y, hh * m.rng.uniform(0.85, 1.1))) + polar(TAU * i / n, rad[i] * 0.5) for i in range(n)]
        top = Vector((x, y, hh * 1.02))
        inside = Vector((x, y, -0.05))
        for i in range(n):
            i2 = (i + 1) % n
            for q, cc in (([foot[i], foot[i2], low[i]], (deep, deep, mid)), ([foot[i2], low[i2], low[i]], (deep, mid, mid)),
                          ([low[i], low[i2], high[i2]], (mid, mid, light)), ([low[i], high[i2], high[i]], (mid, light, mid)),
                          ([high[i], high[i2], top], (mid, light, light))):
                if lod and cc == (mid, mid, light):
                    pass
                m.face(q, [rgba(c) for c in cc], sum(q, Vector()) / 3 - inside)
        if lod == 0:
            for i in range(12 if h < 2 else 6):
                a = i * 2.39996
                f = math.sqrt((i + 0.5) / 12.0)
                b = Vector((x, y, hh * (1.0 - 0.55 * f * f) - 0.008)) + polar(a, rad[0] * 0.95 * f)
                sd = polar(a + math.pi / 2, 0.016)
                m.two([b - sd, b + sd, b + polar(a, 0.02, m.rng.uniform(0.03, 0.055))], [rgba(mid), rgba(mid), rgba(light, 0.2)])
        if lod == 0 and h < 3:
            for i in range(5):
                a = m.rng.uniform(0, TAU)
                b = Vector((x, y, hh * 0.8)) + polar(a, r * m.rng.uniform(0.1, 0.6))
                t = b + polar(a, 0.015, m.rng.uniform(0.05, 0.085))
                m.two([b - Vector((0.003, 0, 0)), b + Vector((0.003, 0, 0)), t], rgba((0.35, 0.18, 0.04), 0.2))
                octa(m, t, 0.009, (0.50, 0.22, 0.03), 0.2, 1.4)


def clay_bank(m, lod):
    """A dug bank of red-ochre clay: turf hanging over the top, level beds, deep gullies, lumps at the foot."""
    nx = 14 if lod == 0 else 6
    red, ochre, dark, pale = (0.23, 0.055, 0.020), (0.40, 0.165, 0.035), (0.10, 0.028, 0.014), (0.46, 0.27, 0.11)
    turf, grass = (0.030, 0.060, 0.016), (0.09, 0.17, 0.03)
    # (height, y, colour of the strip above this row)
    lv = [(0.0, -0.34, dark), (0.13, -0.24, red), (0.16, -0.12, dark), (0.34, -0.10, ochre), (0.38, -0.02, pale),
          (0.55, 0.04, red), (0.66, -0.13, turf), (0.73, 0.02, turf), (0.52, 0.36, turf), (0.0, 0.66, turf)]
    if lod:
        lv = [lv[0], lv[1], lv[3], lv[5], lv[6], lv[7], lv[9]]
    gully = [m.rng.uniform(0.14, 0.24) if i % 4 == 2 else m.rng.uniform(-0.04, 0.04) for i in range(nx + 1)]
    crest = [m.rng.uniform(0.82, 1.15) for _ in range(nx + 1)]
    rows = []
    for j, (z, y, _) in enumerate(lv):
        row = []
        for i in range(nx + 1):
            u = i / nx * 2 - 1
            env = max(0.0, 1 - abs(u) ** 2.4)
            inner = z > 0 and z < 0.6
            back = gully[i] if inner and y < 0.2 else 0.0
            zz = z * env * (crest[i] if z > 0.3 else 1.0)
            if lv[j][2] is turf and y < 0 and i % 2:
                zz -= 0.10 * env  # ragged turf edge
            row.append(Vector((u * 1.0 + m.rng.uniform(-0.025, 0.025), y * (0.55 + 0.45 * env) + back, max(0.0, zz))))
        rows.append(row)
    for j in range(len(lv) - 1):
        for i in range(nx):
            a, b, c, d = rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]
            f = 0.55 if gully[i] > 0.1 or gully[i + 1] > 0.1 else 1.0 + 0.10 * ((i // 2) % 3 - 1)
            for q in ((a, b, c), (a, c, d)):
                m.face(q, rgba(k(lv[j][2], f if lv[j][2] is not turf else 1.0 + 0.5 * (i % 2))), Vector((0, -0.5, 0.8)) if j != 5 else Vector((0, -0.5, -0.8)))
    if lod == 0:
        for i in range(8):
            r = m.rng.uniform(0.09, 0.22)
            block(m, 1, m.rng.uniform(-0.7, 0.7), m.rng.uniform(-0.55, -0.40), -0.02, r, r * 0.8, r * 0.55, m.rng.uniform(0, TAU), 900 + i,
                  0.0, False, 0.01, 1.0, (red, ochre)[i % 2])
        for i in range(16):
            b = rows[6 if i % 2 else 7][m.rng.randrange(1, nx)]
            a = m.rng.uniform(0, TAU)
            m.two([b + Vector((-0.016, 0, 0)), b + Vector((0.016, 0, 0)), b + polar(a, 0.09, 0.11)],
                  [rgba(turf), rgba(turf), rgba(k(grass, 1.3), 0.6)])


def feather_lying(m, lod):
    """A long barred flight feather, its tip lifted off the ground, and a small one beside it."""
    def one(length, width, n, lift, dark, light):
        def spine(t):
            return Vector((-length / 2 + length * t, 0.05 * length * math.sin(math.pi * t), 0.012 + lift * t * t))

        def wid(t):
            return width * math.sin(math.pi * min(1.0, 0.12 + 0.88 * t)) ** 0.7

        stem(m, [spine(t) for t in (0, 0.25, 0.55, 0.92)], [0.006, 0.005, 0.0035, 0.0015], 3, (0.75, 0.68, 0.50), (0.0, 0.3))
        for i in range(n):
            t0, t1 = 0.18 + 0.82 * i / n, 0.18 + 0.82 * (i + 1) / n
            col = dark if (i * 7 // n) % 2 == 0 else light
            for side, f in ((-1, 1.0), (1, 0.7)):
                w0, w1 = wid(t0) * f, wid(t1) * f
                notch = 0.55 if (i == n // 2 and side < 0) else 1.0
                p0 = spine(t0)
                p1 = spine(t1)
                e0 = spine(min(1.0, t0 + 0.07)) + Vector((0, side * w0 * notch, 0.012))
                e1 = spine(min(1.0, t1 + 0.07)) + Vector((0, side * w1, 0.012))
                m.two([p0, e0, e1, p1], rgba(col, 0.25 * t0))

    one(0.50, 0.070, 14 if lod == 0 else 5, 0.10, (0.045, 0.060, 0.14), (0.62, 0.60, 0.55))
    if lod == 0:
        with m.at(0.02, -0.13, 0.0, 0.7):
            one(0.24, 0.042, 6, 0.03, (0.16, 0.10, 0.07), (0.45, 0.36, 0.25))


# ---------------------------------------------------------------- crops
def soil(m, lod, r, h):
    """A little heap of dark earth."""
    n = 9 if lod == 0 else 5
    ring = [polar(TAU * i / n, r * m.rng.uniform(0.85, 1.15), 0.002) for i in range(n)]
    mid = [polar(TAU * (i + 0.5) / n, r * 0.55, h * m.rng.uniform(0.7, 1.1)) for i in range(n)]
    top = Vector((0, 0, h))
    for i in range(n):
        i2 = (i + 1) % n
        for q in ([ring[i], ring[i2], mid[i]], [ring[i2], mid[i2], mid[i]], [mid[i], mid[i2], top]):
            m.face(q, rgba(k((0.085, 0.045, 0.025), 0.8 + 0.25 * (i % 2))), UP)


def frond(m, lod, b, a, ln, rise, green, parts):
    """A feathery carrot leaf."""
    side = polar(a + math.pi / 2, 1.0)

    def sp(t):
        return b + polar(a, ln * 0.55 * t * t) + UP * rise * (t - 0.18 * t * t)

    if lod == 0:
        stem(m, [sp(0), sp(0.5), sp(1.0)], [0.005, 0.004, 0.002], 3, (0.10, 0.22, 0.05), (0.0, 0.8), tip=False)
    for j in range(parts):
        t = 0.35 + 0.65 * j / parts
        w = ln * 0.17 * (1.1 - t * 0.6)
        for s in (-1, 1):
            m.two([sp(t), sp(t + 0.10) + side * s * w, sp(min(1.1, t + 0.22)) + side * s * w * 0.4],
                  [rgba(green, t * 0.7), rgba(k(green, 1.5), t), rgba(green, t)])
    m.two([sp(0.95) - side * 0.012, sp(0.95) + side * 0.012, sp(1.14)], rgba(k(green, 1.4), 0.9))


def carrot(m, lod, stage):
    green = (0.055, 0.22, 0.035)
    soil(m, lod, (0.10, 0.14, 0.17)[stage], (0.025, 0.035, 0.045)[stage])
    n = (4, 7, 11)[stage] if lod == 0 else (3, 4, 5)[stage]
    for i in range(n):
        a = i * 2.39996
        frond(m, lod, polar(a, 0.035, 0.02), a, (0.11, 0.22, 0.34)[stage] * m.rng.uniform(0.85, 1.15),
              (0.08, 0.19, 0.32)[stage] * m.rng.uniform(0.85, 1.15), green, (2, 3, 4)[stage] if lod == 0 else 1)
    if stage == 2:
        for i, (x, y) in enumerate(((0.085, -0.075), (-0.095, -0.04), (0.01, -0.115))):
            n2 = 7 if lod == 0 else 4
            top = Vector((x, y, 0.095))
            ring = [Vector((x, y, 0.072)) + polar(TAU * j / n2, 0.034) for j in range(n2)]
            foot = [Vector((x, y, 0.005)) + polar(TAU * j / n2, 0.026) for j in range(n2)]
            m.group()
            for j in range(n2):
                j2 = (j + 1) % n2
                out = polar(TAU * (j + 0.5) / n2, 1.0, 0.2)
                m.face([foot[j], foot[j2], ring[j2], ring[j]], rgba((0.80, 0.24, 0.01)), out)
                m.face([ring[j], ring[j2], top], rgba((0.95, 0.38, 0.02)), out + UP)


def potato(m, lod, stage):
    green = (0.035, 0.155, 0.05)
    soil(m, lod, (0.11, 0.16, 0.22)[stage], (0.04, 0.06, 0.085)[stage])
    stalks = clump(m, (3, 5, 7)[stage] if lod == 0 else (2, 3, 4)[stage], (0.03, 0.07, 0.11)[stage])
    for i, (b, a, hs) in enumerate(stalks):
        h = (0.09, 0.24, 0.36)[stage] * hs
        path = bent(b + UP * 0.03, a, h, (0.02, 0.06, 0.10)[stage], 2)
        if lod == 0:
            stem(m, path, [0.009, 0.007, 0.004], 3, (0.08, 0.17, 0.05), (0.0, 0.6), tip=False)
        for p in range((2, 3, 3)[stage] if lod == 0 else 2):
            t = 0.45 + 0.55 * p / 2
            at = path[0].lerp(path[1], t * 2) if t < 0.5 else path[1].lerp(path[2], t * 2 - 1)
            size = (0.065, 0.095, 0.11)[stage]
            for off in (-1.1, 1.1) if p < 2 else (-0.5, 0.5):
                leaf(m, at, a + off, size, size * 0.78, 0.02, mix(green, (0.10, 0.28, 0.07), p / 3), (0.2, 0.6), 0.025)
        if stage == 2 and i % 2 == 0:
            tip = path[-1] + UP * 0.05
            stem(m, [path[-1], tip], [0.004, 0.003], 3, (0.10, 0.20, 0.07), (0.5, 0.7), tip=False)
            star(m, tip, 5, 0.035, 0.022, (0.80, 0.74, 0.88), (0.95, 0.65, 0.05), 0.7, (0.4, 0), 0.15, 0.35 if lod == 0 else 0)
    if stage == 2:
        for x, y, r in ((0.13, -0.12, 0.050), (-0.10, -0.16, 0.042), (0.03, -0.19, 0.034), (-0.18, -0.04, 0.040)):
            if lod == 0:
                fruit(m, (x, y, r * 0.62), r, (0.55, 0.34, 0.12), 0.0, 0.72)
            else:
                octa(m, (x, y, r * 0.62), r, (0.55, 0.34, 0.12), 0.0, 0.72)


def tomato(m, lod, stage):
    green = (0.045, 0.17, 0.035)
    soil(m, lod, (0.09, 0.12, 0.15)[stage], 0.03)
    H = (0.14, 0.52, 0.86)[stage]
    if stage:
        x = 0.035
        stem(m, [(x, 0.01, 0.0), (x + 0.012, 0.01, H * 1.06)], [0.013, 0.010], 4, (0.30, 0.17, 0.07), smooth=False)
    path = [Vector((0, 0, 0.02)), Vector((-0.015, 0, H * 0.34)), Vector((0.012, -0.012, H * 0.67)), Vector((-0.005, 0, H))]
    stem(m, path, [0.012, 0.010, 0.008, 0.004], 4 if lod == 0 else 3, (0.09, 0.19, 0.05), (0.0, 0.5))

    def along(t):
        i = min(2, int(t * 3))
        return path[i].lerp(path[i + 1], t * 3 - i)

    n = (4, 8, 11)[stage] if lod == 0 else (3, 4, 5)[stage]
    for i in range(n):
        t = 0.25 + 0.75 * i / max(1, n - 1)
        a = i * 2.39996
        base = along(t)
        ln = (0.075, 0.19, 0.23)[stage] * (1.15 - t * 0.5)
        end = base + polar(a, ln, 0.02 - ln * 0.15)
        if lod == 0 and stage:
            stem(m, [base, base.lerp(end, 0.6)], [0.004, 0.002], 3, (0.09, 0.19, 0.05), (0.3, 0.5), tip=False)
        leaf(m, base.lerp(end, 0.45), a, ln * 0.62, ln * 0.45, 0.0, green, (0.4, 0.7), 0.03, 2 if lod == 0 else 0)
        if stage:
            for s in (-1, 1):
                leaf(m, base.lerp(end, 0.35), a + s * 1.2, ln * 0.42, ln * 0.3, 0.0, k(green, 1.3), (0.3, 0.6), 0.02)
    if stage:
        ripe = stage == 2
        for i, (t, a) in enumerate(((0.33, -1.6), (0.55, -0.6), (0.75, -2.4)) if ripe else ((0.45, -1.3), (0.68, -2.3))):
            hub = along(t) + polar(a, 0.085, -0.01)
            stem(m, [along(t), hub], [0.004, 0.003], 3, (0.10, 0.20, 0.06), (0.3, 0.5), tip=False)
            for j in range(3 if lod == 0 else 1):
                c = hub + polar(a + j * 2.1, 0.028 if j else 0.0, -0.022 - 0.022 * j)
                col = (0.70, 0.035, 0.008) if ripe and not (i == 2 and j > 1) else (0.30, 0.42, 0.05) if not ripe else (0.85, 0.28, 0.01)
                r = (0.040 if ripe else 0.028) * (1.0 if lod == 0 else 1.5)
                if lod == 0:
                    fruit(m, c, r, col, 0.4)
                else:
                    octa(m, c, r, col, 0.4, 0.88)
    if stage == 1 and lod == 0:
        star(m, along(0.92) + polar(-1.5, 0.06), 5, 0.022, 0.008, (0.95, 0.70, 0.03), (0.6, 0.3, 0.0), 0.7, (1.0, 0), 0.2, 0)


def herb_crop(m, lod, stage):
    """A greenhouse herb: a tidy ball of glossy spoon leaves, flowering when ripe."""
    green = (0.10, 0.27, 0.035)
    soil(m, lod, (0.09, 0.11, 0.13)[stage], 0.025)
    stalks = clump(m, (2, 6, 9)[stage] if lod == 0 else (2, 3, 4)[stage], (0.025, 0.07, 0.11)[stage])
    for i, (b, a, hs) in enumerate(stalks):
        h = (0.07, 0.17, 0.26)[stage] * hs
        path = bent(b + UP * 0.02, a, h, (0.01, 0.05, 0.08)[stage], 2)
        if lod == 0:
            stem(m, path, [0.006, 0.005, 0.003], 3, (0.12, 0.20, 0.05), (0.0, 0.6), tip=False)
        for p in range((1, 2, 3)[stage] if lod == 0 else 1):
            t = 1.0 - 0.33 * p
            at = path[2].lerp(path[1], (1 - t) * 2)
            size = (0.06, 0.08, 0.085)[stage]
            for off in (0, math.pi):
                leaf(m, at, a + p * 1.57 + off, size, size * 0.82, 0.035 - 0.012 * p,
                     mix(green, (0.23, 0.44, 0.06), t - 0.3), (0.3, 0.7), 0.008)
        if stage == 2 and i % 2 == 0:
            tip = path[-1]
            for j in range(4 if lod == 0 else 1):
                octa(m, tip + UP * (0.045 + 0.028 * j), 0.018 - 0.003 * j, (0.75, 0.68, 0.85), 0.8, 0.8)
            if lod == 0:
                stem(m, [tip, tip + UP * 0.12], [0.003, 0.002], 3, (0.12, 0.20, 0.05), (0.6, 0.8), tip=False)


# ---------------------------------------------------------------- rocks
FOOT, STONE, TOPS = (0.028, 0.038, 0.062), (0.165, 0.195, 0.255), (0.34, 0.355, 0.39)
MOSS_D, MOSS_M, MOSS_L = (0.038, 0.080, 0.014), (0.090, 0.170, 0.022), (0.175, 0.260, 0.040)


def block(m, lod, x, y, z, w, d, h, yaw, seed, moss=0.0, under=True, tall=1.0, tone=1.0, stone=None, jag=0.0, peak=1.0):
    """One cracked, layered block with chipped edges. The same seed gives the same shape at every LOD.
    `moss` is the share of the rim the moss covers; `tall` the height at which the stone is no longer dark."""
    r = random.Random(seed)
    N = 12
    ang = [TAU * (i + r.uniform(-0.3, 0.3)) / N for i in range(N)]
    rad = [r.uniform(0.86, 1.13) for _ in range(N)]
    for i in r.sample(range(N), 3):
        rad[i] *= r.uniform(0.74, 0.86)
    chip = {i: r.uniform(0.62, 0.82) for i in r.sample(range(N), 3)}
    crack = r.uniform(0.34, 0.56)
    levels = [(0.0, 0.96), (crack - 0.07, 1.02), (crack, 0.985), (crack + 0.035, 1.0), (0.87, 1.01), (1.0, 0.90)]
    first = r.randrange(N)
    split = {(first + q) % N for q in range(5)}  # the side the crack runs along
    jr = [[r.uniform(0.93, 1.07) for _ in range(N)] for _ in levels]
    jz = [[r.uniform(-0.045, 0.045) for _ in range(N)] for _ in levels]
    topz = [r.uniform(0.90 - jag, 1.08 + jag) for _ in range(N)]
    slope = (r.uniform(-0.17, 0.17) * peak, r.uniform(-0.12, 0.12) * peak)
    shrink = [r.uniform(0.66, 1.04) if peak > 0.5 else 1.0 for _ in range(N)]
    lean = r.uniform(-0.09, 0.09) * peak
    shades = [r.choice((0.82, 0.93, 1.0, 1.1)) for _ in range(N)]
    idx = list(range(N)) if lod == 0 else [0, 2, 4, 6, 8, 10] if lod == 1 else [0, 3, 6, 9]
    use = list(range(len(levels))) if lod == 0 else [0, 2, 4, 5] if lod == 1 else [0, 4, 5]
    p = 3.0

    def pt(li, i, grow=1.0):
        frac, sc = levels[li]
        a = ang[i]
        c, s = math.cos(a), math.sin(a)
        sup = (abs(c) ** p + abs(s) ** p) ** (-1 / p)
        rr = sup * rad[i] * sc * jr[li][i] * grow * (0.84 if li == 2 and i in split else 1.0) * (shrink[i] if li == 5 else 1.0)
        xx, yy = c * rr * w / 2, s * rr * d / 2
        zz = h * frac
        if li >= 4:
            zz *= topz[i]
            zz += (xx * slope[0] + yy * slope[1])
            if li == 4:
                zz = min(zz, h * frac * chip.get(i, 1.1))
        elif li:
            zz += h * jz[li][i]
        return Vector((xx, yy, zz))

    def col(q, base, f):
        zw = sum((m.mat @ v).z for v in q) / len(q)
        t = max(0.0, min(1.0, zw / tall))
        bed = (1.0, 0.86, 1.08, 0.94)[int(max(0.0, zw) / max(0.07, tall * 0.17)) % 4]
        return rgba(k(mix(FOOT, stone or base, 0.25 + 0.75 * t ** 0.6), f * tone * bed))

    with m.at(x, y, z, yaw, 1.0, lean):
        m.group()
        n = len(idx)
        for a in range(len(use) - 1):
            l0, l1 = use[a], use[a + 1]
            for s in range(n):
                i, j = idx[s], idx[(s + 1) % n]
                q = [pt(l0, i), pt(l0, j), pt(l1, j), pt(l1, i)]
                c = sum(q, Vector()) / 4
                out = Vector((c.x / (w * w), c.y / (d * d), 0))
                crev = lod == 0 and 2 in (l0, l1) and i in split and j in split
                base, f = (TOPS, 1.0) if l1 == 5 else (STONE, shades[i] * (0.45 if crev else 1.0))
                if l1 == 5:
                    out = out.normalized() + UP
                for tri in ((q[0], q[1], q[2]), (q[0], q[2], q[3])):
                    m.face(tri, col(tri, base, f), out)
        last = use[-1]
        ring = [pt(last, i) for i in idx]
        mid = sum(ring, Vector()) / n
        mid.z += h * r.uniform(-0.04, 0.05 + 0.17 * peak)
        covered = set()
        if moss > 0:
            start = r.randrange(N)
            covered = {(start + q) % N for q in range(int(N * moss * 0.72 + 0.5))}
        for s in range(n):
            tri = (ring[s], ring[(s + 1) % n], mid)
            green = idx[s] in covered
            m.face(tri, rgba(k(MOSS_M if s % 2 else MOSS_L, 1.0)) if green and moss > 0.6 else col(tri, TOPS, shades[idx[s]]), UP)
        if under:
            base_ring = [pt(0, i) for i in idx]
            for s in range(1, n - 1):
                tri = (base_ring[0], base_ring[s], base_ring[s + 1])
                m.face(tri, col(tri, STONE, 0.5), -UP)
        if not covered:
            return
        # moss: lies over the edge and hangs from it in narrow ragged strands
        m.group()
        below = use[-2]
        reach = min(h, 1.0)
        for s in range(n):
            i, j = idx[s], idx[(s + 1) % n]
            if i not in covered:
                continue
            thick = min(0.08, h * 0.09) + 0.014
            e0, e1 = pt(last, i, 1.07) + UP * thick, pt(last, j, 1.07) + UP * thick
            f0, f1 = pt(below, i, 1.08), pt(below, j, 1.08)
            c0, c1 = pt(last, i).lerp(mid, 0.30) + UP * thick, pt(last, j).lerp(mid, 0.30) + UP * thick
            out = (f0 + f1) / 2 - Vector((0, 0, (f0.z + f1.z) / 2))
            for tri, col in (((c0, e0, e1), MOSS_M), ((c0, e1, c1), MOSS_L), ((c0, c1, mid + UP * thick), MOSS_L if s % 2 else MOSS_M)):
                m.face(tri, rgba(col), UP)
            m.face([e0, f0, f1], rgba(MOSS_M), out + UP * out.length)
            m.face([e0, f1, e1], rgba(MOSS_L if s % 3 == 0 else MOSS_M), out + UP * out.length)
            strands = 3 if lod == 0 else 1
            for q in range(strands):
                a0, a1 = f0.lerp(f1, q / strands), f0.lerp(f1, (q + 1) / strands)
                drop = reach * r.choice((0.04, 0.09, 0.15, 0.24, 0.45))
                tip = a0.lerp(a1, r.uniform(0.2, 0.8)) - UP * drop
                tip.x *= 1.02
                tip.y *= 1.02
                m.face([a0, a1, tip], [rgba(MOSS_M), rgba(MOSS_M), rgba(MOSS_D)], out)


def rock_flat(m, lod):
    block(m, lod, 0.0, 0.0, -0.01, 0.64, 0.46, 0.17, 0.2, 11, 0.0, False, 0.20, peak=0.4)
    block(m, lod, 0.30, -0.14, -0.01, 0.22, 0.18, 0.09, 1.1, 12, 0.0, False, 0.20, peak=0.4)


def rock_mossy_a(m, lod):
    block(m, lod, -0.02, 0.02, -0.02, 0.50, 0.46, 0.22, 0.1, 21, 0.0, False, 0.36)
    block(m, lod, 0.01, 0.04, 0.19, 0.38, 0.36, 0.18, 0.6, 22, 0.6, True, 0.36)
    block(m, lod, 0.27, -0.12, -0.02, 0.22, 0.2, 0.14, 2.0, 23, 0.0, False, 0.36)


def rock_mossy_b(m, lod):
    block(m, lod, 0.0, 0.0, -0.02, 0.36, 0.30, 0.34, 0.3, 31, 0.0, False, 0.5)
    block(m, lod, -0.02, 0.02, 0.29, 0.30, 0.26, 0.24, -0.4, 32, 0.66, True, 0.5)
    block(m, lod, 0.22, -0.08, -0.02, 0.20, 0.18, 0.20, 1.0, 33, 0.5, False, 0.5)


def rock_mossy_c(m, lod):
    block(m, lod, -0.17, 0.0, -0.02, 0.42, 0.33, 0.24, 0.05, 41, 0.66, False, 0.28)
    block(m, lod, 0.21, 0.02, -0.02, 0.36, 0.30, 0.17, -0.25, 42, 0.45, False, 0.28)


def rock_slab(m, lod):
    block(m, lod, 0.0, 0.0, -0.02, 0.98, 0.68, 0.14, 0.0, 51, 0.0, False, 0.30, peak=0.4)
    block(m, lod, -0.05, 0.03, 0.11, 0.84, 0.58, 0.11, 0.14, 52, 0.0, True, 0.30, peak=0.4)
    block(m, lod, 0.06, 0.02, 0.21, 0.66, 0.50, 0.12, -0.08, 53, 0.55, True, 0.30, peak=0.4)


def rock_pile(m, lod):
    spots = [(-0.34, 0.05, -0.02, 0.62, 0.56, 0.40, 0.2), (0.30, 0.10, -0.02, 0.66, 0.54, 0.34, -0.5),
             (0.02, -0.36, -0.02, 0.50, 0.42, 0.28, 0.9), (0.0, 0.44, -0.02, 0.44, 0.40, 0.26, 1.7),
             (-0.06, 0.08, 0.30, 0.55, 0.46, 0.32, 0.6), (0.52, -0.24, -0.02, 0.28, 0.24, 0.18, 2.2),
             (0.04, 0.04, 0.58, 0.32, 0.28, 0.24, -0.9), (-0.56, -0.30, -0.02, 0.24, 0.22, 0.16, 0.3)]
    for i, (x, y, z, w, d, h, yaw) in enumerate(spots):
        block(m, lod, x, y, z, w, d, h, yaw, 60 + i, 0.5 if i in (4, 1) else 0.0, z > 0, 0.6, 0.9 + 0.05 * (i % 3))


def stack(m, lod, spots, seed, tall):
    """spots: (x, y, z, w, d, h, yaw, moss)."""
    for i, (x, y, z, w, d, h, yaw, moss) in enumerate(spots):
        block(m, lod, x, y, z, w, d, h, yaw, seed + i, moss, z > 0.1, tall, 0.92 + 0.04 * ((i * 7) % 5))


def boulder_a(m, lod):
    stack(m, lod, [
        (-0.35, 0.1, -0.3, 4.1, 3.6, 3.1, 0.2, 0.0), (1.55, -0.35, -0.3, 2.3, 2.7, 2.1, -0.35, 0.55),
        (-0.8, 0.3, 2.2, 2.7, 2.5, 1.5, 0.6, 0.66), (-2.2, -0.7, -0.3, 1.5, 1.7, 1.6, 0.9, 0.4),
        (1.5, -1.8, -0.2, 1.1, 0.9, 0.7, 0.3, 0.5)], 100, 2.4)


def boulder_b(m, lod):
    stack(m, lod, [
        (0.0, 0.0, -0.3, 3.0, 2.8, 3.3, 0.3, 0.0), (0.2, 0.2, 2.5, 2.2, 2.1, 2.4, -0.45, 0.0),
        (0.0, 0.25, 4.5, 1.4, 1.3, 1.1, 0.4, 0.75), (1.35, -0.45, -0.3, 1.6, 1.7, 2.6, -0.6, 0.6),
        (-1.45, -0.65, -0.3, 1.3, 1.4, 1.4, 1.0, 0.5)], 200, 3.0)


def boulder_c(m, lod):
    stack(m, lod, [
        (-1.3, 0.0, -0.3, 3.8, 2.9, 2.0, 0.25, 0.0), (1.3, 0.15, -0.3, 3.6, 3.4, 2.8, -0.2, 0.55),
        (-1.7, 0.2, 1.35, 2.4, 2.2, 1.1, 0.55, 0.66), (3.15, -0.5, -0.3, 1.5, 1.7, 1.5, 0.7, 0.5),
        (-0.1, -1.5, -0.2, 1.6, 1.1, 0.8, -0.4, 0.6)], 300, 2.2)


def cliff(m, lod, width, courses, seed, tall):
    """Courses of blocks, each set back from the one below, so ledges carry moss."""
    r = random.Random(seed)
    z = -0.25
    n = 0
    for ci, (h, depth, step, pieces) in enumerate(courses):
        shares = [r.uniform(0.6, 1.5) for _ in range(pieces)]
        inset = 0.0 if ci == 0 else r.uniform(0.1, 0.5) * ci
        x = -width / 2 + inset
        span = width - inset - (0.0 if ci == 0 else r.uniform(0.1, 0.5) * ci)
        for pi in range(pieces):
            w = span * shares[pi] / sum(shares)
            top = ci == len(courses) - 1
            hh = h * r.uniform(0.65, 1.35) if top else h * r.uniform(0.95, 1.45)
            yy = step + r.uniform(-0.35, 0.35)
            zz = z - (r.uniform(0.0, 0.5) if ci else 0.0)
            block(m, lod, x + w / 2, yy, zz, w * 1.14, depth * r.uniform(0.85, 1.1), hh, r.uniform(-0.18, 0.18), seed * 10 + n,
                  (0.6 if r.random() < 0.6 else 0.0) if ci else 0.0, ci > 0, tall, r.choice((0.86, 0.95, 1.0, 1.08)), None, 0.10 if top else 0.0)
            x += w
            n += 1
        z += h * 0.92
    for i, fx in enumerate((-0.34, 0.06, 0.37)):
        hh = z * r.uniform(0.38, 0.68)
        block(m, lod, fx * width + r.uniform(-0.4, 0.4), -1.35 + r.uniform(-0.2, 0.25), -0.3, r.uniform(1.3, 2.2), r.uniform(1.4, 1.9), hh,
              r.uniform(-0.5, 0.5), seed * 10 + 80 + i, 0.55 if i != 1 else 0.0, False, tall, 1.04, None, 0.08)


def cliff_a(m, lod):
    cliff(m, lod, 9.6, [(2.3, 3.8, 0.0, 3), (1.3, 3.4, 0.45, 4), (2.1, 3.0, 0.75, 3), (1.4, 2.6, 1.15, 3)], 7, 5.5)


def cliff_b(m, lod):
    cliff(m, lod, 11.6, [(3.4, 3.6, 0.0, 5), (0.9, 3.9, 0.15, 3), (2.3, 2.9, 0.8, 4)], 9, 5.0)


# ---------------------------------------------------------------- Blender side
def crop(fn, stage):
    return lambda m, lod: fn(m, lod, stage)


SMALL = [(bolete, "MushroomBolete"), (fly_agaric, "MushroomFly"), (chanterelle, "MushroomChanterelle"), (morel, "MushroomMorel"),
         (ink_cap, "MushroomInk"), (mushroom_brown, "MushroomBrown"), (mushroom_red, "MushroomRed")]
HERBS = [(herb_mint, "HerbMint"), (herb_yarrow, "HerbYarrow"), (flower_blue, "FlowerBlue"), (flower_white, "FlowerWhite"),
         (flower_tall, "FlowerTall"), (flower_small, "FlowerSmall"), (bush_blueberry, "BushBlueberry"), (moss_patch, "MossPatch"),
         (clay_bank, "ClayBank"), (feather_lying, "FeatherLying")]
CROPS = [(crop(fn, s), "%s%d" % (nm, s + 1)) for fn, nm in
         ((carrot, "CropCarrot"), (potato, "CropPotato"), (tomato, "CropTomato"), (herb_crop, "CropHerb")) for s in range(3)]
STONES = [(rock_flat, "RockFlat"), (rock_mossy_a, "RockMossyA"), (rock_mossy_b, "RockMossyB"), (rock_mossy_c, "RockMossyC"),
          (rock_slab, "RockSlab"), (rock_pile, "RockPile")]
BIG = [(boulder_a, "BoulderA"), (boulder_b, "BoulderB"), (boulder_c, "BoulderC"), (cliff_a, "CliffBlockA"), (cliff_b, "CliffBlockB")]
ALL = SMALL + HERBS + CROPS + STONES + BIG


def build(fn, name, lod):
    m = M(zlib.crc32(name.encode()))
    fn(m, lod)
    return m


def to_object(m, name):
    me = bpy.data.meshes.new(name)
    me.from_pydata(m.verts, [], [f[0] for f in m.faces])
    me.materials.append(MAT)
    me.polygons.foreach_set("use_smooth", [f[2] for f in m.faces])
    attr = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    data = []
    for _, cols, _ in m.faces:
        for c in cols:
            data.extend(c)
    assert len(data) == 4 * len(me.loops), name
    attr.data.foreach_set("color", data)
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)


def export():
    over = []
    for fn, name in ALL:
        clear()
        big = any(name == n for _, n in BIG)
        lods = 3 if big else 2
        obs = [to_object(build(fn, name, lod), "%s_LOD%d" % (name, lod)) for lod in range(lods)]
        for o in obs:
            o.select_set(True)
        want = [(tris(o), max(d.color[3] for d in o.data.color_attributes["Col"].data)) for o in obs]
        path = os.path.join(OUT, name + ".fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                                 colors_type="LINEAR", add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
        clear()
        bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
        back = sorted(bpy.data.objects, key=lambda o: o.name)
        assert [o.name for o in back] == ["%s_LOD%d" % (name, i) for i in range(lods)], [o.name for o in back]
        for o, (count, wind) in zip(back, want):
            data = o.data.color_attributes["Col"].data
            assert tris(o) == count, (o.name, tris(o), count)
            assert abs(max(d.color[3] for d in data) - wind) < 0.02, (o.name, "wind lost")
            assert max(max(d.color[:3]) for d in data) > 0.05, (o.name, "black")
        pts = [back[0].matrix_world @ v.co for v in back[0].data.vertices]
        size = [round(max(p[i] for p in pts) - min(p[i] for p in pts), 2) for i in range(3)]
        kb = os.path.getsize(path) / 1024
        print("MODEL %-20s tris %-18s %6.0f kB  size %s wind %.2f" % (name, "/".join(str(c) for c, _ in want), kb, size, want[0][1]))
        limit = None if big or name.startswith("Rock") else (700, 150)
        if kb > 500 or (limit and (want[0][0] > limit[0] or want[1][0] > limit[1])):
            over.append((name, [c for c, _ in want], round(kb)))
        for mm in list(bpy.data.materials):
            if mm != MAT:
                bpy.data.materials.remove(mm)
    print("OVER", over)


# ---------------------------------------------------------------- previews
FOG = (0.105, 0.135, 0.235)


def material():
    """Vertex colour, and for the previews a fog that thickens with distance."""
    mm = bpy.data.materials.new("Solid")
    mm.use_nodes = True
    nt = mm.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.9
    col = nt.nodes.new("ShaderNodeAttribute")
    col.attribute_name = "Col"
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    cam = nt.nodes.new("ShaderNodeCameraData")
    rng = nt.nodes.new("ShaderNodeMapRange")
    rng.inputs["From Min"].default_value = 6.0
    rng.inputs["From Max"].default_value = 60.0
    rng.inputs["To Max"].default_value = 0.85
    nt.links.new(cam.outputs["View Distance"], rng.inputs["Value"])
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*FOG, 1)
    sh = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(rng.outputs["Result"], sh.inputs["Fac"])
    nt.links.new(bsdf.outputs["BSDF"], sh.inputs[1])
    nt.links.new(em.outputs["Emission"], sh.inputs[2])
    nt.links.new(sh.outputs["Shader"], out.inputs["Surface"])
    return mm


def setup():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 12
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "PNG"
    w = bpy.data.worlds.new("dusk")
    sc.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    for name, rot, energy, col in (("sun", (62, 0, -48), 3.6, (1.0, 0.62, 0.34)), ("fill", (50, 0, 55), 0.9, (0.45, 0.58, 1.0))):
        d = bpy.data.lights.new(name, "SUN")
        d.energy, d.color = energy, col
        o = bpy.data.objects.new(name, d)
        sc.collection.objects.link(o)
        o.rotation_euler = [math.radians(v) for v in rot]
    cam = bpy.data.cameras.new("cam")
    cam.clip_end = 500
    co = bpy.data.objects.new("cam", cam)
    sc.collection.objects.link(co)
    sc.camera = co
    return bg, co


def ground_mesh(size):
    me = bpy.data.meshes.new("g")
    me.from_pydata([(-size, -size, -0.001), (size, -size, -0.001), (size, size, -0.001), (-size, size, -0.001)], [], [(0, 1, 2, 3)])
    attr = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    attr.data.foreach_set("color", [0.022, 0.032, 0.038, 0.0] * 4)
    me.materials.append(MAT)
    ob = bpy.data.objects.new("g", me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def shot(co, bg, name, eye, look, lens, sky=FOG, w=1600, h=900):
    sc = bpy.context.scene
    co.data.lens = lens
    co.location = eye
    co.rotation_euler = (Vector(look) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    bg.inputs["Color"].default_value = (*sky, 1)
    bg.inputs["Strength"].default_value = 1.0
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.filepath = os.path.join(OUT, name)
    bpy.ops.render.render(write_still=True)


def put(fn, name, x, y, yaw=0.0):
    ob = to_object(build(fn, name, 0), "p_" + name)
    ob.location = (x, y, 0)
    ob.rotation_euler.z = yaw
    return ob


def sheet(co, bg, models, cols, dx, dy, name, dist, lens):
    obs = []
    rows = (len(models) + cols - 1) // cols
    for i, (fn, nm) in enumerate(models):
        x = (i % cols - (cols - 1) / 2) * dx
        y = ((rows - 1) / 2 - i // cols) * dy
        obs.append(put(fn, nm, x, y))
    el = math.radians(30)
    shot(co, bg, name, (0, -dist * math.cos(el), dist * math.sin(el)), (0, 0, 0.1), lens)
    return obs


def previews():
    clear()
    bg, co = setup()
    ground_mesh(300)

    def drop(obs):
        for o in obs:
            bpy.data.objects.remove(o)

    drop(sheet(co, bg, SMALL, 4, 0.62, 0.75, "preview-mushrooms.png", 3.0, 45))
    drop(sheet(co, bg, HERBS, 5, 1.25, 1.35, "preview-plants.png", 7.6, 47))
    drop(sheet(co, bg, CROPS, 6, 0.75, 1.05, "preview-crops.png", 6.0, 45))
    drop(sheet(co, bg, STONES, 3, 1.5, 1.5, "preview-stones.png", 6.2, 45))
    # as one walks: eye at 1.65 m, the things 3 to 5 m away
    obs = []
    for i, (fn, nm) in enumerate(SMALL + HERBS[:8] + STONES[:4]):
        x = (i % 7 - 3) * 0.72 + (0.3 if (i // 7) % 2 else 0.0)
        obs.append(put(fn, nm, x, (i // 7) * 0.95, i * 1.3))
    shot(co, bg, "preview-near.png", (0, -3.4, 1.65), (0, 0.9, 0.0), 38)
    drop(obs)
    big = [put(boulder_a, "BoulderA", -10.5, 0, 0.2), put(boulder_b, "BoulderB", -4.5, -2.0, -0.3), put(boulder_c, "BoulderC", 1.5, -3.0, 0.1),
           put(cliff_a, "CliffBlockA", -3.0, 7.0, 0.05), put(cliff_b, "CliffBlockB", 8.5, 6.0, -0.15)]
    shot(co, bg, "preview-rocks.png", (-1, -22, 5.0), (-1, 2, 2.2), 38)
    extra = [put(bush_blueberry, "BushBlueberry", 3.6, -8.0), put(flower_tall, "FlowerTall", 2.6, -8.5),
             put(rock_pile, "RockPile", 5.2, -7.0), put(fly_agaric, "MushroomFly", 1.8, -9.0), put(boulder_a, "BoulderA", 7.5, -3.0, 2.0)]
    shot(co, bg, "preview-15m.png", (0, -18, 1.65), (0, -2, 2.0), 30)
    black = bpy.data.materials.new("Sil")
    black.use_nodes = True
    nt = black.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (0, 0, 0, 1)
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    drop(big + extra)
    for o in list(bpy.data.objects):
        if o.name.startswith("g"):
            bpy.data.objects.remove(o)
    some = SMALL + HERBS + [CROPS[2], CROPS[5], CROPS[8], CROPS[11]] + STONES
    obs = []
    for i, (fn, nm) in enumerate(some):
        o = put(fn, nm, (i % 9 - 4) * 1.05, 0)
        o.location.z = (2 - i // 9) * 0.95
        o.data.materials[0] = black
        obs.append(o)
    co.data.type = "ORTHO"
    co.data.ortho_scale = 9.8
    shot(co, bg, "preview-silhouette.png", (0, -20, 1.4), (0, 0, 1.4), 50, (0.55, 0.60, 0.70))


MAT = material()
export()
previews()
