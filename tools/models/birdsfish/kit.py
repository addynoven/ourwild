"""Mesh, skeleton, action, export and picture helpers for birds and fish.

Authoring points are (f, z, x): forward, up, to the animal's left (Blender: x, -f, z), as in
tools/models/deer. A model is a list of closed shells, each with its own face colours and weights.
"""
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
import os as _os
import sys as _sys
_sys.path[:0] = [_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), *up, "common") for up in (("..",), ("..", ".."))]
import unstack

FPS = 30


def P(f, z, x=0.0):
    return Vector((x, -f, z))


def lin(hexa):
    """sRGB hex to linear RGB."""
    out = []
    for i in (0, 2, 4):
        c = int(hexa[i:i + 2], 16) / 255
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return tuple(out)


def jitter(co, amount=0.09):
    """A small step of shade, the same for the same place."""
    h = math.sin(co.x * 917.3 + co.y * 631.7 + co.z * 433.1) * 43758.5453
    return 1.0 + (math.floor((h - math.floor(h)) * 3) - 1) * amount


def noise(co, scale):
    h = math.sin(co.x * scale * 1.7 + 1.3) + math.sin(co.y * scale * 2.3 + 0.4) + math.sin(co.z * scale * 2.9 + 2.2)
    return h / 3


def catmull(keys, t):
    n = len(keys)
    i = max(0, min(int(t), n - 2))
    u = t - i
    p0, p1, p2, p3 = keys[max(i - 1, 0)], keys[i], keys[i + 1], keys[min(i + 2, n - 1)]
    return 0.5 * (2 * p1 + (p2 - p0) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (3 * p1 - p0 - 3 * p2 + p3) * u ** 3)


class Builder:
    def __init__(self, shade=0.07):
        """shade: the random step of shade between faces (birds have none: it reads as squares)."""
        self.verts, self.faces, self.colours, self.weights = [], [], [], []
        self.shade = shade

    def add(self, verts, faces, colour, weight, corner=None):
        """One closed shell. colour: rgb, list per face, or fn(centre, index); weight: bone or fn(co).

        corner: fn(face index, vertex index) -> rgb, for colour that fades across faces.
        """
        bm = bmesh.new()
        vs = [bm.verts.new(v) for v in verts]
        made = []
        for i, f in enumerate(faces):
            face = bm.faces.new([vs[j] for j in f])
            made.append(face)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.verts.index_update()
        base = len(self.verts)
        for i, face in enumerate(made):
            idx = [v.index for v in face.verts]
            c = face.calc_center_median()
            self.faces.append(tuple(base + j for j in idx))
            if corner:
                self.colours.append([corner(i, j) for j in idx])
                continue
            if callable(colour):
                col = colour(c, i)
            elif isinstance(colour, list):
                col = colour[i]
            else:
                col = colour
            k = jitter(c, self.shade)
            self.colours.append(tuple(min(1.0, x * k) for x in col))
        for v in verts:
            self.verts.append(Vector(v))
            w = weight(Vector(v)) if callable(weight) else {weight: 1.0}
            self.weights.append(w)
        bm.free()

    def object(self, name, rig, angle=38.0):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        me.update()
        col = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
        for poly, c in zip(me.polygons, self.colours):
            for n, li in enumerate(poly.loop_indices):
                col.data[li].color = (*(c[n] if isinstance(c, list) else c), 0.0)
        me.color_attributes.active_color = col
        unstack.mesh(me)
        ob = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(ob)
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))
        mat = bpy.data.materials.get("Solid") or bpy.data.materials.new("Solid")
        me.materials.append(mat)
        groups = {}
        for i, w in enumerate(self.weights):
            for bone, x in w.items():
                if bone not in groups:
                    groups[bone] = ob.vertex_groups.new(name=bone)
                groups[bone].add([i], x, "REPLACE")
        ob.parent = rig
        ob.modifiers.new("Armature", "ARMATURE").object = rig
        return ob


