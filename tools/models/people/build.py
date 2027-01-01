"""The four friends (folk.py, docs/credits/people.md). Run by run.sh on the Mac:
    PERSON=0..3 blender -b --factory-startup --python build.py -- <out> <src> [shots]
<src> has model-<PERSON>.glb, Axe.fbx and folk.py. Writes <out>/<name>.fbx and, for the shots asked for
(line,portrait,face,stand,walk,run,chop,bend,moves), <out>/shot-*.png and <out>/Portrait<PERSON>.png."""
import array
import math
import os
import sys

import bmesh
import bpy
import numpy
from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
from folk import EYE, PEOPLE  # noqa: E402
import fine

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT, SRC = ARGS[0], ARGS[1]
SHOTS = ARGS[2].split(",") if len(ARGS) > 2 else []
STYLE = os.environ.get("STYLE") or "flat"  # "real": his own picture; "flat": the game's flat facets
FINE = bool(os.environ.get("FINE"))  # the PC's rounder, smooth surface (fine.py)
CHOP = os.environ.get("CHOP", "")  # a Kimodo take to use instead of our own chop
FPS = 30
PERSON = int(os.environ.get("PERSON") or 0)
P = PEOPLE[PERSON]
SIZE = EYE / P["source_eye"]  # the source is built this much larger
FACE_Y = [-0.085]  # in front of this is the face; set from the head's bone
# Triangles near, by part, and far in all.
TARGETS = {"face": 2600, "head": 2300, "lefthand": 800, "righthand": 800, "pack": 1400, "rest": 3000}
if STYLE == "flat":  # fewer, so that the facets show
    TARGETS = {"face": 2000, "head": 1800, "lefthand": 800, "righthand": 800, "pack": 1100, "rest": 4200}
    if PERSON:  # no backpack to speak of
        TARGETS = {"face": 2000, "head": 2000, "lefthand": 800, "righthand": 800, "pack": 500, "rest": 4800}
    if PERSON > 1:  # their straight hems and waists add facets
        TARGETS["rest"] = 4100
FAR = 2000
NAMES = {"Spine02": "Spine", "Spine01": "Chest", "Spine": "UpperChest", "neck": "Neck"}
for side in ("Left", "Right"):
    NAMES.update({side + "UpLeg": side + "UpperLeg", side + "Leg": side + "LowerLeg", side + "ToeBase": side + "Toes",
                  side + "Arm": side + "UpperArm", side + "ForeArm": side + "LowerArm"})

SOMA = ["Hips", "Spine1", "Spine2", "Chest", "Neck1", "Neck2", "Head", "Jaw", "LeftEye", "RightEye",
        "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "LeftHandThumbEnd", "LeftHandMiddleEnd",
        "RightShoulder", "RightArm", "RightForeArm", "RightHand", "RightHandThumbEnd", "RightHandMiddleEnd",
        "LeftLeg", "LeftShin", "LeftFoot", "LeftToeBase", "RightLeg", "RightShin", "RightFoot", "RightToeBase"]
UP, DOWN, FRONT = Vector((0, 0, 1)), Vector((0, 0, -1)), Vector((0, -1, 0))
# our bone: (Kimodo's joint, where the limb points in Kimodo's rest, the bone our limb ends at)
FROM = {"Hips": ("Hips", None, None), "Spine": ("Spine1", UP, "Chest"), "Chest": ("Spine2", UP, "UpperChest"),
        "UpperChest": ("Chest", UP, "Neck"), "Neck": ("Neck1", UP, "Head"), "Head": ("Head", None, None)}
for side, x in (("Left", 1.0), ("Right", -1.0)):
    out = Vector((x, 0, 0))
    FROM.update({side + "Shoulder": (side + "Shoulder", None, None),
                 side + "UpperArm": (side + "Arm", out, side + "LowerArm"),
                 side + "LowerArm": (side + "ForeArm", out, side + "Hand"), side + "Hand": (side + "Hand", out, "fingers"),
                 side + "UpperLeg": (side + "Leg", DOWN, side + "LowerLeg"),
                 side + "LowerLeg": (side + "Shin", DOWN, side + "Foot"), side + "Foot": (side + "Foot", None, None),
                 side + "Toes": (side + "ToeBase", None, None)})

HANDS = {}  # side -> wrist-to-tip, towards the palm, to the thumb (all at rest), length


def select(*objects):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.hide_set(False)
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


def update():
    bpy.context.view_layer.update()


def ordered(rig):
    out = []

    def walk(bone):
        out.append(bone.name)
        for child in bone.children:
            walk(child)
    for bone in rig.data.bones:
        if bone.parent is None:
            walk(bone)
    return out


def smooth(a, b, t):
    k = min(1.0, max(0.0, (t - a) / (b - a)))
    return k * k * (3 - 2 * k)


# ---- the model ---------------------------------------------------------------------------------

def dominant(body):
    names = [g.name for g in body.vertex_groups]
    return [names[max(v.groups, key=lambda g: g.weight).group] if v.groups else "" for v in body.data.vertices]


def triangles(ob):
    ob.data.calc_loop_triangles()
    return len(ob.data.loop_triangles)


def part_of(body):
    """Which part each face belongs to."""
    top = dominant(body)
    points = [v.co for v in body.data.vertices]
    parts = []
    for poly in body.data.polygons:
        at = sum((points[i] for i in poly.vertices), Vector()) / len(poly.vertices)
        bone = top[poly.vertices[0]]
        if bone in ("LeftHand", "RightHand"):
            parts.append(bone.lower())
        elif bone in ("Head", "head_end", "headfront", "neck", "Neck") and at.z > EYE - 0.208 and (PERSON or at.y < 0.08):
            front = at.y < FACE_Y[0] and EYE - 0.108 < at.z < EYE + 0.052
            parts.append("face" if front else "head")
        elif PERSON == 0 and at.y > 0.07 and 0.95 < at.z < 1.78 and abs(at.x) < 0.3:
            parts.append("pack")
        elif PERSON == 2 and at.y > FACE_Y[0] + 0.09 and 0.95 < at.z < 1.55 and abs(at.x) < 0.14:
            parts.append("pack")  # her braid
        else:
            parts.append("rest")
    return parts


def cut(body):
    for part, target in TARGETS.items():
        parts = part_of(body)
        have = sum(1 for p in parts if p == part)
        if have <= target:
            continue
        select(body)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.context.tool_settings.mesh_select_mode = (False, False, True)
        bpy.ops.mesh.select_all(action="DESELECT")
        bpy.ops.object.mode_set(mode="OBJECT")
        for poly, p in zip(body.data.polygons, parts):
            poly.select = p == part
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.decimate(ratio=target / have)
        bpy.ops.object.mode_set(mode="OBJECT")
        print("CUT", part, have, "->", target)


def unwrap(body):
    """A fresh map for the cut mesh: a triangle of the old one can span two far places of its picture.
    The head and hands get twice the room."""
    while body.data.uv_layers:
        body.data.uv_layers.remove(body.data.uv_layers[0])
    body.data.uv_layers.new(name="UVMap")
    select(body)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.context.tool_settings.mesh_select_mode = (False, False, True)
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0)
    bpy.ops.object.mode_set(mode="OBJECT")
    layer = body.data.uv_layers.active.data
    for poly, part in zip(body.data.polygons, part_of(body)):
        room = 2.6 if part == "face" else 1.7 if part == "head" else 1.4 if part.endswith("hand") else 1.0
        for i in poly.loop_indices:
            layer[i].uv *= room
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.context.tool_settings.use_uv_select_sync = True
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(margin=0.003)
    bpy.ops.object.mode_set(mode="OBJECT")


