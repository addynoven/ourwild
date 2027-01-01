"""The PC's finer ruins: the same walls, stone by stone, with every edge worn round.

    tools/models/mac.sh fineruins
The ruins part draws the same random numbers here, so each stone lies where it lies today. The plans (collision) are
the ruins part's own and are not copied.
"""
import os
import sys

import bmesh
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
RUINS = os.path.join(HERE, "..", "ruins")
sys.path[:0] = [RUINS, os.path.join(HERE, "..", "common"), os.path.join(HERE, "..", "..", "common")]
import geo  # noqa: E402
import kit  # noqa: E402
import places  # noqa: E402
import soft  # noqa: E402

LOD = [0]


def emit(model, bm, col, mat, centre, wind):
    for f in bm.faces:
        model.face([tuple(v.co) for v in f.verts], col, mat, centre, wind)
    bm.free()


def worn(bm, width, segments):
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=width, offset_type="OFFSET", segments=segments, profile=0.5,
                    affect="EDGES", clamp_overlap=True)


plain_hexa = geo.Model.hexa


def hexa(self, c, col, mat="Solid", skip=(), wind=0.0):
    """A stone or timber with its edges worn off; far away it stays the plain block."""
    sides = [((c[(1, j, k)][0] - c[(0, j, k)][0]) ** 2 + (c[(1, j, k)][1] - c[(0, j, k)][1]) ** 2 + (c[(1, j, k)][2] - c[(0, j, k)][2]) ** 2) ** 0.5
             for j in (0, 1) for k in (0, 1)]
    other = [sum((c[(i, 1, k)][a] - c[(i, 0, k)][a]) ** 2 for a in range(3)) ** 0.5 for i in (0, 1) for k in (0, 1)]
    third = [sum((c[(i, j, 1)][a] - c[(i, j, 0)][a]) ** 2 for a in range(3)) ** 0.5 for i in (0, 1) for j in (0, 1)]
    least = min(sum(sides), sum(other), sum(third)) / 4
    if LOD[0] > 1 or mat != "Solid" or least < 0.09:
        return plain_hexa(self, c, col, mat, skip, wind)
    bm = bmesh.new()
    v = {key: bm.verts.new(p) for key, p in c.items()}
    ring = ((0, 0), (1, 0), (1, 1), (0, 1))
    for axis in range(3):
        others = [a for a in range(3) if a != axis]
        for side in (0, 1):
            corners = []
            for a, b in ring:
                key = [0, 0, 0]
                key[axis], key[others[0]], key[others[1]] = side, a, b
                corners.append(v[tuple(key)])
            bm.faces.new(corners)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    worn(bm, min(least * 0.3, 0.11), 1)
    centre = tuple(sum(p[a] for p in c.values()) / 8 for a in range(3))
    emit(self, bm, col, mat, centre, wind)


plain_rock = kit.rock


def rock(m, c, r, col=None, squash=0.7, lod=0):
    """The same boulder, its points wrapped in a skin and worn round."""
    caught = geo.Model()
    plain_rock(caught, c, r, col, squash, lod)  # draws the same numbers as today's
    if not caught.faces:
        return
    colour = caught.faces[0][1]
    points = list({tuple(round(x, 4) for x in p) for f in caught.faces for p in f[0]})
    bm = bmesh.new()
    for p in points:
        bm.verts.new(p)
    hull = bmesh.ops.convex_hull(bm, input=bm.verts[:])
    bmesh.ops.delete(bm, geom=list(set(hull["geom_interior"]) | set(hull["geom_unused"])), context="VERTS")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if lod == 0:
        worn(bm, r * 0.22, 1)
    centre = tuple(sum(p[a] for p in points) / len(points) for a in range(3))
    emit(m, bm, colour, "Solid", centre, 0.0)


geo.Model.hexa = hexa
kit.rock = rock
places.rock = rock

# ruins/build.py without its last lines, which would build today's ruins
ns = {"__file__": os.path.join(RUINS, "build.py"), "__name__": "ruins_build"}
source = open(ns["__file__"]).read()
cut = source.index("\nLEAVES = leaf_image()\n")
exec(compile(source[:cut], ns["__file__"], "exec"), ns)
plain_model, plain_object = ns["model"], ns["to_object"]


def model(name, lod):
    LOD[0] = lod
    return plain_model(name, lod)


OLD = {}
geo.Model.hexa, places.rock, kit.rock = plain_hexa, plain_rock, plain_rock
for name in ns["BUILD"]:
    kit.rng.seed(11)
    OLD[name] = [plain_model(name, lod).tris() for lod in range(ns["LODS"].get(name, 3))]
kit.rng.seed(11)
geo.Model.hexa, places.rock, kit.rock = hexa, rock, rock
ns["model"] = model
ns["to_object"] = lambda mdl, name: soft.rounded(plain_object(mdl, name))
exec(compile(source[cut:], ns["__file__"], "exec"), ns)
for name, old in OLD.items():
    print("COUNT", name, "old", old, "new", [model(name, lod).tris() for lod in range(len(old))])
