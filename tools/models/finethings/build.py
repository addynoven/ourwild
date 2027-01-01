"""The PC's finer tools, rooms and camp things, made from today's files: the same names, places and sizes, with
rounded corners, rounder turned parts, paler worn edges and soft shading. Into Resources/ModelsFine.
    tools/models/mac.sh finethings        # what is in "models"
Only the nearest level is changed; far levels, and anything with leaf pictures, go through as they are.
Each file has a budget of near triangles; the finest treatment that fits is taken."""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path[:0] = [os.path.join(HERE, *up, "common") for up in (("..",), ("..", ".."))]
import unstack  # noqa: E402

OUT = sys.argv[sys.argv.index("--") + 1]
IN = os.path.join(HERE, "..", "in")

# (bevel segments, halve and round curved surfaces, shortest edge that is rounded, in widths)
LADDER = [(2, True, 2.2), (1, True, 2.2), (2, False, 2.2), (1, False, 2.2), (1, False, 5.0), (1, False, 10.0),
          (1, False, 20.0), (0, False, 0.0)]


def kind(name):
    """(near triangles allowed, width of the rounding in metres, may it be halved)"""
    if name.endswith("Shell"):
        return 33000, 0.018, False
    if name.startswith(("Kitchen", "Bedroom", "Reading", "Greenhouse", "Workshop")):
        return (3000 if "Plug" in name else 26000), 0.014, False
    if name in ("Campfire", "Tent", "Crate", "LogLying"):
        return 7000, 0.012, True
    return 3900, 0.005, True  # held in the hand


def tris(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def noise(*key):
    v = math.sin(sum(k * f for k, f in zip(key, (12.9898, 78.233, 37.719)))) * 43758.5453
    return (v - math.floor(v)) * 2 - 1


def halve(bm):
    """Every edge halved; on curved surfaces the new point is lifted onto the curve. Sharp edges stay straight."""
    normals = {}
    for f in bm.faces:
        for v in f.verts:
            near = [g.normal for g in v.link_faces if g.normal.angle(f.normal, 0) < math.radians(50)]
            normals[f.index, v.index] = sum(near, Vector()).normalized()
    lift = {}
    for e in bm.edges:
        if len(e.link_faces) != 2 or e.calc_face_angle(0) > math.radians(50):
            continue
        a, b = e.verts
        middle = (a.co + b.co) / 2
        f = e.link_faces[0]
        off = sum(((v.co - middle).dot(normals[f.index, v.index]) * normals[f.index, v.index] for v in (a, b)), Vector()) / 2
        longest = 0.16 * e.calc_length()
        if off.length > longest:
            off *= longest / off.length
        lift[tuple(round(c, 6) for c in middle)] = off * 0.75
    old = set(bm.verts)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True)
    for v in bm.verts:
        if v not in old:
            off = lift.get(tuple(round(c, 6) for c in v.co))
            if off:
                v.co += off


def treated(source, width, step, solid, speckle):
    """A copy of the mesh with one step of the ladder."""
    segments, half, shortest = step
    me = source.copy()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.normal_update()
    bm.faces.index_update()
    bm.verts.index_update()
    if half:
        halve(bm)
        bm.normal_update()
    if segments:
        edges = []
        for e in bm.edges:
            if len(e.link_faces) != 2 or not e.is_convex or any(f.material_index not in solid for f in e.link_faces):
                continue
            angle = e.calc_face_angle(0)
            if not math.radians(50) <= angle <= math.radians(135):
                continue
            length = e.calc_length()
            # the faces beside it must be wide enough for the rounding
            if length < shortest * width or any(f.calc_area() / length < 1.2 * width for f in e.link_faces):
                continue
            edges.append(e)
        made = bmesh.ops.bevel(bm, geom=edges, offset=width, offset_type="OFFSET", segments=segments, profile=0.5,
                               affect="EDGES", clamp_overlap=True)
        worn = set(made["faces"])
    else:
        worn = set()
    layer = bm.loops.layers.float_color.get("Col")
    if layer:
        for f in bm.faces:
            if f.material_index in solid:
                c = f.calc_center_median()
                k = (1.14 if f in worn else 1.0) * (1 + speckle * noise(round(c.x, 2), round(c.y, 2), round(c.z, 2)))
                for loop in f.loops:
                    r, g, b, a = loop[layer]
                    loop[layer] = (r * k, g * k, b * k, a)
    bm.to_mesh(me)
    bm.free()
    me.update()
    return me


