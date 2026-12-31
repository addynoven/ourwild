"""Builds the ruins' FBX files, RuinsLeaves.png and the Plan<Name>.json files, checks them, renders previews.
    tools/models/mac.sh ruins
Previews are sheets: one row per model: close, from further off, black silhouette, coarsest LOD."""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import leaves
from places import BUILD, LODS, model
from walk import write as write_plans
import os as _os
import sys as _sys
_sys.path[:0] = [_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), *up, "common") for up in (("..",), ("..", ".."))]
import unstack

OUT = sys.argv[sys.argv.index("--") + 1]
MATS = ("Solid", "Leaf", "Glow", "Glass")


def bl(p):
    """Unity space to Blender space; the FBX export turns it back."""
    return (-p[0], -p[2], p[1])


def leaf_image():
    a = leaves.atlas()
    img = bpy.data.images.new("RuinsLeaves", a.shape[1], a.shape[0], alpha=True)
    img.pixels.foreach_set(a.ravel())
    img.filepath_raw = os.path.join(OUT, "RuinsLeaves.png")
    img.file_format = "PNG"
    img.save()
    return img


LEAVES = None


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
        e.inputs["Strength"].default_value = 2.5
        nt.links.new(col.outputs["Color"], e.inputs["Color"])
        nt.links.new(e.outputs[0], out.inputs[0])
    elif name == "Glass":
        t = nt.nodes.new("ShaderNodeBsdfTransparent")
        g = nt.nodes.new("ShaderNodeBsdfGlossy")
        g.inputs["Roughness"].default_value = 0.05
        mix = nt.nodes.new("ShaderNodeMixShader")
        mix.inputs[0].default_value = 0.1
        nt.links.new(col.outputs["Color"], g.inputs["Color"])
        nt.links.new(t.outputs[0], mix.inputs[1])
        nt.links.new(g.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs[0])
        m.surface_render_method = "BLENDED"
    else:
        b = nt.nodes.new("ShaderNodeBsdfPrincipled")
        b.inputs["Roughness"].default_value = 0.9
        b.inputs["Specular IOR Level"].default_value = 0.15
        if name == "Leaf":
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = LEAVES
            mul = nt.nodes.new("ShaderNodeVectorMath")
            mul.operation = "MULTIPLY"
            nt.links.new(col.outputs["Color"], mul.inputs[0])
            nt.links.new(tex.outputs["Color"], mul.inputs[1])
            cut = nt.nodes.new("ShaderNodeMath")
            cut.operation = "GREATER_THAN"
            cut.inputs[1].default_value = 0.5
            nt.links.new(tex.outputs["Alpha"], cut.inputs[0])
            nt.links.new(mul.outputs[0], b.inputs["Base Color"])
            nt.links.new(cut.outputs[0], b.inputs["Alpha"])
        else:
            nt.links.new(col.outputs["Color"], b.inputs["Base Color"])
        nt.links.new(b.outputs[0], out.inputs[0])
    return m


def to_object(mdl, name):
    verts, index, faces, mats, cols, uvs, seen = [], {}, [], [], [], [], set()
    used = [n for n in MATS if any(f[2] == n for f in mdl.faces)]
    for pts, col, mat, winds, uv in mdl.faces:
        ids = []
        for p in pts:
            key = tuple(round(v, 4) for v in p)
            if key not in index:
                index[key] = len(verts)
                verts.append(bl(p))
            ids.append(index[key])
        whole = frozenset(ids)
        if len(whole) != len(ids) or whole in seen:
            continue
        seen.add(whole)
        faces.append(ids)
        mats.append(used.index(mat))
        cols.extend(v for w in winds for v in (col[0], col[1], col[2], w))
        uvs.extend(v for t in uv for v in t)
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    for n in used:
        me.materials.append(material(n))
    me.polygons.foreach_set("material_index", mats)
    layer = me.uv_layers.new(name="UVMap")
    layer.data.foreach_set("uv", uvs)
    attr = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    attr.data.foreach_set("color", cols)
    me.update()
    unstack.mesh(me)
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob


def clear():
    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.lights, bpy.data.cameras, bpy.data.materials):
        for x in list(coll):
            coll.remove(x)


