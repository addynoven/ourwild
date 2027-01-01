"""The PC's finer forest: same names, heights and footprints as tools/models/trees, smooth and richer.

    tools/models/mac.sh finetrees
Writes into Resources/ModelsFine. The trees part's own code does the exporting, far pictures and previews.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
TREES = os.path.join(HERE, "..", "trees")
sys.path[:0] = [TREES, HERE, os.path.join(HERE, "..", "common"), os.path.join(HERE, "..", "..", "common")]
import pines  # noqa: E402
import shapes  # noqa: E402
import soft  # noqa: E402

# today's counts, before anything is replaced
OLD = {name: [m.tris() for m in make()] for name, make in shapes.all_models().items()}

pines.install(shapes)

# trees/build.py without its last line, which would build today's forest
ns = {"__file__": os.path.join(TREES, "build.py"), "__name__": "trees_build"}
source = open(ns["__file__"]).read().rstrip()
assert source.endswith("main()")
exec(compile(source[:-len("main()")], ns["__file__"], "exec"), ns)
plain = ns["to_object"]


def to_object(name, mesh, mats):
    ob = plain(name, mesh, mats)
    if not name.endswith("_LOD3"):
        soft.smooth(ob, 75.0)
        soft_crown(ob)
    return ob


def soft_crown(ob):
    """Leaf cards lit as one round crown: their normals lean out from the trunk and up."""
    me = ob.data
    normals = [Vector(n.vector) for n in me.corner_normals]
    changed = False
    for p in me.polygons:
        if p.material_index != shapes.LEAF:
            continue
        face = Vector(p.normal)
        if face.z < 0:
            face = -face
        for i in p.loop_indices:
            co = me.vertices[me.loops[i].vertex_index].co
            out = Vector((co.x, co.y, 0))
            if out.length > 1e-4:
                out.normalize()
            normals[i] = (face * 0.35 + out * 0.45 + shapes.UP * 0.4).normalized()
            changed = True
    if changed:
        me.normals_split_custom_set(normals)


ns["to_object"] = to_object
ns["main"]()


def loose(ob):
    """How many parts of leaf faces there are, and how many of them touch no wood."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.01)
    bm.faces.ensure_lookup_table()
    wood = BVHTree.FromBMesh(bm)
    solid = [f for f in bm.faces if f.material_index != shapes.LEAF]
    trunk = BVHTree.FromPolygons([v.co.copy() for f in solid for v in f.verts],
                                 [list(range(i, i + len(f.verts))) for i, f in zip(starts(solid), solid)])
    seen, parts, free = set(), 0, 0
    for face in bm.faces:
        if face.material_index != shapes.LEAF or face in seen:
            continue
        stack, near = [face], 1e9
        seen.add(face)
        while stack:
            f = stack.pop()
            for v in f.verts:
                near = min(near, trunk.find_nearest(v.co)[3])
                for g in v.link_faces:
                    if g not in seen and g.material_index == shapes.LEAF:
                        seen.add(g)
                        stack.append(g)
        parts += 1
        free += near > 0.4
    bm.free()
    return parts, free


def starts(faces):
    at = 0
    for f in faces:
        yield at
        at += len(f.verts)


for name in pines.PINES:
    for lod in range(3):
        parts, free = loose(bpy.data.objects["%s_LOD%d" % (name, lod)])
        print("PARTS", name, "LOD%d" % lod, "leaf parts", parts, "touching no wood", free)
for name, old in OLD.items():
    new = [soft.count(o) for o in bpy.data.objects if o.name.startswith(name + "_LOD")]
    print("COUNT", name, "old", old, "new(LOD0.. as exported)", new)


# the near pines against a flat bright sky: from four sides, from under them at 3 and 10 m, and a bough before the eye
preview = ns["preview"]
black = preview.materials(bpy.data.images["TreesLeaves.png"] if "TreesLeaves.png" in bpy.data.images
                          else bpy.data.images["TreesLeaves"], black=True)
preview.setup()
preview.world((0.80, 0.78, 0.74), (0.62, 0.70, 0.82))
for name in ("PineTallA", "PineTallC", "PineYoungA"):
    ob = bpy.data.objects[name + "_LOD0"]
    high = max(v.co.z for v in ob.data.vertices)
    crown = high * (0.12 if "Young" in name else 0.34)
    preview.clear()
    for i in range(4):
        preview.stand(ob, black, ((i - 1.5) * high * 0.33, 0, 0), i * math.pi / 2)
    preview.camera((0, -300, high / 2), (0, 0, high / 2), ortho=high * 1.36)
    preview.shot(os.path.join(ns["OUT"], "preview-check-%s-sides.png" % name), 1600, 1300)
    preview.clear()
    preview.stand(ob, black, (0, 0, 0))
    for far in (3, 10):
        preview.camera((0, -far, 1.65), (0, 0, max(1.8, crown * 1.15)), 18)
        preview.shot(os.path.join(ns["OUT"], "preview-check-%s-below%dm.png" % (name, far)), 1280, 960)
    if "Young" not in name:
        reach = max(v.co.x for v in ob.data.vertices)
        preview.camera((reach + 3, -2, crown + 1), (0, 0, crown + 2.5), 24)
        preview.shot(os.path.join(ns["OUT"], "preview-check-%s-bough.png" % name), 1280, 960)