def extent(me):
    return [f(v.co[i] for v in me.vertices) for f in (min, max) for i in range(3)]


def soften(ob, width, budget, may_halve):
    me = ob.data
    solid = {i for i, m in enumerate(me.materials) if m.name.split(".")[0] == "Solid"}
    if not solid or "Col" not in me.color_attributes:
        return None
    if me.has_custom_normals:
        bpy.context.view_layer.objects.active = ob
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
        me = ob.data
    for step in LADDER:
        if step[1] and not may_halve:
            continue
        new = treated(me, width, step, solid, 0.04 if width > 0.01 else 0.0)  # none on hand things: it reads as facets
        # within budget, and no bigger or smaller than before (a folded cloth may swell when halved)
        if tris(new) <= budget and max(abs(a - b) for a, b in zip(extent(me), extent(new))) < 0.006:
            break
        bpy.data.meshes.remove(new)
    else:
        return None
    name = me.name
    ob.data = new
    bpy.data.meshes.remove(me)
    new.name = name
    new.shade_smooth()
    new.set_sharp_from_angle(angle=math.radians(50))
    bpy.context.view_layer.objects.active = ob
    mod = ob.modifiers.new("weighted", "WEIGHTED_NORMAL")
    mod.keep_sharp = True
    mod.weight = 60
    bpy.ops.object.modifier_apply(modifier=mod.name)
    unstack.mesh(ob.data)
    return step


def boxes():
    """Where every object is, in the world: must be the same after writing and reading again."""
    bpy.context.view_layer.update()
    out = {}
    for o in bpy.data.objects:
        if o.type == "MESH" and o.data.vertices:
            pts = [o.matrix_world @ v.co for v in o.data.vertices]
            out[o.name] = [min(p[i] for p in pts) for i in range(3)] + [max(p[i] for p in pts) for i in range(3)]
        else:
            out[o.name] = list(o.matrix_world.translation)
        out[o.name] += [v for row in o.matrix_world for v in row]  # and turned and scaled as before
    return out


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")


def treat(name):
    source = os.path.join(IN, name + ".fbx")
    load(source)
    if bpy.data.actions or any(o.type == "ARMATURE" for o in bpy.data.objects):
        print("SKIP", name, "it moves by itself")
        return
    want = boxes()  # as today's file is read
    # Written two ways by the scripts that made them: with the axes baked into the points (the object then reads
    # back turned a quarter) or into the object (it reads back upright). Write each the way it was.
    baked = any(abs(o.matrix_world.to_euler().x) > 0.1 for o in bpy.data.objects if o.parent is None)
    if baked:
        # stand the objects upright again, as the script made them: writing turns them once more
        bpy.ops.object.select_all(action="SELECT")
        bpy.context.view_layer.objects.active = next(o for o in bpy.data.objects if o.type == "MESH")
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    budget, width, may_halve = kind(name)
    near = [o for o in bpy.data.objects if o.type == "MESH" and (o.name.endswith("_LOD0") or "_LOD" not in o.name)]
    before = {o.name: tris(o.data) for o in near}
    total = sum(before.values())
    taken = []
    for o in near:
        # each object's share of the file's budget goes by its size
        step = soften(o, width, max(1, int(budget * before[o.name] / total)), may_halve)
        taken.append(step)
    after = sum(tris(o.data) for o in near)
    bpy.ops.object.select_all(action="SELECT")
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "EMPTY"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=baked, mesh_smooth_type="FACE",
                             colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
    load(path)
    got = boxes()
    assert sorted(got) == sorted(want), (name, sorted(got), sorted(want))
    worst = max(abs(a - b) for k in want for a, b in zip(want[k], got[k]))
    assert worst < 0.01, (name, worst, want, got)
    print("MODEL %s old %d new %d budget %d step %s off %.4f" % (name, total, after, budget, taken, worst))


