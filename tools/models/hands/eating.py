"""Contact sheets of eating and drinking from the eye, with the meal in the hand, placed as the game places it.

Run on the Mac beside the source folder; models from ../../models. Arguments after --: out folder, then
"before" (the meal by the rim in the right fist) or "after" (the dish on the left hand, a spoon in the right).
    Blender --background --factory-startup --python src/eating.py -- <out> after
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
os.environ.setdefault("JUDGE_MODELS", os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models"))
from body import build_arms  # noqa: E402
from motion import bake  # noqa: E402
from rig import Rig  # noqa: E402
from preview import cylinder, flat, look, scene_setup, sheet, shoot  # noqa: E402
from judge import load  # noqa: E402

OUT, MODE = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps = 30
material = flat("Solid", (0.55, 0.3, 0.2))
rig = Rig()
rig.object.animation_data_create()
part = build_arms(rig)
arms = part.to_object("arms", material)
nodes = material.node_tree.nodes
colour = nodes.new("ShaderNodeAttribute")
colour.attribute_name = "Col"
material.node_tree.links.new(colour.outputs["Color"], next(n for n in nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"])
arms.parent = rig.object
arms.modifiers.new("Armature", "ARMATURE").object = rig.object
actions = bake(rig)
sc, camera, ground = scene_setup()
models = {name: load(name) for name in ("ItemMushroomSoup", "ItemGrilledFish", "Mug")}
for meshes, _, _ in models.values():
    for ob in meshes:
        ob.hide_render = True
data = rig.object.animation_data_create()


def run(action, thing, first, last, label):
    act, slot, frames = actions[action]
    data.action, data.action_slot = act, slot
    meshes, low, high = models[thing]
    for ob in meshes:
        ob.hide_render = False
    paths, nearest = [], 9.0
    for k in range(12):
        number = round(first + (last - first) * k / 11)
        sc.frame_set(number)
        m = frames[number]
        eye = m["Eye"].translation
        right, left = m["GripR"].translation, m["GripL"].translation
        made = []
        if thing == "Mug":
            at = right
            to = Matrix.Translation(at + Vector((0.03, -0.045, 0))) @ (
                Matrix.Rotation(math.radians(30 * max(0.0, 1 - (at - eye).length / 0.45)), 4, "X"))
        elif MODE == "before":
            side = Vector((1, 0, 0))
            rim = max(0.0, (high.x - low.x) / 2 - 0.02)
            to = Matrix.Translation(right - side * rim - (low + high) / 2)
        else:
            to = Matrix.Translation(left - Vector(((low.x + high.x) / 2, (low.y + high.y) / 2, low.z + 0.012)))
            # the spoon, as Meal.cs lays it: from the fist to the dish when low, to the mouth when up
            bowl_at = left + Vector((0, 0, 0.05))
            mouth = eye + Vector((0, -0.10, -0.16))
            up = min(1.0, max(0.0, 1 - ((right - (eye + Vector((-0.02, -0.33, -0.20)))).length) / 0.14))
            way = (bowl_at - right).normalized().lerp((mouth - right).normalized(), up).normalized()
            tip = right + way * 0.085
            pale = flat("spoon", (0.55, 0.36, 0.17))
            if thing == "ItemGrilledFish":
                tip = right + way * 0.01
                made.append(cylinder(tip - way * 0.018, tip + way * 0.018, 0.015, 0.011, flat("bite", (0.73, 0.28, 0.05))))
            else:
                made.append(cylinder(right - way * 0.025, tip, 0.005, 0.005, pale))
                made.append(cylinder(tip - way * 0.006, tip + way * 0.022, 0.012, 0.009, pale))
            nearest = min(nearest, (tip + way * 0.022 - eye).length)
        corners = [to @ v.co for ob in meshes for v in ob.data.vertices]
        nearest = min(nearest, min((c - eye).length for c in corners))
        for ob in meshes:
            ob.matrix_world = to
        for name in ("hand_r", "hand_l"):
            nearest = min(nearest, (m[name].translation - eye).length)
        look(camera, eye, eye + Vector((0, -1, 0)))
        q = os.path.join(OUT, f"tmp-{label}-{k}.png")
        shoot(q, (480, 270))
        paths.append(q)
        for ob in made:
            bpy.data.objects.remove(ob)
    sheet(paths, os.path.join(OUT, f"{label}-{MODE}.png"), 4)
    for ob in meshes:
        ob.hide_render = True
    print(f"NEAREST {label} {MODE}: {nearest * 100:.0f} cm")


end = len(actions["Eat"][2]) - 1
run("Eat", "ItemMushroomSoup", 0, end, "eat-soup")
run("Eat", "ItemGrilledFish", 0, end, "eat-fish")
run("HoldMug", "Mug", 54, 129, "drink")
