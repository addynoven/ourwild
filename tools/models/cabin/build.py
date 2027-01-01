"""Builds the cabin's FBX files in Blender, checks them, and renders previews.
    tools/models/mac.sh cabin
The plan (plan.json) is written by walk.py, which needs no Blender."""
import math
import os
import random
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import geo
from room import build_room, plan as make_plan, PLACES, STOOLS, F
from shell import build_shell, build_deck, build_door, build_plug, PLUG_NAMES, DOOR_HINGE
from places import build_place, build_stool, PLACES as PLACE_MODELS
from walk import walk, missed
sys.path[:0] = [os.path.join(os.path.dirname(os.path.abspath(__file__)), *up, "common") for up in (("..",), ("..", ".."))]
import unstack

OUT = sys.argv[sys.argv.index("--") + 1]
ONLY_CHECK = os.environ.get("CABIN_NO_RENDER")
SHOW_FINE = False  # which cabin the pictures and the mesh check show


def bl(p):
    """Unity space to Blender space; the FBX export turns it back."""
    return (-p[0], -p[2], p[1])


def material(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    col = nt.nodes.new("ShaderNodeAttribute")
    col.attribute_name = "Col"
    if name == "Glow":
        e = nt.nodes.new("ShaderNodeEmission")
        e.inputs["Strength"].default_value = 3.0
        nt.links.new(col.outputs["Color"], e.inputs["Color"])
        nt.links.new(e.outputs[0], out.inputs[0])
    elif name == "Glass":
        t = nt.nodes.new("ShaderNodeBsdfTransparent")
        g = nt.nodes.new("ShaderNodeBsdfGlossy")
        g.inputs["Roughness"].default_value = 0.05
        mix = nt.nodes.new("ShaderNodeMixShader")
        mix.inputs[0].default_value = 0.08
        nt.links.new(col.outputs["Color"], g.inputs["Color"])
        nt.links.new(t.outputs[0], mix.inputs[1])
        nt.links.new(g.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs[0])
        m.surface_render_method = "BLENDED"
    else:
        b = nt.nodes.new("ShaderNodeBsdfPrincipled")
        b.inputs["Roughness"].default_value = 0.85
        b.inputs["Specular IOR Level"].default_value = 0.2
        nt.links.new(col.outputs["Color"], b.inputs["Base Color"])
        nt.links.new(b.outputs[0], out.inputs[0])
    return m


def soften(ob):
    """Smooth over rounded edges, sharp at corners; the big faces keep their own normal."""
    me = ob.data
    me.shade_smooth()
    me.set_sharp_from_angle(angle=math.radians(50))
    mod = ob.modifiers.new("weighted", "WEIGHTED_NORMAL")
    mod.keep_sharp = True
    mod.weight = 60
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=mod.name)


def to_object(model, name):
    verts, index, faces, mats, cols = [], {}, [], [], []
    order = ["Solid", "Glow", "Glass"]
    used = [n for n in order if any(f[2] == n for f in model.faces)]
    seen = {}
    for pts, col, mat in model.faces:
        ids = []
        for p in pts:
            key = tuple(round(v, 5) for v in p)
            if key not in index:
                index[key] = len(verts)
                verts.append(bl(p))
            ids.append(index[key])
        if len(set(ids)) != len(ids):
            continue
        # two faces on the same corners are where two pieces touch: nobody sees them
        seen.setdefault(frozenset(ids), []).append((ids, col, mat))
    for same in seen.values():
        if len(same) > 1:
            continue
        ids, col, mat = same[0]
        faces.append(ids)
        mats.append(used.index(mat))
        cols.append(col)
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    for n in used:
        me.materials.append(material(n))
    me.polygons.foreach_set("material_index", mats)
    attr = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    data = []
    for poly, col in zip(me.polygons, cols):
        for c in col if isinstance(col, list) else [col] * poly.loop_total:
            data.extend((c[0], c[1], c[2], 0.0))
    attr.data.foreach_set("color", data)
    me.update()
    unstack.mesh(me)
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    if model.fine:
        soften(ob)
    return ob


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)


BUILDERS = {"CabinShell": build_shell, "CabinDeck": build_deck, "CabinDoor": build_door, "CabinRoom": build_room, "CabinStool": build_stool}
BUILDERS.update({n: (lambda lod, room=room: build_plug(room, lod)) for room, n in PLUG_NAMES.items()})
BUILDERS.update({n: (lambda lod, n=n: build_place(n, lod)) for n in PLACE_MODELS})


def built(build, lod, fine):
    geo.FINE = fine and lod == 0  # the far level is the same for both
    model = build(lod)
    geo.FINE = False
    return model


