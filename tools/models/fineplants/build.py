"""The PC's finer flowers, moss patch and mushrooms; same names as tools/models/plants, into Resources/ModelsFine.

    tools/models/mac.sh fineplants
A flower model is a dense clump that stands among blades of grass; the moss patch is one cushion with a torn rim
lying on the ground; the mushrooms are the plants part's own, bigger, brighter and smooth, to be found from 6 m.
"""
import math
import os
import sys

import bpy
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
PLANTS = os.path.join(HERE, "..", "plants")
sys.path[:0] = [PLANTS, os.path.join(HERE, "..", "common"), os.path.join(HERE, "..", "..", "common")]
import soft  # noqa: E402

ns = {"__file__": os.path.join(PLANTS, "build.py"), "__name__": "plants_build"}
source = open(ns["__file__"]).read().rstrip()
assert source.endswith("export()\npreviews()")
exec(compile(source[:-len("export()\npreviews()")], ns["__file__"], "exec"), ns)
TAU, UP, polar, rgba, mix, k = ns["TAU"], ns["UP"], ns["polar"], ns["rgba"], ns["mix"], ns["k"]
today_build, today_object = ns["build"], ns["to_object"]


def blade(m, foot, a, h, lean, w, root, tip, rows=3):
    """A bent blade as one-sided faces (the game draws both sides)."""
    side = polar(a + math.pi / 2, w / 2)
    prev = [foot - side, foot + side]
    for i in range(1, rows + 1):
        t = i / rows
        c = foot + polar(a, lean * t * t) + UP * h * (t - 0.18 * t * t) / 0.82
        col = rgba(mix(root, tip, t), t * 0.8)
        low = rgba(mix(root, tip, (i - 1) / rows), (i - 1) / rows * 0.8)
        if i < rows:
            new = [c - side * (1 - t), c + side * (1 - t)]
            m.face([prev[0], prev[1], new[1], new[0]], [low, low, col, col], UP)
            prev = new
        else:
            m.face([prev[0], prev[1], c], [low, low, col], UP)


def among_grass(m, lod, count, rad, h):
    for _ in range(max(6, int(count * (1, 0.45, 0.2)[lod]))):
        foot = polar(m.rng.uniform(0, TAU), rad * math.sqrt(m.rng.random()))
        blade(m, foot, m.rng.uniform(0, TAU), h * m.rng.uniform(0.6, 1.25), h * m.rng.uniform(0.15, 0.6),
              0.016 * (1, 1.6, 2.6)[lod], (0.05, 0.12, 0.04), (0.28, 0.50, 0.14), (3, 2, 1)[lod])


def head_disc(m, c, n, r, col, centre, wind, tilt, cup=0.12):
    """Petals round a middle, one face each."""
    for i in range(n):
        a = TAU * i / n
        h = math.pi / n * 1.25

        def p(aa, rr, z):
            q = polar(aa, rr, z)
            q.z += q.x * tilt[0] + q.y * tilt[1]
            return c + q

        m.face([p(a - h, r * 0.18, 0), p(a - h * 0.5, r, r * cup), p(a + h * 0.5, r, r * cup), p(a + h, r * 0.18, 0)],
               rgba(col, wind), UP)
    if centre:
        ring = [c + polar(TAU * i / 5, r * 0.3, 0.004) for i in range(5)]
        for i in range(5):
            m.face([ring[i], ring[(i + 1) % 5], c + UP * (r * 0.22)], rgba(centre, wind), UP)