def bake_picture(high, body):
    """His colours from the full mesh onto the cut one."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples, scene.cycles.device = 1, "CPU"
    for material in high.data.materials:
        nodes, links = material.node_tree.nodes, material.node_tree.links
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        source = bsdf.inputs["Base Color"].links[0].from_socket
        glow = nodes.new("ShaderNodeEmission")
        links.new(source, glow.inputs["Color"])
        links.new(glow.outputs["Emission"], next(n for n in nodes if n.type == "OUTPUT_MATERIAL").inputs["Surface"])
    picture = bpy.data.images.new("HikerPicture", 1024, 1024, alpha=False)
    target = bpy.data.materials.new("bake")
    target.use_nodes = True
    node = target.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = picture
    target.node_tree.nodes.active = node
    body.data.materials.clear()
    body.data.materials.append(target)
    for poly in body.data.polygons:
        poly.material_index = 0
    select(body, high)
    bpy.ops.object.bake(type="EMIT", use_selected_to_active=True, cage_extrusion=0.02, max_ray_distance=0.08, margin=12)
    path = os.path.join(OUT, "HikerPicture.jpg")
    settings = scene.render.image_settings
    settings.file_format, settings.color_mode, settings.quality = "JPEG", "RGB", 92
    picture.save_render(path, scene=scene)
    bpy.data.objects.remove(high)
    return path


def paint(body, path, rig):
    """The game's look: no picture, one colour of the palette to a facet with a small step of shade, hard edges,
    and eyes and brows of their own where his picture has them."""
    wrists = cuffs(body, rig)
    for height, above, below, *_ in P["hems"]:
        cut_level(body, height)
    image = bpy.data.images.load(path)
    wide, high = image.size
    pixels = numpy.array(image.pixels[:]).reshape(high, wide, 4)[:, :, :3] * 255
    top = dominant(body)
    layer = body.data.uv_layers.active.data
    weights = [(a, b, 1 - a - b) for a in (0.1, 0.3, 0.5, 0.7) for b in (0.1, 0.3, 0.5, 0.7) if a + b < 0.95]
    parts = part_of(body)
    colours = []
    skin, mouth = P["skin"], EYE + P["mouth"]
    for poly, part in zip(body.data.polygons, parts):
        uv = [layer[i].uv for i in poly.loop_indices][:3]
        seen = []
        for w in weights:
            u = sum((uv[i] * w[i] for i in range(3)), Vector((0, 0)))
            seen.append(pixels[min(high - 1, max(0, int(u.y * high))), min(wide - 1, max(0, int(u.x * wide)))])
        colour = numpy.median(numpy.array(seen), axis=0)
        choices = P["colours"](poly.center, top[poly.vertices[0]], part, FACE_Y[0])
        pick = min(choices, key=lambda c: sum((colour - numpy.array(c[0])) ** 2))[1]
        at = poly.center
        if part == "face":
            if pick == "#c47f62" or pick in ("#c07a60", "#c8866a", "#c68c70"):
                pick = skin  # one skin: two read as dirt
            if EYE - 0.033 < at.z < EYE + 0.032 and abs(at.x) < 0.058:
                pick = skin  # the eyes and brows are shapes of their own
            if abs(at.x) < 0.036 and mouth - 0.012 < at.z < mouth + 0.028:
                pick = skin
            elif P["beard"] and abs(at.x) < 0.042 and mouth - 0.047 < at.z <= mouth - 0.012:
                pick = P["beard"]
            if P["woman"] and abs(at.x) < 0.050 and mouth - 0.060 < at.z < EYE - 0.02:
                pick = skin
        if P["name"] != "Fisherman" and part in ("face", "head") and at.z < mouth - 0.035 and at.y < FACE_Y[0] + 0.1 \
                and pick in P["hair"]:
            pick = skin  # the beard ends at the chin
        colours.append(pick)
    # The cuffs: skin, a band, the sleeve, cut along straight lines. What flares out wider than a wrist is sleeve.
    fixed = set()
    for i, poly in enumerate(body.data.polygons):
        bone = top[poly.vertices[0]]
        for side, (joint, along) in wrists.items():
            if bone not in (side + "Hand", side + "LowerArm"):
                continue
            joint_at, past, bare, band, sleeve = P["cuff"]
            d = (poly.center - joint).dot(along) - past
            near = (poly.center - joint).length < 0.11
            wrist = rig.data.bones[side + "Hand"].head_local
            arm = (wrist - rig.data.bones[side + "LowerArm"].head_local).normalized()
            out = poly.center - wrist
            wide = (out - arm * out.dot(arm)).length > 0.043 and out.dot(arm) < 0.02 and joint_at == "Hand"
            if d > 0 and (poly.center - joint).length < 0.3:
                colours[i] = band if wide else bare
                fixed.add(i)
            elif near:
                colours[i] = band if d > -0.028 else sleeve
                fixed.add(i)
    for i, poly in enumerate(body.data.polygons):
        for side in ("Left", "Right"):
            wrist = rig.data.bones[side + "Hand"].head_local
            along = (wrist - rig.data.bones[side + "LowerArm"].head_local).normalized()
            if (poly.center - wrist).length < 0.24 and (poly.center - wrist).dot(along) > 0.022:
                colours[i] = P["skin"] if PERSON else "#d99a76"
                fixed.add(i)
    # Hems and boot tops are straight lines.
    for i, poly in enumerate(body.data.polygons):
        at = poly.center
        for height, above, below, *wide in P["hems"]:
            if i not in fixed and abs(at.z - height) < 0.055 and abs(at.x) < (wide or [0.3])[0] and "Arm" not in top[poly.vertices[0]]:
                colours[i] = above if at.z > height else below
                fixed.add(i)
    # A facet unlike all its neighbours is a speck of the picture, not a shape.
    edges = {}
    for i, poly in enumerate(body.data.polygons):
        for key in poly.edge_keys:
            edges.setdefault(key, []).append(i)
    for _ in range(2):
        for i, poly in enumerate(body.data.polygons):
            near = [colours[j] for key in poly.edge_keys for j in edges[key] if j != i]
            if i not in fixed and near and (near.count(colours[i]) == 0 or parts[i] == "face" and near.count(colours[i]) == 1 and len(set(near)) < len(near)):
                colours[i] = max(set(near), key=near.count)
    despeckle(colours, edges, body, parts, fixed)
    col = body.data.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for i, poly in enumerate(body.data.polygons):
        step = 1 + (-1.0, -0.5, 0.0, 0.5, 1.0)[(i * 7919) % 5] * (0.0 if FINE or parts[i] == "face" else 0.06)
        rgb = [min(1.0, c * step) for c in linear(colours[i])]
        part, share = dyed(colours[i], parts[i])
        for loop in poly.loop_indices:
            col.data[loop].color = (*rgb, 0.0)
            layer[loop].uv = (part, share * step)
        poly.use_smooth = parts[i] == "face"
    if FINE:
        fine.rounder(body)  # before the face's shapes are laid on it
    z, x, middle = EYE, P["x"], 0.0
    shapes = []

    def strip(cx, cz, half, top, bottom, colour, lift, tilt=0.0):
        """A flat shape laid on the face: top and bottom edges by -1..1 across."""
        ring = []
        for u in [k / 6 - 1 for k in range(13)]:
            for edge in (bottom, top):
                px, pz = cx + half * u, cz + edge(u) + tilt * u * half
                hit, where, _, _ = body.ray_cast(Vector((px, -1, pz)), Vector((0, 1, 0)))
                ring.append(Vector((px, (where.y if hit else -0.11) - lift, pz)))
        shapes.append((ring, [(2 * k, 2 * k + 2, 2 * k + 3, 2 * k + 1) for k in range(12)], colour))

    def round_(u):
        return math.sqrt(max(0.0, 1 - u * u))
    woman = P["woman"]
    lid = 1.12 if woman else 1.0
    for side in (1, -1):
        cx = middle + side * x
        strip(cx, z, 0.0125 * lid, lambda u: 0.0056 * lid * round_(u), lambda u: -0.0046 * lid * round_(u), "#e6d3c6", 0.0032)
        strip(cx, z, 0.0056, lambda u: 0.0054 * round_(u), lambda u: -0.0050 * round_(u), P["iris"], 0.0040)
        strip(cx - 0.0018, z + 0.0017, 0.0017, lambda u: 0.0017 * round_(u), lambda u: -0.0017 * round_(u), "#f6f2ea", 0.0050)
        # The upper lid: one dark line over the eye, a little longer than it, heavier on the women.
        heavy = 0.0034 if woman else 0.0030
        strip(cx + side * 0.001 * woman, z, 0.0142 * lid, lambda u: 0.0056 * lid * round_(u * 0.92) + heavy,
              lambda u: 0.0056 * lid * round_(u * 0.92) - 0.0002, P["lash"], 0.0056, 0.08 * side if woman else 0.0)
        weight = P["brow_weight"]
        strip(middle + side * (x + 0.003), z + P["brow"], 0.0205, lambda u: (0.0042 - 0.0014 * u * u) * weight,
              lambda u: (-0.0034 + 0.0024 * u * u) * weight, P["brows"], 0.0055, 0.10 * side)
    mouth = EYE + P["mouth"]
    if P["moustache"]:
        strip(middle, mouth + 0.0095, 0.032, lambda u: 0.0062 - 0.0050 * u * u, lambda u: -0.0022 - 0.0060 * u * u,
              P["moustache"], 0.0062)
    dark, full = P["lips"]
    plump = 1.35 if woman else 1.0
    strip(middle, mouth + 0.0005, 0.021, lambda u: 0.0016 * plump * round_(u), lambda u: -0.0022 * round_(u), dark, 0.0050)
    strip(middle, mouth - 0.0035, 0.016 * plump, lambda u: 0.0012 * round_(u), lambda u: -0.0040 * plump * round_(u), full, 0.0046)
    if woman:
        strip(middle, mouth + 0.0030, 0.019, lambda u: 0.0030 * round_(u) - 0.0012 * max(0.0, 1 - 6 * abs(u)),
              lambda u: -0.0004, full, 0.0052)
    for ring, faces, colour in shapes:
        data = bpy.data.meshes.new("face-part")
        data.from_pydata(ring, [], faces)
        data.update()
        if data.polygons[0].normal.y > 0:
            data.flip_normals()
        ob = bpy.data.objects.new("face-part", data)
        bpy.context.collection.objects.link(ob)
        ob.vertex_groups.new(name="Head").add(range(len(ring)), 1.0, "REPLACE")
        own = data.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
        for loop in own.data:
            loop.color = (*linear(colour), 0.0)
        data.uv_layers.new(name="UVMap")
        part, share = dyed(colour, "face")
        for loop in data.uv_layers[0].data:
            loop.uv = (part, share)
        data.materials.append(body.data.materials[0])
        select(body, ob)
        bpy.ops.object.join()
    if "bob" in P:
        bob(body, rig, *P["bob"])
    material = flat("Solid")
    node = material.node_tree.nodes.new("ShaderNodeAttribute")
    node.attribute_name = "Col"
    bsdf = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    material.node_tree.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
    body.data.materials.clear()
    body.data.materials.append(material)
    for poly in body.data.polygons:
        poly.material_index = 0
    if FINE:
        fine.smooth(body)
    os.remove(path)


def despeckle(colours, edges, body, parts, fixed, least=9):
    """A patch of fewer than `least` facets takes the colour that most surrounds it. The face keeps its own."""
    near = [[j for key in poly.edge_keys for j in edges[key] if j != i] for i, poly in enumerate(body.data.polygons)]
    for _ in range(3):
        seen = set()
        for start in range(len(colours)):
            if start in seen or parts[start] == "face":
                continue
            patch, todo = [], [start]
            seen.add(start)
            around = []
            while todo:
                i = todo.pop()
                patch.append(i)
                for j in near[i]:
                    if colours[j] != colours[start]:
                        around.append(colours[j])
                    elif j not in seen and parts[j] != "face":
                        seen.add(j)
                        todo.append(j)
            if len(patch) < least and around and not any(i in fixed for i in patch):
                most = max(sorted(set(around)), key=around.count)
                for i in patch:
                    colours[i] = most


def bob(body, rig, light, dark):
    """A bob to the jaw, one closed shape out of her own hair: over the ears, against cheek and neck, full behind,
    in the same flat facets; it moves with the head. Every point is found from the head under it."""
    crown = [v.co for v in body.data.vertices if EYE + 0.01 < v.co.z < EYE + 0.05]
    front, back = min(p.y for p in crown), max(p.y for p in crown)
    wide = min(0.092, max(abs(p.x) for p in crown))
    cy, deep = (front + back) / 2, min(0.110, (back - front) / 2)
    # (height from the eyes, fullness against the head's oval, how far round to the front the edge comes, degrees)
    rows = [(0.078, None, 42), (0.055, 0.98, 50), (0.022, 1.08, 64), (-0.015, 1.13, 74), (-0.050, 1.17, 68),
            (-0.085, 1.18, 60), (-0.115, 1.03, 56)]
    steps = 24

    def under(a, z):
        """The radius of her head (ears, cheek, neck, own hair) this way at this height."""
        way = Vector((math.sin(a), -math.cos(a), 0))
        axis = Vector((0, cy, z))
        hit, where, _, _ = body.ray_cast(axis + way * 0.3, -way)
        found = (where - axis).length if hit else 0.0
        return way, axis, min(found, 0.135) if found > 0.02 else 0.06

    points, faces, shades = [], [], []
    across, down = steps + 1, len(rows)
    radius = []
    for r, (height, full, start) in enumerate(rows):
        line = []
        for k in range(across):
            a = math.radians(start + (360 - 2 * start) * k / steps)
            way, axis, skin = under(a, EYE + height)
            oval = 1 / math.hypot(math.sin(a) / wide, math.cos(a) / deep)
            if full is None:
                line.append(skin - 0.007)  # the top starts inside her own hair
                continue
            hang = oval * full * (1 + 0.10 * max(0.0, -math.cos(a)))
            if k in (0, steps):
                hang = skin + 0.004  # the edge lies on the cheek
            elif k in (1, steps - 1):
                hang = (hang + skin + 0.008) / 2
            line.append(max(hang, skin + 0.007))
        radius.append(line)
    for r, (height, full, start) in enumerate(rows):
        for k in range(across):
            a = math.radians(start + (360 - 2 * start) * k / steps)
            line = radius[r]
            near = [line[max(0, k - 1)], line[k], line[min(steps, k + 1)]]
            d = max(line[k], sum(near) / 3) * (1 + (0.022 if k % 2 else -0.012) * (0 < r < down - 1 and 1 < k < steps - 1))
            z = EYE + height - ((0.020 if k % 2 else 0.0) + 0.006 * (k % 3 == 0) if r == down - 1 else 0.0)
            points.append(Vector((d * math.sin(a), cy - d * math.cos(a), z)))

    def inside(r, k, up=0.0):
        """The point under an edge, just inside the head: what closes the shape."""
        height, _, start = rows[r]
        a = math.radians(start + (360 - 2 * start) * k / steps)
        way, axis, skin = under(a, EYE + height + up)
        points.append(axis + way * (skin - 0.008))
        return len(points) - 1

    def quad(a, b, c, d, shade):
        faces.extend([(a, b, c), (a, c, d)])
        shades.extend([shade, shade])
    for r in range(down - 1):
        for k in range(steps):
            a = r * across + k
            quad(a, a + across, a + across + 1, a + 1, dark if k % 5 == 2 and r > 0 else light)
    under_bottom = [inside(down - 1, k, 0.022) for k in range(across)]
    for k in range(steps):
        a = (down - 1) * across + k
        quad(a, under_bottom[k], under_bottom[k + 1], a + 1, dark)
    for k, turn in ((0, True), (steps, False)):
        held = [inside(r, k) for r in range(down - 1)] + [under_bottom[k]]
        for r in range(down - 1):
            a = r * across + k
            edge = (a, held[r], held[r + 1], a + across)
            quad(*(reversed(edge) if turn else edge), light)
    data = bpy.data.meshes.new("bob")
    data.from_pydata(points, [], faces)
    data.update()
    middle = data.polygons[(down // 2 * steps + steps // 2) * 2]
    if middle.normal.y < 0:  # it is at the back: outward is +y
        data.flip_normals()
    print("BOB facets", len(faces), "back normal y", round(middle.normal.y, 2))
    ob = bpy.data.objects.new("bob", data)
    bpy.context.collection.objects.link(ob)
    ob.vertex_groups.new(name="Head").add(range(len(points)), 1.0, "REPLACE")
    own = data.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    data.uv_layers.new(name="UVMap")
    for i, poly in enumerate(data.polygons):
        step = 1 + (-1.0, -0.5, 0.0, 0.5, 1.0)[(i // 2 * 7919) % 5] * 0.06
        rgb = [min(1.0, c * step) for c in linear(shades[i])]
        for loop in poly.loop_indices:
            own.data[loop].color = (*rgb, 0.0)
            data.uv_layers[0].data[loop].uv = (0, 1)
    data.materials.append(body.data.materials[0])
    select(body, ob)
    bpy.ops.object.join()


# The colours a seat can change: part number -> the palette's colours of it, the first the main one.
DYED = P["dyed"]


def dyed(colour, part):
    """(part number, brightness against the part's main colour): kept in the UVs for the game."""
    for number, shades in DYED.items():
        if colour in shades and not (number == 1 and part in ("face", "head")):
            return number, sum(linear(colour)) / sum(linear(shades[0]))
    return 0, 1.0


def cut_level(body, height):
    """Cuts the legs and the hem straight across at this height."""
    mesh = bmesh.new()
    mesh.from_mesh(body.data)
    near = [f for f in mesh.faces
            if abs(f.calc_center_median().z - height) < 0.08 and abs(f.calc_center_median().x) < 0.32]
    geom = near + list({e for f in near for e in f.edges}) + list({v for f in near for v in f.verts})
    bmesh.ops.bisect_plane(mesh, geom=geom, plane_co=Vector((0, 0, height)), plane_no=UP)
    mesh.to_mesh(body.data)
    mesh.free()
    body.data.update()


def cuffs(body, rig):
    """Cuts the mesh straight round each wrist, so that skin and sleeve meet in a line."""
    out = {}
    for side in ("Left", "Right"):
        joint = rig.data.bones[side + P["cuff"][0]].head_local.copy()
        if P["cuff"][0] == "Hand":
            along = (joint - rig.data.bones[side + "LowerArm"].head_local).normalized()
        else:
            along = (rig.data.bones[side + "Hand"].head_local - joint).normalized()
        out[side] = (joint, along)
        past = P["cuff"][1]
        for offset in (past, past - 0.028):
            mesh = bmesh.new()
            mesh.from_mesh(body.data)
            near = [f for f in mesh.faces if (f.calc_center_median() - joint).length < 0.1]
            geom = near + list({e for f in near for e in f.edges}) + list({v for f in near for v in f.verts})
            bmesh.ops.bisect_plane(mesh, geom=geom, plane_co=joint + along * offset, plane_no=along)
            mesh.to_mesh(body.data)
            mesh.free()
    body.data.update()
    return out


def linear(hex_colour):
    def lin(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return tuple(lin(int(hex_colour[i:i + 2], 16) / 255) for i in (1, 3, 5))


def fingers(rig, body):
    """The pack's hands are one bone: two joints for the four fingers, so that a fist closes on a haft."""
    for side, x in (("Left", 1.0), ("Right", -1.0)):
        top = dominant(body)
        mine = [v for v in body.data.vertices if top[v.index] == side + "Hand"]
        wrist = rig.data.bones[side + "Hand"].head_local.copy()
        points = numpy.array([v.co for v in mine])
        along = (Vector(points.mean(axis=0).tolist()) - wrist).normalized()
        values, vectors = numpy.linalg.eigh(numpy.cov((points - points.mean(axis=0)).T))
        palm = Vector(vectors[:, 0].tolist())
        palm -= along * palm.dot(along)
        palm.normalize()
        if palm.x * x > 0:  # the palm faces the thigh
            palm.negate()
        thumb = palm.cross(along).normalized()
        if thumb.y > 0:
            thumb.negate()
        length = max((v.co - wrist).dot(along) for v in mine)
        wide = max((v.co - wrist).dot(thumb) for v in mine)
        HANDS[side] = (along, palm, thumb, length)
        hand = body.vertex_groups[side + "Hand"]
        low = body.vertex_groups.new(name=side + "MiddleProximal")
        high = body.vertex_groups.new(name=side + "MiddleIntermediate")
        for v in mine:
            t = (v.co - wrist).dot(along) / length
            if (v.co - wrist).dot(thumb) > wide * 0.62 and t < 0.6:
                continue  # the thumb
            a, b = smooth(0.46, 0.56, t), smooth(0.68, 0.76, t)
            if a <= 0:
                continue
            had = next((g.weight for g in v.groups if g.group == hand.index), 0.0)
            hand.add([v.index], had * (1 - a), "REPLACE")
            low.add([v.index], had * a * (1 - b), "REPLACE")
            high.add([v.index], had * a * b, "REPLACE")
        select(rig)
        bpy.ops.object.mode_set(mode="EDIT")
        bones = rig.data.edit_bones
        parent = bones[side + "Hand"]
        for name, start, end in (("MiddleProximal", 0.51, 0.72), ("MiddleIntermediate", 0.72, 1.0)):
            bone = bones.new(side + name)
            bone.head, bone.tail, bone.parent = wrist + along * length * start, wrist + along * length * end, parent
            parent = bone
        bpy.ops.object.mode_set(mode="OBJECT")


def bake(rig, name, frames):
    """Armature-space matrices, frame by frame, as an action."""
    rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
    order = ordered(rig)
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    clear(rig)
    rig.animation_data_create().action = action
    for bone in rig.pose.bones:
        bone.rotation_mode = "QUATERNION"
    last = {}
    for f, frame in enumerate(frames):
        posed = {}
        for bone_name in order:
            parent = rig.data.bones[bone_name].parent
            local = rest[bone_name] if parent is None else rest[parent.name].inverted() @ rest[bone_name]
            up = Matrix.Identity(4) if parent is None else posed[parent.name]
            place, turn = Vector((0, 0, 0)), Quaternion()
            if bone_name in frame:
                place, turn, _ = ((up @ local).inverted() @ frame[bone_name]).decompose()
                if bone_name != "Hips":
                    place = Vector((0, 0, 0))
            if bone_name in last:
                turn.make_compatible(last[bone_name])
            last[bone_name] = turn
            bone = rig.pose.bones[bone_name]
            bone.location, bone.rotation_quaternion = place, turn
            bone.keyframe_insert("rotation_quaternion", frame=f)
            if bone_name == "Hips":
                bone.keyframe_insert("location", frame=f)
            posed[bone_name] = up @ local @ Matrix.LocRotScale(place, turn, None)
    rig.animation_data.action = None
    clear(rig)
    return action


def load():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, f"model-{PERSON}.glb"))
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons))
    for extra in [o for o in bpy.data.objects if o not in (rig, body)]:
        bpy.data.objects.remove(extra)
    # His own walk and run, in metres; the pack counts in 24 a second.
    taken = {}
    for action in list(bpy.data.actions):
        rig.animation_data_create().action = action
        if action.slots:
            rig.animation_data.action_slot = action.slots[0]
        first, last = action.frame_range
        frames = []
        for i in range(int(round((last - first) / 24 * FPS)) + 1):
            f = first + i * 24 / FPS
            bpy.context.scene.frame_set(int(f), subframe=f - int(f))
            update()
            frames.append({b.name: Matrix.LocRotScale((rig.matrix_world @ b.matrix).translation,
                                                      (rig.matrix_world @ b.matrix).to_quaternion(), None)
                           for b in rig.pose.bones})
        taken[action.name.title()] = frames
    rig.animation_data_clear()
    for action in list(bpy.data.actions):
        bpy.data.actions.remove(action)
    for bone in rig.pose.bones:
        bone.matrix_basis.identity()
    update()

    world = body.matrix_world.copy()
    body.parent = None
    body.data.transform(world)
    body.matrix_world = Matrix.Identity(4)
    rig.data.transform(rig.matrix_world)
    rig.matrix_world = Matrix.Identity(4)
    low = min(v.co.z for v in body.data.vertices)
    ground = Matrix.Scale(SIZE, 4) @ Matrix.Translation((0, 0, -low))
    body.data.transform(ground)
    rig.data.transform(ground)
    FACE_Y[0] = rig.data.bones["Head"].head_local.y - (0.085 if PERSON == 0 else 0.065)
    body.parent = rig
    for mod in list(body.modifiers):
        body.modifiers.remove(mod)

    # One skin: split points along the picture's seams tear as soon as triangles are taken away.
    select(body)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0002)
    bpy.ops.object.mode_set(mode="OBJECT")
    if body.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    high = body.copy()
    high.data = body.data.copy()
    bpy.context.collection.objects.link(high)
    high.parent = None
    cut(body)
    unwrap(body)
    path = bake_picture(high, body)
    for gone in ("head_end", "headfront"):
        group = body.vertex_groups.get(gone)
        if group:
            into = body.vertex_groups["Head"]
            for v in body.data.vertices:
                for g in v.groups:
                    if g.group == group.index and g.weight > 0:
                        into.add([v.index], g.weight, "ADD")
            body.vertex_groups.remove(group)
    select(rig)
    bpy.ops.object.mode_set(mode="EDIT")
    for gone in ("head_end", "headfront"):
        if gone in rig.data.edit_bones:
            rig.data.edit_bones.remove(rig.data.edit_bones[gone])
    bpy.ops.object.mode_set(mode="OBJECT")
    for old, new in NAMES.items():
        rig.data.bones[old].name = "~" + new
        group = body.vertex_groups.get(old)
        if group:
            group.name = "~" + new
    for bone in rig.data.bones:
        bone.name = bone.name.lstrip("~")
    for group in body.vertex_groups:
        group.name = group.name.lstrip("~")
    taken = {move: [{NAMES.get(k, k): v for k, v in frame.items() if k not in ("head_end", "headfront")}
                    for frame in frames] for move, frames in taken.items()}
    def grounded(m):
        return Matrix.LocRotScale((m.translation - Vector((0, 0, low))) * SIZE, m.to_quaternion(), None)
    taken = {move: [{k: grounded(v) for k, v in frame.items()} for frame in frames] for move, frames in taken.items()}
    fingers(rig, body)
    body.modifiers.new("Armature", "ARMATURE").object = rig
    # Flat faces, as in his picture; but a face cut into hard planes is no good face: smooth there and on the hands.
    for poly, part in zip(body.data.polygons, part_of(body)):
        poly.use_smooth = part.endswith("hand") or part in ("face", "head") and poly.center.z < 1.71

    # His colours, a picture of at most 1024, nothing shiny.
    material = flat("Person", path)
    body.data.materials.clear()
    body.data.materials.append(material)
    for poly in body.data.polygons:
        poly.material_index = 0
    if STYLE == "flat":
        paint(body, path, rig)
    rig.name = rig.data.name = "Rig"
    body.name = body.data.name = P["name"] + "_LOD0"
    print("BOX height", round(max(v.co.z for v in body.data.vertices), 3), "TRIS near", triangles(body))
    return rig, body, taken


