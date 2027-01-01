"""The PC's finer ground plants: many thin, softly bent blades with a low skirt round each tuft.

    tools/models/mac.sh finegrass
Same names and heights as tools/models/ground; three steps of detail, into Resources/ModelsFine.
"""
import math
import os
import sys
import zlib

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
GROUND = os.path.join(HERE, "..", "ground")
sys.path[:0] = [GROUND, os.path.join(HERE, "..", "common"), os.path.join(HERE, "..", "..", "common")]
import soft  # noqa: E402

# ground/build.py without its last line, which would build today's
g = {"__file__": os.path.join(GROUND, "build.py"), "__name__": "ground_build"}
source = open(g["__file__"]).read().rstrip()
assert source.endswith("\nrun()")
exec(compile(source[:-len("run()")], g["__file__"], "exec"), g)
TAU = math.tau
ribbon, tube, rgba, cj = g["ribbon"], g["tube"], g["rgba"], g["cj"]

# blades, rows to a blade, width factor: near, middle, far
NEAR = ((1.0, 5, 0.62), (0.42, 3, 1.15), (0.2, 2, 2.0))


def grass(m, lod, count, hmin, hmax, lean, rad, root, tip, skirt, spread=2.6):
    share, k, wide = NEAR[lod]
    with m.part("", "Solid", True):
        for i in range(max(5, int(count * share))):
            a = m.rng.uniform(0, TAU)
            r = rad * math.sqrt(m.rng.random())
            h = m.rng.uniform(hmin * 0.72, hmax)
            sag = h * m.rng.uniform(0.08, 0.32)
            ribbon(m, (r * math.cos(a), r * math.sin(a), 0.0), a + m.rng.uniform(-0.6, 0.6),
                   h * m.rng.uniform(0.03, 0.10), h + sag, lean * m.rng.uniform(0.6, 1.6) + h * 0.12, sag,
                   0.024 * wide * m.rng.uniform(0.75, 1.3), k, root, tip)
        # short blades lying out round the foot: no bare ground between one tuft and the next
        for i in range(int(skirt * share)):
            a = m.rng.uniform(0, TAU)
            r = rad * m.rng.uniform(0.6, spread)
            h = m.rng.uniform(0.07, 0.17)
            ribbon(m, (r * math.cos(a), r * math.sin(a), 0.0), m.rng.uniform(0, TAU), m.rng.uniform(0.02, 0.07), h * 1.3,
                   0.04, h * 0.3, 0.022 * wide, max(2, k - 2), root, tuple(c * 0.8 for c in tip))


def grass_a(m, lod):
    grass(m, lod, 46, 0.55, 0.70, 0.07, 0.14, (0.05, 0.12, 0.04), (0.36, 0.58, 0.16), 34)


def grass_b(m, lod):
    grass(m, lod, 44, 0.80, 1.00, 0.16, 0.17, (0.06, 0.13, 0.04), (0.30, 0.52, 0.14), 32)


def grass_c(m, lod):
    grass(m, lod, 40, 0.90, 1.10, 0.28, 0.20, (0.08, 0.14, 0.05), (0.44, 0.60, 0.20), 32)


def grass_short(m, lod):
    grass(m, lod, 44, 0.18, 0.32, 0.05, 0.26, (0.07, 0.14, 0.04), (0.34, 0.50, 0.15), 60, 3.4)


def fern_a(m, lod):
    g["fern"](m, min(lod, 1), *((9, 7, 0.55, 0.25, 6, 5, 0.13, 0.06) if lod < 2 else (5, 5, 0.55, 0.25, 5, 5, 0.13, 0.07)))


def fern_b(m, lod):
    g["fern"](m, min(lod, 1), *((8, 6, 0.45, 0.40, 7, 6, 0.10, 0.05) if lod < 2 else (4, 4, 0.45, 0.40, 6, 6, 0.10, 0.06)))


