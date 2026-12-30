"""Ground part of the adventure spot: grass, plants, rocks, logs and camp props.

Blender 5.3 (Python), run on the Mac by tools/models/mac.sh ground:
    blender --background --factory-startup --python build.py -- <out-dir>
Writes <Name>.fbx per model (meshes <Name>_LOD0 / <Name>_LOD1, sub-meshes as
<Name>_<Sub>_LOD<n>) and preview-*.png of a 6 x 6 m square. Everything is generated
here: no picture, no outside asset. Material Glow and Glass are only used where named.
"""
import bmesh
import bpy
import contextlib
import math
import os
import random
import sys
import zlib
from mathutils import Vector

OUT = sys.argv[sys.argv.index("--") + 1]
os.makedirs(OUT, exist_ok=True)
TAU = 2.0 * math.pi

SLATE = (0.25, 0.26, 0.28)
MOSS = (0.22, 0.36, 0.13)


# ---------------------------------------------------------------- vector helpers
def vsub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def vcross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def vnorm(a):
    n = math.sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]) or 1.0
    return (a[0] / n, a[1] / n, a[2] / n)


def rgba(c, a=0.0):
    return (c[0], c[1], c[2], a)


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def pick(lod, hi, lo):
    return hi if lod == 0 else lo


# ---------------------------------------------------------------- model container
class Part:
    def __init__(self, mat, smooth):
        self.mat, self.smooth = mat, smooth
        self.v, self.c, self.f = [], [], []


class Model:
    """Collects vertices per sub-mesh. frame() places local geometry; colours are RGBA,
    A is the wind weight (0 = still, 1 = grass tip)."""

    def __init__(self, seed):
        self.rng = random.Random(seed)
        self.parts = {}
        self.cur = None
        self.pl = (0.0, 0.0, 0.0, 1.0)  # x, y, yaw, scale of the current frame

    @contextlib.contextmanager
    def part(self, sub="", mat="Solid", smooth=True):
        old = self.cur
        p = self.parts.get(sub)
        if p is None:
            p = self.parts[sub] = Part(mat, smooth)
        p.mat, p.smooth = mat, smooth
        self.cur = p
        try:
            yield p
        finally:
            self.cur = old

    @contextlib.contextmanager
    def frame(self, x=0.0, y=0.0, yaw=0.0, s=1.0):
        old = self.pl
        px, py, oyaw, os_ = old
        c, sn = math.cos(oyaw), math.sin(oyaw)
        self.pl = (px + (x * c - y * sn) * os_, py + (x * sn + y * c) * os_, oyaw + yaw, os_ * s)
        try:
            yield
        finally:
            self.pl = old

    def V(self, p, col):
        x, y, z = p
        px, py, yaw, s = self.pl
        c, sn = math.cos(yaw), math.sin(yaw)
        P = self.cur
        P.v.append((px + (x * c - y * sn) * s, py + (x * sn + y * c) * s, z * s))
        P.c.append(col)
        return len(P.v) - 1

    def quad(self, a, b, c, d):
        self.cur.f.append((a, b, c, d))

    def tri(self, a, b, c):
        self.cur.f.append((a, b, c))


def cj(m, c, j=0.04):
    """Colour with a small random jitter (flat patches, not noise)."""
    return tuple(min(1.0, max(0.0, v + m.rng.uniform(-j, j))) for v in c)


# ---------------------------------------------------------------- primitives
def rings_faces(m, rings):
    for a, b in zip(rings, rings[1:]):
        if len(a) == 1 and len(b) == 1:
            continue
        if len(a) == 1:
            for s in range(len(b)):
                m.tri(a[0], b[(s + 1) % len(b)], b[s])
        elif len(b) == 1:
            for s in range(len(a)):
                m.tri(b[0], a[s], a[(s + 1) % len(a)])
        else:
            for s in range(len(a)):
                s2 = (s + 1) % len(a)
                m.quad(a[s], a[s2], b[s2], b[s])


def lathe(m, prof, sides, colf):
    """Surface of revolution. prof = [(x, y, z, r)], horizontal rings, bottom to top.
    r = 0 makes a pole. colf(k, s) -> RGBA."""
    rings = []
    for k, (x, y, z, r) in enumerate(prof):
        if r < 1e-6:
            rings.append([m.V((x, y, z), colf(k, 0))])
            continue
        ring = []
        for s in range(sides):
            th = TAU * s / sides
            ring.append(m.V((x + r * math.cos(th), y + r * math.sin(th), z), colf(k, s)))
        rings.append(ring)
    rings_faces(m, rings)


def sweep(m, pts, radii, sides, colf):
    """Tube along a path; rings are perpendicular to the path. Ends are open unless
    the radius is 0 (pole)."""
    n = len(pts)
    rings = []
    for i, p in enumerate(pts):
        r = radii[i]
        if r < 1e-6:
            rings.append([m.V(p, colf(i, 0))])
            continue
        T = vnorm(vsub(pts[min(i + 1, n - 1)], pts[max(i - 1, 0)]))
        u = (0.0, 0.0, 1.0) if abs(T[2]) < 0.9 else (1.0, 0.0, 0.0)
        N = vnorm(vcross(T, u))
        B = vcross(T, N)
        ring = []
        for s in range(sides):
            th = TAU * s / sides
            c, sn = math.cos(th), math.sin(th)
            q = (p[0] + r * (c * N[0] + sn * B[0]),
                 p[1] + r * (c * N[1] + sn * B[1]),
                 p[2] + r * (c * N[2] + sn * B[2]))
            ring.append(m.V(q, colf(i, s)))
        rings.append(ring)
    rings_faces(m, rings)


def tube(m, pts, radii, sides, colf):
    """Closed tube: poles are added at both ends."""
    if not isinstance(radii, (list, tuple)):
        radii = [radii] * len(pts)
    sweep(m, [pts[0]] + list(pts) + [pts[-1]], [0.0] + list(radii) + [0.0], sides, colf)


def ribbon(m, base, dirn, run, rise, bend, sag, w, k, root, tip):
    """A blade or leaf: k rows of two vertices, then one tip vertex.
    Triangles = 2 * (k - 1) + 1. Root colour at the base, tip colour at the end,
    wind weight in alpha. Width runs sideways (horizontal), so rise > 0 makes a
    standing blade and run > 0 with rise 0 makes a flat leaf on the ground."""
    bx, by, bz = base
    dx, dy = math.cos(dirn), math.sin(dirn)
    px, py = -dy, dx

    def centre(t):
        d = run * t + bend * t * t
        return (bx + dx * d, by + dy * d, bz + rise * t - sag * t * t)

    rows = []
    for i in range(k):
        t = i / k
        cx, cy, cz = centre(t)
        hw = w * 0.5 * (1.0 - t)
        col = rgba(cj(m, mix(root, tip, t), 0.03), t)
        rows.append((m.V((cx + px * hw, cy + py * hw, cz), col),
                     m.V((cx - px * hw, cy - py * hw, cz), col)))
    tx, ty, tz = centre(1.0)
    top = m.V((tx, ty, tz), rgba(cj(m, tip, 0.03), 1.0))
    for (l0, r0), (l1, r1) in zip(rows, rows[1:]):
        m.quad(l0, r0, r1, l1)
    l, r = rows[-1]
    m.tri(l, r, top)