def clump_of(m, lod, stems, rad, height, head, grass, grass_h):
    """`stems` flowers in natural disorder: thick in the middle, the outer ones lower and leaning out."""
    n = max(3, int(stems * (1, 0.6, 0.35)[lod]))
    for i in range(n):
        a = i * 2.39996 + m.rng.uniform(-0.5, 0.5)
        r = rad * math.sqrt((i + 0.3) / n) * m.rng.uniform(0.7, 1.25)
        h = height * (1.08 - 0.4 * r / (rad * 1.25)) * m.rng.uniform(0.8, 1.08)
        foot = polar(a, r)
        top = foot + polar(a, h * m.rng.uniform(0.05, 0.22)) + UP * h
        bend = foot.lerp(top, 0.5) - polar(a, h * 0.05)
        green = (0.09, 0.21, 0.06)
        w = 0.008 * (1, 1.5, 2.2)[lod]
        side = polar(a + math.pi / 2, w / 2)
        for p, q, s, t in ((foot, bend, 1.0, 0.8), (bend, top, 0.8, 0.5)):
            m.face([p - side * s, p + side * s, q + side * t, q - side * t], rgba(green, 0.4), UP)
        if lod == 0:
            blade(m, foot, a + m.rng.uniform(-1.5, 1.5), h * 0.45, h * 0.35, 0.035, (0.05, 0.15, 0.05), (0.14, 0.32, 0.09), 2)
        head(m, lod, top, a, i)
    among_grass(m, lod, grass, rad * 1.5, grass_h)


def flower_white(m, lod):
    def head(m, lod, top, a, i):
        head_disc(m, top, (8, 6, 4)[lod], 0.045 * (1, 1.15, 1.5)[lod], (0.88, 0.88, 0.82), (0.90, 0.55, 0.02) if lod == 0 else None,
                  0.8, (-math.cos(a) * 0.35, -math.sin(a) * 0.35 - 0.2))

    clump_of(m, lod, 17, 0.20, 0.27, head, 30, 0.22)


def flower_small(m, lod):
    def head(m, lod, top, a, i):
        head_disc(m, top, (5, 5, 4)[lod], 0.034 * (1, 1.2, 1.6)[lod], (0.97, 0.70, 0.02), (0.60, 0.28, 0.01) if lod == 0 else None,
                  0.6, (-math.cos(a) * 0.3, -math.sin(a) * 0.3), 0.4)

    clump_of(m, lod, 22, 0.22, 0.24, head, 34, 0.17)


def flower_blue(m, lod):
    def head(m, lod, top, a, i):
        low, high = rgba((0.09, 0.12, 0.50), 0.8), rgba((0.26, 0.38, 0.98), 0.85)
        for j in range((2, 2, 1)[lod]):
            aa = a + j * 2.4
            crown = top + polar(aa, 0.030 + 0.018 * j) - UP * (0.008 + 0.075 * j)
            m.face([top - UP * 0.075 * j, crown - polar(aa + 1.57, 0.005), crown + polar(aa + 1.57, 0.005)], low, UP)
            n = (5, 4, 3)[lod]
            r = 0.027 * (1, 1.25, 1.9)[lod]
            mid = [crown + polar(TAU * q / n + aa, r * 0.78, -r * 0.6) for q in range(n)]
            rim = [crown + polar(TAU * (q + 0.5) / n + aa, r * 1.25, -r * 1.75) for q in range(n)]
            for q in range(n):
                q2 = (q + 1) % n
                out = polar(TAU * (q + 0.5) / n + aa, 1.0, 0.8)
                m.face([crown, mid[q], mid[q2]], [low, high, high], out)
                m.face([mid[q], rim[q], mid[q2]], high, out)

    clump_of(m, lod, 13, 0.16, 0.42, head, 30, 0.28)