def flat(name, picture=None, colour=None):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    nodes = material.node_tree.nodes
    bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 1
    bsdf.inputs["Specular IOR Level"].default_value = 0
    if picture:
        image = nodes.new("ShaderNodeTexImage")
        image.image = bpy.data.images.load(picture)
        material.node_tree.links.new(image.outputs["Color"], bsdf.inputs["Base Color"])
    if colour:
        bsdf.inputs["Base Color"].default_value = (*colour, 1)
    return material


# ---- posing ------------------------------------------------------------------------------------

def clear(rig):
    for bone in rig.pose.bones:
        bone.matrix_basis.identity()
    update()


def snapshot(rig):
    return {b.name: b.matrix.copy() for b in rig.pose.bones}


def show(rig, frame):
    """A recorded frame onto the pose."""
    for name in ordered(rig):
        if name in frame:
            bone = rig.pose.bones[name]
            bone.matrix = frame[name]
            update()


def turn(rig, name, rotation):
    """About the bone's own joint, in the person's space."""
    bone = rig.pose.bones[name]
    at = Matrix.Translation(bone.head)
    bone.matrix = at @ rotation.to_matrix().to_4x4() @ at.inverted() @ bone.matrix
    update()


def spin(rig, name, axis, degrees):
    turn(rig, name, Quaternion(axis, math.radians(degrees)))


