"""Body building for any four-legged animal: lofted tubes -> one closed surface -> LODs.

Authoring coordinates are (f, z, x): forward, up, to the animal's left. In Blender the animal
faces -Y, so a point is (x, -f, z); the FBX export turns that into +Z forward in Unity.
"""
import math

import bmesh
import bpy
from mathutils import Vector, kdtree
from mathutils.bvhtree import BVHTree

VOXEL = 0.0065


def P(f, z, x=0.0):
    return Vector((x, -f, z))


def catmull(keys, t):
    """Smooth value at t (0..len-1) through a list of numbers."""
    n = len(keys)
    i = min(int(t), n - 2)
    u = t - i
    p0, p1, p2, p3 = keys[max(i - 1, 0)], keys[i], keys[i + 1], keys[min(i + 2, n - 1)]
    return 0.5 * (2 * p1 + (p2 - p0) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (3 * p1 - p0 - 3 * p2 + p3) * u ** 3)


def loft(rows, sides=24, steps=6, across=(1, 0, 0)):
    """rows: (f, z, x, half_width, half_height). Returns verts, faces, and each vert's 0..1 place."""
    cols = list(zip(*rows))
    n = len(rows)
    samples = []
    for k in range((n - 1) * steps + 1):
        t = k / steps
        f, z, x, w, h = (catmull(c, t) for c in cols)
        samples.append((P(f, z, x), max(w, 0.002), max(h, 0.002), t / (n - 1)))
    rings = []
    for k, (c, w, h, t) in enumerate(samples):
        d = (samples[min(k + 1, len(samples) - 1)][0] - samples[max(k - 1, 0)][0]).normalized()
        side = Vector(across)
        side = (side - d * side.dot(d)).normalized()
        up = d.cross(side).normalized()
        rings.append((c, side, up, d, w, h, t))
    # rounded ends
    def cap(r, sign):
        c, side, up, d, w, h, t = r
        out = []
        for a in (0.4, 0.75):
            out.append((c + d * sign * min(w, h) * 0.7 * math.sin(a * math.pi / 2), side, up, d,
                        w * math.cos(a * math.pi / 2), h * math.cos(a * math.pi / 2), t))
        return out

    rings = cap(rings[0], -1)[::-1] + rings + cap(rings[-1], 1)
    verts, place, faces = [], [], []
    for c, side, up, d, w, h, t in rings:
        for s in range(sides):
            a = 2 * math.pi * s / sides
            verts.append(c + side * math.cos(a) * w + up * math.sin(a) * h)
            place.append(t)
    for r in range(len(rings) - 1):
        for s in range(sides):
            a, b = r * sides + s, r * sides + (s + 1) % sides
            faces.append((a, b, b + sides, a + sides))
    faces.append(tuple(range(sides))[::-1])
    faces.append(tuple(range((len(rings) - 1) * sides, len(rings) * sides)))
    return verts, faces, place


def mirrored(rows):
    return [(f, z, -x, w, h) for f, z, x, w, h in rows]


def new_object(name, verts, faces):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob


def activate(ob):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def apply_modifier(ob, kind, **settings):
    activate(ob)
    m = ob.modifiers.new(kind, kind)
    for k, v in settings.items():
        setattr(m, k, v)
    bpy.ops.object.modifier_apply(modifier=m.name)


class Labels:
    """Remembers which tube every bit of space belongs to, for colours and weights."""

    def __init__(self, parts):
        self.items = []
        for name, (verts, _, place) in parts.items():
            self.items += [(v, name, t) for v, t in zip(verts, place)]
        self.tree = kdtree.KDTree(len(self.items))
        for i, (v, _, _) in enumerate(self.items):
            self.tree.insert(v, i)
        self.tree.balance()

    def at(self, co):
        _, i, _ = self.tree.find(co)
        return self.items[i][1], self.items[i][2]


def surface(name, parts, voxel=VOXEL):
    """Union of all tubes as one closed, evenly meshed, lightly smoothed surface."""
    verts, faces = [], []
    for v, f, _ in parts.values():
        base = len(verts)
        verts += v
        faces += [tuple(i + base for i in face) for face in f]
    ob = new_object(name, verts, faces)
    apply_modifier(ob, "REMESH", mode="VOXEL", voxel_size=voxel, adaptivity=0.0)
    apply_modifier(ob, "SMOOTH", factor=0.6, iterations=8)
    return ob


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def copy_of(ob, name):
    new = ob.copy()
    new.data = ob.data.copy()
    new.name = new.data.name = name
    bpy.context.collection.objects.link(new)
    return new


def decimate(ob, target):
    if tris(ob) > target:
        apply_modifier(ob, "DECIMATE", ratio=target / tris(ob), use_collapse_triangulate=True)


def union(ob, other):
    apply_modifier(ob, "BOOLEAN", operation="UNION", solver="EXACT", object=other)
    bpy.data.objects.remove(other)