def bridge(rings, closed_start=None, closed_end=None):
    """Quads between rings of equal size; the ends close to a point. Returns verts, faces, tags."""
    n = len(rings[0])
    verts = [v for r in rings for v in r]
    faces, tags = [], []
    for r in range(len(rings) - 1):
        for s in range(n):
            a, b = r * n + s, r * n + (s + 1) % n
            faces.append((a, b, b + n, a + n))
            tags.append((r, s))
    for point, r, tag in ((closed_start, 0, -1), (closed_end, len(rings) - 1, len(rings) - 1)):
        if point is None:
            continue
        verts.append(point)
        for s in range(n):
            faces.append((r * n + s, r * n + (s + 1) % n, len(verts) - 1))
            tags.append((tag, s))
    return verts, faces, tags


def tube(points, radii, sides=6):
    """A tapered tube through Blender points."""
    rings = []
    for i, p in enumerate(points):
        d = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
        side = d.orthogonal().normalized()
        up = d.cross(side)
        rings.append([p + side * math.cos(a) * radii[i] + up * math.sin(a) * radii[i]
                      for a in (2 * math.pi * k / sides for k in range(sides))])
    a = points[0] - (points[1] - points[0]).normalized() * radii[0] * 0.4
    b = points[-1] + (points[-1] - points[-2]).normalized() * radii[-1] * 1.2
    v, f, _ = bridge(rings, a, b)
    return v, f


def path_loft(rows, sides, steps):
    """rows: (f, z, half_width, half_height) along the middle line, seen from the side."""
    cols = list(zip(*rows))
    n = len(rows)
    pts = []
    for k in range((n - 1) * steps + 1):
        f, z, w, h = (catmull(c, k / steps) for c in cols)
        pts.append((P(f, z), max(w, 0.0015), max(h, 0.0015)))
    rings = []
    for k, (c, w, h) in enumerate(pts):
        d = (pts[min(k + 1, len(pts) - 1)][0] - pts[max(k - 1, 0)][0]).normalized()
        side = Vector((1, 0, 0))
        up = d.cross(side).normalized()
        rings.append([c + side * math.sin(a) * w + up * math.cos(a) * h
                      for a in (2 * math.pi * s / sides for s in range(sides))])
    start = pts[0][0] - (pts[1][0] - pts[0][0]).normalized() * min(pts[0][1:]) * 0.6
    end = pts[-1][0] + (pts[-1][0] - pts[-2][0]).normalized() * min(pts[-1][1:]) * 0.6
    v, f, _ = bridge(rings, start, end)
    return v, f


def tree_of(verts, faces):
    return BVHTree.FromPolygons([tuple(v) for v in verts], faces)


def side_point(tree, f, z, sign):
    """Where a ray from the side meets the shell: (point, normal) or (None, None)."""
    hit, normal, _, _ = tree.ray_cast(P(f, z, sign * 2.0), Vector((-sign, 0, 0)))
    return hit, normal


def eye(builder, centre, normal, radius, iris, weight, sides=10):
    """Round eye with iris, pupil and one light point."""
    n = normal.normalized()
    a = n.cross(Vector((0, 0, 1))).normalized()
    b = a.cross(n).normalized()
    if b.z < 0:
        b = -b
    front = a if a.y < 0 else -a
    if sides <= 5:  # far away: a dark bead is enough
        r = radius * 1.2
        builder.add([centre + a * r, centre + b * r, centre - a * r, centre - b * r, centre + n * r * 0.5, centre - n * r],
                    [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (1, 0, 5), (2, 1, 5), (3, 2, 5), (0, 3, 5)],
                    lin("140e0c"), weight)
        return

    def ring(r, h):
        return [centre + n * h + (a * math.cos(t) + b * math.sin(t)) * r
                for t in (2 * math.pi * k / sides for k in range(sides))]

    rings = [ring(radius * 1.18, -radius * 0.15), ring(radius, radius * 0.22), ring(radius * 0.6, radius * 0.42)]
    v, f, tags = bridge(rings, centre - n * radius * 0.6, centre + n * radius * 0.52)
    black = lin("0b0a0c")
    cols = []
    for r, _ in tags:
        cols.append(lin("17120f") if r in (-1, 0) else iris if r == 1 else black)
    builder.add(v, f, cols, weight)
    s = radius * 0.24
    at = centre + n * radius * 0.6 + b * radius * 0.28 + front * radius * 0.22
    builder.add([at + a * s, at + b * s, at - a * s, at - b * s, at + n * s * 0.5, at - n * s],
                [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (1, 0, 5), (2, 1, 5), (3, 2, 5), (0, 3, 5)],
                (1.0, 1.0, 0.95), weight)