def export(fine=False):
    folder = os.path.join(OUT, "ModelsFine") if fine else OUT
    os.makedirs(folder, exist_ok=True)
    for name, build in BUILDERS.items():
        clear()
        obs = [to_object(built(build, lod, fine), "%s_LOD%d" % (name, lod)) for lod in (0, 1)]
        for o in obs:
            o.select_set(True)
        tris = [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs]
        path = os.path.join(folder, name + ".fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                                 colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
        clear()
        bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
        back = sorted((o for o in bpy.data.objects), key=lambda o: o.name)
        assert [o.name for o in back] == ["%s_LOD0" % name, "%s_LOD1" % name], [o.name for o in back]
        for o, want in zip(back, tris):
            got = sum(len(p.vertices) - 2 for p in o.data.polygons)
            assert got == want, (o.name, got, want)
            attr = o.data.color_attributes.get("Col")
            assert attr, o.name + " lost its vertex colour"
            assert max(max(d.color[:3]) for d in attr.data) > 0.05, o.name + " is black"
            assert all(m.name.split(".")[0] in ("Solid", "Glow", "Glass") for m in o.data.materials)
        pts = [back[0].matrix_world @ v.co for v in back[0].data.vertices]
        lo = [round(min(p[i] for p in pts), 2) for i in range(3)]
        hi = [round(max(p[i] for p in pts), 2) for i in range(3)]
        print("MODEL" + ("-FINE" if fine else "") + " %-18s LOD0 %6d LOD1 %6d  %6.0f kB  blender bounds %s %s" % (name, tris[0], tris[1], os.path.getsize(path) / 1024, lo, hi))
        for m in list(bpy.data.materials):
            bpy.data.materials.remove(m)


def place(build, name, pos=(0, 0, 0), yaw=0):
    o = to_object(built(build, 0, SHOW_FINE), name)
    o.location = bl(pos)
    o.rotation_euler = (0, 0, -math.radians(yaw))
    return o


def compose(models):
    """The whole cabin; `models` names what stands in each of the four places."""
    clear()
    obs = [place(build_shell, "shell"), place(build_deck, "deck"), place(build_room, "room"), place(build_door, "door", DOOR_HINGE)]
    obs += [place(BUILDERS[n], n) for n in PLUG_NAMES.values()]
    for (spot, y, x, z, yaw), model in zip(PLACES, models):
        obs.append(place(BUILDERS[model], spot, (x, y, z), yaw))
    for i, (x, z) in enumerate(STOOLS):
        obs.append(place(build_stool, "stool%d" % i, (x, F, z)))
    bpy.context.view_layer.update()
    return obs


def check_meshes(obs, plan):
    """Walks the plan's reachable places through the real meshes: nothing in the body, a floor under the feet."""
    verts, faces, owner = [], [], []
    for o in obs:
        if o.name == "door":
            continue
        start = len(verts)
        verts.extend(o.matrix_world @ v.co for v in o.data.vertices)
        for p in o.data.polygons:
            faces.append([start + i for i in p.vertices])
            owner.append(o.name)
    tree = BVHTree.FromPolygons(verts, faces)
    bad, hollow, count, where, holes = 0, 0, 0, {}, {}
    for x, y, z in walk(plan)[::5]:
        count += 1
        for h in (0.75, 1.1, 1.5):
            hit = tree.find_nearest(Vector(bl((x, y + h, z))), 0.18)
            if hit[0] is not None:
                bad += 1
                key = (owner[hit[2]], round(x), round(y + h, 1), round(z))
                where[key] = where.get(key, 0) + 1
                break
        if y > 0.01:
            hits = [tree.ray_cast(Vector(bl((x + d, y + 0.40, z + d))), Vector((0, 0, -1)), 0.75)[0] for d in (0.0, -0.03, 0.03)]
            if all(h is None or abs(h.z - y) > 0.30 for h in hits):
                hollow += 1
                key = (round(x * 2) / 2, round(y, 2), round(z * 2) / 2)
                holes[key] = holes.get(key, 0) + 1
    print("CHECK places %d, body in a mesh %d, no floor under the feet %d" % (count, bad, hollow))
    for key, n in sorted(where.items(), key=lambda kv: -kv[1])[:8]:
        print("CHECK   in", key, n)
    for key, n in sorted(holes.items(), key=lambda kv: -kv[1])[:8]:
        print("CHECK   no floor at", key, n)
    # every plan box of furniture has mesh inside it
    empty = [b["name"] for b in plan["furniture"]
             if not any(b["x0"] - .02 <= -v.x <= b["x1"] + .02 and b["y0"] - .02 <= v.z <= b["y1"] + .02 and b["z0"] - .02 <= -v.y <= b["z1"] + .02 for v in verts)]
    print("CHECK boxes without mesh:", empty)


# ---------------------------------------------------------------- previews

def flat(name, col, strength=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (*col, 1)
    e.inputs["Strength"].default_value = strength
    nt.links.new(e.outputs[0], out.inputs[0])
    return m


def poly(name, pts, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata([bl(p) for p in pts], [], [list(range(len(pts)))])
    me.materials.append(mat)
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def scenery():
    """Stand-ins for the lake, the shore and layers of forest in fog, for the pictures only."""
    r = random.Random(3)
    ground = bpy.data.materials.new("ground")
    ground.use_nodes = True
    ground.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.008, 0.014, 0.022, 1)
    ground.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
    water = bpy.data.materials.new("water")
    water.use_nodes = True
    b = water.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.015, 0.035, 0.085, 1)
    b.inputs["Roughness"].default_value = 0.16
    poly("shore", [(-70, 0, -70), (70, 0, -70), (70, 0, 3.2), (14, 0, 3.6), (6, 0, 2.9), (-7, 0, 3.3), (-70, 0, 6)], ground)
    poly("lake", [(-90, -0.22, -2), (90, -0.22, -2), (90, -0.22, 90), (-90, -0.22, 90)], water)
    for layer, (dist, col) in enumerate(((24, (0.012, 0.025, 0.055)), (38, (0.035, 0.070, 0.135)), (56, (0.10, 0.15, 0.25)))):
        mat = flat("trees%d" % layer, col)
        for side in ("back", "front", "left", "right"):
            if side == "front" and layer == 0:
                continue
            d = dist + (14 if side == "front" else 0)
            u = -d - 10
            while u < d + 10:
                h, w = r.uniform(5, 11), r.uniform(1.2, 2.3)
                dd = d + r.uniform(-3, 3)
                outline = [(-w, 0)]
                for k in range(4):
                    outline += [(-w * (1 - k / 4.4) * 0.45, h * (k / 4 + 0.17)), (-w * (1 - (k + 1) / 4.6), h * (k / 4 + 0.13))]
                outline += [(0, h * 1.12)] + [(-a, b * r.uniform(0.94, 1.04)) for a, b in reversed(outline)]
                at = {"back": lambda a: (u + a, 0, -dd), "front": lambda a: (u + a, 0, dd), "left": lambda a: (-dd, 0, u + a), "right": lambda a: (dd, 0, u + a)}[side]
                poly("tree", [(at(a)[0], b - 0.2, at(a)[2]) for a, b in outline], mat)
                u += w * r.uniform(0.9, 1.5)


def sky(top, horizon, strength=1.0):
    w = bpy.data.worlds.new("sky")
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    geo = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.02
    ramp.color_ramp.elements[0].color = (*horizon, 1)
    ramp.color_ramp.elements[1].position = 0.45
    ramp.color_ramp.elements[1].color = (*top, 1)
    nt.links.new(geo.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs["Z"], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = strength
    bpy.context.scene.world = w


def light(kind, pos, energy, col, size=0.08):
    d = bpy.data.lights.new("l", kind)
    d.energy, d.color = energy, col
    if kind == "POINT":
        d.shadow_soft_size = size
    o = bpy.data.objects.new("l", d)
    o.location = bl(pos)
    bpy.context.collection.objects.link(o)
    return o


def evening(plan):
    for o in [o for o in bpy.data.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    sun = light("SUN", (0, 10, 0), 1.3, (1.0, 0.45, 0.18))
    sun.rotation_euler = Vector(bl((-0.55, -0.28, -0.75))).to_track_quat("-Z", "Y").to_euler()
    fill = light("SUN", (0, 10, 0), 0.5, (0.25, 0.42, 1.0))
    fill.rotation_euler = Vector(bl((0.5, -0.7, 0.4))).to_track_quat("-Z", "Y").to_euler()
    warm = (1.0, 0.55, 0.22)
    power = {"stove_fire": 25, "table_lamp": 60, "kitchen_lamp": 30, "floor_lamp": 30, "desk_lamp": 12, "loft_lamp": 14, "door_lamp": 25, "deck_lantern": 14}
    for l in plan["lamps"]:
        light("POINT", (l["x"], l["y"], l["z"]), power[l["name"]], warm)
    for p in plan["places"]:
        light("POINT", (p["lamp"]["x"], p["lamp"]["y"], p["lamp"]["z"] + 0.02), 6, warm, 0.04)
    light("POINT", (0.0, 3.9, -1.4), 22, warm, 0.6)  # soft bounce under the roof
    light("POINT", (0.0, 2.2, -1.5), 14, warm, 0.6)


def shot(name, eye, look, lens):
    wanted = os.path.join(os.path.dirname(os.path.abspath(__file__)), "shots.txt")
    if os.path.exists(wanted) and name not in open(wanted).read().split():
        return
    cam = bpy.data.cameras.new(name)
    cam.lens = lens
    cam.clip_start = 0.05
    o = bpy.data.objects.new(name, cam)
    bpy.context.collection.objects.link(o)
    o.location = bl(eye)
    o.rotation_euler = (Vector(bl(look)) - Vector(bl(eye))).to_track_quat("-Z", "Y").to_euler()
    sc = bpy.context.scene
    sc.camera = o
    sc.render.filepath = os.path.join(OUT, "preview-%s%s.png" % ("fine-" if SHOW_FINE else "", name))
    bpy.ops.render.render(write_still=True)


def render(plan):
    sc = bpy.context.scene
    engines = [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 32
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = "Standard"
    full = ["CabinBed"] * 4
    compose(full)
    scenery()
    evening(plan)
    sky((0.012, 0.030, 0.095), (0.30, 0.22, 0.26))
    shot("lake-evening", (-6.5, 1.5, 15.0), (0.3, 2.1, 1.0), 40)
    shot("near", (9.0, 2.3, 7.5), (0.8, 1.8, 0.8), 34)
    shot("roof", (10.5, 8.2, 10.0), (0.0, 3.4, 0.3), 42)
    shot("door-close", (6.9, 1.9, 3.3), (4.0, 1.55, 1.75), 32)
    shot("outside-right", (9.5, 1.8, -1.0), (4.0, 1.4, -0.2), 30)
    shot("outside-corner", (-8.5, 1.9, 7.5), (-3.6, 1.5, 2.2), 36)
    shot("side-front", (1.5, 2.2, 15.0), (0.3, 2.0, 0.0), 38)
    shot("side-back", (-2.0, 2.0, -13.0), (0.0, 1.9, 0.0), 38)
    shot("side-left", (-13.0, 2.0, -1.5), (0.0, 1.9, 0.5), 38)
    shot("side-right", (13.5, 2.0, 1.0), (0.0, 1.9, 0.8), 38)
    shot("back-close", (2.8, 1.6, -8.0), (-0.2, 1.5, -3.0), 30)
    shot("15m", (10.5, 3.6, -10.5), (0.0, 2.0, 0.0), 42)
    shot("inside-door", (3.45, 2.25, 2.05), (-1.4, 1.35, -0.7), 16)
    shot("sofa-window", (-0.95, 1.85, -0.55), (-0.7, 1.9, 3.0), 17)
    shot("kitchen", (0.15, 2.05, -0.35), (2.5, 1.45, -2.6), 21)
    shot("loft", (0.15, 4.30, 0.55), (-0.1, 3.1, -1.9), 15)
    shot("players-4", (0.0, 4.35, 2.60), (0.0, 2.05, -1.2), 14)
    compose(["CabinBed", "CabinNookReading", "CabinNookPlants", "CabinNookStore"])
    scenery()
    evening(plan)
    shot("players-1", (0.0, 4.35, 2.60), (0.0, 2.05, -1.2), 14)
    # the four place models side by side
    clear()
    for i, n in enumerate(PLACE_MODELS):
        place(BUILDERS[n], n, ((i % 2) * 2.5 - 1.25, 0, (i // 2) * -1.6 + 0.8), 0)
    poly("floor", [(-6, -0.001, -6), (6, -0.001, -6), (6, -0.001, 6), (-6, -0.001, 6)], flat("pale", (0.10, 0.13, 0.20)))
    for o in [o for o in bpy.data.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    sun = light("SUN", (0, 10, 0), 2.5, (1.0, 0.75, 0.5))
    sun.rotation_euler = Vector(bl((-0.4, -0.7, -0.6))).to_track_quat("-Z", "Y").to_euler()
    sky((0.10, 0.16, 0.30), (0.35, 0.40, 0.50))
    shot("places", (0.0, 3.3, 4.2), (0.0, 0.2, -0.1), 36)
    compose(full)
    black = flat("black", (0.002, 0.003, 0.006))
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name in ("shell", "deck", "door"):
            o.data.materials.clear()
            o.data.materials.append(black)
    bpy.data.objects.remove(bpy.data.objects["room"])
    sky((0.45, 0.55, 0.70), (0.70, 0.74, 0.80))
    shot("silhouette", (-11.0, 2.0, 14.0), (0.3, 2.3, 1.0), 40)


build_room(0)
plan = make_plan()
assert not missed(plan, walk(plan)), "the plan cannot be walked"
for fine in (False, True):
    SHOW_FINE = fine
    export(fine)
    obs = compose(["CabinBed"] * 4)
    check_meshes(obs, plan)
    if not ONLY_CHECK:
        render(plan)