def close(ob):
    """Merge slivers and fill the small holes decimating can leave."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0006)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=0.0006)
    for _ in range(3):
        bad = [e for e in bm.edges if len(e.link_faces) > 2]
        if bad:
            bmesh.ops.delete(bm, geom=list({f for e in bad for f in e.link_faces}), context="FACES")
        bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if len(e.link_faces) == 1], sides=0)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.delete(bm, geom=[e for e in bm.edges if not e.link_faces], context="EDGES")
    bm.to_mesh(ob.data)
    bm.free()


def refine(ob, wanted):
    """Cut every edge for which wanted(midpoint) is true once, for finer colour."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    edges = [e for e in bm.edges if wanted((e.verts[0].co + e.verts[1].co) / 2)]
    bmesh.ops.subdivide_edges(bm, edges=edges, cuts=1)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(ob.data)
    bm.free()


def side_hit(ob, f, z):
    """The point where a ray from the left side first meets the surface."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    tree = BVHTree.FromBMesh(bm)
    hit, normal, _, _ = tree.ray_cast(P(f, z, 1.0), Vector((-1, 0, 0)))
    bm.free()
    return hit, normal


def ball(name, centre, radius, squash=(1, 1, 1), detail=2):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=detail, radius=radius)
    for v in bm.verts:
        v.co = Vector((v.co.x * squash[0], v.co.y * squash[1], v.co.z * squash[2])) + centre
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob


def paint(ob, colour, blend=3):
    """colour(vertex_co, normal, vertex_index) -> ((r, g, b) linear, sharp). Soft colours are blended
    over `blend` rings of neighbours so borders do not follow the triangles; sharp ones (eyes, nose) stay.
    Alpha = wind = 0."""
    me = ob.data
    for a in list(me.color_attributes):
        me.color_attributes.remove(a)
    got = [colour(v.co, v.normal, v.index) for v in me.vertices]
    values = [Vector(c) for c, _ in got]
    near = [[] for _ in me.vertices]
    for e in me.edges:
        a, b = e.vertices
        near[a].append(b)
        near[b].append(a)
    for _ in range(blend):
        new = list(values)
        for i, (_, sharp) in enumerate(got):
            soft = [values[o] for o in near[i] if not got[o][1]]
            if not sharp and soft:
                new[i] = values[i] * 0.5 + sum(soft, Vector((0, 0, 0))) * (0.5 / len(soft))
        values = new
    col = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    over = getattr(colour, "over", None)  # small soft marks, laid on after blending
    if over:
        values = [c if got[i][1] else Vector(over(me.vertices[i].co, tuple(c))) for i, c in enumerate(values)]
    for poly in me.polygons:
        for li in poly.loop_indices:
            c = values[me.loops[li].vertex_index]
            col.data[li].color = (c[0], c[1], c[2], 0.0)
    me.color_attributes.active_color = col


def carve(ob, cutter):
    """Cuts a hollow or groove: nostrils, a mouth line."""
    apply_modifier(ob, "BOOLEAN", operation="DIFFERENCE", solver="EXACT", object=cutter)
    bpy.data.objects.remove(cutter)


def hollow(ob, labels, rows_by_part, front_by_part, depth):
    """Presses the front of each ear in, most along its middle."""
    for v in ob.data.vertices:
        part, t = labels.at(v.co)
        if part not in rows_by_part or not 0.08 < t < 0.9:
            continue
        rows = rows_by_part[part]
        k = min(int(t * (len(rows) - 1)), len(rows) - 2)
        u = t * (len(rows) - 1) - k
        a, b = rows[k], rows[k + 1]
        centre = P(*(a[i] + (b[i] - a[i]) * u for i in range(3)))
        width = a[3] + (b[3] - a[3]) * u
        front = front_by_part[part]
        offset = v.co - centre
        across = offset - front * offset.dot(front)
        across -= (P(*b[:3]) - P(*a[:3])).normalized() * across.dot((P(*b[:3]) - P(*a[:3])).normalized())
        r = across.length / (width * 0.82)
        if offset.dot(front) > 0.001 and r < 1:
            v.co -= front * depth * (1 - r * r) * math.sin(math.pi * (t - 0.08) / 0.82) ** 0.5


def finish(ob, angle=34.0):
    """Hard edges where planes really meet, smooth elsewhere; the one material `Solid`."""
    activate(ob)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))
    mat = bpy.data.materials.get("Solid") or bpy.data.materials.new("Solid")
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    for p in ob.data.polygons:
        p.material_index = 0


def open_edges(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bad = sum(1 for e in bm.edges if len(e.link_faces) != 2)
    seen, shells = set(), 0
    for v in bm.verts:
        if v in seen:
            continue
        shells += 1
        stack = [v]
        seen.add(v)
        while stack:
            for e in stack.pop().link_edges:
                for o in e.verts:
                    if o not in seen:
                        seen.add(o)
                        stack.append(o)
    bm.free()
    return bad, shells