def aim(rig, name, child, way, weight=1.0):
    now = (rig.pose.bones[child].head - rig.pose.bones[name].head).normalized()
    full = now.rotation_difference(Vector(way).normalized())
    turn(rig, name, Quaternion().slerp(full, weight))


def reach(rig, upper, lower, end, target, pole):
    """Two bones to a point, the middle joint towards the pole."""
    root = rig.pose.bones[upper].head.copy()
    a = (rig.data.bones[lower].head_local - rig.data.bones[upper].head_local).length
    b = (rig.data.bones[end].head_local - rig.data.bones[lower].head_local).length
    way = target - root
    far = min(a + b - 1e-4, max(abs(a - b) + 1e-4, way.length))
    way.normalize()
    near = (a * a - b * b + far * far) / (2 * far)
    side = Vector(pole) - way * Vector(pole).dot(way)
    side.normalize()
    middle = root + way * near + side * math.sqrt(max(0.0, a * a - near * near))
    aim(rig, upper, lower, middle - root)
    aim(rig, lower, end, target - rig.pose.bones[lower].head)


def carried(rig, side, rest_vector):
    """Where a direction of the hand at rest points now."""
    bone = rig.pose.bones[side + "Hand"]
    return bone.matrix.to_quaternion() @ bone.bone.matrix_local.to_quaternion().inverted() @ rest_vector


