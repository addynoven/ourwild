"""Contact sheets of the old car's riders: the driver's own hands from the eye, and the four persons in the
seats, cut through the side. Seats, floor and rim as CarView.cs has them; feet and hands as CarPart.cs asks.

Run on the Mac beside the source folder; OldCar.fbx and the four persons from ../models.
    Blender --background --factory-startup --python src/driving.py -- <out>
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
from body import build_arms  # noqa: E402
from motion import bake  # noqa: E402
from rig import Rig  # noqa: E402
from preview import flat, look, scene_setup, sheet, shoot  # noqa: E402

OUT = sys.argv[sys.argv.index("--") + 1]
MODELS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models")
PEOPLE = (("Hiker", 1.0), ("Fisherman", 0.952), ("Explorer", 0.9136), ("Pilot", 0.944))
SEATS = ((-0.36, 0.90, 0.02), (0.36, 0.90, 0.02), (-0.36, 0.90, -0.60), (0.36, 0.90, -0.60))
FLOOR = 0.65


def bl(p):
    """The car's own x right, y up, z forward to Blender's."""
    return Vector((-p[0], -p[2], p[1]))


def rim(clock):
    a = math.radians(clock)
    return (-0.36 + math.sin(a) * 0.19, 1.19 + math.cos(a) * 0.19 * 0.866, 0.40 + math.cos(a) * 0.19 * 0.5)


def vertex_colours():
    for m in bpy.data.materials:
        if not m.use_nodes:
            continue
        nodes = m.node_tree.nodes
        bsdf = next((n for n in nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf and not m.name.startswith(("ground", "Glass")):
            at = nodes.new("ShaderNodeAttribute")
            at.attribute_name = "Col"
            m.node_tree.links.new(at.outputs["Color"], bsdf.inputs["Base Color"])


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps = 30
material = flat("Solid", (0.55, 0.3, 0.2))
rig = Rig()
rig.object.animation_data_create()
arms = build_arms(rig).to_object("arms", material)
arms.parent = rig.object
arms.modifiers.new("Armature", "ARMATURE").object = rig.object
actions = bake(rig)
car = load(os.path.join(MODELS, "OldCar.fbx"))
sc, camera, ground = scene_setup()
vertex_colours()
for o in car:
    if o.type == "MESH" and o.name.startswith("Glass"):
        o.hide_render = True
wheel = next(o for o in car if o.name.startswith("Steering"))
rest = wheel.matrix_world.copy()

# ---- one's own hands, from the driver's eye
data = rig.object.animation_data
act, slot, frames = actions["Drive"]
data.action, data.action_slot = act, slot
eye = bl((-0.36, 0.90 + 0.72, 0.02))
paths = []
for pitch in (-12, -38):
    for number, turned in ((0, -50), (30, 0), (60, 50)):
        sc.frame_set(number)
        rig.object.location = eye - frames[number]["Eye"].translation
        # about the column, clockwise as the driver sees it
        column = (bl((0, -0.5, 0.866))).normalized()
        hub = rest.translation
        wheel.matrix_world = Matrix.Translation(hub) @ Matrix.Rotation(math.radians(turned), 4, column) @ Matrix.Translation(-hub) @ rest
        p = math.radians(pitch)
        look(camera, eye, eye + Vector((0, -math.cos(p), math.sin(p))))
        q = os.path.join(OUT, f"tmp-own-{len(paths)}.png")
        shoot(q, (480, 300))
        paths.append(q)
sheet(paths, os.path.join(OUT, "preview-drive-own.png"), 3)
wheel.matrix_world = rest
for o in (arms, rig.object):
    o.hide_render = True


# ---- the four persons in the seats
def bone(arm, *ends):
    for b in arm.pose.bones:
        n = b.name.lower().replace("_", "").replace(".", "").replace(" ", "")
        if any(n.endswith(e) for e in ends):
            return b
    raise SystemExit(f"no bone {ends} in {[b.name for b in arm.pose.bones]}")


def world(arm, b):
    return arm.matrix_world @ b.head


def reach(arm, lower, to):
    target = bpy.data.objects.new("to", None)
    bpy.context.collection.objects.link(target)
    target.location = to
    c = lower.constraints.new("IK")
    c.target, c.chain_count, c.use_tail = target, 2, True


def seated(who, size, seat, drives):
    before = set(bpy.data.actions)
    made = load(os.path.join(MODELS, who + ".fbx"))
    vertex_colours()
    arm = next(o for o in made if o.type == "ARMATURE")
    for o in made:
        if o.type == "MESH" and o.name.endswith("LOD1"):
            o.hide_render = True
    sit = next(a for a in bpy.data.actions if a not in before and a.name.split("|")[-1].split(".")[0].endswith("Sit"))
    arm.animation_data_create()
    arm.animation_data.action, arm.animation_data.action_slot = sit, sit.slots[0]
    sc.frame_set(2)
    bpy.context.view_layer.update()
    # The file's clip also keys the object's own place: rendering would put it back. The pose stays without it.
    arm.animation_data.action = None
    arm.scale = arm.scale * size
    bpy.context.view_layer.update()
    at = Vector(SEATS[seat])
    hips = bone(arm, "hips", "pelvis")
    arm.location += bl(at + Vector((0, 0.09 * size, 0))) - world(arm, hips)
    bpy.context.view_layer.update()
    for side, out in (("l", -1), ("r", 1)):
        long = {"l": "left", "r": "right"}[side]
        calf = bone(arm, long + "lowerleg", long + "leg", "calf" + side, "shin" + side, "lowerleg" + side)
        reach(arm, calf, bl((at.x + out * 0.11, FLOOR + 0.16, at.z + 0.52)))
        if drives:
            fore = bone(arm, long + "lowerarm", long + "forearm", "lowerarm" + side, "forearm" + side)
            p = rim(out * 70)
            reach(arm, fore, bl((p[0], p[1] - 0.01, p[2] - 0.07)))
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    low, high = 9.0, 0.0
    for o in made:
        if o.type == "MESH" and not o.hide_render:
            shown = o.evaluated_get(deps)
            mesh = shown.to_mesh()
            for v in mesh.vertices:
                z = (shown.matrix_world @ v.co).z
                low, high = min(low, z), max(high, z)
            shown.to_mesh_clear()
    print(f"SEATED {who} seat {seat}: lowest {low:.3f} (floor {FLOOR}), highest {high:.3f} (roof inside 1.875)")
    return made


def side(x, path):
    """Seen from the car's left, everything nearer than x cut away."""
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 2.6
    camera.location = bl((-5.0, 1.25, -0.1))
    camera.rotation_euler = (bl((1, 0, 0))).to_track_quat("-Z", "Y").to_euler()
    camera.data.clip_start = 5.0 + x
    shoot(path, (720, 520))


bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs["Strength"].default_value = 3.0
paths = []
for k, (who, size) in enumerate(PEOPLE):
    # each person in the driver's seat and one behind, then all moved round
    made = seated(who, size, 0, True) + seated(PEOPLE[(k + 1) % 4][0], PEOPLE[(k + 1) % 4][1], 2, False)
    q = os.path.join(OUT, f"tmp-side-{k}.png")
    side(-0.55, q)
    paths.append(q)
    for o in made:
        bpy.data.objects.remove(o)
sheet(paths, os.path.join(OUT, "preview-drive-seats.png"), 2)
everyone = []
for k, (who, size) in enumerate(PEOPLE):
    everyone += seated(who, size, k, k == 0)
camera.data.type, camera.data.clip_start = "PERSP", 0.03
paths = []
for k, (at, to) in enumerate((((-3.4, 2.2, 3.2), (0, 1.1, 0)), ((3.4, 2.2, 3.2), (0, 1.1, 0)), ((-3.6, 0.45, 0.4), (0, 0.8, -0.2)),
                              ((0.0, 1.7, 2.6), (0, 1.35, -0.3)))):
    look(camera, bl(at), bl(to), 42)
    q = os.path.join(OUT, f"tmp-all-{k}.png")
    shoot(q, (720, 520))
    paths.append(q)
sheet(paths, os.path.join(OUT, "preview-drive-all.png"), 2)