def hull_rock(m, pts, colf):
    """Convex hull of random points: flat facets with sharp edges, never a blob."""
    bm = bmesh.new()
    for p in pts:
        bm.verts.new(p)
    bm.verts.ensure_lookup_table()
    bmesh.ops.convex_hull(bm, input=list(bm.verts))
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    idx = {}
    for v in bm.verts:
        idx[v] = m.V((v.co.x, v.co.y, v.co.z), rgba(cj(m, colf(tuple(v.co)), 0.03)))
    for f in bm.faces:
        m.cur.f.append(tuple(idx[v] for v in f.verts))
    bm.free()


def box(m, x0, x1, y0, y1, z0, z1, col, jit=0.006):
    corners = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
               (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    ids = []
    for x, y, z in corners:
        q = (x + m.rng.uniform(-jit, jit), y + m.rng.uniform(-jit, jit), z + m.rng.uniform(-jit, jit))
        ids.append(m.V(q, rgba(cj(m, col, 0.03))))
    a, b, c, d, e, f, g, h = ids
    m.quad(a, d, c, b)  # bottom
    m.quad(e, f, g, h)  # top
    m.quad(a, b, f, e)  # front
    m.quad(c, d, h, g)  # back
    m.quad(a, e, h, d)  # left
    m.quad(b, c, g, f)  # right


# ---------------------------------------------------------------- grass
def grass_tuft(m, lod, n_hi, n_lo, hmin, hmax, bmin, bmax, rad, w, root, tip):
    n, k = pick(lod, n_hi, n_lo), pick(lod, 3, 2)
    with m.part("", "Solid", False):
        for _ in range(n):
            a = m.rng.uniform(0, TAU)
            r = rad * math.sqrt(m.rng.random())
            ribbon(m, (r * math.cos(a), r * math.sin(a), 0.0), a + m.rng.uniform(-0.5, 0.5),
                   0.0, m.rng.uniform(hmin, hmax), m.rng.uniform(bmin, bmax), 0.0,
                   w * m.rng.uniform(0.8, 1.3), k, root, tip)


def grass_a(m, lod):  # tight tuft, 0.55 to 0.7 m
    grass_tuft(m, lod, 12, 8, 0.55, 0.70, 0.02, 0.10, 0.12, 0.035, (0.05, 0.12, 0.04), (0.36, 0.58, 0.16))


def grass_b(m, lod):  # bent tuft, 0.8 to 1.0 m
    grass_tuft(m, lod, 11, 7, 0.80, 1.00, 0.10, 0.22, 0.15, 0.030, (0.06, 0.13, 0.04), (0.30, 0.52, 0.14))


def grass_c(m, lod):  # splayed tuft, 0.9 to 1.1 m
    grass_tuft(m, lod, 10, 6, 0.90, 1.10, 0.20, 0.38, 0.18, 0.028, (0.08, 0.14, 0.05), (0.44, 0.60, 0.20))


def grass_short(m, lod):
    grass_tuft(m, lod, 14, 10, 0.18, 0.32, 0.03, 0.08, 0.20, 0.030, (0.07, 0.14, 0.04), (0.34, 0.50, 0.15))


def reeds(m, lod):
    sides, k, n = pick(lod, 5, 4), pick(lod, 3, 2), pick(lod, 7, 4)
    stalk_col = (0.26, 0.38, 0.14)
    for _ in range(n):
        a = m.rng.uniform(0, TAU)
        d = m.rng.uniform(0, 0.4)
        bx, by = d * math.cos(a), d * math.sin(a)
        bend = m.rng.uniform(0.02, 0.10)
        H = m.rng.uniform(1.2, 1.8)
        da = m.rng.uniform(0, TAU)

        def at(t, bx=bx, by=by, bend=bend, da=da, H=H):
            return (bx + bend * t * t * math.cos(da), by + bend * t * t * math.sin(da), H * t)

        pts = [at(i / 6) for i in range(7)]
        with m.part("", "Solid", True):
            tube(m, pts, [0.011 * (1 - 0.4 * i / 6) for i in range(7)], sides,
                 lambda i, s: rgba(cj(m, stalk_col, 0.03), min(1.0, i / 6.0)))
            for _ in range(pick(lod, 4, 2)):
                t = m.rng.uniform(0.2, 0.7)
                ribbon(m, at(t), m.rng.uniform(0, TAU), m.rng.uniform(0.35, 0.55), 0.0, 0.0,
                       0.10, 0.035, k, (0.12, 0.22, 0.07), (0.30, 0.44, 0.14))
        with m.part("Cattail", "Solid", True):
            tx, ty, tz = at(1.0)
            cp = [(tx, ty, tz - 0.15), (tx, ty, tz - 0.10), (tx, ty, tz - 0.04), (tx, ty, tz + 0.02)]
            sweep(m, cp, [0.0, 0.015, 0.017, 0.0], sides,
                  lambda i, s: rgba((0.32, 0.20, 0.10), 0.0))


# ---------------------------------------------------------------- ferns, bushes, flowers, ivy
def fern(m, lod, nf_hi, nf_lo, flen, arch, np_hi, np_lo, plen, pw):
    nf, npin = pick(lod, nf_hi, nf_lo), pick(lod, np_hi, np_lo)
    root, tip = (0.07, 0.16, 0.04), (0.20, 0.42, 0.10)
    with m.part("", "Solid", True):
        for i in range(nf):
            d = TAU * i / nf + m.rng.uniform(-0.25, 0.25)
            fl = flen * m.rng.uniform(0.85, 1.10)

            def path(t, d=d, fl=fl):
                return (fl * t * math.cos(d), fl * t * math.sin(d), arch * t * (1.0 - 0.5 * t))

            tube(m, [path(j / 6) for j in range(7)], [0.005 * (1.0 - 0.4 * j / 6) for j in range(7)],
                 3, lambda i_, s_: rgba((0.20, 0.30, 0.10), 0.5))
            for j in range(npin):
                t = 0.15 + 0.8 * j / max(1, npin - 1)
                ln = plen * (1.0 - 0.55 * t) * m.rng.uniform(0.85, 1.15)
                for side in (-1.0, 1.0):
                    ribbon(m, path(t), d + side * m.rng.uniform(0.9, 1.3), ln * 0.9, 0.0, 0.0,
                           ln * 0.3, pw * (1.0 - 0.5 * t), 2, root, tip)


def fern_a(m, lod):
    fern(m, lod, 7, 5, 0.55, 0.25, 12, 7, 0.10, 0.04)


def fern_b(m, lod):
    fern(m, lod, 6, 4, 0.45, 0.40, 16, 9, 0.07, 0.03)


def bush(m, lod, berries):
    nl = pick(lod, 40, 22)
    root, tip = (0.06, 0.17, 0.04), (0.20, 0.40, 0.10)
    with m.part("", "Solid", True):
        for _ in range(pick(lod, 6, 4)):
            a = m.rng.uniform(0, TAU)
            tube(m, [(0.25 * t * math.cos(a), 0.25 * t * math.sin(a), 0.5 * t) for t in (0.0, 0.25, 0.5, 0.75, 1.0)],
                 [0.012, 0.010, 0.008, 0.006, 0.004], pick(lod, 4, 3), lambda i, s: rgba((0.20, 0.14, 0.07), 0.3))
        for _ in range(nl):
            a = m.rng.uniform(0, TAU)
            r = 0.35 * math.sqrt(m.rng.random())
            base = (r * math.cos(a), r * math.sin(a), m.rng.uniform(0.08, 0.35))
            ribbon(m, base, a + m.rng.uniform(-0.8, 0.8), m.rng.uniform(0.12, 0.20),
                   m.rng.uniform(0.10, 0.20), 0.0, m.rng.uniform(0.08, 0.16),
                   m.rng.uniform(0.08, 0.12), pick(lod, 3, 2), root, tip)
    if berries:
        with m.part("Berries", "Solid", True):
            for _ in range(pick(lod, 16, 9)):
                a = m.rng.uniform(0, TAU)
                r = m.rng.uniform(0.2, 0.38)
                bx, by, bz = r * math.cos(a), r * math.sin(a), m.rng.uniform(0.2, 0.4)
                rd = m.rng.uniform(0.020, 0.028)
                prof = [(bx, by, bz - rd, 0.0), (bx, by, bz - 0.6 * rd, 0.8 * rd), (bx, by, bz, rd),
                        (bx, by, bz + 0.6 * rd, 0.8 * rd), (bx, by, bz + rd, 0.0)]
                lathe(m, prof, pick(lod, 6, 4), lambda k, s: rgba(cj(m, (0.72, 0.05, 0.05), 0.05), 0.0))


def bush_leafy(m, lod):
    bush(m, lod, False)


def bush_berry(m, lod):
    bush(m, lod, True)


def flower(m, lod, h, head, npet, plen, pcol, ccol, sway):
    k = pick(lod, 2, 1)
    with m.part("", "Solid", True):
        sa = m.rng.uniform(0, TAU)
        sx, sy = sway * math.cos(sa), sway * math.sin(sa)
        pts = [(sx * t * t, sy * t * t, h * t) for t in (0.0, 0.33, 0.66, 1.0)]
        tube(m, pts, [0.006, 0.005, 0.004, 0.003], pick(lod, 4, 3),
             lambda i, s: rgba((0.22, 0.40, 0.12), min(1.0, i / 3.0)))
        for _ in range(2):
            ribbon(m, (0.0, 0.0, 0.02), m.rng.uniform(0, TAU), 0.08, 0.02, 0.0, 0.0, 0.05,
                   k, (0.10, 0.22, 0.06), (0.25, 0.45, 0.12))
        hx, hy, hz = pts[-1]
        for p in range(npet):
            a = TAU * p / npet + m.rng.uniform(-0.2, 0.2)
            ribbon(m, (hx, hy, hz), a, plen, 0.01, 0.0, 0.0, plen * 0.55, k, pcol, pcol)
        lathe(m, [(hx, hy, hz, 0.0), (hx, hy, hz + 0.004, head * 0.4), (hx, hy, hz + 0.008, 0.0)],
              pick(lod, 6, 4), lambda kk, s: rgba(ccol, 0.0))


def flower_tall(m, lod):
    flower(m, lod, 0.70, 0.03, 5, 0.045, (0.74, 0.62, 0.92), (0.95, 0.80, 0.25), 0.05)


def flower_small(m, lod):
    flower(m, lod, 0.22, 0.02, 5, 0.030, (0.98, 0.85, 0.30), (0.45, 0.28, 0.10), 0.02)


def ivy(m, lod):
    with m.part("", "Solid", True):
        for _ in range(pick(lod, 5, 3)):
            a = m.rng.uniform(0, TAU)
            ln = m.rng.uniform(0.25, 0.45)
            pts = [(ln * t * math.cos(a) + 0.03 * math.sin(7 * t), ln * t * math.sin(a), 0.01)
                   for t in (0.0, 0.25, 0.5, 0.75, 1.0)]
            tube(m, pts, 0.004, 3, lambda i, s: rgba((0.12, 0.20, 0.07), 0.5))
            for _ in range(pick(lod, 8, 5)):
                t = m.rng.uniform(0.2, 1.0)
                ribbon(m, (ln * t * math.cos(a), ln * t * math.sin(a), 0.012),
                       a + m.rng.uniform(-1.4, 1.4), 0.07, 0.0, 0.0, 0.0, 0.085, 2,
                       (0.09, 0.20, 0.05), (0.24, 0.42, 0.12))


# ---------------------------------------------------------------- mushrooms
DOME = [(0.0, 0.08), (0.12, 0.08), (0.13, 0.084), (0.125, 0.096), (0.10, 0.108), (0.05, 0.116), (0.0, 0.118)]


# ---------------------------------------------------------------- rocks
# ---------------------------------------------------------------- logs, roots
def branches(m, lod):
    sides, n = pick(lod, 6, 4), pick(lod, 4, 3)
    with m.part("", "Solid", True):
        for _ in range(n):
            with m.frame(m.rng.uniform(-1.2, 1.2), m.rng.uniform(-1.2, 1.2), m.rng.uniform(0, TAU)):
                ln = m.rng.uniform(0.8, 1.3)
                bend = m.rng.uniform(-0.15, 0.15)
                ts = (0.0, 0.2, 0.4, 0.6, 0.8, 1.0)
                pts = [(ln * t, bend * math.sin(math.pi * t), 0.05 + 0.02 * math.sin(3 * t)) for t in ts]
                tube(m, pts, [0.03 - 0.022 * i / 5 for i in range(6)], sides,
                     lambda i, s: rgba(cj(m, (0.20, 0.14, 0.09), 0.03), 0.0))
                with m.frame(pts[3][0], pts[3][1], m.rng.uniform(0.6, 1.2)):
                    tw = [(0.0, 0.0, 0.05), (0.12, 0.0, 0.07), (0.22, 0.02, 0.11)]
                    tube(m, tw, [0.012, 0.008, 0.003], max(3, sides - 2),
                         lambda i, s: rgba((0.22, 0.16, 0.10), 0.0))


def root_arch(m, lod):
    seg, sides = pick(lod, 10, 6), pick(lod, 7, 5)
    with m.part("", "Solid", True):
        pts, rad = [], []
        for i in range(seg + 1):
            t = i / seg
            pts.append((-0.9 + 1.8 * t, 0.0, 0.45 * math.sin(math.pi * t)))
            rad.append(0.075 * (1.0 - 0.5 * t))
        tube(m, pts, rad, sides, lambda i, s: rgba(cj(m, (0.24, 0.16, 0.09), 0.03), 0.0))
        mx, _, mz = pts[seg // 2]
        for side in (-1.0, 1.0):
            pts2 = [(mx, 0.0, mz), (mx * 0.8, side * 0.2, mz * 0.4), (mx * 0.6, side * 0.4, 0.0),
                    (mx * 0.5, side * 0.6, 0.0)]
            tube(m, pts2, [0.03, 0.02, 0.015, 0.01], pick(lod, 5, 4),
                 lambda i, s: rgba((0.20, 0.14, 0.08), 0.0))


# ---------------------------------------------------------------- camp
def tent(m, lod):
    nx, nv = pick(lod, 8, 4), pick(lod, 5, 3)
    hw, hh, hl = 0.75, 0.95, 1.1
    canvas = (0.50, 0.45, 0.35)
    with m.part("", "Solid", True):
        for side in (-1.0, 1.0):
            grid = []
            for i in range(nx + 1):
                x = -hl + 2 * hl * i / nx
                row = []
                for j in range(nv + 1):
                    v = j / nv
                    fold = 0.04 * math.sin(i * 1.9 + j * 0.7) * v
                    z = max(0.0, hh * (1.0 - v) - 0.05 * v * (1 - v) * math.sin(math.pi * i / nx) + fold)
                    shade = 0.84 + 0.12 * math.sin(i * 1.9 + j * 0.7)
                    row.append(m.V((x, side * hw * v, z), rgba(tuple(c * shade for c in canvas), 0.0)))
                grid.append(row)
            for i in range(nx):
                for j in range(nv):
                    m.quad(grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])
        # back gable, the front stays open
        g = [m.V((hl, -hw, 0.0), rgba(canvas)), m.V((hl, hw, 0.0), rgba(canvas)), m.V((hl, 0.0, hh), rgba(canvas))]
        m.tri(*g)
    with m.part("Poles", "Solid", True):
        wood = (0.38, 0.26, 0.15)
        tube(m, [(-hl - 0.05, 0.0, hh + 0.01), (0.0, 0.0, hh + 0.01), (hl + 0.05, 0.0, hh + 0.01)],
             0.018, 4, lambda i, s: rgba(wood, 0.0))
        for end in (-1.0, 1.0):
            tube(m, [(end * hl, 0.0, 0.0), (end * hl, 0.0, hh * 0.5), (end * hl, 0.0, hh)],
                 0.016, 4, lambda i, s: rgba(wood, 0.0))
    with m.part("Ropes", "Solid", True):
        for end in (-1.0, 1.0):
            for side in (-1.0, 1.0):
                peg = (end * (hl + 0.9), side * 0.9, 0.0)
                mid = ((end * hl + peg[0]) * 0.5, side * 0.45, 0.02)
                tube(m, [(end * hl, 0.0, hh), mid, (peg[0], peg[1], 0.02)], 0.006, 3,
                     lambda i, s: rgba((0.55, 0.50, 0.40), 0.0))
    with m.part("Pegs", "Solid", True):
        for end in (-1.0, 1.0):
            for side in (-1.0, 1.0):
                px, py = end * (hl + 0.9), side * 0.9
                lathe(m, [(px, py, 0.0, 0.0), (px, py, 0.0, 0.012), (px, py, 0.12, 0.004), (px, py, 0.13, 0.0)],
                      pick(lod, 5, 4), lambda k, s: rgba((0.36, 0.24, 0.14), 0.0))


def lantern(m, lod):
    with m.part("Glass", "Glass", False):
        lathe(m, [(0, 0, 0.02, 0.0), (0, 0, 0.02, 0.055), (0, 0, 0.12, 0.058), (0, 0, 0.14, 0.0)],
              6, lambda k, s: rgba((0.85, 0.92, 0.95), 0.0))
    with m.part("Frame", "Solid", False):
        dark = (0.12, 0.10, 0.09)
        for a in (0.0, math.pi / 2, math.pi, 1.5 * math.pi):
            x, y = 0.058 * math.cos(a), 0.058 * math.sin(a)
            tube(m, [(x, y, 0.0), (x, y, 0.12)], 0.0035, 4, lambda i, s: rgba(dark, 0.0))
        lathe(m, [(0, 0, 0.12, 0.062), (0, 0, 0.16, 0.02), (0, 0, 0.175, 0.0)], 6,
              lambda k, s: rgba(dark, 0.0))
        tube(m, [(0.03 * math.cos(a), 0.0, 0.175 + 0.03 * math.sin(a))
                 for a in [math.pi * i / 6 for i in range(7)]], 0.004, 4, lambda i, s: rgba(dark, 0.0))
    with m.part("Wick", "Glow", True):
        lathe(m, [(0, 0, 0.02, 0.0), (0, 0, 0.02, 0.008), (0, 0, 0.06, 0.006), (0, 0, 0.065, 0.0)], 5,
              lambda k, s: rgba((1.0, 0.5, 0.12), 0.0))


def axe(m, lod):
    with m.part("Handle", "Solid", True):
        pts = [(0.012 * math.sin(3 * t), 0.0, 0.72 * t) for t in (0.0, 0.25, 0.5, 0.75, 1.0)]
        tube(m, pts, [0.020, 0.019, 0.018, 0.017, 0.016], pick(lod, 6, 4),
             lambda i, s: rgba(cj(m, (0.42, 0.27, 0.14), 0.03), 0.0))
    with m.part("", "Solid", False):
        pts = [(-0.03, -0.012, 0.58), (-0.03, 0.012, 0.58), (-0.03, -0.012, 0.66), (-0.03, 0.012, 0.66),
               (0.02, -0.006, 0.60), (0.02, 0.006, 0.60), (0.10, -0.002, 0.63), (0.10, 0.002, 0.63),
               (0.06, 0.0, 0.66)]
        hull_rock(m, pts, lambda p: (0.36, 0.37, 0.40))


def fishing_rod(m, lod):
    S, sides = pick(lod, 10, 6), pick(lod, 5, 4)
    ts = [i / S for i in range(S + 1)]
    pts = [(1.6 * t, 0.12 * t * t, 0.02 + 0.03 * t) for t in ts]
    with m.part("Rod", "Solid", True):
        tube(m, pts, [0.018 * (1 - 0.75 * i / S) for i in range(S + 1)], sides,
             lambda i, s: rgba((0.20, 0.14, 0.08) if (i // 2) % 2 else (0.60, 0.50, 0.30), 0.0))
    with m.part("Reel", "Solid", True):
        lathe(m, [(0.25, 0.0, 0.02, 0.0), (0.25, 0.0, 0.03, 0.035), (0.25, 0.0, 0.05, 0.035), (0.25, 0.0, 0.06, 0.0)],
              pick(lod, 8, 6), lambda k, s: rgba((0.40, 0.40, 0.42), 0.0))
    with m.part("Line", "Solid", False):
        end = pts[-1]
        tube(m, [end, (end[0] + 0.25, end[1] + 0.05, 0.01), (end[0] + 0.30, end[1] + 0.05, 0.01)],
             [0.0012, 0.001, 0.001], 3, lambda i, s: rgba((0.80, 0.80, 0.80), 0.0))


def mug(m, lod):
    sides = pick(lod, 10, 6)
    with m.part("", "Solid", True):
        prof = [(0, 0, 0.0, 0.0), (0, 0, 0.0, 0.040), (0, 0, 0.10, 0.043),
                (0, 0, 0.10, 0.036), (0, 0, 0.012, 0.036), (0, 0, 0.012, 0.0)]
        lathe(m, prof, sides, lambda k, s: rgba((0.55, 0.22, 0.16) if k < 3 else (0.86, 0.83, 0.78), 0.0))
    with m.part("Handle", "Solid", True):
        pts = [(0.045 + 0.028 * math.cos(a), 0.0, 0.065 + 0.028 * math.sin(a))
               for a in [-math.pi / 2 + math.pi * i / 5 for i in range(6)]]
        tube(m, pts, 0.007, 4, lambda i, s: rgba((0.55, 0.22, 0.16), 0.0))


def basket(m, lod):
    sides = pick(lod, 14, 8)
    outer = [(0.0, 0.0), (0.15, 0.01), (0.18, 0.12), (0.20, 0.22)]
    inner = [(0.19, 0.215), (0.175, 0.12), (0.14, 0.02), (0.0, 0.02)]
    rows = [(0, 0, z, r) for r, z in outer + inner]
    weave = [(0.62, 0.48, 0.27), (0.50, 0.37, 0.20)]
    with m.part("", "Solid", False):
        lathe(m, rows, sides, lambda k, s: rgba(cj(m, weave[k % 2], 0.02), 0.0))
    with m.part("Ribs", "Solid", True):
        for i in range(8):
            a = TAU * i / 8
            pts = [(r * math.cos(a), r * math.sin(a), z) for r, z in outer[1:]]
            tube(m, pts, 0.007, 3, lambda k, s: rgba((0.50, 0.38, 0.20), 0.0))
        ring = [(0.20 * math.cos(TAU * i / 24), 0.20 * math.sin(TAU * i / 24), 0.22) for i in range(25)]
        sweep(m, ring, [0.010] * len(ring), 4, lambda k, s: rgba((0.50, 0.38, 0.20), 0.0))
        arc = [(-0.2 + 0.4 * t, 0.0, 0.22 + 0.14 * math.sin(math.pi * t)) for t in (0.0, 0.25, 0.5, 0.75, 1.0)]
        tube(m, arc, 0.008, 4, lambda k, s: rgba((0.50, 0.38, 0.20), 0.0))


def ground(m, lod):
    n = 12
    with m.part("", "Solid", False):
        grid = []
        for i in range(n + 1):
            row = []
            for j in range(n + 1):
                x, y = -3 + 6 * i / n, -3 + 6 * j / n
                z = -0.02 + 0.01 * math.sin(x * 1.7 + y * 2.3)
                row.append(m.V((x, y, z), rgba(cj(m, (0.07, 0.10, 0.05), 0.02))))
            grid.append(row)
        for i in range(n):
            for j in range(n):
                m.quad(grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])


# ---------------------------------------------------------------- round 2: stone, camp, crate, log, mushrooms
GREY = (0.36, 0.40, 0.46)
FOOT = (0.14, 0.16, 0.19)


def stone_bm(rng, sx, sy, sz, ncut, ox=0.0, oy=0.0, oz=0.0):
    """A block cut by slanted planes: flat faces, sharp edges, chipped look."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = (v.co.x * sx + ox, v.co.y * sy + oy, v.co.z * sz + oz)
    for _ in range(ncut):
        # a slanted plane near one face or corner; of the two halves, keep the bigger one
        n = vnorm((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 0.6)))
        reach = (abs(n[0]) * sx + abs(n[1]) * sy + abs(n[2]) * sz) / 2.0
        f = rng.uniform(0.6, 0.92) * reach
        p = (ox + n[0] * f, oy + n[1] * f, oz + n[2] * f)
        best = None
        for keep_outer in (True, False):
            t = bm.copy()
            geom = list(t.verts) + list(t.edges) + list(t.faces)
            bmesh.ops.bisect_plane(t, geom=geom, dist=1e-6, plane_co=p, plane_no=n,
                                   clear_outer=keep_outer, clear_inner=not keep_outer)
            bnd = [e for e in t.edges if len(e.link_faces) == 1]
            if bnd:
                bmesh.ops.holes_fill(t, edges=bnd, sides=0)
            if t.faces and (best is None or len(t.verts) > len(best.verts)):
                if best is not None:
                    best.free()
                best = t
            else:
                t.free()
        if best is None:
            break
        bm.free()
        bm = best
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    return bm


def bm_to_part(m, bm, colf):
    if not bm.faces:
        bm.free()
        return
    zs = [v.co.z for v in bm.verts]
    zmin, zmax = min(zs), max(zs)
    idx = {}
    for v in bm.verts:
        idx[v] = m.V(tuple(v.co), rgba(cj(m, colf(v, zmin, zmax), 0.025)))
    for f in bm.faces:
        m.cur.f.append(tuple(idx[v] for v in f.verts))
    bm.free()


def rock_colf(v, zmin, zmax, moss):
    """Grey-blue stone, darker at the foot. Moss only on faces that point up,
    with a jagged edge (the cut-off height varies per vertex)."""
    t = (v.co.z - zmin) / max(1e-6, zmax - zmin)
    base = mix(FOOT, GREY, min(1.0, t * 1.4))
    if moss:
        up = max((f.normal.z for f in v.link_faces), default=0.0)
        jag = math.sin(v.co.x * 41.3 + v.co.y * 17.7 + v.co.z * 9.1)
        if up > 0.55 and t > 0.55 + 0.2 * jag:
            return MOSS
    return base


def stone(m, sx, sy, sz, ncut, moss=False, ox=0.0, oy=0.0, oz=0.0):
    bm = stone_bm(m.rng, sx, sy, sz, ncut, ox, oy, oz)
    bm_to_part(m, bm, lambda v, zmin, zmax: rock_colf(v, zmin, zmax, moss))


def rock_flat(m, lod):
    with m.part("", "Solid", False):
        stone(m, 0.60, 0.42, 0.20, pick(lod, 12, 8), False, oz=0.10)


def rock_mossy_a(m, lod):
    with m.part("", "Solid", False):
        stone(m, 0.50, 0.45, 0.34, pick(lod, 13, 9), True, oz=0.12)


def rock_mossy_b(m, lod):
    with m.part("", "Solid", False):
        stone(m, 0.34, 0.30, 0.50, pick(lod, 12, 8), True, oz=0.18)


def rock_mossy_c(m, lod):
    with m.part("", "Solid", False):
        stone(m, 0.70, 0.32, 0.22, pick(lod, 12, 8), True, oz=0.08)


def rock_slab(m, lod):
    """Two layers with offset edges, the upper one mossy."""
    with m.part("", "Solid", False):
        stone(m, 0.95, 0.66, 0.13, pick(lod, 12, 8), False, oz=0.06)
        stone(m, 0.80, 0.56, 0.12, pick(lod, 10, 7), True, ox=0.06, oy=-0.03, oz=0.19)


def campfire(m, lod):
    n = pick(lod, 11, 9)
    for i in range(n):
        a = TAU * i / n + m.rng.uniform(-0.15, 0.15)
        r = 0.66 + m.rng.uniform(-0.07, 0.07)
        with m.frame(r * math.cos(a), r * math.sin(a), m.rng.uniform(0, TAU)):
            with m.part("", "Solid", False):
                stone(m, m.rng.uniform(0.17, 0.22), m.rng.uniform(0.14, 0.18), m.rng.uniform(0.11, 0.14),
                      pick(lod, 10, 7), False, oz=0.03)
    with m.part("Ash", "Solid", False):
        lathe(m, [(0, 0, 0.0, 0.0), (0, 0, 0.006, 0.34), (0, 0, 0.012, 0.22), (0, 0, 0.014, 0.0)],
              pick(lod, 10, 7), lambda k, s: rgba((0.30, 0.30, 0.32) if k % 2 else (0.22, 0.22, 0.24), 0.0))
    charred = (0.09, 0.065, 0.05)
    with m.part("Logs", "Solid", True):
        for yaw, z in ((0.5, 0.05), (0.5 + math.pi / 2 - 0.2, 0.09)):
            with m.frame(0.0, 0.0, yaw):
                tube(m, [(-0.6, 0.0, z + 0.02), (-0.2, 0.02, z), (0.2, -0.02, z), (0.6, 0.0, z + 0.02)],
                     [0.045, 0.04, 0.04, 0.045], pick(lod, 6, 5),
                     lambda i, s: rgba(cj(m, charred, 0.02), 0.0))
    with m.part("Ember", "Glow", False):
        for _ in range(pick(lod, 7, 4)):
            a = m.rng.uniform(0, TAU)
            r = m.rng.uniform(0.0, 0.28)
            bm = stone_bm(m.rng, 0.09, 0.07, 0.04, 5, r * math.cos(a), r * math.sin(a), 0.03)
            bm_to_part(m, bm, lambda v, zmin, zmax: (1.0, 0.45, 0.10))


def disc(m, centre, radii, cols, sides):
    """Concentric rings on a cut end, in the plane x = const (outer ring first, pole last)."""
    cx, cy, cz = centre
    rings = []
    for k, r in enumerate(radii):
        if r < 1e-6:
            rings.append([m.V((cx, cy, cz), rgba(cols[k]))])
            continue
        rings.append([m.V((cx, cy + r * math.cos(TAU * s / sides), cz + r * math.sin(TAU * s / sides)),
                          rgba(cols[k])) for s in range(sides)])
    rings_faces(m, rings)


def log_lying(m, lod):
    S, sides = pick(lod, 12, 6), pick(lod, 16, 8)
    pts, rad = [], []
    for i in range(S + 1):
        t = i / S
        pts.append((-1.2 + 2.4 * t, 0.03 * math.sin(3 * t), 0.16 + 0.025 * math.sin(5 * t + 1)))
        rad.append(0.17 - 0.04 * t + (0.010 if i % 3 == 1 else 0.0))

    def bark(i, s):
        th = TAU * s / sides
        pu, pv = i // 3, (s * 4) // sides
        h = ((pu * 37 + pv * 91) % 7) / 7.0
        if -math.sin(th) > 0.6 and (pu * 13 + pv * 7) % 5 < 2:
            return rgba((0.22, 0.34, 0.12), 0.0)
        return rgba(mix((0.20, 0.14, 0.09), (0.30, 0.22, 0.14), h), 0.0)

    with m.part("", "Solid", True):
        sweep(m, pts, rad, sides, bark)
    end_cols = [(0.30, 0.20, 0.12), (0.62, 0.46, 0.28), (0.40, 0.28, 0.17), (0.52, 0.38, 0.23), (0.52, 0.38, 0.23)]
    fr = [1.0, 0.8, 0.6, 0.38, 0.0]
    with m.part("Cut", "Solid", False):
        for p, rr in ((pts[0], rad[0]), (pts[-1], rad[-1])):
            disc(m, p, [rr * f for f in fr], end_cols, sides)


def box_chip(m, x0, x1, y0, y1, z0, z1, col, jit=0.006):
    box(m, x0, x1, y0, y1, z0, z1, col, jit)


def crate(m, lod):
    W, D, H, t, gap = 0.60, 0.50, 0.45, 0.035, 0.025
    nb = pick(lod, 4, 3)
    wood = (0.52, 0.37, 0.21)
    nail = (0.20, 0.20, 0.22)
    with m.part("", "Solid", False):
        for i in range(3):  # floor boards with gaps
            y0 = -D / 2 + i * D / 3 + gap / 2
            box(m, -W / 2, W / 2, y0, y0 + D / 3 - gap, 0.0, 0.03, wood)
        for j in range(nb):  # front and back boards
            x0 = -W / 2 + j * W / nb + gap / 2
            x1 = x0 + W / nb - gap
            jit = 0.03 if j == 0 else 0.006  # one chipped corner
            box_chip(m, x0, x1, -D / 2, -D / 2 + t, 0.03, H, wood, jit)
            box(m, x0, x1, D / 2 - t, D / 2, 0.03, H, wood)
        ny = pick(lod, 3, 2)  # side boards, between the front and back boards
        span = D - 2 * t
        for j in range(ny):
            y0 = -D / 2 + t + j * span / ny + gap / 2
            y1 = y0 + span / ny - gap
            box(m, -W / 2, -W / 2 + t, y0, y1, 0.03, H, wood)
            box(m, W / 2 - t, W / 2, y0, y1, 0.03, H, wood)
        for j in range(nb):  # nails, two per front and back board
            cx = -W / 2 + (j + 0.5) * W / nb
            for z in (0.09, H - 0.06):
                box(m, cx - 0.007, cx + 0.007, -D / 2 - 0.005, -D / 2, z - 0.007, z + 0.007, nail, 0.0008)
                box(m, cx - 0.007, cx + 0.007, D / 2, D / 2 + 0.005, z - 0.007, z + 0.007, nail, 0.0008)
    with m.part("Rope", "Solid", True):  # rope handle, fixed to the side boards
        pts = [(-W / 2 + t / 2 + (W - t) * i / 6, 0.0, H - 0.03 + 0.17 * math.sin(math.pi * i / 6))
               for i in range(7)]
        tube(m, pts, 0.009, pick(lod, 6, 4), lambda i, s: rgba((0.55, 0.45, 0.30), 0.0))


def one_mushroom(m, lod, x, y, dirn, sc, bend, top, under, stem_col, gill_col, spots):
    h = 0.10 * sc
    sides = pick(lod, 8, 5)
    with m.frame(x, y, dirn):
        pts = [(bend * t * t, 0.0, h * t) for t in (0.0, 0.5, 1.0)]
        with m.part("Stem", "Solid", True):
            tube(m, pts, [0.018 * sc, 0.015 * sc, 0.012 * sc], sides, lambda i, s: rgba(stem_col, 0.0))
        cx = bend
        ring_z = h * 0.45
        ring = [(bend * 0.2 + 0.024 * sc * math.cos(TAU * i / 12), 0.024 * sc * math.sin(TAU * i / 12), ring_z)
                for i in range(13)]
        with m.part("Ring", "Solid", True):
            sweep(m, ring, [0.004 * sc] * len(ring), 4, lambda i, s: rgba(stem_col, 0.0))
        cap = [(cx, 0.0, h + (z - 0.08) * 2.5 * sc, r * sc) for r, z in DOME]
        with m.part("Cap", "Solid", True):
            lathe(m, cap, pick(lod, 10, 6), lambda k, s: rgba(under if k < 3 else top, 0.0))
        with m.part("Gills", "Solid", False):
            for g in range(pick(lod, 16, 10)):
                ribbon(m, (cx, 0.0, h - 0.001), TAU * g / pick(lod, 16, 10), 0.105 * sc, 0.0, 0.0, 0.0,
                       0.005 * sc, 1, gill_col, gill_col)
        if spots:
            with m.part("Spots", "Solid", True):
                for _ in range(6):
                    a = m.rng.uniform(0, TAU)
                    rn = m.rng.uniform(0.2, 0.8)
                    sx, sy = cx + rn * 0.1 * sc * math.cos(a), rn * 0.1 * sc * math.sin(a)
                    sz = h + 0.095 * sc * (1 - 0.42 * rn * rn) + 0.002
                    lathe(m, [(sx, sy, sz, 0.0), (sx, sy, sz + 0.004 * sc, 0.011 * sc), (sx, sy, sz + 0.008 * sc, 0.0)],
                          pick(lod, 5, 4), lambda k, s: rgba((0.97, 0.95, 0.90), 0.0))


def mushroom_group(m, lod, top, under, stem_col, gill_col, spots):
    """A group of 3 to 5 mushrooms with bent stems, each with a ring and gills."""
    specs = [(0.0, 0.0, 0.0, 1.0, 0.00), (0.17, 0.08, 1.2, 0.8, 0.03), (-0.12, 0.13, 2.4, 0.62, 0.02),
             (0.06, -0.16, 0.8, 0.7, 0.04), (0.14, -0.12, 1.0, 0.9, 0.02)]
    for x, y, d, sc, bend in specs[:pick(lod, 5, 3)]:
        one_mushroom(m, lod, x, y, d, sc, bend, top, under, stem_col, gill_col, spots)


def mushroom_red(m, lod):
    mushroom_group(m, lod, (0.74, 0.10, 0.07), (0.92, 0.88, 0.80), (0.82, 0.78, 0.66), (0.92, 0.88, 0.80), True)


def mushroom_brown(m, lod):
    mushroom_group(m, lod, (0.42, 0.26, 0.14), (0.55, 0.46, 0.34), (0.82, 0.78, 0.66), (0.35, 0.25, 0.15), False)


def preview_each():
    """One labelled grid with every model alone at LOD0, from above and in front."""
    clear_scene()
    bg, co = setup_render()
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    cols = 6
    for idx, (fn, name) in enumerate(FBX_MODELS):
        x = (idx % cols) * 3.2
        y = -(idx // cols) * 3.2
        m = Model(zlib.crc32(name.encode()))
        with m.frame(x, y, 0.0, 1.0):
            fn(m, 0)
        to_blender(m, name, 0)
        cu = bpy.data.curves.new(name + "_label", "FONT")
        cu.body = name
        cu.size = 0.28
        lab = bpy.data.objects.new(name + "_label", cu)
        sc.collection.objects.link(lab)
        lab.location = (x - 1.3, y - 1.5, 0.0)
    rows = (len(FBX_MODELS) + cols - 1) // cols
    aim(co, ((cols - 1) * 1.6, -(rows - 1) * 1.6 - 20.0, 24.0), ((cols - 1) * 1.6, -(rows - 1) * 1.6 + 0.5, 0.0))
    shoot("preview-each.png")


# ---------------------------------------------------------------- Blender side
FBX_MODELS = [
    (grass_a, "GrassTallA"), (grass_b, "GrassTallB"), (grass_c, "GrassTallC"), (grass_short, "GrassShort"),
    (reeds, "Reeds"), (fern_a, "FernA"), (fern_b, "FernB"), (bush_leafy, "BushLeafy"),
    (bush_berry, "BushBerry"), (flower_tall, "FlowerTall"), (flower_small, "FlowerSmall"), (ivy, "Ivy"),
    (mushroom_brown, "MushroomBrown"), (mushroom_red, "MushroomRed"), (rock_flat, "RockFlat"),
    (rock_mossy_a, "RockMossyA"), (rock_mossy_b, "RockMossyB"), (rock_mossy_c, "RockMossyC"),
    (rock_slab, "RockSlab"), (log_lying, "LogLying"), (branches, "BranchesFallen"), (root_arch, "RootArch"),
    (campfire, "Campfire"), (tent, "Tent"), (crate, "Crate"), (lantern, "Lantern"), (axe, "Axe"),
    (fishing_rod, "FishingRod"), (mug, "Mug"), (basket, "Basket"),
]

MAT = {}


def set_in(node, name, value):
    if name in node.inputs:
        node.inputs[name].default_value = value
    else:
        print("WARN no shader input", name)


def make_materials():
    # Solid: no picture, the colour is the Col vertex colour alone.
    m = bpy.data.materials.new("Solid")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
    set_in(bsdf, "Roughness", 0.85)
    MAT["Solid"] = m
    for name, base, extra in (
        ("Glow", (0.05, 0.02, 0.01, 1.0), {"Emission Color": (1.0, 0.42, 0.10, 1.0), "Emission Strength": 1.6}),
        ("Glass", (0.90, 0.95, 1.0, 1.0), {"Roughness": 0.05, "Transmission Weight": 1.0, "IOR": 1.45}),
    ):
        g = bpy.data.materials.new(name)
        g.use_nodes = True
        gt = g.node_tree
        gt.nodes.clear()
        go = gt.nodes.new("ShaderNodeOutputMaterial")
        gb = gt.nodes.new("ShaderNodeBsdfPrincipled")
        gt.links.new(gb.outputs["BSDF"], go.inputs["Surface"])
        set_in(gb, "Base Color", base)
        for k, v in extra.items():
            set_in(gb, k, v)
        MAT[name] = g


def clear_scene():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)


def to_blender(m, name, lod):
    objs = []
    for sub, p in m.parts.items():
        if not p.f:
            continue
        nm = f"{name}_{sub}_LOD{lod}" if sub else f"{name}_LOD{lod}"
        me = bpy.data.meshes.new(nm)
        me.from_pydata(p.v, [], p.f)
        me.validate()
        me.update()
        ca = me.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="POINT")
        flat = []
        for c in p.c:
            flat.extend(c)
        ca.data.foreach_set("color", flat)
        me.polygons.foreach_set("use_smooth", [p.smooth] * len(me.polygons))
        me.materials.append(MAT[p.mat])
        ob = bpy.data.objects.new(nm, me)
        bpy.context.scene.collection.objects.link(ob)
        objs.append(ob)
    return objs


def tri_count(ob):
    return sum(max(0, len(p.vertices) - 2) for p in ob.data.polygons)


def export(objs, path):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"}, global_scale=1.0,
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
        use_mesh_modifiers=True, mesh_smooth_type="FACE", use_custom_props=False,
        add_leaf_bones=False, bake_anim=False, embed_textures=False, path_mode="AUTO")


# ---------------------------------------------------------------- previews
FIXED = [
    (campfire, 0.0, 0.0, 0.0), (tent, -1.4, -0.9, 0.4), (crate, 1.2, -1.2, 0.2),
    (lantern, 0.45, 0.5, 0.0), (axe, -0.6, 1.0, 0.8), (fishing_rod, 1.0, 1.6, 0.9),
    (mug, 0.3, -0.6, 0.0), (basket, -2.0, 1.9, 0.0), (log_lying, 2.0, 2.0, 0.3),
    (rock_slab, -2.3, -2.3, 0.0), (rock_mossy_a, 2.2, -0.2, 0.1), (rock_mossy_b, -2.6, 0.4, 0.0),
    (rock_mossy_c, 0.6, 2.4, 0.2), (rock_flat, 1.0, -2.3, 0.0), (branches, -1.0, -2.2, 0.0),
    (root_arch, 2.4, -2.5, 0.0),
]
SCATTER = [
    (grass_a, 30), (grass_b, 25), (grass_c, 20), (grass_short, 30), (reeds, 4), (fern_a, 5), (fern_b, 4),
    (bush_leafy, 3), (bush_berry, 2), (flower_tall, 6), (flower_small, 10), (ivy, 2),
    (mushroom_brown, 3), (mushroom_red, 3),
]
# reeds are tall (1.2 to 1.8 m): only two in the square so they do not hide the camp
SCATTER = [(fn, 2 if fn is reeds else n) for fn, n in SCATTER]


def build_square():
    clear_scene()
    rng = random.Random(4242)
    models = {}

    def put(fn, x, y, yaw=0.0, s=1.0):
        m = models.get(fn)
        if m is None:
            m = models[fn] = Model(zlib.crc32(fn.__name__.encode()))
        with m.frame(x, y, yaw, s):
            fn(m, 0)

    put(ground, 0.0, 0.0)
    for fn, x, y, yaw in FIXED:
        put(fn, x, y, yaw)
    for fn, count in SCATTER:
        for _ in range(count):
            put(fn, rng.uniform(-2.9, 2.9), rng.uniform(-2.9, 2.9), rng.uniform(0, TAU), rng.uniform(0.85, 1.15))
    objs = []
    for fn, m in models.items():
        objs += to_blender(m, "sq_" + fn.__name__, 0)
    return objs


def setup_render():
    sc = bpy.context.scene
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            continue
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.render.image_settings.file_format = "PNG"
    sc.render.film_transparent = False
    try:
        sc.view_settings.view_transform = "Standard"
    except TypeError:
        pass
    world = bpy.data.worlds.new("Dusk")
    world.use_nodes = True
    sc.world = world
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.04, 0.06, 0.15, 1.0)
    bg.inputs["Strength"].default_value = 0.5
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 3.0
    sun.color = (1.0, 0.55, 0.25)
    so = bpy.data.objects.new("Sun", sun)
    sc.collection.objects.link(so)
    so.rotation_euler = (math.radians(68), 0.0, math.radians(-35))
    cam = bpy.data.cameras.new("Cam")
    cam.lens = 35
    co = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(co)
    sc.camera = co
    return bg, co


def aim(co, loc, tgt):
    co.location = loc
    d = Vector(tgt) - Vector(loc)
    co.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def shoot(name):
    sc = bpy.context.scene
    sc.render.filepath = os.path.join(OUT, name)
    bpy.ops.render.render(write_still=True)


def silhouette(objs):
    mat = bpy.data.materials.new("Sil")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    for ob in objs:
        ob.data.materials.clear()
        ob.data.materials.append(mat)


def previews(objs):
    bg, co = setup_render()
    aim(co, (3.4, -3.4, 1.65), (-0.4, 0.4, 0.3))
    shoot("preview-square.png")
    aim(co, (1.5, -2.5, 1.65), (0.1, 0.1, 0.3))
    shoot("preview-near.png")
    aim(co, (-10.6, -10.6, 1.65), (0.0, 0.0, 0.4))
    shoot("preview-15m.png")
    silhouette(objs)
    bg.inputs["Color"].default_value = (0.78, 0.80, 0.84, 1.0)
    bg.inputs["Strength"].default_value = 1.0
    shoot("preview-silhouette.png")


def run():
    make_materials()
    for fn, name in FBX_MODELS:
        clear_scene()
        objs = []
        for lod in (0, 1):
            m = Model(zlib.crc32(f"{name}-{lod}".encode()))
            fn(m, lod)
            objs += to_blender(m, name, lod)
        if not objs:
            raise SystemExit(f"{name} produced no geometry")
        export(objs, os.path.join(OUT, name + ".fbx"))
        for ob in objs:
            print("TRIS", ob.name, tri_count(ob))
    objs = build_square()
    previews(objs)
    preview_each()


run()
