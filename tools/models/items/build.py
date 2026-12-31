"""Hand items, the held tools and every icon.    tools/models/mac.sh items
only.txt (not committed) with ids or model names makes a quick round of just those."""
import math
import os
import random
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Vector

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import held
import kit
import made
import nature
sys.path[:0] = [os.path.join(os.path.dirname(os.path.abspath(__file__)), *up, "common") for up in (("..",), ("..", ".."))]
import unstack

OUT = sys.argv[sys.argv.index("--") + 1]
ONLY = set(open(os.path.join(HERE, "only.txt")).read().split()) if os.path.exists(os.path.join(HERE, "only.txt")) else None
TMP = tempfile.mkdtemp()


def camel(i):
    return "".join(w.capitalize() for w in i.split("_"))


def bl(p):
    """Unity space to Blender space. This mirrors, so faces are wound the other way round."""
    return (-p[0], -p[2], p[1])


def build(fn, name):
    kit.rng.seed(sum(map(ord, fn.__name__)) * 7)  # a change to one item leaves the others alone
    m = kit.Model(name)
    fn(m)
    return m


def material(name, icon=False):
    key = name + ("_icon" if icon else "")
    m = bpy.data.materials.get(key)
    if m:
        return m
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    col = nt.nodes.new("ShaderNodeAttribute")
    col.attribute_name = "Col"
    if name == "Glow":
        e = nt.nodes.new("ShaderNodeEmission")
        e.inputs["Strength"].default_value = 1.05 if icon else 2.0
        nt.links.new(col.outputs["Color"], e.inputs["Color"])
        nt.links.new(e.outputs[0], out.inputs[0])
        return m
    b = nt.nodes.new("ShaderNodeBsdfPrincipled")
    b.inputs["Roughness"].default_value = 0.2 if name == "Glass" else 0.8
    b.inputs["Specular IOR Level"].default_value = 0.2
    nt.links.new(col.outputs["Color"], b.inputs["Base Color"])
    if name == "Glass":
        b.inputs["Alpha"].default_value = 0.34
        m.surface_render_method = "BLENDED"
        m.use_transparency_overlap = False
        m.use_backface_culling = True
    nt.links.new(b.outputs[0], out.inputs[0])
    return m


def to_object(model, name, icon=False, offset=(0, 0, 0)):
    verts, faces, mats, cols, smooth = [], [], [], [], []
    order = [n for n in ("Solid", "Glow", "Glass") if any(p[1] == n for p in model.parts)]
    for fs, mat, sm in model.parts:
        index = {}
        for pts, col in fs:
            ids = []
            for p in pts:
                key = tuple(round(v, 5) for v in p)
                if key not in index:
                    index[key] = len(verts)
                    verts.append(bl(kit.sub(p, offset)))
                if index[key] not in ids:
                    ids.append(index[key])
            if len(ids) < 3:
                continue
            faces.append(ids[::-1])
            mats.append(order.index(mat))
            cols.append(col)
            smooth.append(sm)
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    for n in order:
        me.materials.append(material(n, icon))
    me.polygons.foreach_set("material_index", mats)
    me.polygons.foreach_set("use_smooth", smooth)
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


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


# ---------------------------------------------------------------- the models

MODELS = {"Item" + camel(f.__name__): f for f in nature.ITEMS + made.ITEMS}
MODELS.update({"MapSheet": made.map_sheet, "Compass": made.compass, "Sketchbook": made.sketchbook,
               "SketchbookOpen": made.sketchbook_open, "Pick": made.pick, "Blueprint": made.blueprint})


