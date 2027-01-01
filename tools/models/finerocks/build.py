"""The PC's finer rocks: the same masses, seeds and sizes as tools/models/plants, with worn round edges.

    tools/models/mac.sh finerocks
Writes the six small rocks, the three boulders and the two cliff blocks into Resources/ModelsFine.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
PLANTS = os.path.join(HERE, "..", "plants")
sys.path[:0] = [PLANTS, os.path.join(HERE, "..", "common"), os.path.join(HERE, "..", "..", "common")]
import rocks  # noqa: E402
import soft  # noqa: E402

# plants/build.py without its last two lines, which would build today's plants
ns = {"__file__": os.path.join(PLANTS, "build.py"), "__name__": "plants_build"}
source = open(ns["__file__"]).read().rstrip()
assert source.endswith("export()\npreviews()")
exec(compile(source[:-len("export()\npreviews()")], ns["__file__"], "exec"), ns)

ALL, BIG = ns["STONES"] + ns["BIG"], ns["BIG"]


def triangles(name):
    return [soft.count(ns["to_object"](ns["build"](fn, n, lod), "old")) for fn, n in ALL if n == name
            for lod in range(3 if (fn, n) in BIG else 2)]


OLD = {name: triangles(name) for _, name in ALL}


def box(ob):
    return [(min(v.co[i] for v in ob.data.vertices), max(v.co[i] for v in ob.data.vertices)) for i in range(3)]


# the fine rock is stretched back to exactly the width, depth and top of today's: what one bumps into stays true
WANT = {name: box(ns["to_object"](ns["build"](fn, name, 0), "want")) for fn, name in ALL}
FIT = {}


def fit(ob, name):
    if name not in FIT:
        got = box(ob)
        FIT[name] = [(WANT[name][i][1] - WANT[name][i][0]) / (got[i][1] - got[i][0]) for i in (0, 1)] + [WANT[name][2][1] / got[2][1]]
    for v in ob.data.vertices:
        for i in range(3):
            v.co[i] *= FIT[name][i]
    ob.data.update()
    return ob


def weathered(bm, lod, size, seed):
    """The sharp mass remade as one worn stone: an even skin, softened, gently uneven, then thinned out again."""
    me = bpy.data.meshes.new("raw")
    bm.to_mesh(me)
    ob = bpy.data.objects.new("raw", me)
    bpy.context.scene.collection.objects.link(ob)
    remesh = ob.modifiers.new("skin", "REMESH")
    remesh.mode, remesh.voxel_size = "VOXEL", max(size * 0.065, 0.012)
    soften = ob.modifiers.new("worn", "SMOOTH")
    soften.factor, soften.iterations = 0.6, (9, 7)[lod]
    out = bmesh.new()
    out.from_object(ob, bpy.context.evaluated_depsgraph_get())
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(me)
    out.normal_update()
    off = Vector((seed * 7.31, seed * 3.17, seed * 1.93))
    moves = [v.normal * size * (0.085 * noise.noise(v.co / (size * 0.8) + off) + 0.025 * noise.noise(v.co / (size * 0.27) + off))
             for v in out.verts]
    for v, d in zip(out.verts, moves):
        v.co += d
    bmesh.ops.triangulate(out, faces=out.faces[:])
    area = sum(f.calc_area() for f in out.faces)
    edge = max(size * (0.17, 0.34)[lod] * (1.12 if size > 1.8 else 2.55 if size < 0.7 else 1.0), 0.028)
    want = max(40, int(area / (edge * edge * 0.43)))
    me = bpy.data.meshes.new("thin")
    out.to_mesh(me)
    out.free()
    ob = bpy.data.objects.new("thin", me)
    bpy.context.scene.collection.objects.link(ob)
    thin = ob.modifiers.new("fewer", "DECIMATE")
    thin.ratio = min(1.0, want / max(1, len(me.polygons)))
    out = bmesh.new()
    out.from_object(ob, bpy.context.evaluated_depsgraph_get())
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(me)
    for f in out.faces:
        f.material_index = rocks.PLAIN
    return out


def piece(m, lod, poly, size, ground, seed, amount=0.5, crack=None, tall=1.0, tone=1.0):
    """As rocks.piece, but the mass is weathered round instead of chamfered."""
    bm = bmesh.new()
    seen = {}
    for pts, kind in poly:
        vs = []
        for p in pts:
            key = (round(p.x, 3), round(p.y, 3), round(p.z, 3))
            if key not in seen:
                seen[key] = bm.verts.new(p)
            if seen[key] not in vs:
                vs.append(seen[key])
        if len(vs) > 2 and bm.faces.get(vs) is None:
            bm.faces.new(vs).material_index = kind
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=size * 0.045)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    if lod < 2 and bm.faces:
        raw, bm = bm, weathered(bm, lod, size, seed)
        raw.free()
    else:
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bm.normal_update()

    faces, corner_normals = [], []
    for f in bm.faces:
        pts = [v.co.copy() for v in f.verts]
        normal = f.normal.copy()
        if max(p.z for p in pts) < ground + 0.02 or (normal.z < -0.85 and sum(p.z for p in pts) / len(pts) < ground + size * 0.1):
            continue
        faces.append((pts, normal, f.material_index))
        corner_normals.append([v.normal.copy() for v in f.verts])
    bm.free()

    m.group()
    for (pts, normal, kind), around in zip(faces, corner_normals):
        cols = []
        for p, n in zip(pts, around):
            # colour by the corner, not the face: shade runs over the round without steps
            t = max(0.0, min(1.0, (m.mat @ p).z / tall))
            base = rocks._mix(rocks.STONE, rocks.TOPS, (n.z - 0.15) * 1.25)
            shade = 1.0 + 0.07 * math.sin(p.x * 5.1 / max(size, 0.2) + seed) * math.sin((p.y + p.z) * 4.3 / max(size, 0.2))
            f = tone * shade
            cols.append(rocks._rgba(rocks._mix(rocks.FOOT, base, 0.2 + 0.8 * t ** 0.6), f))
        m.face(pts, cols, normal)
    if amount > 0:
        moss(m, lod, faces, corner_normals, size, ground, seed, amount, crack)


# deeper than today's three greens (rocks.MOSS_*), which from close by read as one yellow sheet
DEEP, MID, LIGHT = (0.010, 0.032, 0.010), (0.026, 0.072, 0.015), (0.064, 0.128, 0.022)


def moss_colour(p, off, v):
    """Broad patches with small dark and light cushions in them; darker where the skin thins out at the rim."""
    t = 0.5 + 0.75 * noise.noise(p * 1.7 + off) + 0.5 * noise.noise(p * 5.5 - off) + 0.25 * noise.noise(p * 15.0 + off)
    t = max(0.0, min(1.0, t - max(0.0, 0.25 - v) * 1.2))
    return rocks._mix(DEEP, MID, t * 2) if t < 0.5 else rocks._mix(MID, LIGHT, t * 2 - 1)


def moss(m, lod, faces, around, size, ground, seed, amount, crack):
    """Moss as a skin cut along a wandering line: it thickens from nothing at its torn rim, so it lies on the stone."""
    s = max(size, 0.25)
    ns_ = min(s, 1.0)
    off = Vector((seed * 2.7, seed * 5.1, seed * 3.3))
    # a boulder's rim is cut fine: one stands beside it, and a hand's width already reads as a tooth there. The
    # small stones are drawn in hundreds and the cliff blocks are huge: they keep the coarser cut
    if BOULDER:
        edge = 0.085 * (1, 2.6, 6)[lod]
    else:
        edge = max(0.05, min(s * (0.3 if size < 0.7 else 0.17), 0.36)) * (1, 2.1, 5)[lod]
    thick = max(0.008, min(s * 0.026, 0.05))

    def value(c):
        p, n = c
        if p.z < ground + s * 0.2:
            return -1.0
        q = p / ns_ + off
        v = 0.55 * noise.noise(q * 1.3) + 0.38 * noise.noise(q * 3.6)
        if lod < 2:
            # tufts and bites along the rim, in metres whatever the rock's size
            v += 0.24 * noise.noise(p * 6.5 + off) + (0.2 * noise.noise(p * 14.0 - off) if lod == 0 else 0.0)
        v += (n.normalized().z - 0.74) * 2.4 + (amount - 0.55) * 1.6
        if crack is not None and abs(crack[0].dot(p - crack[1])) < crack[2] * 1.3:
            v += 0.5
        return v

    def emit(corners, values):
        pts, cols = [], []
        for (p, n), v in zip(corners, values):
            lump = 0.75 + 0.55 * noise.noise(p * 7.0 + off)
            pts.append(p + n.normalized() * (0.004 + thick * min(1.0, v * 2.5) * lump))
            cols.append(rocks._rgba(moss_colour(p, off, v)))
        for i in range(1, len(pts) - 1):
            m.face([pts[0], pts[i], pts[i + 1]], [cols[0], cols[i], cols[i + 1]], corners[0][1])

    m.group()
    for (pts, normal, _), vn in zip(faces, around):
        # steep faces too, so the rim is where value() says and never a face's straight side
        if max(n.z for n in vn) > -0.15:
            soft.torn(tuple(zip(pts, vn)), value, edge, emit, ((7, 4, 1) if BOULDER else (5, 3, 1))[lod])


rocks.piece = piece
BOULDER = False
build_rock = ns["build"]


def build(fn, name, lod):
    global BOULDER
    BOULDER = name.startswith("Boulder")
    return build_rock(fn, name, lod)


build.fit = build_rock.fit  # plants/build.py keeps its fit on the name
ns["build"] = build
plain_face = ns["M"].face
MOSSES = {tuple(round(x, 4) for x in c) for c in (rocks.MOSS_D, rocks.MOSS_M, rocks.MOSS_L)}


def face(self, pts, cols, want=None, smooth=False):
    """Everything smooth; moss shades by where it is, not triangle by triangle."""
    one = cols[0] if isinstance(cols[0], (tuple, list)) else cols
    if tuple(round(x, 4) for x in one[:3]) in MOSSES:
        cols = []
        for p in pts:
            t = 0.5 + 0.32 * math.sin(p[0] * 7.0 + p[2] * 3.0) * math.sin(p[1] * 6.0) + 0.2 * math.sin((p[0] + p[1] + p[2]) * 19.0)
            c = rocks._mix(DEEP, MID, t * 2) if t < 0.5 else rocks._mix(MID, LIGHT, t * 2 - 1)
            cols.append(rocks._rgba(c))
    plain_face(self, pts, cols, want, True)


ns["M"].face = face
plain = ns["to_object"]

def to_object(m, name):
    ob = plain(m, name)
    own = name.removeprefix("p_").split("_LOD")[0]
    return soft.rounded(fit(ob, own) if own in WANT else ob)


ns["to_object"] = to_object

# every rock in three steps
ns["ALL"], ns["BIG"] = ALL, ALL
ns["export"]()
for o in bpy.data.objects:
    o.select_set(False)
for name, old in OLD.items():
    new = [soft.count(ns["to_object"](ns["build"](fn, n, lod), "new")) for fn, n in ALL if n == name for lod in range(3)]
    print("COUNT", name, "old", old, "new", new)
ns["BIG"] = BIG
ns["clear"]()
bg, co = ns["setup"]()
ns["ground_mesh"](300)
ns["rock_shots"](co, bg)