def bush(m, lod, berries):
    leaves, k, size = ((62, 3, 1.15), (30, 2, 1.5), (16, 2, 1.9))[lod]
    root, tip = (0.06, 0.17, 0.04), (0.20, 0.40, 0.10)
    with m.part("", "Solid", True):
        for _ in range((4, 3, 0)[lod]):
            a = m.rng.uniform(0, TAU)
            tube(m, [(0.25 * t * math.cos(a), 0.25 * t * math.sin(a), 0.5 * t) for t in (0.0, 0.25, 0.5, 0.75, 1.0)],
                 [0.012, 0.010, 0.008, 0.006, 0.004], (4, 3, 3)[lod], lambda i, s: rgba((0.20, 0.14, 0.07), 0.3))
        for _ in range(leaves):
            a = m.rng.uniform(0, TAU)
            up = m.rng.random()
            r = 0.35 * math.sqrt(m.rng.random()) * (1.0 - 0.45 * up * up)  # a round head, not a drum
            ln = m.rng.uniform(0.11, 0.18) * size
            ribbon(m, (r * math.cos(a), r * math.sin(a), 0.04 + 0.38 * up), a + m.rng.uniform(-0.9, 0.9), ln,
                   ln * m.rng.uniform(0.5, 1.1), 0.0, ln * m.rng.uniform(0.4, 0.9), 0.085 * size, k, root, tip)
    if berries and lod < 2:
        with m.part("Berries", "Solid", True):
            for _ in range((7, 4)[lod]):
                a = m.rng.uniform(0, TAU)
                r = m.rng.uniform(0.2, 0.36)
                bx, by, bz = r * math.cos(a), r * math.sin(a), m.rng.uniform(0.2, 0.4)
                rd = m.rng.uniform(0.020, 0.028)
                prof = [(bx, by, bz - rd, 0.0), (bx, by, bz - 0.7 * rd, 0.75 * rd), (bx, by, bz, rd),
                        (bx, by, bz + 0.7 * rd, 0.75 * rd), (bx, by, bz + rd, 0.0)]
                g["lathe"](m, prof, (5, 4)[lod], lambda kk, s: rgba(cj(m, (0.72, 0.05, 0.05), 0.05), 0.0))


def reeds(m, lod):
    stalks, leaves = ((10, 34), (7, 14), (5, 7))[lod]
    for i in range(stalks):
        a = m.rng.uniform(0, TAU)
        d = 0.42 * math.sqrt(m.rng.random())
        h = m.rng.uniform(1.1, 1.8)
        lean, da = m.rng.uniform(0.04, 0.22), m.rng.uniform(0, TAU)

        def at(t):
            return (d * math.cos(a) + lean * t * t * math.cos(da), d * math.sin(a) + lean * t * t * math.sin(da), h * t)

        with m.part("", "Solid", True):
            rows = (3, 2, 1)[lod]
            tube(m, [at(j / rows) for j in range(rows + 1)], [0.009 * (1 - 0.4 * j / rows) for j in range(rows + 1)], 3,
                 lambda j, s, rows=rows: rgba(cj(m, (0.26, 0.38, 0.14), 0.03), j / rows))
        if i % 3 != 2:
            with m.part("Cattail", "Solid", True):
                x, y, z = at(1.0)
                g["sweep"](m, [(x, y, z - 0.17), (x, y, z - 0.14), (x, y, z - 0.02), (x, y, z + 0.03)], [0.0, 0.020, 0.020, 0.0],
                           (5, 4, 3)[lod], lambda j, s: rgba((0.32, 0.20, 0.10), 0.0))
    with m.part("", "Solid", True):
        for _ in range(leaves):
            a = m.rng.uniform(0, TAU)
            d = 0.48 * math.sqrt(m.rng.random())
            h = m.rng.uniform(0.45, 1.25)
            ribbon(m, (d * math.cos(a), d * math.sin(a), 0.0), a + m.rng.uniform(-1.2, 1.2), 0.04, h * 1.15,
                   m.rng.uniform(0.12, 0.35), h * 0.15, 0.028 * (1, 1.5, 2.2)[lod], (5, 3, 2)[lod], (0.10, 0.20, 0.06), (0.34, 0.48, 0.16))


