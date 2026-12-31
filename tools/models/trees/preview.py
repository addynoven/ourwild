"""Preview pictures: a flat, two-colour evening with layered fog, close to the look in the agreement."""
import math
import os
import random

import bpy
import numpy as np
from mathutils import Vector

SKY_LOW = (0.95, 0.36, 0.11)
SKY_HIGH = (0.045, 0.11, 0.27)
SUN = Vector((-0.55, -0.35, 0.55)).normalized()


def node(nt, kind, **kw):
    n = nt.nodes.new(kind)
    for k, v in kw.items():
        setattr(n, k, v)
    return n


def math_node(nt, op, a, b=None, clamp=False):
    n = node(nt, "ShaderNodeMath", operation=op, use_clamp=clamp)
    for i, x in enumerate((a, b)):
        if x is None:
            continue
        if isinstance(x, (int, float)):
            n.inputs[i].default_value = x
        else:
            nt.links.new(x, n.inputs[i])
    return n.outputs[0]


def vec(nt, op, a, b):
    n = node(nt, "ShaderNodeVectorMath", operation=op)
    for i, x in enumerate((a, b)):
        if isinstance(x, (tuple, Vector)):
            n.inputs[i].default_value = tuple(x)
        else:
            nt.links.new(x, n.inputs[i])
    return n.outputs["Value" if op == "DOT_PRODUCT" else "Vector"]


def blend(nt, fac, a, b):
    """a + (b - a) * fac for colours given as sockets or tuples."""
    d = vec(nt, "SUBTRACT", b, a)
    s = node(nt, "ShaderNodeVectorMath", operation="SCALE")
    nt.links.new(d, s.inputs[0])
    if isinstance(fac, (int, float)):
        s.inputs["Scale"].default_value = fac
    else:
        nt.links.new(fac, s.inputs["Scale"])
    return vec(nt, "ADD", a, s.outputs[0])


def material(name, image, cut, flat=False, fog=0.0, black=False, lit=True):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial")
    emit = node(nt, "ShaderNodeEmission")
    col = node(nt, "ShaderNodeAttribute", attribute_name="Col").outputs["Color"]
    alpha = None
    if cut:
        tex = node(nt, "ShaderNodeTexImage", image=image, interpolation="Linear", extension="CLIP")
        col = vec(nt, "MULTIPLY", col, tex.outputs["Color"])
        alpha = tex.outputs["Alpha"]
    if black:
        colour = (0.004, 0.006, 0.012)
    elif flat:
        colour = col
    else:
        geo = node(nt, "ShaderNodeNewGeometry")
        sun = math_node(nt, "ABSOLUTE" if cut else "MAXIMUM", vec(nt, "DOT_PRODUCT", geo.outputs["Normal"], SUN), None if cut else 0.0)
        step = math_node(nt, "GREATER_THAN", sun, 0.35)  # two flat steps of light
        ambient = vec(nt, "MULTIPLY", col, (0.45, 0.70, 1.20))
        direct = vec(nt, "MULTIPLY", col, (2.6, 1.55, 0.85))
        colour = blend(nt, step, ambient, vec(nt, "ADD", ambient, vec(nt, "MULTIPLY", direct, (0.75, 0.75, 0.75)))) if lit else col
    if fog:
        dist = node(nt, "ShaderNodeCameraData").outputs["View Distance"]
        f = math_node(nt, "SUBTRACT", 1.0, math_node(nt, "POWER", 2.718, math_node(nt, "MULTIPLY", math_node(nt, "MAXIMUM", math_node(nt, "SUBTRACT", dist, 8.0), 0.0), -fog)), clamp=True)
        z = node(nt, "ShaderNodeSeparateXYZ")
        nt.links.new(node(nt, "ShaderNodeNewGeometry").outputs["Position"], z.inputs[0])
        high = math_node(nt, "DIVIDE", math_node(nt, "SUBTRACT", z.outputs["Z"], 2.0), 34.0, clamp=True)
        haze = blend(nt, high, (0.62, 0.27, 0.13), (0.10, 0.17, 0.33))
        colour = blend(nt, f, colour, haze)
    if isinstance(colour, tuple):
        emit.inputs["Color"].default_value = (*colour, 1)
    else:
        nt.links.new(colour, emit.inputs["Color"])
    shader = emit.outputs[0]
    if alpha is not None:
        clear = node(nt, "ShaderNodeBsdfTransparent")
        mx = node(nt, "ShaderNodeMixShader")
        nt.links.new(math_node(nt, "GREATER_THAN", alpha, 0.5), mx.inputs[0])
        nt.links.new(clear.outputs[0], mx.inputs[1])
        nt.links.new(shader, mx.inputs[2])
        shader = mx.outputs[0]
    nt.links.new(shader, out.inputs["Surface"])
    return m


