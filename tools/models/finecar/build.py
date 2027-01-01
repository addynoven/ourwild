"""The PC's finer old 4x4: today's car with every edge of the body struck off and rounded, and rounder wheels.
Same size, seats, moving parts and pivots.

    tools/models/mac.sh finecar
"""
import math
import os
import sys

import bmesh

HERE = os.path.dirname(os.path.abspath(__file__))
CAR = os.path.join(HERE, "..", "car")
sys.path[:0] = [os.path.join(HERE, "..", "common"), os.path.join(HERE, "..", "..", "common")]
sys.dont_write_bytecode = True
import soft  # noqa: E402

# car/build.py without its run lines
ns = {"__file__": os.path.join(CAR, "build.py"), "__name__": "car_build"}
source = open(ns["__file__"]).read()
source = source[:source.rindex("\nexport()\n")]
assert source.count("assert total < 9000, total") == 1
source = source.replace("assert total < 9000, total", "assert total < 40000, total")
exec(compile(source, ns["__file__"], "exec"), ns)

Part, Vector = ns["Part"], ns["Vector"]
solid, lathe, rod, to_object = Part.solid, Part.lathe, Part.rod, Part.to_object


def rounded_solid(self, points, faces, colour, mat="Solid", vary=0.07):
    thin = min(max(p[i] for p in points) - min(p[i] for p in points) for i in range(3))
    if mat != "Solid" or thin < 0.015:
        return solid(self, points, faces, colour, mat, vary)
    bm = bmesh.new()
    vs = [bm.verts.new(p) for p in points]
    for f in faces:
        bm.faces.new([vs[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(35)]
    big = thin >= 0.1
    bmesh.ops.bevel(bm, geom=edges, offset=min(0.045, thin * 0.3), offset_type="OFFSET", segments=2 if big else 1,
                    profile=0.5, affect="EDGES", clamp_overlap=True)
    bm.verts.index_update()
    new = [v.co.copy() for v in bm.verts]
    made = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    solid(self, new, made, colour, mat, vary * 0.5)


Part.solid = rounded_solid
Part.lathe = lambda self, centre, axis, profile, sides, colour, **kw: lathe(self, centre, axis, profile, sides + 8 if sides >= 12 else sides + 2, colour, **kw)
Part.rod = lambda self, a, b, radius, colour, sides=6, **kw: rod(self, a, b, radius, colour, sides + 4, **kw)


def soft_object(self, materials):
    ob = to_object(self, materials)
    soft.rounded(ob)
    return ob


Part.to_object = soft_object

ns["export"]()
for o in list(ns["bpy"].data.objects):
    ns["bpy"].data.objects.remove(o)
for m in list(ns["bpy"].data.materials):
    ns["bpy"].data.materials.remove(m)
ns["pictures"]()