def preview(names):
    """Old on the left, new on the right."""
    for name in names:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        engines = [e.identifier for e in type(scene.render).bl_rna.properties["engine"].enum_items]
        scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
        scene.render.resolution_x, scene.render.resolution_y = 1200, 600
        scene.view_settings.view_transform = "Standard"
        shown, wide = [], 0.0
        for n, path in enumerate((os.path.join(IN, name + ".fbx"), os.path.join(OUT, name + ".fbx"))):
            had = set(bpy.data.objects)
            bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
            new = [o for o in bpy.data.objects if o not in had]
            for o in new:
                if "_LOD1" in o.name:
                    bpy.data.objects.remove(o)
            new = [o for o in bpy.data.objects if o not in had]
            bpy.context.view_layer.update()
            pts = [o.matrix_world @ Vector(c) for o in new if o.type == "MESH" for c in o.bound_box]
            wide = wide or (max(p.x for p in pts) - min(p.x for p in pts)) * 1.15
            for o in new:
                if o.parent is None:
                    o.location.x += wide * n
            shown += pts
        material = bpy.data.materials.new("look")
        material.use_nodes = True
        nodes = material.node_tree.nodes
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        colour = nodes.new("ShaderNodeAttribute")
        colour.attribute_name = "Col"
        material.node_tree.links.new(colour.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.8
        for me in bpy.data.meshes:
            for i in range(len(me.materials)):
                me.materials[i] = material
        lo = Vector((min(p[i] for p in shown) for i in range(3)))
        hi = Vector((max(p[i] for p in shown) for i in range(3)))
        centre = (lo + hi) / 2 + Vector((wide / 2, 0, 0))
        size = max(wide * 2.1, (hi.z - lo.z) * 2.2, (hi.y - lo.y) * 1.6, 0.1)
        cam = bpy.data.cameras.new("c")
        cam.type, cam.ortho_scale = "ORTHO", size
        eye = bpy.data.objects.new("c", cam)
        scene.collection.objects.link(eye)
        way = Vector((0.35, -1, 0.75)).normalized()
        eye.location = centre + way * 20
        eye.rotation_euler = way.to_track_quat("Z", "Y").to_euler()
        scene.camera = eye
        for energy, colour_, to in ((3.0, (1, 0.85, 0.65), (-0.5, 0.7, -0.6)), (1.2, (0.4, 0.55, 1), (0.7, 0.2, -0.4))):
            sun = bpy.data.lights.new("s", "SUN")
            sun.energy, sun.color = energy, colour_
            o = bpy.data.objects.new("s", sun)
            o.rotation_euler = Vector(to).to_track_quat("-Z", "Y").to_euler()
            scene.collection.objects.link(o)
        world = bpy.data.worlds.new("w")
        world.use_nodes = True
        world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.09, 0.11, 0.18, 1)
        scene.world = world
        scene.render.filepath = os.path.join(OUT, "preview-%s.png" % name)
        bpy.ops.render.render(write_still=True)


names = open(os.path.join(HERE, "models")).read().split()
for each in names:
    treat(each)
preview([n for n in ("Axe", "Lantern", "FishingRod", "Mug", "SketchbookOpen", "Compass", "Kitchen3", "KitchenShell",
                     "Bedroom3", "Workshop3", "Greenhouse3", "Reading3", "Crate", "Campfire", "Tent") if n in names
         and os.path.exists(os.path.join(OUT, n + ".fbx"))])