def materials(leaf_img, **kw):
    tag = "_".join(f"{k}{v}" for k, v in kw.items())
    return [material("p_solid_" + tag, None, False, **kw), material("p_leaf_" + tag, leaf_img, True, **kw)]


def setup(samples=8):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = samples
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    return sc


def world(low, high):
    w = bpy.data.worlds.new("sky")
    bpy.context.scene.world = w
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputWorld")
    bg = node(nt, "ShaderNodeBackground")
    xyz = node(nt, "ShaderNodeSeparateXYZ")
    nt.links.new(node(nt, "ShaderNodeTexCoord").outputs["Generated"], xyz.inputs[0])
    t = math_node(nt, "MULTIPLY", xyz.outputs["Z"], 2.4, clamp=True)
    nt.links.new(blend(nt, t, low, high), bg.inputs["Color"])
    nt.links.new(bg.outputs[0], out.inputs["Surface"])


def camera(pos, target, lens=35.0, ortho=None):
    sc = bpy.context.scene
    cam = bpy.data.cameras.new("c")
    cam.lens = lens
    cam.clip_end = 2000
    if ortho:
        cam.type, cam.ortho_scale = "ORTHO", ortho
    ob = bpy.data.objects.new("c", cam)
    sc.collection.objects.link(ob)
    ob.location = pos
    ob.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
    sc.camera = ob
    return ob