def rot_about(point, axis, degrees):
    return Matrix.Translation(point) @ Matrix.Rotation(math.radians(degrees), 4, axis) @ Matrix.Translation(-point)


def armature(name, bones):
    """bones: name -> (parent, head, tail), parents first."""
    arm = bpy.data.armatures.new(name + "Rig")
    ob = bpy.data.objects.new(name + "Rig", arm)
    bpy.context.collection.objects.link(ob)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    for n, (parent, head, tail) in bones.items():
        b = arm.edit_bones.new(n)
        b.head, b.tail = head, tail
        b.roll = 0
        if parent:
            b.parent = arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    return ob


def action(rig, bones, name, frames, motion):
    """motion(t 0..1) -> {bone: transform in rest space, relative to its parent's}."""
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = act
    rest = {n: rig.data.bones[n].matrix_local.copy() for n in bones}
    last = {}
    for frame in range(frames + 1):
        local = motion(frame / frames)
        whole, pose = {}, {}
        for n, (parent, _, _) in bones.items():
            d = local.get(n, Matrix.Identity(4))
            whole[n] = whole[parent] @ d if parent else d
            pose[n] = whole[n] @ rest[n]
            basis = pose[n]
            if parent:
                basis = (rest[parent].inverted() @ rest[n]).inverted() @ (pose[parent].inverted() @ pose[n])
            else:
                basis = rest[n].inverted() @ pose[n]
            loc, q, s = basis.decompose()
            pb = rig.pose.bones[n]
            pb.rotation_mode = "QUATERNION"
            if n in last:
                q.make_compatible(last[n])
            last[n] = q
            pb.location, pb.rotation_quaternion, pb.scale = loc, q, s
            for what in ("location", "rotation_quaternion", "scale"):
                pb.keyframe_insert(what, frame=frame)
    return act


def use(rig, act):
    rig.animation_data.action = act
    if act.slots:
        rig.animation_data.action_slot = act.slots[0]


def rest_pose(rig):
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.scene.frame_set(0)


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def export(out, name, rig, meshes):
    rest_pose(rig)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in [rig] + meshes:
        ob.hide_render = False
        ob.select_set(True)
    bpy.context.view_layer.objects.active = rig
    path = f"{out}/{name}.fbx"
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        use_space_transform=True, bake_space_transform=False, mesh_smooth_type="EDGE", colors_type="LINEAR",
        add_leaf_bones=False, use_armature_deform_only=False, bake_anim=True, bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.8)
    print(f"SIZE {name}.fbx {os.path.getsize(path)} bytes, tris={[tris(o) for o in meshes]} bones={len(rig.data.bones)}")


def check(out, name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f"{out}/{name}.fbx")
    meshes = sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name)
    lod0 = meshes[0]
    pts = [lod0.matrix_world @ v.co for v in lod0.data.vertices]
    size = [max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3)]
    worst = max(sum(1 for g in v.groups if g.weight > 0) for v in lod0.data.vertices)
    print(f"CHECK {name} meshes={[m.name for m in meshes]} colours={[a.name for a in lod0.data.color_attributes]} "
          f"materials={[m.name for m in lod0.data.materials]} actions={sorted(a.name.split('|')[-1] for a in bpy.data.actions)}")
    print(f"CHECK {name} size x y z = {size[0]:.3f} {size[1]:.3f} {size[2]:.3f}, lowest {min(p.z for p in pts):.3f}, influences<={worst}")


# ---------------------------------------------------------------- pictures

FOG = (0.16, 0.22, 0.36)
PAGE = (0.012, 0.016, 0.028)