def fist(rig, side, degrees=72):
    along, palm, _, _ = HANDS[side]
    for joint, share in (("MiddleProximal", 1.0), ("MiddleIntermediate", 1.05)):
        axis = carried(rig, side, along.cross(palm)).normalized()
        spin(rig, side + joint, axis, degrees * share)


def grip(rig, side):
    along, palm, _, length = HANDS[side]
    wrist = rig.pose.bones[side + "Hand"].head
    return wrist + carried(rig, side, along) * length * 0.5 + carried(rig, side, palm) * 0.028


def orient(rig, side, fingers_way, thumb_way, weight=1.0):
    """Turns the hand so that the fingers point one way and the thumb another."""
    along, _, thumb, _ = HANDS[side]

    def frame(a, t):
        a = a.normalized()
        t = (t - a * t.dot(a)).normalized()
        return Matrix((a, t, a.cross(t))).transposed()
    now = frame(carried(rig, side, along), carried(rig, side, thumb))
    wanted = frame(Vector(fingers_way), Vector(thumb_way))
    turn(rig, side + "Hand", Quaternion().slerp((wanted @ now.transposed()).to_quaternion(), weight))


def carry(rig, weight=1.0):
    """The axe low at the right side, head a little ahead: the arm hangs and barely swings."""
    aim(rig, "RightUpperArm", "RightLowerArm", (-0.2, 0.03, -1), weight)
    aim(rig, "RightLowerArm", "RightHand", (-0.1, -0.1, -1), weight)
    orient(rig, "Right", (-0.02, -0.05, -1), (0, -1, -0.12), weight)
    fist(rig, "Right")


def relaxed(rig, side, x):
    aim(rig, side + "UpperArm", side + "LowerArm", (0.15 * x, 0.04, -1))
    aim(rig, side + "LowerArm", side + "Hand", (0.05 * x, -0.14, -1))
    along, palm, _, _ = HANDS[side]
    orient(rig, side, (0, -0.1, -1), (-0.35 * x, -1, 0))
    fist(rig, side, 18)


LOOKS = [(0, 0), (2.2, 0), (3.1, 30), (4.4, 26), (5.4, 0), (6.3, -13), (7.0, -10), (7.8, 0), (8, 0)]


def stand(rig, t):
    """Eight seconds: the weight on the right leg, the other knee soft, a slow breath, a look around."""
    clear(rig)
    rest = {b.name: b.head_local.copy() for b in rig.data.bones}
    hips = rig.pose.bones["Hips"]
    matrix = hips.matrix.copy()
    sway = math.sin(t * math.tau / 8)
    matrix.translation += Vector((-0.052 + 0.007 * sway, 0, -0.016))
    hips.matrix = matrix
    update()
    spin(rig, "Hips", (0, 1, 0), 4.0)
    spin(rig, "Spine", (0, 1, 0), -3.0)
    spin(rig, "Chest", (0, 1, 0), -1.8)
    breath = math.sin(t * math.tau / 4)
    spin(rig, "UpperChest", (1, 0, 0), -1.4 * breath)
    spin(rig, "Spine", (0, 0, 1), 2.0 * sway)
    for side, x in (("Left", 1.0), ("Right", -1.0)):
        spin(rig, side + "Shoulder", (0, 1, 0), x * (3.5 - 1.2 * breath))
        relaxed(rig, side, x)
    for side, x, place, out in (("Right", -1.0, (0.035, 0.0, 0), -5.0), ("Left", 1.0, (0.025, -0.1, 0), 13.0)):
        foot = rest[side + "Foot"] + Vector(place)
        reach(rig, side + "UpperLeg", side + "LowerLeg", side + "Foot", foot, (0.15 * x, -1, 0))
        bone = rig.pose.bones[side + "Foot"]
        flat_foot = Quaternion((0, 0, 1), math.radians(out)) @ bone.bone.matrix_local.to_quaternion()
        bone.matrix = Matrix.LocRotScale(bone.head, flat_foot, None)
        update()
    for (a, va), (b, vb) in zip(LOOKS, LOOKS[1:]):
        if a <= t <= b:
            look = va + (vb - va) * smooth(a, b, t)
    spin(rig, "Neck", (0, 0, 1), look * 0.4)
    spin(rig, "Head", (0, 0, 1), look * 0.6)
    spin(rig, "Head", (1, 0, 0), 2.0 - abs(look) * 0.06)


def kimodo(rig, take):
    """A Kimodo take (30 joints, y up, facing z) on his skeleton, facing front."""
    folder = os.path.join(SRC, "kimo", take)

    def read(name):
        values = array.array("f")
        with open(os.path.join(folder, name), "rb") as f:
            values.frombytes(f.read())
        return values
    local, root = read("local_rotations_xyzw.f32"), read("root_positions.f32")
    parents = [-1, 0, 1, 2, 3, 4, 5, 6, 6, 6, 3, 10, 11, 12, 13, 13, 3, 16, 17, 18, 19, 19, 0, 22, 23, 24, 0, 26, 27, 28]
    swap = Quaternion((1, 0, 0), math.radians(90))  # y up, z front -> z up, -y front
    clear(rig)
    rest = {b.name: b.matrix_local.to_quaternion() for b in rig.data.bones}
    ready = {}
    for name, (_, way, child) in FROM.items():
        now = None
        if child == "fingers":
            now = HANDS[name[:-4]][0]
        elif child:
            now = (rig.data.bones[child].head_local - rig.data.bones[name].head_local).normalized()
        ready[name] = (now.rotation_difference(way) if now else Quaternion()) @ rest[name]
    count = len(root) // 3
    hips_rest = rig.data.bones["Hips"].head_local.copy()
    frames, first, facing = [], None, None
    for f in range(count):
        world = []
        for j, parent in enumerate(parents):
            x, y, z, w = local[(f * 30 + j) * 4:(f * 30 + j) * 4 + 4]
            q = Quaternion((w, x, y, z))
            world.append(q if parent < 0 else world[parent] @ q)
        turned = {name: swap @ world[SOMA.index(source)] @ swap.inverted() for name, (source, _, _) in FROM.items()}
        at = swap @ Vector(root[f * 3:f * 3 + 3])
        if first is None:
            first = at.copy()
            ahead = turned["Hips"] @ FRONT
            facing = Quaternion((0, 0, 1), -math.atan2(ahead.x, -ahead.y))
        moved = facing @ (at - first) * (hips_rest.z / first.z)
        place = Vector((hips_rest.x + moved.x, hips_rest.y + moved.y, hips_rest.z + moved.z))
        clear(rig)
        hips = rig.pose.bones["Hips"]
        hips.matrix = Matrix.LocRotScale(place, facing @ turned["Hips"] @ ready["Hips"], None)
        update()
        for name in ordered(rig):
            if name in FROM and name != "Hips":
                bone = rig.pose.bones[name]
                bone.matrix = Matrix.LocRotScale(bone.head, facing @ turned[name] @ ready[name], None)
                update()
        # The feet stand on the ground, whatever the take's own legs were long.
        low = min(rig.pose.bones[s + "Foot"].head.z - rig.data.bones[s + "Foot"].head_local.z for s in ("Left", "Right"))
        matrix = hips.matrix.copy()
        matrix.translation.z -= low
        hips.matrix = matrix
        update()
        frames.append(snapshot(rig))
    clear(rig)
    return frames