def shot(path, w=1280, h=720):
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def render_card(ob, mats, half, top, pw, ph):
    """One tree from the front on a clear ground, as pixels."""
    sc = setup(4)
    sc.render.film_transparent = True
    twin = stand(ob, mats, (0, 0, 0))
    for o in sc.collection.objects:
        o.hide_render = o is not twin
    cam = camera((0, -300, top / 2), (0, 0, top / 2), ortho=max(2 * half, top))
    cam.data.sensor_fit = "VERTICAL" if top >= 2 * half else "HORIZONTAL"
    path = os.path.join(bpy.app.tempdir, "card.png")
    shot(path, pw, ph)
    img = bpy.data.images.load(path)
    px = np.empty(pw * ph * 4, np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    bpy.data.objects.remove(twin)
    bpy.data.objects.remove(cam)
    sc.render.film_transparent = False
    for o in sc.collection.objects:
        o.hide_render = False
    return px.reshape(ph, pw, 4)


def stand(src, mats, pos, turn=0.0, scale=1.0):
    """A copy of a tree in the scene wearing preview materials."""
    ob = bpy.data.objects.new("p", src.data)
    bpy.context.scene.collection.objects.link(ob)
    for slot, m in zip(ob.material_slots, mats):
        slot.link = "OBJECT"
        slot.material = m
    ob.location = pos
    ob.rotation_euler.z = turn
    ob.scale = (scale,) * 3
    return ob


def clear():
    for o in list(bpy.context.scene.collection.objects):
        if o.name.startswith(("p", "c", "g")):
            bpy.data.objects.remove(o)


def ground(fog):
    rng = random.Random(4)
    n, size = 60, 260.0
    verts = []
    for j in range(n + 1):
        for i in range(n + 1):
            x, y = -size / 2 + size * i / n, -120 + size * j / n
            verts.append((x, y, rng.uniform(-.2, .12)))
    faces = [(j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i + 1, (j + 1) * (n + 1) + i)
             for j in range(n) for i in range(n)]
    me = bpy.data.meshes.new("g")
    me.from_pydata(verts, [], faces)
    col = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    col.data.foreach_set("color", [v for _ in range(len(faces) * 4) for v in (0.016, 0.028, 0.035, 0)])
    me.materials.append(material("g_mat", None, False, fog=fog))
    ob = bpy.data.objects.new("g", me)
    bpy.context.scene.collection.objects.link(ob)


def render_felled(out, objects, leaf_img):
    """The dead pine down beside its stump, as it was (roots and all) and as it is, and the cut end close."""
    setup(8)
    world(SKY_LOW, SKY_HIGH)
    lit = materials(leaf_img, fog=0.0)

    def lay(name, at):
        ob = stand(objects[name][0], lit, (0, 0, 0))
        ob.rotation_euler = (0, math.pi / 2, 0)  # up becomes +x
        ob.location = at
        return ob

    for tag in ("before", "after"):
        clear()
        ground(0.0)
        stump = stand(objects["Stump"][0], lit, (0, 0, 0))
        if tag == "before":
            lay("PineBroken", (0.5, 0, 0.4))  # over about its foot
        else:
            stump.scale = (1.2, 1.2, 1.0 / 0.745)
            lay("PineFelled", (0.95 - 1.0, 0, 0.5))
        camera((1.0, -6.5, 2.4), (1.2, 0, 0.6), 35)
        shot(os.path.join(out, f"preview-felled-{tag}.png"))

    clear()
    ob = stand(objects["PineFelled"][0], lit, (0, 0, 0))
    camera((1.1, -1.1, -0.5), (0, 0, 1.15), 35)
    shot(os.path.join(out, "preview-felled-end.png"))


def render_sheet(out, objects, leaf_img, names):
    """Every felled tree lying, cut end to the left, and beside it its standing self, small on the right."""
    setup(8)
    clear()
    world((0.62, 0.55, 0.50), (0.45, 0.52, 0.62))
    lit = materials(leaf_img, fog=0.0)
    row = 11.0
    for i, name in enumerate(names):
        top = max(v.co.z for v in objects[name][0].data.vertices)
        col, line = i % 2, i // 2
        x, z = col * 62.0, -line * row
        lying = stand(objects[name + "Felled"][0], lit, (x, 0, z))
        lying.rotation_euler = (0, math.pi / 2, 0)  # up becomes +x
        lying.scale = (min(1.0, 40.0 / top) if top > 8 else 8.0 / top,) * 3
        up = stand(objects[name][0], lit, (x + 50, 0, z - 4.5))
        up.scale = (min(9.5 / top, 3.0),) * 3
    camera((55, -300, -1.5 * row), (55, 0, -1.5 * row), ortho=124)
    shot(os.path.join(out, "preview-sheet.png"), 1920, 1080)


def render_all(out, objects, leaf_img, far_img):
    setup(8)
    for obs in objects.values():  # the originals stay out of the pictures; copies stand in
        for o in obs:
            o.hide_render = True
    world(SKY_LOW, SKY_HIGH)
    lit = materials(leaf_img, fog=0.010)
    far = materials(far_img, fog=0.010, lit=False)
    black = materials(leaf_img, black=True)
    black_far = materials(far_img, black=True)

    def path(n):
        return os.path.join(out, f"preview-{n}.png")

    # near: the foot of a tall pine with its neighbours
    clear()
    ground(0.010)
    for name, x, y, t in (("PineTallA", -1.6, 0, 0.4), ("PineTallB", 6, 9, 2.0), ("PineYoungA", 3.0, 1.5, 0), ("Stump", 1.0, -1.5, 0.7),
                          ("PineFallen", -1, 6, 0.15), ("Birch", -8, 8, 1.0), ("PineTallC", -10, 22, 0), ("PineYoungB", -4, 0, 1)):
        stand(objects[name][0], lit, (x, y, 0), t)
    camera((1.0, -10, 1.65), (0, 0, 3.6), 28)
    shot(path("near"))

    row = ("PineTallA", "PineTallB", "PineTallC", "PineThin", "Larch", "Birch", "PineBroken", "PineYoungA", "PineYoungB")
    xs = (0, 11, 22, 32, 40, 50, 58, 64, 68)

    def lineup(mats, far_mats, lod=0):
        for name, x in zip(row, xs):
            stand(objects[name][lod], far_mats if lod == 3 else mats, (x - 34, 0, 0))

    # every standing tree, far enough to see it whole
    clear()
    ground(0.004)
    lineup(materials(leaf_img, fog=0.004), None)
    camera((0, -86, 1.65), (0, 0, 19), 35)
    shot(path("all"), 1600, 900)

    # from 15 m
    clear()
    ground(0.010)
    for name, x, y in (("PineTallA", -5, 0), ("PineTallB", 3, 2), ("PineThin", 9, 0), ("PineYoungA", -1, -1), ("PineBroken", -12, 3)):
        stand(objects[name][0], lit, (x, y, 0))
    camera((0, -15, 1.65), (0, 0, 8), 24)
    shot(path("15m"))

    # black on pale fog
    clear()
    world((0.62, 0.55, 0.50), (0.45, 0.52, 0.62))
    lineup(black, None)
    camera((0, -200, 20), (0, 0, 20), ortho=88)
    shot(path("silhouette"), 1600, 900)

    # dead wood close
    clear()
    world(SKY_LOW, SKY_HIGH)
    ground(0.010)
    for name, x, y, t in (("PineFallen", -1.5, 1, -0.25), ("Stump", 5.0, -2, 0), ("PineBroken", 8.5, 5, 0)):
        stand(objects[name][0], lit, (x, y, 0), t)
    camera((-1, -12, 3.0), (1, 0, 1.2), 32)
    shot(path("deadwood"))

    # from below, to catch flat sheets
    clear()
    stand(objects["PineTallA"][0], lit, (0, 0, 0))
    stand(objects["Birch"][0], lit, (9, 3, 0))
    camera((2.5, -4.5, 1.65), (1.5, 0, 16), 24)
    shot(path("below"))

    # silhouettes across the LODs: LOD0..3 of each tree side by side
    for tag, names in (("lods", ("PineTallA", "PineTallB", "PineTallC", "PineThin")), ("lods2", ("Larch", "Birch", "PineBroken", "PineYoungA"))):
        clear()
        world((0.62, 0.55, 0.50), (0.45, 0.52, 0.62))
        x = 0.0
        hi = 0.0
        for name in names:
            w = max(v.co.x for v in objects[name][0].data.vertices) - min(v.co.x for v in objects[name][0].data.vertices)
            hi = max(hi, max(v.co.z for v in objects[name][0].data.vertices))
            for lod in range(4):
                stand(objects[name][lod], black_far if lod == 3 else black, (x + w / 2, 0, 0))
                x += w * 1.05
            x += w * 0.5
        camera((x / 2, -300, hi / 2), (x / 2, 0, hi / 2), ortho=max(x, hi * 16 / 9) * 1.03)
        shot(path(tag), 1920, 1080)

    # 40 trees in evening fog, seen by a person
    clear()
    world(SKY_LOW, SKY_HIGH)
    ground(0.014)
    lit = materials(leaf_img, fog=0.014, lit=True)
    far = materials(far_img, fog=0.014, lit=False)
    rng = random.Random(8)
    kinds = ["PineTallA"] * 8 + ["PineTallB"] * 7 + ["PineTallC"] * 7 + ["PineThin"] * 4 + ["Larch"] * 4 + ["Birch"] * 3 \
        + ["PineYoungA"] * 3 + ["PineYoungB"] * 2 + ["PineBroken"] * 2
    rng.shuffle(kinds)
    spots = [(-7.5, 4), (8.5, 9), (-13, 17)]
    while len(spots) < len(kinds):
        x, y = rng.uniform(-50, 50), rng.uniform(8, 120)
        if abs(x) < 3 + y * 0.05 or any((x - a) ** 2 + (y - b) ** 2 < 22 for a, b in spots):
            continue
        spots.append((x, y))
    for name, (x, y) in zip(kinds, spots):
        d = math.hypot(x, y + 8)
        lod = 0 if d < 35 else 1 if d < 60 else 2 if d < 95 else 3
        ob = stand(objects[name][lod], far if lod == 3 else lit, (x, y, 0), rng.uniform(0, 6.3) if lod < 3 else 0, rng.uniform(0.75, 1.12))
    for name, x, y, t in (("PineFallen", 5, 7, 0.5), ("Stump", -3, 3, 0), ("PineYoungB", -5, 8, 0), ("PineYoungA", 6.5, 16, 0)):
        stand(objects[name][0], lit, (x, y, 0), t)
    camera((0, -8, 1.65), (0, 20, 7.5), 26)
    shot(path("forest"))
