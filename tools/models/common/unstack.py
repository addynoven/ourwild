"""Faces of two colours lying in one plane and looking the same way flicker. Before a mesh is exported,
the one in front (in the very same plane: the smaller) is lifted off along its normal until it stands 2.4 mm in front. It
comes loose from its neighbours, so nothing else changes shape; the slit it leaves is too thin to see. The pairs
are the ones tools/models/doubles.py lists (mac.sh copies it beside this file).

    unstack.mesh(me)    a Blender mesh in metres with the corner colours "Col"
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..")]
import doubles

GAP, COLOUR, CLEAR, PASSES = 0.002, 0.03, 0.0024, 40


def lifts(verts, polys, colours, clear=CLEAR):
    """One pass: (pairs found, [(polygons that move together, by how much)]).
    colours: per polygon, one colour or one per corner."""
    verts = np.array(verts, float)
    tris = np.array([(p[0], p[k], p[k + 1]) for p in polys for k in range(1, len(p) - 1)])
    owner = np.array([i for i, p in enumerate(polys) for _ in range(1, len(p) - 1)])
    shade = []   # per triangle, as doubles.py takes it from the file
    for p, c in zip(polys, colours):
        c = np.asarray(c, float)
        shade += [c if c.ndim == 1 else (c[0] + c[k] + c[k + 1]) / 3 for k in range(1, len(p) - 1)]
    pairs = doubles.find_pairs(verts, tris, np.array(shade), GAP, COLOUR)
    if not pairs:
        return 0, []
    a, b, c, normal, _ = doubles.triangle_geometry(verts, tris)
    area = np.zeros(len(polys))
    np.add.at(area, owner, np.linalg.norm(np.cross(b - a, c - a), axis=1) / 2)
    def ahead(t, u):   # how far t's middle stands before u's plane
        return float(((a[t] + b[t] + c[t]) / 3 - a[u]) @ normal[u])

    between = {}   # two polygons -> their pairs of triangles, the lower polygon's first
    for i, j, _, _ in pairs:
        if owner[i] > owner[j]:
            i, j = j, i
        between.setdefault((int(owner[i]), int(owner[j])), []).append((i, j))
    push = {}   # polygon -> (how far, which way)
    for (p, q), these in sorted(between.items()):
        # One of the two is in front, as a whole: two leaning faces each have a part before the other, and
        # pushing both by turns moves them out together for ever. In the very same plane the smaller one leads.
        lead = sum(ahead(i, j) - ahead(j, i) for i, j in these)
        front = p if lead > 5e-5 else q if lead < -5e-5 else min((p, q), key=lambda f: (area[f], -f))
        for i, j in these:
            m, o = (i, j) if front == p else (j, i)
            far = clear - ahead(m, o)
            if far > push.get(front, (0, None))[0]:
                push[front] = (far, normal[m])
    groups = {}   # faces of one direction lifted alike stay joined
    for p, (far, n) in sorted(push.items()):
        groups.setdefault((*np.round(n, 2), round(far, 4)), []).append((int(p), far * n))
    return len(pairs), [([p for p, _ in g], np.mean([d for _, d in g], axis=0)) for g in groups.values()]


def mesh(me):
    import bmesh
    from mathutils import Vector
    if me.color_attributes.get("Col") is None or not len(me.polygons):
        return
    for turn in range(PASSES + 1):
        col = me.color_attributes.get("Col")
        at = "vertices" if col.domain == "POINT" else "loop_indices"   # where the colours are kept
        colours = [[col.data[i].color[:3] for i in getattr(p, at)] for p in me.polygons]
        left, groups = lifts([v.co[:] for v in me.vertices], [list(p.vertices) for p in me.polygons], colours,
                             CLEAR + 0.0006 * (turn // 6))   # what will not part: ask for more
        if not groups or turn == PASSES:
            break
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        faces = [[bm.faces[p] for p in group] for group, _ in groups]
        for group, (_, offset) in zip(faces, groups):
            apart = bmesh.ops.split(bm, geom=group)["geom"]
            bmesh.ops.translate(bm, verts=[e for e in apart if isinstance(e, bmesh.types.BMVert)], vec=Vector(offset))
        bm.to_mesh(me)
        bm.free()
    me.update()
    if left:
        print("UNSTACK", me.name, "pairs left", left)