def export():
    total = 0
    for name, fn in list(MODELS.items()) + list(held.HELD.items()):
        if ONLY and name not in ONLY:
            continue
        clear()
        for m in list(bpy.data.materials):
            bpy.data.materials.remove(m)
        if name in held.HELD:
            obs = [to_object(build(lambda m: fn(m, lod), name), "%s_LOD%d" % (name, lod)) for lod in (0, 1)]
        else:
            obs = [to_object(build(fn, name), name + "_LOD0")]
        if name == "Compass":
            n = to_object(build(made.needle, "Needle"), "Needle")
            n.location = bl(made.NEEDLE_PIVOT)
            obs.append(n)
        for o in obs:
            o.select_set(True)
        want = {o.name: tris(o) for o in obs}
        path = os.path.join(OUT, name + ".fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                                 colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
        clear()
        bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
        assert sorted(o.name for o in bpy.data.objects) == sorted(want), [o.name for o in bpy.data.objects]
        note = ""
        for o in bpy.data.objects:
            assert tris(o) == want[o.name], (o.name, tris(o), want[o.name])
            attr = o.data.color_attributes.get("Col")
            assert attr and max(max(d.color[:3]) for d in attr.data) > 0.05, o.name + " lost its vertex colour"
            assert all(m.name.split(".")[0] in ("Solid", "Glow", "Glass") for m in o.data.materials), list(o.data.materials)
            if o.name == "Needle":
                note = "needle %d tris at %s" % (want[o.name], [round(v, 4) for v in o.matrix_world.translation])
        pts = [o.matrix_world @ v.co for o in bpy.data.objects for v in o.data.vertices]
        size = [round(max(p[i] for p in pts) - min(p[i] for p in pts), 3) for i in range(3)]
        kb = os.path.getsize(path) / 1024
        total += kb
        main = want[name + "_LOD0"]
        if name in held.HELD:
            pts = [o.matrix_world @ v.co for o in bpy.data.objects if o.name.endswith("LOD0") for v in o.data.vertices]
            note = "LOD1 %d, Unity x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f" % (want[name + "_LOD1"], -max(p.x for p in pts), -min(p.x for p in pts),
                    min(p.z for p in pts), max(p.z for p in pts), -max(p.y for p in pts), -min(p.y for p in pts))
        print("MODEL %-20s tris %4d %s %5.0f kB size x %.3f y %.3f z %.3f %s" %
              (name, main, "  " if 200 <= main <= 900 else "!!", kb, size[0], size[2], size[1], note))
    print("TOTAL %d models %.0f kB" % (len(MODELS), total))


# ---------------------------------------------------------------- pictures

def engine(samples, w, h, transparent):
    sc = bpy.context.scene
    engines = [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = samples
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.film_transparent = transparent
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"
    return sc


def sky(col, strength):
    w = bpy.data.worlds.new("sky")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (*col, 1)
    bg.inputs["Strength"].default_value = strength
    bpy.context.scene.world = w


def sun(towards, energy, col, angle=20):
    d = bpy.data.lights.new("l", "SUN")
    d.energy, d.color, d.angle = energy, col, math.radians(angle)
    o = bpy.data.objects.new("l", d)
    o.rotation_euler = Vector(towards).normalized().to_track_quat("Z", "Y").to_euler()
    bpy.context.collection.objects.link(o)
    return o


def camera(eye, forward, ortho=None, lens=None):
    cam = bpy.data.cameras.new("c")
    if ortho:
        cam.type, cam.ortho_scale = "ORTHO", ortho
    else:
        cam.lens = lens
    cam.clip_start = 0.01
    o = bpy.data.objects.new("c", cam)
    bpy.context.collection.objects.link(o)
    o.location = eye
    o.rotation_euler = Vector(forward).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = o
    return o


def render(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def pixels(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    a = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(a)
    bpy.data.images.remove(img)
    return a.reshape(h, w, 4)


def save(a, path):
    h, w = a.shape[:2]
    img = bpy.data.images.new("out", w, h, alpha=True)
    img.pixels.foreach_set(np.ascontiguousarray(a, np.float32).ravel())
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()
    bpy.data.images.remove(img)


def outline(a, radius, ink=(0.075, 0.06, 0.12)):
    """A dark line around the whole shape, put under it."""
    alpha = a[..., 3]
    solid = np.clip(alpha * 2.2, 0, 1)
    grown = solid.copy()
    pad = np.pad(solid, radius)
    h, w = solid.shape
    for dy in range(-radius, radius + 1):
        for dx in range(-radius, radius + 1):
            if radius * radius - 2 * radius - 2 < dx * dx + dy * dy <= radius * radius + radius:
                np.maximum(grown, pad[radius + dy:radius + dy + h, radius + dx:radius + dx + w], out=grown)
    out_a = alpha + grown * (1 - alpha)
    rgb = (a[..., :3] * alpha[..., None] + np.array(ink, np.float32) * (grown * (1 - alpha))[..., None]) / np.maximum(out_a, 1e-6)[..., None]
    return np.dstack((rgb, out_a)).astype(np.float32)


def shrink(a, k):
    h, w = a.shape[0] // k, a.shape[1] // k
    pre = a.copy()
    pre[..., :3] *= pre[..., 3:]
    s = pre.reshape(h, k, w, k, 4).mean(axis=(1, 3))
    s[..., :3] /= np.maximum(s[..., 3:], 1e-6)
    return s


# how each picture is taken: from (x, y, z) in Unity space, turned in the picture by `roll` degrees
FRONT, TOP, BACK = (0.35, 0.55, 1.0), (0.2, 1.0, 0.55), (0.12, 1.0, -0.6)
VIEW = {
    "stick": (TOP, 38), "wood": ((0.75, 0.6, 0.75), 0), "stone": (FRONT, 0), "resin": ((0.1, 0.8, 1), 14), "reed": ((0.1, 0.2, 1), -28),
    "feather": ((0.0, 1.0, 0.35), 40), "iron": (FRONT, 0), "crystal": ((0.15, 0.3, 1), 0), "moss": (FRONT, 0),
    "berry_red": ((0.1, 0.25, 1), 0), "berry_blue": ((0.1, 0.25, 1), 0), "herb_mint": ((0.15, 0.6, 1), -18), "herb_yarrow": ((0.1, 0.55, 1), -14),
    "flower_blue": ((0.05, 0.4, 1), -22), "flower_white": ((0.05, 0.4, 1), -22),
    "mush_bolete": ((0.25, 0.3, 1), 0), "mush_fly": ((0.2, 0.3, 1), 0), "mush_chanterelle": ((0.1, 0.62, 1), 0), "mush_morel": ((0.2, 0.3, 1), -12),
    "mush_ink": ((0.15, 0.2, 1), 0), "mush_glow": ((0.1, 0.25, 1), 0),
    "carrot": ((0.1, 0.25, 1), -35), "potato": (FRONT, 18), "tomato": ((0.25, 0.65, 1), 0),
    "seed_carrot": ((0.22, 0.14, 1), -8), "seed_potato": ((0.22, 0.14, 1), -8), "seed_tomato": ((0.22, 0.14, 1), -8), "seed_herb": ((0.22, 0.14, 1), -8),
    "grilled_fish": ((0.15, 1.0, 0.8), 14), "berry_jam": ((0.15, 0.32, 1), 0), "mushroom_soup": ((0.15, 0.9, 1), 0), "fish_stew": ((0.15, 1.0, 0.9), 0),
    "herb_tea": ((-0.2, 0.6, 1), 0), "baked_potato": ((0.2, 0.85, 1), 0), "berry_pie": ((0.15, 0.85, 1), 0), "salad": ((0.15, 1.0, 0.9), 0),
    "plank": (TOP, 32), "rope": ((0.15, 1.0, 0.7), 0), "nail": ((0.05, 1.0, 0.25), -40), "glass": ((0.25, 1.0, 0.7), 0), "lamp_oil": ((0.1, 0.25, 1), 0),
    "cloth": ((0.55, 0.8, 1), 0), "blueprint": ((-0.3, 1.0, 0.8), 24), "letter": ((0.05, 1.0, -0.25), 10), "photo": ((0.18, 0.12, 1), 8),
    "old_key": ((0.1, 0.2, 1), 40), "radio_part": ((0.2, 0.3, 1), 0), "carving": ((0.3, 0.22, 1), 0),
    "map": (BACK, 0), "compass": ((0.1, 1.0, -0.45), 0), "pick": ((1.0, 0.12, 0.18), -40),
    "fish_minnow": ((0.0, 0.12, 1), 32), "fish_perch": ((0.0, 0.12, 1), 28), "fish_trout": ((0.0, 0.12, 1), 32), "fish_pike": ((0.0, 0.12, 1), 36),
    "fish_char": ((0.0, 0.12, 1), 32), "fish_eel": ((0.0, 0.12, 1), 25),
    "axe": ((1.0, 0.18, 0.3), -38), "rod": ((1.0, 0.25, 0.12), 38), "lantern": ((0.35, 0.3, 1), 0), "basket": ((0.3, 0.6, 1), 0), "mug": ((0.35, 0.6, 1), 0),
}
ICONS = [f.__name__ for f in nature.ITEMS[:16]] + [f.__name__ for f in nature.ITEMS[16:22]] + \
        [f.__name__ for f in made.FISH] + [f.__name__ for f in nature.ITEMS[22:]] + \
        [f.__name__ for f in made.ITEMS[:14]] + ["axe", "rod", "lantern", "basket", "mug", "pick", "map", "compass"] + \
        [f.__name__ for f in made.ITEMS[14:]]


def icon_objects(i):
    fns = {f.__name__: f for f in nature.ITEMS + made.ITEMS + made.FISH}
    fns.update({"map": made.map_sheet, "compass": made.compass, "pick": made.pick, "axe": held.axe, "lantern": held.lantern,
                "mug": held.mug, "basket": held.basket, "rod": lambda m: held.fishing_rod(m, 0, thick=2.4, short=0.3)})
    kit.rng.seed(sum(map(ord, i)) * 7)
    m = kit.Model(i)
    fns[i](m)
    obs = [to_object(m, i, True)]
    if i == "compass":
        n = to_object(build(made.needle, "Needle"), "Needle", True)
        n.location = bl(made.NEEDLE_PIVOT)
        n.rotation_euler = (0, 0, math.radians(28))
        obs.append(n)
    return obs


def icons():
    sheet, missing = [], []
    for i in ICONS:
        if ONLY and i not in ONLY:
            continue
        clear()
        engine(16, 384, 384, True)
        sky((0.42, 0.47, 0.66), 0.85)
        obs = icon_objects(i)
        bpy.context.view_layer.update()
        view, roll = VIEW.get(i, (FRONT, 0))
        towards = Vector(bl(view)).normalized()
        f = -towards
        right = f.cross(Vector((0, 0, 1)))
        right = right.normalized() if right.length > 1e-4 else Vector((-1, 0, 0))
        up = right.cross(f).normalized()
        a = math.radians(roll)
        right, up = right * math.cos(a) - up * math.sin(a), up * math.cos(a) + right * math.sin(a)
        pts = [o.matrix_world @ v.co for o in obs for v in o.data.vertices]
        xs, ys = [p.dot(right) for p in pts], [p.dot(up) for p in pts]
        cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
        mid = sum(pts, Vector()) / len(pts)
        eye = right * cx + up * cy + towards * (mid.dot(towards) + 4)
        cam = camera(eye, f, ortho=max(max(xs) - min(xs), max(ys) - min(ys)) / 0.92)
        from mathutils import Matrix
        cam.rotation_euler = Matrix((right, up, towards)).transposed().to_euler()
        sun(-right * 0.75 + up * 0.8 + towards * 0.55, 3.1, (1.0, 0.92, 0.8))  # one light, from the upper left
        sun(right * 0.9 + up * 0.2 - towards * 0.45, 1.6, (0.45, 0.65, 1.0))
        raw = os.path.join(TMP, i + ".png")
        render(raw)
        big = outline(pixels(raw), 8)
        small = shrink(big, 3)
        save(small, os.path.join(OUT, "Icon" + camel(i) + ".png"))
        sheet.append((i, shrink(big, 2), small))
    print("ICONS", len(sheet), missing)
    return sheet


def over(dst, src, x, y):
    h, w = src.shape[:2]
    part = dst[y:y + h, x:x + w]
    part[..., :3] = src[..., :3] * src[..., 3:] + part[..., :3] * (1 - src[..., 3:])


def sheets(sheet):
    def page(cells, cols, size, bg, path):
        rows = (len(cells) + cols - 1) // cols
        a = np.zeros((rows * size, cols * size, 4), np.float32)
        a[...] = (*bg, 1)
        for n, c in enumerate(cells):
            x, y = n % cols * size, (rows - 1 - n // cols) * size
            a[y + 2:y + size - 2, x + 2:x + size - 2, :3] *= 1.14
            over(a, c, x + (size - c.shape[1]) // 2, y + (size - c.shape[0]) // 2)
        save(a, path)

    bg = (0.23, 0.25, 0.33)
    for p in range(0, len(sheet), 24):
        page([s[1] for s in sheet[p:p + 24]], 6, 200, bg, os.path.join(OUT, "preview-big%d.png" % (p // 24 + 1)))
    page([s[2] for s in sheet], 9, 136, bg, os.path.join(OUT, "preview-icons.png"))
    page([small48(s[2]) for s in sheet], 11, 56, (0.78, 0.72, 0.58), os.path.join(OUT, "preview-icons48.png"))


def small48(a):
    """128 to 48 by area."""
    return shrink(np.repeat(np.repeat(a, 3, 0), 3, 1), 8)


def table(silhouette):
    """All models at their real size, on a plank table at dusk or black against fog."""
    clear()
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)
    sc = engine(32, 1280, 720, False)
    names = list(MODELS)
    cols = 11
    for n, name in enumerate(names):
        o = to_object(build(MODELS[name], name), name)
        pts = [v.co for v in o.data.vertices]
        x = (n % cols - (cols - 1) / 2) * 0.36
        z = ((len(names) - 1) // cols / 2 - n // cols) * 0.36
        o.location = (-x, -z, -min(p.z for p in pts))
        if name == "Pick":
            o.rotation_euler = (math.radians(-90), 0, 0)
            o.location = (-x, -z + 0.2, 0.03)
        elif name == "MapSheet":
            o.location = (-x, -z + 0.14, 0.002)
    g = bpy.data.materials.new("table")
    g.use_nodes = True
    b = g.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.017, 0.022, 0.04, 1) if not silhouette else (0.55, 0.6, 0.7, 1)
    b.inputs["Roughness"].default_value = 1.0
    me = bpy.data.meshes.new("t")
    me.from_pydata([(-9, -9, -0.002), (9, -9, -0.002), (9, 9, -0.002), (-9, 9, -0.002)], [], [[0, 1, 2, 3]])
    me.materials.append(g)
    bpy.context.collection.objects.link(bpy.data.objects.new("t", me))
    if silhouette:
        black = bpy.data.materials.new("black")
        black.use_nodes = True
        nt = black.node_tree
        e = nt.nodes.new("ShaderNodeEmission")
        e.inputs["Color"].default_value = (0.002, 0.003, 0.006, 1)
        nt.links.new(e.outputs[0], nt.nodes["Material Output"].inputs[0])
        for o in bpy.data.objects:
            if o.type == "MESH" and o.name != "t":
                o.data.materials.clear()
                o.data.materials.append(black)
        sky((0.55, 0.62, 0.75), 1.0)
    else:
        sky((0.05, 0.09, 0.22), 1.0)
        sun((0.6, -0.35, 0.55), 3.2, (1.0, 0.52, 0.22), 8)
        sun((-0.5, 0.3, 0.8), 0.9, (0.3, 0.48, 1.0))
    eye = Vector((0, 3.3, 3.5))
    camera(eye, -eye + Vector((0, 0.05, 0)), lens=38)
    render(os.path.join(OUT, "preview-%s.png" % ("silhouette" if silhouette else "near")))


def held_view():
    """The four tools as one holds them, from half a metre, at dusk."""
    cells = []
    for name, eye, look in (("FishingRod", (-0.36, 0.2, -0.36), (0.0, -0.02, 0.06)), ("Axe", (0.95, 0.55, 0.6), (0.0, 0.22, 0.02)),
                            ("Lantern", (0.3, 0.0, 0.62), (0.0, -0.165, 0.0)), ("Mug", (0.1, 0.2, 0.34), (-0.05, -0.004, 0.0))):
        clear()
        engine(32, 640, 360, False)
        sky((0.05, 0.09, 0.22), 1.1)
        sun(bl((-0.6, 0.55, 0.35)), 3.2, (1.0, 0.55, 0.26), 8)
        sun(bl((0.6, 0.4, 0.5)), 1.1, (0.35, 0.55, 1.0))
        to_object(build(held.HELD[name], name), name)
        camera(bl(eye), Vector(bl(look)) - Vector(bl(eye)), lens=42)
        raw = os.path.join(TMP, name + "-held.png")
        render(raw)
        cells.append(pixels(raw))
    save(np.vstack((np.hstack(cells[2:]), np.hstack(cells[:2]))), os.path.join(OUT, "preview-held.png"))


export()
if not ONLY or "held" in ONLY:
    held_view()
sheets(icons())
if not ONLY:
    table(False)
    table(True)