def ntris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def export(name):
    clear()
    lods = LODS.get(name, 3)
    obs = [to_object(model(name, i), "%s_LOD%d" % (name, i)) for i in range(lods)]
    for o in obs:
        o.select_set(True)
    tris = [ntris(o) for o in obs]
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             colors_type="LINEAR", add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
    clear()
    bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
    back = sorted(bpy.data.objects, key=lambda o: o.name)
    assert [o.name for o in back] == ["%s_LOD%d" % (name, i) for i in range(lods)], [o.name for o in back]
    for o, want in zip(back, tris):
        assert ntris(o) == want, (o.name, ntris(o), want)
        attr = o.data.color_attributes.get("Col")
        assert attr, o.name + " lost its vertex colour"
        assert max(max(d.color[:3]) for d in attr.data) > 0.05, o.name + " is black"
        assert all(m.name.split(".")[0] in MATS for m in o.data.materials), [m.name for m in o.data.materials]
    wind = max(d.color[3] for d in back[0].data.color_attributes["Col"].data)
    size = os.path.getsize(path) / 1024
    pts = [back[0].matrix_world @ v.co for v in back[0].data.vertices]
    dim = [round(max(p[i] for p in pts) - min(p[i] for p in pts), 1) for i in range(3)]
    print("MODEL %-12s tris %s  %4.0f kB  wind %.2f  size x/z/y %s%s" % (name, tris, size, wind, dim, "  TOO BIG" if os.path.getsize(path) >= 500000 else ""))


# ---------------------------------------------------------------- previews

W, H = 640, 400


def flat(name, col):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (*col, 1)
    nt.links.new(e.outputs[0], out.inputs[0])
    return m


def black_leaf():
    m = bpy.data.materials.new("blackleaf")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = LEAVES
    cut = nt.nodes.new("ShaderNodeMath")
    cut.operation = "GREATER_THAN"
    cut.inputs[1].default_value = 0.5
    nt.links.new(tex.outputs["Alpha"], cut.inputs[0])
    t = nt.nodes.new("ShaderNodeBsdfTransparent")
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (0.004, 0.006, 0.012, 1)
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(cut.outputs[0], mix.inputs[0])
    nt.links.new(t.outputs[0], mix.inputs[1])
    nt.links.new(e.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs[0])
    return m


def poly(pts, mat):
    me = bpy.data.meshes.new("p")
    me.from_pydata([bl(p) for p in pts], [], [list(range(len(pts)))])
    me.materials.append(mat)
    o = bpy.data.objects.new("p", me)
    bpy.context.collection.objects.link(o)
    return o


def backdrop(yaw, dist, ground_col, hole):
    """Ground (cut where the plan cuts it) and two walls of fog-pale forest behind the model."""
    ground = flat("ground", ground_col)
    x0, x1, z0, z1 = hole if hole else (0, 0, 0, 0)
    for a, b, c, d in ((-300, x0, -300, 300), (x1, 300, -300, 300), (x0, x1, -300, z0), (x0, x1, z1, 300)):
        poly([(a, -0.02, c), (b, -0.02, c), (b, -0.02, d), (a, -0.02, d)], ground)
    fwd = (-math.sin(yaw), 0, -math.cos(yaw))
    side = (-fwd[2], 0, fwd[0])
    import random
    r = random.Random(5)
    for k, (off, col) in enumerate(((dist * 1.6 + 14, (0.045, 0.075, 0.14)), (dist * 2.6 + 30, (0.12, 0.15, 0.24)))):
        mat = flat("wood%d" % k, col)
        u = -off
        while u < off:
            h, w = r.uniform(4, 9) * (1 + k), r.uniform(1.2, 2.4) * (1 + k)
            base = (fwd[0] * off + side[0] * u, 0, fwd[2] * off + side[2] * u)
            outline = [(-w, -1), (-w * .35, h * .45), (-w * .55, h * .42), (0, h), (w * .55, h * .42), (w * .35, h * .45), (w, -1)]
            poly([(base[0] + side[0] * a, b, base[2] + side[2] * a) for a, b in outline], mat)
            u += w * r.uniform(0.8, 1.4)


def sun(direction, energy, col):
    d = bpy.data.lights.new("s", "SUN")
    d.energy, d.color = energy, col
    o = bpy.data.objects.new("s", d)
    o.rotation_euler = Vector(bl(direction)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(o)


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
    ramp.color_ramp.elements[1].position = 0.4
    ramp.color_ramp.elements[1].color = (*top, 1)
    nt.links.new(geo.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs["Z"], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], bg.inputs["Color"])
    bpy.context.scene.world = w


def shot(eye, look, lens, path):
    cam = bpy.data.cameras.new("c")
    cam.lens = lens
    cam.clip_end = 2000
    o = bpy.data.objects.new("c", cam)
    bpy.context.collection.objects.link(o)
    o.location = bl(eye)
    o.rotation_euler = (Vector(bl(look)) - Vector(bl(eye))).to_track_quat("-Z", "Y").to_euler()
    sc = bpy.context.scene
    sc.camera = o
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    a = np.empty(W * H * 4, np.float32)
    img.pixels.foreach_get(a)
    bpy.data.images.remove(img)
    os.remove(path)
    return a.reshape(H, W, 4)


