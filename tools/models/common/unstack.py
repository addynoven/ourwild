"""Faces of two colours lying in one plane and looking the same way flicker. Before a mesh is exported,
the one in front (in the very same plane: the smaller) is pushed out along its normal until it stands 2.4 mm in front: its part gets
that much longer or moves that far, shape and colours stay. The pairs are the ones tools/models/doubles.py
lists (mac.sh copies it beside this file).

    unstack.mesh(me)    a Blender mesh in metres with the corner colours "Col"
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..")]
import doubles

GAP, COLOUR, CLEAR = 0.002, 0.03, 0.0024
# Left as they are, their pairs have to be mended by hand: thin layers lying on each other come apart
# or change order when one is pushed, or a part would move more than 10 mm.
LEFT = {"PlayerBody",
        "BridgeSmall", "CabinBed", "CabinDeck", "CabinPlugBack", "CabinPlugLeft", "CabinPlugLoft",
        "CabinShell", "CliffBlockA", "CliffBlockB", "Duck", "FeatherLying", "FishChar",
        "FishTrout", "GrassTallA", "GreenhouseShell", "ItemFeather", "ItemLetter", "ItemMushFly",
        "ItemOldKey", "ItemPhoto", "Ivy", "Kitchen1", "MapSheet", "Owl",
        "RockMossyC", "RockSlab", "SketchbookOpen", "Songbird", "Workshop3"}


def moved(verts, polys, colours, passes=12):
    """The vertices after the front face of every pair is pushed out. Returns (verts, pairs left)."""
    verts = np.array(verts, float)
    tris = np.array([(p[0], p[k], p[k + 1]) for p in polys for k in range(1, len(p) - 1)])
    owner = np.array([i for i, p in enumerate(polys) for _ in range(1, len(p) - 1)])
    tri_col = np.asarray(colours, float)[owner]
    for turn in range(passes + 1):
        pairs = doubles.find_pairs(verts, tris, tri_col, GAP, COLOUR)
        if not pairs or turn == passes:
            return verts, len(pairs)
        a, b, c, normal, _ = doubles.triangle_geometry(verts, tris)
        area = np.zeros(len(polys))
        np.add.at(area, owner, np.linalg.norm(np.cross(b - a, c - a), axis=1) / 2)
        push = {}   # polygon -> (how far, which way)
        for i, j, _, _ in pairs:
            # who is in front stays in front; only faces in the very same plane are told apart by size
            ahead = float(((a[i] + b[i] + c[i]) / 3 - a[j]) @ normal[j])
            if abs(ahead) > 5e-5:
                m, o = (i, j) if ahead > 0 else (j, i)
            else:
                m, o = sorted((i, j), key=lambda t: (area[owner[t]], -owner[t]))
            far = CLEAR - float(((a[m] + b[m] + c[m]) / 3 - a[o]) @ normal[o])
            if far > push.get(owner[m], (0, None))[0]:
                push[owner[m]] = (far, normal[m])
        shift = {}
        for p, (far, n) in sorted(push.items()):
            for v in polys[p]:
                d = shift.get(v, np.zeros(3))
                shift[v] = d + max(0.0, far - float(d @ n)) * n
        for v, d in shift.items():
            verts[v] += d


def mesh(me):
    col = me.color_attributes.get("Col")
    if col is None or not len(me.polygons) or me.name.split("_")[0] in LEFT:
        return
    polys = [list(p.vertices) for p in me.polygons]
    at = "vertices" if col.domain == "POINT" else "loop_indices"   # where the colours are kept
    colours = [np.mean([col.data[i].color[:3] for i in getattr(p, at)], axis=0) for p in me.polygons]
    verts, left = moved([v.co[:] for v in me.vertices], polys, colours)
    for v, at in zip(me.vertices, verts):
        v.co = at
    me.update()
    if left:
        print("UNSTACK", me.name, "pairs left", left)