def two_hands(rig):
    """Both fists on one haft: its direction, from the left hand to the right."""
    for side in ("Left", "Right"):
        fist(rig, side)
    low, high = grip(rig, "Left"), grip(rig, "Right")
    way = high - low
    if way.length > 0.55 or way.length < 0.06:
        way = carried(rig, "Right", HANDS["Right"][2])
    way.normalize()
    for side in ("Left", "Right"):
        along = carried(rig, side, HANDS[side][0])
        orient(rig, side, along - way * along.dot(way), way)
    low, high = grip(rig, "Left"), grip(rig, "Right")
    if 0.06 < (high - low).length < 0.55:
        way = (high - low).normalized()
    return low, way


# The chop, one stroke of 1.6 seconds with the blow at 0.93, as the first-person hands have it (Deed.Bites in the
# game, motion.chop in tools/models/hands): the same keys and pace, the places taken out to a whole body. Each key:
# seconds, the upper (right) fist, the haft towards the head, the chest's turn (less than nothing: to his right),
# its lean, the hips, how it is reached.
SWING, BITES = 1.6, 0.93
LOW = ((-0.12, -0.36, 1.14), (0.0, -0.69, 0.72), -8, 6, (0.0, 0.0, -0.04))
CHOPS = [
    (0.00, *LOW, ""),
    (0.14, (-0.16, -0.33, 1.14), (-0.10, -0.58, 0.81), -12, 8, (0.0, 0.01, -0.05), ""),
    (0.58, (-0.29, -0.15, 1.37), (-0.40, 0.15, 0.90), -32, -2, (-0.02, 0.02, -0.04), ""),
    (0.76, (-0.30, -0.05, 1.42), (-0.34, 0.76, 0.55), -42, -5, (-0.03, 0.03, -0.035), ""),
    (0.872, (-0.26, -0.28, 1.45), (-0.50, -0.35, 0.79), -15, 6, (-0.01, -0.01, -0.05), "whip"),
    (0.93, (-0.02, -0.58, 1.14), (0.16, -0.985, 0.05), 14, 25, (0.02, -0.09, -0.09), "drive"),
    (0.98, (-0.01, -0.59, 1.11), (0.20, -0.98, 0.0), 18, 28, (0.02, -0.10, -0.10), "out"),
    (1.14, (-0.02, -0.58, 1.13), (0.17, -0.985, 0.03), 15, 25, (0.02, -0.09, -0.09), ""),
    (1.25, (-0.04, -0.56, 1.14), (0.14, -0.97, 0.18), 6, 16, (0.01, -0.05, -0.07), ""),
    (1.45, (-0.09, -0.48, 1.17), (0.05, -0.83, 0.55), -3, 10, (0.0, -0.02, -0.05), ""),
    (SWING, *LOW, ""),
]
APART = 0.2  # metres between the fists


def plant(rig, places):
    for side, x, place, out in places:
        rest = rig.data.bones[side + "Foot"].head_local
        reach(rig, side + "UpperLeg", side + "LowerLeg", side + "Foot", rest + Vector(place), (0.2 * x, -1, 0))
        bone = rig.pose.bones[side + "Foot"]
        flat_foot = Quaternion((0, 0, 1), math.radians(out)) @ bone.bone.matrix_local.to_quaternion()
        bone.matrix = Matrix.LocRotScale(bone.head, flat_foot, None)
        update()


def lower(rig, by, lean, twist=0.0):
    clear(rig)
    hips = rig.pose.bones["Hips"]
    matrix = hips.matrix.copy()
    matrix.translation += Vector(by)
    hips.matrix = matrix
    update()
    spin(rig, "Hips", (0, 0, 1), twist * 0.3)
    for name in ("Spine", "Chest", "UpperChest"):
        spin(rig, name, (0, 0, 1), twist * 0.25)
        spin(rig, name, (1, 0, 0), lean / 3)


def place_hand(rig, side, at, pole, fingers_way, thumb_way, curl):
    """The fist's middle at this point."""
    wrist = Vector(at)
    for _ in range(3):
        reach(rig, side + "UpperArm", side + "LowerArm", side + "Hand", wrist, pole)
        orient(rig, side, fingers_way, thumb_way)
        wrist = Vector(at) - (grip(rig, side) - rig.pose.bones[side + "Hand"].head)
    fist(rig, side, curl)


def chop(rig, t):
    """Poses him at this moment of the stroke; gives where the axe lies: the low fist and the haft's way."""
    t = t % SWING
    for a, b in zip(CHOPS, CHOPS[1:]):
        if a[0] <= t <= b[0]:
            break
    k = (t - a[0]) / (b[0] - a[0])
    how = b[6]
    k = k * k if how == "whip" else k if how == "drive" else 1 - (1 - k) ** 2 if how == "out" else k * k * (3 - 2 * k)
    high, way = Vector(a[1]).lerp(Vector(b[1]), k), Vector(a[2]).lerp(Vector(b[2]), k).normalized()
    twist, lean, hips_by = a[3] + (b[3] - a[3]) * k, a[4] + (b[4] - a[4]) * k, Vector(a[5]).lerp(Vector(b[5]), k)
    lower(rig, hips_by, lean, twist)
    spin(rig, "Neck", (0, 0, 1), -twist * 0.4)
    spin(rig, "Head", (0, 0, 1), -twist * 0.45)
    # Both feet stay on the ground through the whole stroke.
    plant(rig, (("Left", 1.0, (0.05, -0.15, 0), 5.0), ("Right", -1.0, (-0.06, 0.08, 0), -28.0)))
    spin(rig, "RightShoulder", (0, 0, 1), 8)
    spin(rig, "LeftShoulder", (0, 0, 1), -20)
    low = high - way * APART
    for side, at, pole in (("Left", low, (0.5, -0.45, -1)), ("Right", high, (-1, 0.3, -0.7))):
        for _ in range(2):
            fore = rig.pose.bones[side + "Hand"].head - rig.pose.bones[side + "LowerArm"].head
            over = fore.normalized() + Vector((-1.0 if side == "Left" else 1.0, -0.2, -0.3))
            place_hand(rig, side, at, pole, over - way * over.dot(way), way, 115)
    feet = [round(rig.pose.bones[s + "Foot"].head.z - rig.data.bones[s + "Foot"].head_local.z, 3) for s in ("Left", "Right")]
    short = [round((grip(rig, s) - at).length, 2) for s, at in (("Left", low), ("Right", high))]
    if max(short) > 0.03 or max(map(abs, feet)) > 0.015:
        print("CHOP off", round(t, 2), "fists", short, "feet", feet)
    return grip(rig, "Left"), way


def sit(rig, t):
    """On a seat half a metre high, or a log by the fire."""
    breath = math.sin(t * math.tau / 4)
    hips_z = rig.data.bones["Hips"].head_local.z
    lower(rig, (0, 0.04, 0.56 - hips_z), 8)
    spin(rig, "UpperChest", (1, 0, 0), -1.2 * breath)
    plant(rig, (("Left", 1.0, (0.06, -0.40, 0), 8.0), ("Right", -1.0, (-0.04, -0.34, 0), -10.0)))
    for side, x in (("Left", 1.0), ("Right", -1.0)):
        place_hand(rig, side, (0.13 * x, -0.27, 0.66), (x, 0.3, -0.4), (-0.3 * x, -1, -0.2), (-x, 0, 0.2), 25)
    spin(rig, "Head", (0, 0, 1), 8 * math.sin(t * math.tau / 8))


def warm(rig, t):
    rub = math.sin(t * math.tau / 1.5)
    lower(rig, (0, 0.06, -0.09), 24)
    spin(rig, "Head", (1, 0, 0), -10)
    plant(rig, (("Left", 1.0, (0.05, -0.08, 0), 8.0), ("Right", -1.0, (-0.05, 0.06, 0), -12.0)))
    for side, x in (("Left", 1.0), ("Right", -1.0)):
        place_hand(rig, side, ((0.07 + 0.015 * rub) * x, -0.50, 1.03 + 0.02 * rub * x), (x, 0.1, -0.8),
                   (-0.1 * x, -0.75, 0.65), (-x, 0.1, 0.2), 8)


