"""The PC's finer forest: same names, heights and footprints as tools/models/trees, smooth and richer.

    tools/models/mac.sh finetrees
Writes into Resources/ModelsFine. The trees part's own code does the exporting, far pictures and previews.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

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
for name, old in OLD.items():
    new = [soft.count(o) for o in bpy.data.objects if o.name.startswith(name + "_LOD")]
    print("COUNT", name, "old", old, "new(LOD0.. as exported)", new)
