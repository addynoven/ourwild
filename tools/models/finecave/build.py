"""The PC's finer cave pieces: today's shapes, seeds and places, with worn round edges.

    tools/models/mac.sh finecave
The rock of the inside is the same surface net as today's, thinned less, so walls and floor stay where the plan has
them. Blocks, stones and drip stones get their edges struck off, and the light is smooth over every shallow fold.
Each cave is cut into the same number of files as today's, because the game asks for them by number. The water and
the shaft of light have no finer form: today's are drawn.
"""
import math
import os
import sys

import bmesh
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
CAVE = os.path.join(HERE, "..", "cave")
sys.path[:0] = [CAVE, os.path.join(HERE, "..", "common"), os.path.join(HERE, "..", "..", "common")]
import soft  # noqa: E402
from kit import Part  # noqa: E402

# cave/build.py without its run line, and with the two places changed where a finer cave differs
ns = {"__file__": os.path.join(CAVE, "build.py"), "__name__": "cave_build"}
source = open(ns["__file__"]).read().rstrip()
assert source.endswith("\nmain()")
source = source[:-len("main()")]
for old, new in (("halves(parts[g], 8200)", "halves_like(parts[g], SPLITS[name][g])"),
                 ("assert total <= 24000", "assert total <= 64000"),
                 ('export(name + "Water", [lake(cave)])', "pass"),
                 ('export(name + "Shaft", [shaft(cave)])', "pass")):
    assert source.count(old) == 1, old
    source = source.replace(old, new)
exec(compile(source, ns["__file__"], "exec"), ns)


def todays_splits():
    """Into how many files today's build cuts each part of each cave."""
    out = {}
    for name, make in ns["CAVES"].items():
        cave = make()
        points, faces = ns["whole"](*cave.mesh())
        extras = ns["furnish"](cave, 7)
        tris = ns["reduce"](points, faces, min(ns["WANT"][name], 23600 - sum(len(e.pts) for e in extras.values())))
        parts = ns["rock_part"](cave, tris, 5)
        for g, extra in extras.items():
            parts.setdefault(g, Part()).add(extra)
        out[name] = {g: len(ns["halves"](p, 8200)) for g, p in parts.items()}
    return out


def halves_like(part, count):
    """`count` files by the same cut as today's (along the longer side, at the middle)."""
    if count == 1:
        assert len(part.pts) * 3 < 65000, "a piece too big for one mesh"
        return [part]
    assert count % 2 == 0, count
    return [h for half in ns["halves"](part, len(part.pts) - 1) for h in halves_like(half, count // 2)]


ns["SPLITS"], ns["halves_like"] = todays_splits(), halves_like
print("SPLITS", ns["SPLITS"])


# ---- worn edges: every broken block has its edges struck off once more, narrowly
sharp_rock = Part.rock


def worn_rock(self, centre, size, col, *args, **kw):
    raw = Part()
    raw.r = self.r          # the same dice, so the same block as today's
    sharp_rock(raw, centre, size, col, *args, **kw)
    # the block again as the hull of its faces, each drawn in from its edges: every edge is struck off, and a tiny
    # edge cannot stop it (a bevel shrinks itself to nothing there)
    faces = {}
    for tri, c in zip(raw.pts, raw.col):
        t = [Vector(p) for p in tri]
        normal = (t[1] - t[0]).cross(t[2] - t[0])
        if normal.length < 1e-9:
            continue
        normal.normalize()
        face = faces.setdefault(tuple(round(v, 2) for v in normal), (normal, {}, c[0][:3]))
        for point in t:
            face[1][tuple(round(v, 4) for v in point)] = point
    foot = min(p.y for f in faces.values() for p in f[1].values())
    w, bm = .16 * min(size), bmesh.new()
    for _, points, _ in faces.values():
        middle = sum(points.values(), Vector()) / len(points)
        for point in points.values():
            to = middle - point
            bm.verts.new(point + to * min(.45, w / max(to.length, 1e-6)))
            if point.y < foot + 1e-3:
                bm.verts.new(point)                 # what stands on the floor stays on it
    hull = bmesh.ops.convex_hull(bm, input=bm.verts[:])
    bmesh.ops.delete(bm, geom=[v for v in hull["geom_interior"] if isinstance(v, bmesh.types.BMVert) and v.is_valid], context="VERTS")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    out = Part()
    for f in bmesh.ops.triangulate(bm, faces=bm.faces[:])["faces"]:
        f.normal_update()
        if f.normal.y < -.9:
            continue                                # never seen
        near = max(faces.values(), key=lambda n: n[0].dot(f.normal))[2]
        out.tri(*(tuple(v.co) for v in f.verts), near)
    bm.free()
    self.add(blend(out))        # each face has its own painted light: run it over the new edges too


Part.rock = worn_rock


# ---- drip stones and mushrooms: rounder (more sides), the ones one picks up a quarter bigger
stalactite, mushroom = ns["stalactite"], Part.mushroom


def round_stalactite(part, at, length, wide, col, tip, up=False, n=7):
    stalactite(part, at, length, wide, col, tip, up, n + 3 if n >= 7 else n)


def big_mushroom(self, foot, height, wide, lean, cap, under, stem, n=9):
    k = 1.25
    mushroom(self, (foot[0] * k, foot[1], foot[2] * k), height * k, wide * k, (lean[0] * k, lean[1] * k), cap, under, stem, n + 3 if n >= 9 else n)


ns["stalactite"], Part.mushroom = round_stalactite, big_mushroom


# ---- colour and light run over the shallow folds instead of stepping at every face
def blend(part, fold=50.0):
    pts = np.array(part.pts, float)
    col = np.array(part.col, float)
    n = ns["normals"](pts)
    _, index = np.unique(np.round(pts.reshape(-1, 3), 3), axis=0, return_inverse=True)
    at = {}
    for corner, v in enumerate(index.ravel()):
        at.setdefault(v, []).append(corner)
    flat, out = col.reshape(-1, 4), col.reshape(-1, 4).copy()
    solid = np.array([m == "Solid" for m in part.mat])          # what glows keeps its sharp facets
    limit = math.cos(math.radians(fold))
    for corners in at.values():
        faces = np.array(corners) // 3
        for c, f in zip(corners, faces):
            if solid[f]:
                out[c, :3] = flat[np.array(corners)[(n[faces] @ n[f] > limit) & solid[faces]], :3].mean(axis=0)
    part.col = [tuple(map(tuple, t)) for t in out.reshape(-1, 3, 4)]
    return part


rock_part, dress, reduce, to_object = ns["rock_part"], ns["dress"], ns["reduce"], ns["to_object"]
def blended_rock(cave, tris, seed):
    """Blended as one skin before it is shared out to the cave's parts, or their seam shows as a row of teeth."""
    parts, every, at = rock_part(cave, tris, seed), Part(), 0
    for p in parts.values():
        every.add(p)
    blend(every)
    for p in parts.values():
        p.col, at = every.col[at:at + len(p.col)], at + len(p.col)
    return parts


ns["rock_part"] = blended_rock
tint = ns["tint"]                    # the cave's light is laid on face by face: blend it afterwards
ns["tint"] = lambda *args: blend(tint(*args)) if args[1].pts else args[1]
ns["dress"] = lambda part, *args: (blend(part), dress(part, *args))
# twice the triangles of the inside and the mouth's near levels; its far level stays
ns["reduce"] = lambda points, faces, want: reduce(points, faces, want * 2 if want > 500 else want)
ns["to_object"] = lambda part, name: soft.smooth(to_object(part, name), 62.0)

ns["main"]()