def pick_up(rig, t):
    """2.4 seconds, the hand at the thing at 1.02, as the first-person hands have it."""
    k = smooth(0.1, 1.0, t) - smooth(1.25, 2.3, t)
    lower(rig, (0, 0.16 * k, -0.40 * k), 58 * k)
    spin(rig, "Head", (1, 0, 0), -14 * k)
    plant(rig, (("Left", 1.0, (0.03, -0.12, 0), 8.0), ("Right", -1.0, (-0.03, 0.14, 0), -15.0)))
    for side, x in (("Left", 1.0), ("Right", -1.0)):
        relaxed(rig, side, x)
    rest = grip(rig, "Right")
    place_hand(rig, "Right", rest.lerp(Vector((-0.10, -0.46, 0.14)), k), (-1, 0.4, 0), (0, -0.3, -1), (0, -1, 0.2), 20 + 60 * k)
    rest = grip(rig, "Left")
    place_hand(rig, "Left", rest.lerp(Vector((0.17, -0.28, 0.55)), k), (1, 0.3, 0), (-0.2, -0.3, -1), (-1, -0.3, 0), 20)


def fish(rig, t):
    """The rod held before the belly, both hands, rocking a little."""
    sway = math.sin(t * math.tau / 3)
    lower(rig, (0, 0.01, -0.035), 4, -6)
    spin(rig, "Head", (1, 0, 0), 8)
    plant(rig, (("Left", 1.0, (0.05, -0.10, 0), 10.0), ("Right", -1.0, (-0.06, 0.06, 0), -18.0)))
    way = Vector((0, -0.82, 0.57))
    low = Vector((-0.05, -0.24, 1.02 + 0.012 * sway))
    for side, at, pole in (("Left", low, (0.8, 0.2, -1)), ("Right", low + way * 0.2, (-1, 0.3, -0.5))):
        x = 1.0 if side == "Left" else -1.0
        over = Vector((-x, -0.2, -0.3))
        place_hand(rig, side, at, pole, over - way * over.dot(way), way, 95)


def idle(rig):
    """Standing easy, the arms hanging: where the hands' own doings start from."""
    lower(rig, (0, 0, -0.012), 2)
    plant(rig, (("Left", 1.0, (0.03, -0.06, 0), 10.0), ("Right", -1.0, (-0.02, 0.02, 0), -8.0)))
    for side, x in (("Left", 1.0), ("Right", -1.0)):
        relaxed(rig, side, x)


def to_mouth(rig, k, at, fingers_way, thumb_way, curl):
    """The right fist from where it hangs (k 0) to this point (k 1), the elbow out and down."""
    if k > 0.001:
        rest = grip(rig, "Right")
        way = Vector((-0.1, -0.2, -1)).lerp(Vector(fingers_way), k).normalized()
        thumb = Vector((0, -1, 0)).lerp(Vector(thumb_way), k).normalized()
        out = Vector((0, -0.14 * math.sin(math.pi * k), 0))  # round the chest, not through it
        place_hand(rig, "Right", rest.lerp(Vector(at), k) + out, (-1, 0.1, -0.9), way, thumb, curl)


def eat(rig, t):
    """Two seconds, the first bite at 0.7, as the first-person hands have it; a second one after."""
    k = smooth(0.05, 0.68, t) - 0.35 * smooth(0.8, 1.05, t) + 0.35 * smooth(1.1, 1.35, t) - smooth(1.45, 1.95, t)
    idle(rig)
    spin(rig, "Head", (1, 0, 0), 7 * k)
    to_mouth(rig, k, (-0.025, -0.19, EYE - 0.11), (0.6, -0.1, 0.8), (0.1, 1, 0.2), 70)


def drink(rig, t):
    """The sip: the mug up, at the mouth at 1.1, the head back, and down again."""
    k = smooth(0.1, 1.05, t) - smooth(1.8, 2.45, t)
    idle(rig)
    spin(rig, "Neck", (1, 0, 0), -5 * k)
    spin(rig, "Head", (1, 0, 0), -10 * k)
    to_mouth(rig, k, (-0.06, -0.21, EYE - 0.10), (1, -0.1, 0.25), (0, 0.6, 0.8), 85)


def knock(rig, t):
    """Three raps with the knuckles, at 0.45, 0.69 and 0.93 (Deed "knock")."""
    k = smooth(0.0, 0.32, t) - smooth(1.08, 1.43, t)
    rap = max(max(0.0, 1 - abs(t - hit) / 0.11) for hit in (0.45, 0.69, 0.93))
    idle(rig)
    spin(rig, "UpperChest", (0, 0, 1), 6 * k)
    to_mouth(rig, k, (-0.15, -0.38 - 0.10 * rap, EYE - 0.20), (0, -0.25, 1), (1, 0, 0), 110)


def sleep(rig, t):
    """Stretched out and breathing slowly; the game lays this on its back."""
    breath = math.sin(t * math.tau / 4)
    lower(rig, (0, 0, 0), 0)
    plant(rig, (("Left", 1.0, (0.02, 0, 0), 16.0), ("Right", -1.0, (-0.02, 0, 0), -16.0)))
    for side, x in (("Left", 1.0), ("Right", -1.0)):
        relaxed(rig, side, x)
        spin(rig, side + "Shoulder", (0, 1, 0), x * -1.5 * breath)
    spin(rig, "Chest", (1, 0, 0), -1.6 * breath)
    spin(rig, "UpperChest", (1, 0, 0), -2.2 * breath)
    spin(rig, "Neck", (1, 0, 0), 4)
    spin(rig, "Head", (0, 0, 1), 9)


# (name, seconds, how to pose him at a moment); those of the game that loop are named in FriendsSums.Loops.
MOVES = (("Stand", 8.0, stand), ("Chop", SWING, chop), ("PickUp", 2.4, pick_up), ("Sit", 8.0, sit),
         ("Warm", 3.0, warm), ("Fish", 3.0, fish), ("Eat", 2.0, eat), ("Drink", 2.5, drink), ("Knock", 1.45, knock),
         ("Sleep", 4.0, sleep))


# ---- pictures ----------------------------------------------------------------------------------

def axe():
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, "Axe.fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    update()
    ob = next(o for o in new if o.type == "MESH" and ("_LOD" not in o.name or "_LOD0" in o.name))
    data = ob.data.copy()
    data.transform(ob.matrix_world)
    for o in new:
        bpy.data.objects.remove(o)
    # The pack's colours are in the vertices.
    material = flat("tool")
    node = material.node_tree.nodes.new("ShaderNodeAttribute")
    node.attribute_name = "Col"
    bsdf = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    material.node_tree.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
    data.materials.clear()
    data.materials.append(material)
    for poly in data.polygons:
        poly.material_index = 0
    top = max(v.co.z for v in data.vertices)
    head = [v.co for v in data.vertices if v.co.z > top - 0.14]
    blade = max(head, key=lambda c: c.x * c.x + c.y * c.y)
    blade = Vector((blade.x, blade.y, 0)).normalized()
    held = bpy.data.objects.new("axe", data)
    bpy.context.collection.objects.link(held)
    held.hide_render = True
    return held, top, blade


def hold(tool, at, way, edge):
    """The haft along `way` through `at`, the blade towards `edge`."""
    ob, _, blade = tool
    way = way.normalized()
    edge = (edge - way * edge.dot(way)).normalized()

    def frame(z, x):
        return Matrix((x, z.cross(x), z)).transposed()
    rotation = frame(way, edge) @ frame(UP, blade).transposed()
    ob.matrix_world = Matrix.Translation(at) @ rotation.to_4x4()
    ob.hide_render = False


def studio(size, scale, height, way):
    scene = bpy.context.scene
    camera = bpy.data.cameras.new("c")
    camera.type, camera.ortho_scale = "ORTHO", scale
    cam = bpy.data.objects.new("c", camera)
    scene.collection.objects.link(cam)
    d = Vector(way).normalized()
    cam.location = Vector((0, -0.05, height)) + d * 8
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam

    # The evening of shot.py.
    def sun(to, colour, energy):
        light = bpy.data.lights.new("s", "SUN")
        light.color, light.energy, light.angle = colour, energy, 0.05
        ob = bpy.data.objects.new("s", light)
        ob.rotation_euler = Vector(to).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(ob)
    sun((-1, 0.15, -0.45), (1, 0.62, 0.32), 4.2)
    sun((0.6, 1, -0.5), (0.62, 0.6, 0.9), 1.0)
    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    background = world.node_tree.nodes["Background"]
    background.inputs[0].default_value = (0.5, 0.42, 0.55, 1)
    background.inputs[1].default_value = 0.75
    scene.render.engine = "CYCLES"
    scene.cycles.samples, scene.cycles.device = 24, "CPU"
    scene.render.film_transparent = True
    scene.render.image_settings.file_format, scene.render.image_settings.color_mode = "PNG", "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x = scene.render.resolution_y = size
    bpy.ops.mesh.primitive_plane_add(size=8)
    ground = bpy.context.object
    ground.is_shadow_catcher = True
    return cam, ground


def render(name):
    bpy.context.scene.render.filepath = os.path.join(OUT, f"shot-{name}.png")
    bpy.ops.render.render(write_still=True)


