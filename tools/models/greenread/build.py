"""Builds the greenhouse's and the reading room's FBX files, checks them, and renders previews.
    tools/models/mac.sh greenread        (the plans are written by walk.py, which needs no Blender)"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import green
import reading
from cabin_bg import build_shell as cabin_shell, build_deck as cabin_deck
from geo import Model, rng
sys.path[:0] = [os.path.join(os.path.dirname(os.path.abspath(__file__)), *up, "common") for up in (("..",), ("..", ".."))]
import unstack

OUT = sys.argv[sys.argv.index("--") + 1]
ONLY = os.environ.get("GREENREAD_ONLY", "green-inside read-inside 15m")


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


def to_object(model, name, keep=None):
    verts, index, faces, mats, cols = [], {}, [], [], []
    used = [n for n in ("Solid", "Glow", "Glass") if any(f[2] == n for f in model.faces)]
    seen = {}
    for pts, col, mat in model.faces:
        if keep and not keep(pts, mat):
            continue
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
    loose = sorted({i for f in faces for i in f})
    remap = {old: new for new, old in enumerate(loose)}
    me = bpy.data.meshes.new(name)
    me.from_pydata([verts[i] for i in loose], [], [[remap[i] for i in f] for f in faces])
    for n in used:
        me.materials.append(material(n))
    me.polygons.foreach_set("material_index", mats)
    attr = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    data = []
    for poly, col in zip(me.polygons, cols):
        data.extend((col[0], col[1], col[2], 0.0) * poly.loop_total)
    attr.data.foreach_set("color", data)
    me.update()
    unstack.mesh(me)
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)


BUILDERS = {"GreenhouseShell": green.build_shell, "ReadingShell": reading.build_shell}
for s in (1, 2, 3):
    BUILDERS["Greenhouse%d" % s] = lambda lod, s=s: green.build_step(s, lod)
    BUILDERS["Reading%d" % s] = lambda lod, s=s: reading.build_step(s, lod)


def export():
    for name, build in sorted(BUILDERS.items()):
        clear()
        obs = [to_object(build(lod), "%s_LOD%d" % (name, lod)) for lod in (0, 1)]
        for o in obs:
            o.select_set(True)
        tris = [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs]
        limit = (10000, 1000) if name.endswith("Shell") else (16000, 5000)
        assert tris[0] <= limit[0] and tris[1] <= limit[1], (name, tris)
        path = os.path.join(OUT, name + ".fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                                 colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
        clear()
        bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
        back = sorted(bpy.data.objects, key=lambda o: o.name)
        assert [o.name for o in back] == ["%s_LOD0" % name, "%s_LOD1" % name], [o.name for o in back]
        for o, want in zip(back, tris):
            got = sum(len(p.vertices) - 2 for p in o.data.polygons)
            assert got == want, (o.name, got, want)
            attr = o.data.color_attributes.get("Col")
            assert attr, o.name + " lost its vertex colour"
            assert max(max(d.color[:3]) for d in attr.data) > 0.05, o.name + " is black"
            assert all(m.name.split(".")[0] in ("Solid", "Glow", "Glass") for m in o.data.materials)
        size = os.path.getsize(path) / 1024
        print("MODEL %-18s LOD0 %6d LOD1 %6d  %6.0f kB%s" % (name, tris[0], tris[1], size, "  TOO BIG" if size > 500 else ""))
        for m in list(bpy.data.materials):
            bpy.data.materials.remove(m)


# ---------------------------------------------------------------- previews
def flat(name, col):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (*col, 1)
    nt.links.new(e.outputs[0], out.inputs[0])
    return m


def poly(pts, mat):
    me = bpy.data.meshes.new("bg")
    me.from_pydata([bl(p) for p in pts], [], [list(range(len(pts)))])
    me.materials.append(mat)
    o = bpy.data.objects.new("bg", me)
    bpy.context.collection.objects.link(o)
    return o


def scenery():
    """Ground and layers of forest in fog, for the pictures only."""
    r = random.Random(3)
    ground = flat("ground", (0.006, 0.011, 0.022))
    poly([(-70, -0.01, -70), (70, -0.01, -70), (70, -0.01, 30), (-70, -0.01, 30)], ground)
    for layer, (dist, col) in enumerate(((24, (0.012, 0.025, 0.055)), (38, (0.035, 0.070, 0.135)), (56, (0.10, 0.15, 0.25)))):
        mat = flat("trees%d" % layer, col)
        for side in ("back", "right", "left"):
            d = dist
            u = -d - 10
            while u < d + 10:
                h, w = r.uniform(5, 11), r.uniform(1.2, 2.3)
                dd = d + r.uniform(-3, 3)
                outline = [(-w, 0)]
                for k in range(4):
                    outline += [(-w * (1 - k / 4.4) * 0.45, h * (k / 4 + 0.17)), (-w * (1 - (k + 1) / 4.6), h * (k / 4 + 0.13))]
                outline += [(0, h * 1.12)] + [(-a, b * r.uniform(0.94, 1.04)) for a, b in reversed(outline)]
                at = {"back": lambda a: (u + a, 0, -dd), "right": lambda a: (dd, 0, u + a), "left": lambda a: (-dd - 6, 0, u + a)}[side]
                poly([(at(a)[0], b - 0.2, at(a)[2]) for a, b in outline], mat)
                u += w * r.uniform(0.9, 1.5)


def sky(top, horizon):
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
    bpy.context.scene.world = w


def light(kind, pos, energy, col, size=0.08):
    d = bpy.data.lights.new("l", kind)
    d.energy, d.color = energy, col
    if kind == "POINT":
        d.shadow_soft_size = size
    o = bpy.data.objects.new("l", d)
    d.use_shadow = energy > 8
    o.location = bl(pos)
    bpy.context.collection.objects.link(o)
    return o


def evening(plans, step, inside=1.0):
    sun = light("SUN", (0, 10, 0), 1.4, (1.0, 0.45, 0.18))
    sun.rotation_euler = Vector(bl((0.55, -0.35, -0.6))).to_track_quat("-Z", "Y").to_euler()
    fill = light("SUN", (0, 10, 0), 0.6, (0.25, 0.42, 1.0))
    fill.rotation_euler = Vector(bl((-0.5, -0.7, -0.3))).to_track_quat("-Z", "Y").to_euler()
    warm = (1.0, 0.55, 0.22)
    for plan in plans:
        for l in plan["lamps"]:
            if l.get("step", step) == step:
                light("POINT", (l["x"], l["y"], l["z"]), (7 if "string" in l["name"] else 20) * inside, warm)
    light("POINT", (-5.9, 2.5, -1.0), 16 * inside, warm, 0.5)
    light("POINT", (-5.9, 2.5, -5.0), 10 * inside, warm, 0.5)


def shot(name, eye, look, lens):
    if ONLY and name not in ONLY.split():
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
    sc.render.filepath = os.path.join(OUT, "preview-%s.png" % name)
    bpy.ops.render.render(write_still=True)


def put(model, name, keep=None):
    return to_object(model, name, keep)


def whole(step):
    clear()
    put(cabin_shell(0), "house")
    put(cabin_deck(0), "deck")
    obs = [put(green.build_shell(0), "gs"), put(reading.build_shell(0), "rs"), put(green.build_step(step, 0), "g"), put(reading.build_step(step, 0), "r")]
    bpy.context.view_layer.update()
    return obs


def mid(pts, i):
    return sum(p[i] for p in pts) / len(pts)


def render():
    sc = bpy.context.scene
    engines = [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 12
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = "Standard"
    plans = [green.plan(), reading.plan()]
    dusk = ((0.012, 0.030, 0.095), (0.30, 0.22, 0.26))
    for step in (1, 2, 3):
        # doll's house: the roof and the near walls taken off
        for room, name, eye, look, keep in (
                (green, "green", (-1.9, 5.6, -1.3), (-6.0, 0.8, -5.1), lambda p, m: m != "Glass" and mid(p, 1) < 1.25),
                (reading, "read", (-3.3, 5.3, 2.9), (-6.1, 0.9, -1.2), lambda p, m: m != "Glass" and mid(p, 1) < 2.75 and mid(p, 2) < 0.98)):
            clear()
            put(room.build_shell(0), "shell", keep)
            put(room.build_step(step, 0), "step")
            scenery()
            evening(plans, step)
            sky(*dusk)
            shot("%s-step%d" % (name, step), eye, look, 40)
    whole(3)
    scenery()
    evening(plans, 3)
    sky(*dusk)
    shot("green-inside", (-4.12, 2.25, -5.0), (-7.0, 1.35, -5.15), 14)
    shot("read-inside", (-4.1, 2.25, 0.3), (-7.2, 1.35, -1.5), 14)
    shot("read-shelves", (-6.0, 2.0, 0.55), (-5.6, 1.45, -2.8), 17)
    shot("read-desk", (-5.6, 2.15, -1.5), (-6.1, 1.3, 1.0), 20)
    shot("read-window", (-5.0, 1.95, -0.2), (-8.0, 1.6, -1.2), 20)
    shot("green-near", (-10.2, 2.8, 0.8), (-6.0, 1.7, -4.5), 36)
    shot("green-front", (-7.6, 2.2, 0.2), (-5.9, 1.8, -4.5), 32)
    shot("near", (-12.5, 2.4, 2.2), (-6.5, 1.8, -1.8), 36)
    shot("15m", (-18.0, 4.0, 6.0), (-5.0, 1.8, -2.5), 42)
    black = flat("black", (0.002, 0.003, 0.006))
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name != "bg":
            glassy = [i for i, mm in enumerate(o.data.materials) if mm.name.startswith("Glass")]
            for i in range(len(o.data.materials)):
                if i not in glassy:
                    o.data.materials[i] = black
        elif o.type == "MESH":
            o.hide_render = True
    sky((0.45, 0.55, 0.70), (0.70, 0.74, 0.80))
    shot("silhouette", (-18.0, 2.5, 6.0), (-5.5, 1.8, -2.5), 42)


def gaps():
    """Each shell alone against magenta, seen from its middle into every corner and up: a gap shows at once.
    The house and the kitchen wall are flat stand-ins as far in as their outer faces can be; glass is solid grey."""
    sc = bpy.context.scene
    engines = [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 8
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = "Standard"
    for room, name, builder, (x0, x1, z0, z1), eye, (wx, top, door) in (
            (reading, "read", reading.build_shell, (-8.0, -4.03, -2.95, 1.2), (-5.9, 1.8, -0.9), (-4.004, 3.6, (-0.55, 0.40))),
            (green, "green", green.build_shell, (-8.0, -4.0, -7.0, -3.03), (-6.0, 1.9, -5.0), (-3.99, 2.75, (-5.5, -4.55)))):
        clear()
        ob = put(builder(0), "shell")
        grey = flat("pane_%s" % name, (0.10, 0.14, 0.18))
        for i, mm in enumerate(ob.data.materials):
            if mm.name.startswith("Glass"):
                ob.data.materials[i] = grey
        wall = flat("wall_%s" % name, (0.05, 0.08, 0.05))
        for a, b, y0, y1 in ((z0 - 0.3, door[0], 0.0, top), (door[1], z1 + 0.3, 0.0, top), (door[0], door[1], 2.7, top)):
            poly([(wx, y0, a), (wx, y0, b), (wx, y1, b), (wx, y1, a)], wall)
        for dx, dz in ((-0.8, -0.6), (0.8, 0.6)):
            light("POINT", (eye[0] + dx, 2.3, eye[2] + dz), 30, (1.0, 0.8, 0.6), 0.4)
        sky((1.0, 0.0, 1.0), (1.0, 0.0, 1.0))
        for n, (cx, cz) in enumerate(((x0, z0), (x0, z1), (x1, z0), (x1, z1))):
            shot("gap-%s-corner%d" % (name, n + 1), eye, (cx, 1.85, cz), 13)
        shot("gap-%s-up" % name, (eye[0], 1.2, eye[2]), (eye[0] - 0.05, 5.0, eye[2]), 11)
        if name == "read":   # close on the joints: the view from the door, and both corners past the window seat
            shot("gap-read-door", (-4.5, 2.1, -0.4), (-8.0, 2.05, -0.75), 16)
            shot("gap-read-nook-front", (-6.6, 2.1, -0.1), (-7.9, 2.0, 1.03), 18)
            shot("gap-read-nook-back", (-6.6, 2.1, -1.6), (-7.9, 2.0, -2.78), 18)


export()
picked, ONLY = ONLY, ""
gaps()
ONLY = picked
render()
