"""Finishing for the PC's finer animals: fur that breaks the outline, and colour that runs over facets.
Both leave the bones alone; a new point moves with the point it grows from."""
import math
import random

import bmesh
from mathutils import Vector

# what stays smooth: face, ears, feet, claws, antlers (they hang on Head)
BARE = ("Head", "Jaw", "Ear", "Foot", "Hoof", "Paw", "Toe", "Pastern", "Cannon", "Claw", "Nose", "Eye")


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def tufts(ob, length, most=900, limit=15000, seed=5):
    """Small three-sided locks lying along the coat, pointing back and down: the soft edge of fur."""
    count = min(most, (limit - tris(ob)) // 3)
    if count <= 0:
        return 0
    me = ob.data
    names = [g.name for g in ob.vertex_groups]
    height = max(v.co.z for v in me.vertices)
    area = [0.0] * len(me.vertices)
    for p in me.polygons:
        for i in p.vertices:
            area[i] += p.area / len(p.vertices)
    for v in me.vertices:
        top = max(v.groups, key=lambda g: g.weight, default=None)
        if top is None or names[top.group].startswith(BARE) or v.co.z < height * 0.12:
            area[v.index] = 0.0
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.normal_update()
    deform = bm.verts.layers.deform.verify()
    colour = bm.loops.layers.float_color.get("Col")
    r = random.Random(seed)
    roots = [bm.verts[i] for i in r.choices(range(len(area)), weights=area, k=count)]
    made, coat = 0, [tuple(c.vector) for c in me.corner_normals]
    for root in roots:
        i = root.index
        if not root.link_loops:
            continue
        n, base = root.normal.copy(), root.co.copy()
        flow = Vector((0, 1.0, -0.7))                      # back and down (the animal looks along -Y)
        flow -= n * flow.dot(n)
        if flow.length < 0.2:
            continue
        flow.normalize()
        side = n.cross(flow).normalized()
        tail = names[max(me.vertices[i].groups, key=lambda g: g.weight).group].startswith("Tail")
        long = length * r.uniform(0.7, 1.25) * (1.8 if tail else 1.0)
        wide = long * 0.3
        spots = [base + side * wide - n * 0.002, base - side * wide - n * 0.002, base + n * long * 0.08,
                 base + flow * long + n * long * r.uniform(0.08, 0.22)]
        new = []
        for spot in spots:
            v = bm.verts.new(spot)
            for group, weight in root[deform].items():
                v[deform][group] = weight
            new.append(v)
        c = root.link_loops[0][colour]
        c = (c[0], c[1], c[2], c[3])
        a, b, up, tip = new
        for face in ((a, up, tip), (up, b, tip), (b, a, tip)):
            f = bm.faces.new(face)
            f.smooth = True
            f.material_index = 0
            coat += [tuple(n)] * 3
            for loop in f.loops:
                k = 1.05 if loop.vert is tip else 1.0
                loop[colour] = (c[0] * k, c[1] * k, c[2] * k, c[3])
        made += 1
    bm.to_mesh(me)
    bm.free()
    me.update()
    me.normals_split_custom_set(coat)          # a lock is lit as the coat it lies on, not by its own sides
    return made


def soften(ob, close=0.12):
    """Each corner takes the mean of the like colours around its point, so no step shows at a facet's edge.
    Colours far apart (an eye, a bill) stay as they are."""
    me = ob.data
    data = me.color_attributes["Col"].data
    old = [Vector(d.color[:3]) for d in data]
    at = {}
    for li, loop in enumerate(me.loops):
        at.setdefault(loop.vertex_index, []).append(li)
    for corners in at.values():
        for li in corners:
            like = [old[o] for o in corners if (old[o] - old[li]).length < close]
            mean = sum(like, Vector()) / len(like)
            data[li].color = (mean[0], mean[1], mean[2], data[li].color[3])
    me.update()


def smooth(ob, angle=75.0):
    ob.data.polygons.foreach_set("use_smooth", [True] * len(ob.data.polygons))
    ob.data.set_sharp_from_angle(angle=math.radians(angle))
    ob.data.update()