def _material(name, mode):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    if mode == "black":
        e = nt.nodes.new("ShaderNodeEmission")
        e.inputs["Color"].default_value = (0, 0, 0, 1)
        nt.links.new(e.outputs[0], out.inputs[0])
        return m
    b = nt.nodes.new("ShaderNodeBsdfDiffuse")
    if mode == "ground":
        b.inputs["Color"].default_value = (0.020, 0.028, 0.040, 1)
    else:
        col = nt.nodes.new("ShaderNodeVertexColor")
        col.layer_name = "Col"
        nt.links.new(col.outputs["Color"], b.inputs["Color"])
    nt.links.new(b.outputs[0], out.inputs[0])
    return m


class Studio:
    def __init__(self):
        sc = bpy.context.scene
        sc.render.engine = "BLENDER_EEVEE"
        sc.view_settings.view_transform = "Standard"
        sc.world = bpy.data.worlds.new("w")
        sc.world.use_nodes = True
        self.bg = sc.world.node_tree.nodes["Background"]
        self.cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
        sc.collection.objects.link(self.cam)
        sc.camera = self.cam
        for name, colour, energy, rot in (("sun", (1.0, 0.68, 0.45), 3.8, (52, 0, 62)),
                                          ("fill", (0.45, 0.6, 1.0), 1.6, (60, 0, -30)),
                                          ("rim", (1.0, 0.6, 0.35), 2.0, (60, 0, 168))):
            light = bpy.data.lights.new(name, "SUN")
            light.color, light.energy = colour, energy
            ob = bpy.data.objects.new(name, light)
            ob.rotation_euler = [math.radians(a) for a in rot]
            sc.collection.objects.link(ob)
        me = bpy.data.meshes.new("floor")
        me.from_pydata([(-60, -60, -0.002), (60, -60, -0.002), (60, 60, -0.002), (-60, 60, -0.002)], [], [(0, 1, 2, 3)])
        self.floor = bpy.data.objects.new("floor", me)
        sc.collection.objects.link(self.floor)
        self.lit, self.black = _material("lit", "lit"), _material("black", "black")
        me.materials.append(_material("ground", "ground"))

    def shot(self, mesh, eye_at, target, size=(640, 360), ortho=None, lens=70, mode="lit"):
        """Renders one mesh and returns its pixels. mode: lit, page (dark, no floor), silhouette."""
        sc = bpy.context.scene
        sc.render.resolution_x, sc.render.resolution_y = size
        self.cam.location = eye_at
        self.cam.rotation_euler = (Vector(target) - Vector(eye_at)).to_track_quat("-Z", "Y").to_euler()
        self.cam.data.type = "ORTHO" if ortho else "PERSP"
        self.cam.data.lens = lens
        if ortho:
            self.cam.data.ortho_scale = ortho
        col = {"lit": FOG, "page": PAGE, "silhouette": (0.55, 0.62, 0.72)}[mode]
        self.bg.inputs["Color"].default_value = (*col, 1)
        self.floor.hide_render = mode != "lit"
        for ob in bpy.data.objects:
            if ob.type == "MESH" and ob is not self.floor:
                ob.hide_render = ob is not mesh
        mesh.data.materials[0] = self.black if mode == "silhouette" else self.lit
        path = "/tmp/wb-birdsfish-cell.png"
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        a = np.empty(size[0] * size[1] * 4, dtype=np.float32)
        img.pixels.foreach_get(a)
        bpy.data.images.remove(img)
        os.remove(path)
        mesh.data.materials[0] = bpy.data.materials["Solid"]
        return a.reshape(size[1], size[0], 4).copy()


def sheet(path, cells, columns):
    rows = [cells[i:i + columns] for i in range(0, len(cells), columns)]
    for r in rows:
        while len(r) < columns:
            r.append(np.zeros_like(cells[0]))
        for c in r:
            c[:, :2, :3] = 0
            c[:2, :, :3] = 0
    grid = np.concatenate([np.concatenate(r, axis=1) for r in rows[::-1]], axis=0)
    img = bpy.data.images.new("sheet", grid.shape[1], grid.shape[0], alpha=True)
    img.pixels.foreach_set(grid.ravel())
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()
    bpy.data.images.remove(img)