def pictures(rig, body, actions):
    tool = axe()
    cam, ground = studio(1000, 2.3, 0.98, (-0.5, -1, 0.12))

    def aim_camera(way, height=0.98):
        d = Vector(way).normalized()
        cam.location = Vector((0, -0.05, height)) + d * 8
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()

    def carried_axe():
        along, way = carried(rig, "Right", HANDS["Right"][0]), carried(rig, "Right", HANDS["Right"][2])
        hold(tool, grip(rig, "Right") - way * (tool[1] - 0.14), way, along)

    if "stand" in SHOTS:
        for i, t in enumerate((0.0, 1.0, 2.9, 3.8, 5.0, 6.6)):
            stand(rig, t)
            carry(rig)
            carried_axe()
            render(f"stand-{i}")
    for move, way in (("Walk", (-1, -0.75, 0.12)), ("Run", (-1, -0.6, 0.12))):
        if move.lower() in SHOTS:
            aim_camera(way)
            frames = actions[move]
            for i in range(6):
                clear(rig)
                show(rig, frames[i * (len(frames) - 1) // 6])
                carry(rig, 0.85 if move == "Walk" else 0.6)
                carried_axe()
                render(f"{move.lower()}-{i}")
    if "chop" in SHOTS:
        frames = actions["Chop"]
        way_out = (-1, -0.6, 0.14)

        def moment(t):
            if not CHOP:
                return chop(rig, t)
            clear(rig)
            show(rig, frames[min(len(frames) - 1, int(t * FPS))])
            return two_hands(rig)
        times = (0.14, 0.58, 0.76, 0.872, BITES, 1.25)
        # The tree stands where the blade ends up.
        low, way = moment(0.98)
        head = low + way * (tool[1] - 0.09)
        trunk_at = head + Vector((0.19, -0.02, 0))
        print("CHOP axe", round(tool[1], 3), "head at the blow", [round(v, 2) for v in head])
        bpy.ops.mesh.primitive_cylinder_add(vertices=9, radius=0.13, depth=2.6, location=(trunk_at.x, trunk_at.y, 1.3))
        bpy.context.object.data.materials.append(flat("bark", colour=(0.1, 0.055, 0.03)))
        trunk = bpy.context.object
        cam.data.ortho_scale = 2.6
        bpy.context.scene.render.resolution_x = bpy.context.scene.render.resolution_y = 1100
        aim_camera(way_out, 1.1)
        for i, t in enumerate(times):
            low, way = moment(t)
            # The edge leads: towards his left, a little down.
            hold(tool, low - way * 0.01, way, Vector((1, 0.1, -0.5)))
            render(f"chop-{i}")
        bpy.data.objects.remove(trunk)
        # From the front left, where both fists show.
        cam.data.ortho_scale = 1.3
        aim_camera((0.55, -1, 0.25), 1.3)
        for name, t in (("back", 0.76), ("hit", BITES)):
            low, way = moment(t)
            hold(tool, low - way * 0.01, way, Vector((1, 0.1, -0.5)))
            render(f"grip-{name}")
        cam.data.ortho_scale = 2.3
    bpy.context.scene.render.resolution_x = bpy.context.scene.render.resolution_y = 1000
    tool[0].hide_render = True
    if "moves" in SHOTS:
        aim_camera((-1, -0.7, 0.14))
        for name, t, pose in (("pickup", 1.02, pick_up), ("sit", 0.0, sit), ("warm", 0.4, warm), ("fish", 0.0, fish)):
            pose(rig, t)
            render(f"move-{name}")
    if "sit" in SHOTS:
        aim_camera((-1, -0.7, 0.14))
        sit(rig, 0.0)
        render("sit")
    if "walkone" in SHOTS:
        aim_camera((-1, -0.75, 0.12))
        clear(rig)
        show(rig, actions["Walk"][len(actions["Walk"]) // 4])
        render("walkone")
    if "line" in SHOTS:  # at the person's own size, all from the same place
        stand(rig, 0.0)
        cam.data.ortho_scale = 2.3 * SIZE
        aim_camera((-0.45, -1, 0.1), 0.98 * SIZE)
        render("line")
        cam.data.ortho_scale = 2.3
    if "portrait" in SHOTS:
        stand(rig, 0.0)
        ground.hide_render = True
        bpy.context.scene.render.resolution_x = bpy.context.scene.render.resolution_y = 256
        head = rig.pose.bones["Head"].head
        cam.data.ortho_scale = 0.56
        d = Vector((-0.38, -1, 0.05)).normalized()
        cam.location = head + Vector((0, 0, 0.06)) + d * 8
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
        bpy.context.scene.render.filepath = os.path.join(OUT, f"Portrait{PERSON}.png")
        bpy.ops.render.render(write_still=True)
        bpy.context.scene.render.resolution_x = bpy.context.scene.render.resolution_y = 1000
        ground.hide_render = False
        cam.data.ortho_scale = 2.3
    if "bend" in SHOTS:
        # The joints at their worst: deep knees, raised arms, bent elbows.
        aim_camera((-0.6, -1, 0.12))
        clear(rig)
        hips = rig.pose.bones["Hips"]
        matrix = hips.matrix.copy()
        matrix.translation += Vector((0, 0.18, -0.36))
        hips.matrix = matrix
        update()
        spin(rig, "Spine", (1, 0, 0), 22)
        for side, x in (("Left", 1.0), ("Right", -1.0)):
            reach(rig, side + "UpperLeg", side + "LowerLeg", side + "Foot", rig.data.bones[side + "Foot"].head_local,
                  (0.25 * x, -1, 0))
        aim(rig, "LeftUpperArm", "LeftLowerArm", (0.5, -0.2, 0.8))
        aim(rig, "LeftLowerArm", "LeftHand", (-0.5, -0.4, 0.7))
        aim(rig, "RightUpperArm", "RightLowerArm", (-0.3, -1, 0.1))
        aim(rig, "RightLowerArm", "RightHand", (0.2, -0.1, 1))
        render("bend")
    if "hair" in SHOTS:  # the head from the front, the side and behind
        clear(rig)
        ground.hide_render = True
        stand(rig, 0.0)
        head = rig.pose.bones["Head"].head
        cam.data.ortho_scale = 0.46
        for name, way in (("front", (0, -1, 0.05)), ("side", (-1, -0.02, 0.05)), ("back", (-0.3, 1, 0.08))):
            d = Vector(way).normalized()
            cam.location = head + Vector((0, 0, 0.07)) + d * 8
            cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
            render(f"hair-{name}")
    if "face" in SHOTS:
        clear(rig)
        ground.hide_render = True
        stand(rig, 0.0)
        head = rig.pose.bones["Head"].head
        cam.data.ortho_scale = 0.46
        d = Vector((-0.45, -1, 0.05)).normalized()
        cam.location = head + Vector((0, 0, 0.1)) + d * 8
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
        render("face")


def main():
    os.makedirs(OUT, exist_ok=True)
    rig, body, taken = load()
    actions = dict(taken)
    for name, seconds, pose in MOVES:
        actions[name] = []
        for i in range(int(round(seconds * FPS)) + 1):
            pose(rig, i / FPS)
            actions[name].append(snapshot(rig))
    clear(rig)
    carry(rig)
    actions["Carry"] = [snapshot(rig)] * 2
    if CHOP:
        actions["Chop"] = kimodo(rig, CHOP)
    for name, frames in actions.items():
        bake(rig, name, frames)
    # How fast the ground passes under a standing foot: the game plays the gait by the metres gone.
    for name in ("Walk", "Run"):
        frames = actions[name]
        feet = [[f[s + "Foot"].translation for f in frames] for s in ("Left", "Right")]
        floor = min(p.z for foot in feet for p in foot)
        speeds = sorted((b.y - a.y) * FPS for foot in feet for a, b in zip(foot, foot[1:])
                        if a.z < floor + 0.035 and b.z < floor + 0.035 and b.y > a.y)
        print("GAIT", name, "speed", round(speeds[len(speeds) // 2], 3), "seconds", round((len(frames) - 1) / FPS, 3))

    far = body.copy()
    far.data = body.data.copy()
    far.name = far.data.name = P["name"] + "_LOD1"
    bpy.context.collection.objects.link(far)
    far.modifiers.clear()
    select(far)
    mod = far.modifiers.new("lod", "DECIMATE")
    mod.ratio = FAR / triangles(far)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    far.modifiers.new("Armature", "ARMATURE").object = rig
    print("TRIS far", triangles(far))
    select(rig, body, far)
    path = os.path.join(OUT, P["name"] + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
        add_leaf_bones=False, mesh_smooth_type="FACE", use_mesh_modifiers=False, colors_type="LINEAR",
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=1.0)
    print("SIZE", os.path.getsize(path), "TRIS near", triangles(body))
    bpy.data.objects.remove(far)
    if SHOTS:
        pictures(rig, body, actions)


main()