def ivy(m, lod):
    """Creeping stems with many small three-lobed leaves lying on the ground."""
    vines, leaves = ((6, 10), (4, 7), (3, 4))[lod]
    with m.part("", "Solid", True):
        for _ in range(vines):
            a = m.rng.uniform(0, TAU)
            ln = m.rng.uniform(0.25, 0.48)

            def at(t):
                return (ln * t * math.cos(a) + 0.03 * math.sin(7 * t), ln * t * math.sin(a), 0.01)

            tube(m, [at(t) for t in ((0.0, 0.33, 0.66, 1.0) if lod == 0 else (0.0, 1.0))], 0.004, 3,
                 lambda i, s: rgba((0.12, 0.20, 0.07), 0.5))
            for j in range(leaves):
                x, y, z = at(0.15 + 0.85 * (j + m.rng.random()) / leaves)
                turn = a + m.rng.uniform(-1.5, 1.5)
                for lobe, size in ((0.0, 1.0), (1.15, 0.65), (-1.15, 0.65))[:(3, 2, 1)[lod]]:
                    ribbon(m, (x, y, z + 0.004), turn + lobe, 0.065 * size * (1, 1.2, 1.5)[lod], 0.012, 0.0, 0.006,
                           0.052 * size * (1, 1.25, 1.7)[lod], 2, (0.07, 0.17, 0.04), (0.24, 0.43, 0.12))


OURS = [(ivy, "Ivy"), (reeds, "Reeds"), (grass_a, "GrassTallA"), (grass_b, "GrassTallB"), (grass_c, "GrassTallC"), (grass_short, "GrassShort"),
        (fern_a, "FernA"), (fern_b, "FernB"), (lambda m, lod: bush(m, lod, False), "BushLeafy"),
        (lambda m, lod: bush(m, lod, True), "BushBerry")]


def lit_from_above(ob):
    """A blade lit by its own face goes black or white as it turns; lean its light up and the tuft is one soft thing."""
    me = ob.data
    normals = [Vector(n.vector) for n in me.corner_normals]
    for p in me.polygons:
        face = Vector(p.normal)
        if face.z < 0:
            face = -face
        for i in p.loop_indices:
            normals[i] = (face * 0.35 + Vector((0, 0, 0.65))).normalized()
    me.normals_split_custom_set(normals)


def build(fn, name, lod):
    m = g["Model"](zlib.crc32(f"{name}-{lod}".encode()))
    fn(m, lod)
    obs = g["to_blender"](m, name, lod)
    for ob in obs:
        if "Berries" not in ob.name:
            lit_from_above(ob)
    return obs


g["make_materials"]()
today = {name: fn for fn, name in g["FBX_MODELS"]}
for fn, name in OURS:
    old, new = [], []
    for lod in (0, 1):
        g["clear_scene"]()
        old.append(sum(g["tri_count"](o) for o in build(today[name], name, lod)))
    g["clear_scene"]()
    obs = []
    for lod in range(3):
        parts = build(fn, name, lod)
        new.append(sum(g["tri_count"](o) for o in parts))
        obs += parts
    g["export"](obs, os.path.join(OUT if (OUT := g["OUT"]) else ".", name + ".fbx"))
    print("COUNT", name, "old", old, "new", new)

# today's tufts on the left, the fine ones on the right, the same places
import random  # noqa: E402

g["clear_scene"]()
bg, co = g["setup_render"]()
floor = g["Model"](1)
g["ground"](floor, 0)
g["to_blender"](floor, "floor", 0)
kinds = [("GrassTallA", 12), ("GrassTallB", 9), ("GrassShort", 40), ("FernA", 3), ("FernB", 2), ("BushLeafy", 2), ("BushBerry", 1)]
for side, of in ((-1.55, today), (1.55, {name: fn for fn, name in OURS})):
    rng = random.Random(7)
    for name, many in kinds:
        m = g["Model"](zlib.crc32(name.encode()))
        for _ in range(many):
            with m.frame(side + rng.uniform(-1.3, 1.3), rng.uniform(-2.0, 2.5), rng.uniform(0, TAU), rng.uniform(0.85, 1.15)):
                of[name](m, 0)
        for ob in g["to_blender"](m, f"p{side}{name}", 0):
            if of is not today:
                lit_from_above(ob)
g["aim"](co, (0.0, -5.4, 1.65), (0.0, 0.2, 0.2))
g["shoot"]("preview-old-new.png")
g["aim"](co, (1.9, -2.7, 1.1), (1.4, -0.3, 0.2))
g["shoot"]("preview-near.png")