def flower_tall(m, lod):
    def head(m, lod, top, a, i):
        col = (0.26, 0.08, 0.62) if i % 3 else (0.55, 0.18, 0.56)
        tiers, n = ((6, 4), (4, 3), (2, 3))[lod]
        for t in range(tiers):
            f = t / tiers
            at = top - UP * 0.23 * (1 - f)
            r = 0.050 * (1 - 0.68 * f) * (1, 1.25, 1.7)[lod]
            c = mix(col, (0.66, 0.48, 0.85), f)
            for q in range(n):
                aa = TAU * q / n + t * 0.8
                out = polar(aa, r, 0.008)
                side = polar(aa + 1.57, r * 0.55)
                m.face([at + UP * 0.012, at + out * 0.65 + side, at + out + UP * 0.012, at + out * 0.65 - side],
                       [rgba(k(c, 0.7), f), rgba(c, f), rgba(k(c, 1.25), f), rgba(c, f)], polar(aa, 0.5, 1.0))
        spike = [top + polar(TAU * q / 3, 0.012, -0.01) for q in range(3)]
        for q in range(3):
            m.face([spike[q], spike[(q + 1) % 3], top + UP * 0.045], rgba((0.66, 0.48, 0.85), 0.9), polar(TAU * (q + 0.5) / 3, 1.0, 0.5))

    clump_of(m, lod, 9, 0.18, 0.66, head, 30, 0.34)


def moss_patch(m, lod):
    """One low lumpy cushion: its rim torn, thinning to nothing on the ground."""
    deep, mid, light = (0.035, 0.080, 0.015), (0.09, 0.19, 0.025), (0.22, 0.34, 0.05)
    humps = [(0.0, 0.0, 0.27, 0.115), (0.24, 0.10, 0.15, 0.08), (-0.21, 0.13, 0.15, 0.07), (-0.07, -0.20, 0.17, 0.075),
             (0.20, -0.16, 0.11, 0.05)]

    def height(p):
        best = 0.0
        for x, y, r, h in humps:
            d = ((p.x - x) ** 2 + (p.y - y) ** 2) / (r * r * 1.3)
            if d < 1:
                best = max(best, h * (1 - d) ** 0.6)
        return best * (1 + 0.28 * noise.noise(p * 14.0))

    def value(c):
        p = c[0]
        cover = max(1 - ((p.x - x) ** 2 + (p.y - y) ** 2) / (r * r * 1.45) for x, y, r, _ in humps)
        return cover + 0.34 * noise.noise(p * 11.0) + 0.22 * noise.noise(p * 27.0) - 0.08

    def emit(corners, values):
        pts, cols = [], []
        for (p,), v in zip(corners, values):
            h = height(p) * min(1.0, v * 2.2)
            pts.append(Vector((p.x, p.y, 0.003 + h)))
            t = min(1.0, h / 0.10) + 0.25 * noise.noise(p * 22.0)
            cols.append(rgba(mix(deep, mid, t * 2) if t < 0.5 else mix(mid, light, t * 2 - 1)))
        for i in range(1, len(pts) - 1):
            m.face([pts[0], pts[i], pts[i + 1]], [cols[0], cols[i], cols[i + 1]], UP, True)

    m.group()
    n, half = 5, 0.46
    for i in range(n):
        for j in range(n):
            a, b, c, d = [(Vector((-half + 2 * half * x / n, -half + 2 * half * y / n, 0)),) for x, y in
                          ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))]
            for tri in ((a, b, c), (a, c, d)):
                soft.torn(tri, value, (0.085, 0.14, 0.3)[lod], emit, (6, 4, 2)[lod])


# ---------------------------------------------------------------- mushrooms
MUSHROOM = [False]
plain_face, plain_cap = ns["M"].face, ns["cap_stem"]


def face(self, pts, cols, want=None, smooth=False):
    if MUSHROOM[0]:
        many = isinstance(cols[0], (tuple, list))
        lit = []
        for c in (cols if many else [cols]):
            leaf = c[1] > c[0] * 1.5 and c[1] > c[2]
            lit.append(c if leaf else (min(0.97, c[0] * 1.4 + 0.015), min(0.94, c[1] * 1.4 + 0.012), min(0.9, c[2] * 1.3 + 0.008), c[3]))
        cols = lit if many else lit[0]
    plain_face(self, pts, cols, want, smooth or MUSHROOM[0])