def view(yaw, el, dist, look):
    return (look[0] + math.sin(yaw) * math.cos(el) * dist, look[1] + math.sin(el) * dist, look[2] + math.cos(yaw) * math.cos(el) * dist)


HOLES = {"RuinHouse": (-3.45, 1.85, -2.45, 0.45), "BridgeSmall": (-6, 6, -1.9, 1.9)}
# name: yaw of the camera (deg), elevation, close distance, height looked at, far distance
VIEWS = {"RuinChapel": (48, 14, 23, 3.8, 60), "RuinHouse": (-28, 22, 13, 1.8, 32), "RuinWall": (20, 12, 12, 1.4, 28),
         "RuinArch": (18, 10, 10.5, 2.0, 26), "RadioTower": (32, 6, 66, 18.0, 150), "CampOld": (15, 26, 8.0, 0.5, 18),
         "Rowboat": (58, 30, 6.0, 0.35, 15), "Oar": (78, 52, 3.0, 0.05, 8), "Signpost": (8, 8, 5.2, 1.5, 15), "Well": (28, 18, 6.5, 1.3, 16),
         "BridgeSmall": (68, 16, 11.5, 0.5, 28), "StoneCircle": (14, 24, 15, 1.0, 36)}


def scene(name, lod, yaw, dist, dusk=True):
    clear()
    ob = to_object(model(name, lod), name)
    if dusk:
        backdrop(yaw, dist, (0.010, 0.018, 0.028), HOLES.get(name))
        sky((0.020, 0.050, 0.140), (0.36, 0.24, 0.24))
        sun((-math.sin(yaw + 1.0), -0.55, -math.cos(yaw + 1.0)), 3.2, (1.0, 0.55, 0.25))
        sun((math.sin(yaw + 0.9), -0.75, math.cos(yaw + 0.9)), 1.4, (0.35, 0.52, 1.0))
    else:
        sky((0.45, 0.55, 0.70), (0.70, 0.74, 0.80))
        poly([(-90, -0.01, -90), (90, -0.01, -90), (90, -0.01, 90), (-90, -0.01, 90)], flat("pale", (0.45, 0.50, 0.60)))
        blk, bleaf = flat("black", (0.004, 0.006, 0.012)), black_leaf()
        for i, m in enumerate(ob.data.materials):
            if m.name == "Leaf":
                ob.data.materials[i] = bleaf
            elif m.name != "Glow":
                ob.data.materials[i] = blk
    return ob


def sheets(names, tag):
    tmp = os.path.join(OUT, "tmp.png")
    rows = []
    for name in names:
        yaw, el, dist, ly, far = VIEWS[name]
        yaw, el = math.radians(yaw), math.radians(el)
        look = (0, ly, 0)
        scene(name, 0, yaw, dist)
        cells = [shot(view(yaw, el, dist, look), look, 40, tmp)]
        scene(name, 0, yaw, dist * 0.6)
        if name == "RuinHouse":
            eye, at = (2.7, 3.4, -0.3), (-0.2, -0.9, -1.9)
        elif name == "RadioTower":
            eye, at = (5.5, 34.5, 6.5), (-0.6, 32.0, -0.4)
        elif name == "RuinChapel":
            eye, at = (0.6, 1.7, 4.6), (-0.3, 3.8, -6.0)
        else:
            eye, at = view(yaw + 2.3, max(el, 0.25), dist * 0.72, look), look
        cells.append(shot(eye, at, 28, tmp))
        scene(name, 0, yaw, far, dusk=False)
        cells.append(shot(view(yaw, math.radians(3), far, (0, ly, 0)), (0, ly, 0), 70, tmp))
        lods = LODS.get(name, 3)
        scene(name, lods - 1, yaw, dist * 1.4)
        cells.append(shot(view(yaw, el, dist * 1.4, look), look, 40, tmp))
        rows.append(np.concatenate(cells, axis=1))
    a = np.concatenate(rows[::-1], axis=0)
    img = bpy.data.images.new("sheet", a.shape[1], a.shape[0], alpha=True)
    img.pixels.foreach_set(a.ravel())
    img.filepath_raw = os.path.join(OUT, "preview-%s.png" % tag)
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


PREVIEW = list(BUILD)  # cut this down for a quick round


def setup():
    sc = bpy.context.scene
    engines = [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 8
    sc.render.resolution_x, sc.render.resolution_y = W, H
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"


LEAVES = leaf_image()
lost = write_plans(OUT)
assert not lost, lost
for name in BUILD:
    export(name)
setup()
names = PREVIEW
for i in range(0, len(names), 3):
    sheets(names[i:i + 3], "sheet%d" % (i // 3 + 1))