def cap_stem(m, lod, H, lean, stem_prof, cap_prof, cap_cols, under_z, under_cols, stem_col, sides=16, wave=0.0, gill=0.008):
    return plain_cap(m, lod, H, lean, stem_prof, cap_prof, cap_cols, under_z, under_cols, stem_col, min(sides, 12), wave, gill)


ns["M"].face = face
ns["cap_stem"] = cap_stem


def bigger(fn):
    def made(m, lod):
        MUSHROOM[0] = True
        with m.at(0, 0, 0, 0, 1.7):
            fn(m, min(lod, 1))
        MUSHROOM[0] = False

    return made


OURS = [(flower_white, "FlowerWhite"), (flower_small, "FlowerSmall"), (flower_blue, "FlowerBlue"), (flower_tall, "FlowerTall"),
        (moss_patch, "MossPatch")]
SHROOMS = [(bigger(fn), name) for fn, name in ns["SMALL"]]


def thinned(ob, ratio):
    mod = ob.modifiers.new("fewer", "DECIMATE")
    mod.ratio = ratio
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    ob.modifiers.clear()
    ob.data = me
    return ob


def lit_from_above(ob):
    me = ob.data
    normals = [Vector(n.vector) for n in me.corner_normals]
    for p in me.polygons:
        n = Vector(p.normal)
        if n.z < 0:
            n = -n
        for i in p.loop_indices:
            normals[i] = (n * 0.45 + UP * 0.55).normalized()
    me.normals_split_custom_set(normals)


def to_object(m, name):
    ob = today_object(m, name)
    own = name.removeprefix("p_").split("_LOD")[0]
    if own.startswith("Mushroom"):
        if name.endswith("_LOD2"):
            thinned(ob, 0.5)
        soft.smooth(ob, 62.0)
    elif own.startswith("Flower"):
        lit_from_above(ob)
    else:
        soft.smooth(ob, 80.0)
    return ob


def triangles(fn, name, lods):
    ns["clear"]()
    return [soft.count(today_object(today_build(fn, name, lod), "c%d" % lod)) for lod in range(lods)]


names = {name for _, name in OURS + SHROOMS}
today = {name: fn for fn, name in ns["ALL"]}
ns["M"].face = plain_face
ns["cap_stem"] = plain_cap
OLD = {name: triangles(today[name], name, 2) for name in sorted(names)}
ns["M"].face, ns["cap_stem"] = face, cap_stem
ns["ALL"] = OURS + SHROOMS
ns["BIG"] = ns["ALL"]
ns["to_object"] = to_object
ns["export"]()
for fn, name in ns["ALL"]:
    ns["clear"]()
    print("COUNT", name, "old", OLD[name], "new", [soft.count(to_object(today_build(fn, name, lod), "%s_LOD%d" % (name, lod))) for lod in range(3)])

# pictures: the clumps close by, the mushrooms from 6 m at eye height among short grass
ns["clear"]()
bg, co = ns["setup"]()
ns["ground_mesh"](60)
for i, (fn, name) in enumerate(OURS):
    ns["put"](fn, name, (i - 2) * 0.75, 0.0, i)
ns["shot"](co, bg, "preview-flowers.png", (0, -2.6, 1.3), (0, 0, 0.15), 45)
ns["clear"]()
bg, co = ns["setup"]()
ns["ground_mesh"](60)
for i, (fn, name) in enumerate(SHROOMS):
    ns["put"](fn, name, (i - 3) * 0.8, (i % 2) * 0.6, i)
for i in range(60):
    turf = ns["M"](i)
    among_grass(turf, 0, 14, 0.25, 0.2)
    ob = today_object(turf, "turf%d" % i)
    ob.location = (((i * 2.39996) % 6.0) - 3.0, ((i * 1.31) % 2.6) - 1.0, 0)
ns["shot"](co, bg, "preview-mushrooms-6m.png", (0, -6.0, 1.65), (0, 0.2, 0.1), 40)
ns["shot"](co, bg, "preview-mushrooms-near.png", (0.5, -2.2, 1.0), (0.2, 0.2, 0.1), 45)
