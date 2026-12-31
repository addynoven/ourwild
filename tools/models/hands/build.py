"""The player's own body seen from the eye: PlayerArms.fbx and PlayerBody.fbx, one shared armature.

Base shape, skeleton and skin weights: the CC0 MakeHuman base mesh (base.json.gz, see prep.py and
docs/credits/hands.md). Clothes, boots, nails, extra bones and every action are made here.
Blender space: Z up, the player faces -Y, so the player's right hand is at -X.
Run: tools/models/mac.sh hands
"""
import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
from body import build_arms, build_body  # noqa: E402
from motion import bake, write  # noqa: E402
from rig import Rig  # noqa: E402
from preview import render_all  # noqa: E402
sys.path[:0] = [os.path.join(os.path.dirname(os.path.abspath(__file__)), *up, "common") for up in (("..",), ("..", ".."))]
import unstack  # noqa: E402
from measure import measure  # noqa: E402

OUT = sys.argv[sys.argv.index("--") + 1]
LODS = (1.0, 0.45, 0.2)
RATE = 30  # what bake() counts in, and what the game's deeds are timed by


def triangles(ob):
    ob.data.calc_loop_triangles()
    return len(ob.data.loop_triangles)


def make_lods(name, part, rig, material):
    """LOD0 is the built mesh, the others are collapsed copies of it."""
    lods = [part.to_object(f"{name}_LOD0", material)]
    for i, ratio in enumerate(LODS[1:], 1):
        ob = lods[0].copy()
        ob.data = lods[0].data.copy()
        ob.name = ob.data.name = f"{name}_LOD{i}"
        bpy.context.collection.objects.link(ob)
        bpy.context.view_layer.objects.active = ob
        mod = ob.modifiers.new("lod", "DECIMATE")
        mod.ratio = ratio
        bpy.ops.object.modifier_apply(modifier=mod.name)
        lods.append(ob)
    for ob in lods:
        unstack.mesh(ob.data)   # after the collapsing: it would tear at what has come loose
        ob.parent = rig.object
        ob.modifiers.new("Armature", "ARMATURE").object = rig.object
    print("TRIS", name, [triangles(o) for o in lods])
    return lods


def keep_held_poses():
    """Blender's simplifier throws away a curve that never changes, even when it holds a bone away
    from rest (curled fingers, a lowered head). Such curves keep their two end keys."""
    from io_scene_fbx.fbx_utils import AnimationCurveNodeWrapper as Curves
    original = Curves.simplify
    if getattr(original, "keeps_poses", False):
        return

    def simplify(self, fac, step, force_keep=False):
        original(self, fac, step, force_keep)
        if self._frame_times_array is None:
            return
        for values, mask, rest in zip(self._frame_values_array, self._frame_write_mask_array, self.default_values):
            if mask.any() or abs(values - rest).max() > 1e-4:
                mask[0] = mask[-1] = True

    simplify.keeps_poses = True
    Curves.simplify = simplify


def export(name, meshes, rig):
    # The pictures load tools from FBX files, and that sets the scene to those files' rate.
    bpy.context.scene.render.fps, bpy.context.scene.render.fps_base = RATE, 1.0
    keep_held_poses()
    bpy.ops.object.select_all(action="DESELECT")
    for ob in [rig.object, *meshes]:
        ob.hide_set(False)
        ob.select_set(True)
    bpy.context.view_layer.objects.active = rig.object
    path = os.path.join(OUT, f"{name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
        add_leaf_bones=False, mesh_smooth_type="FACE", use_mesh_modifiers=False, colors_type="LINEAR",
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=False, bake_anim_simplify_factor=1.0)
    print("SIZE", name, os.path.getsize(path))


def check(name, grip=None):
    """Reads a written file again: colours, bones and actions must have arrived."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = RATE
    bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, f"{name}.fbx"))
    rate = bpy.context.scene.render.fps / bpy.context.scene.render.fps_base
    if abs(rate - RATE) > 0.01:
        raise SystemExit(f"{name}.fbx plays at {rate} pictures a second, not {RATE}: the arms would lag behind the deeds")
    for ob in bpy.data.objects:
        if ob.type == "MESH":
            colours = ob.data.color_attributes
            first = tuple(round(v, 3) for v in colours[0].data[0].color) if colours else None
            top = max(v.co.z for v in ob.data.vertices)
            print("CHECK", ob.name, "colours", [c.name for c in colours], first,
                  "materials", [m.name for m in ob.data.materials], "top", round(top * ob.scale.z, 3))
        elif ob.type == "ARMATURE":
            eye = ob.matrix_world @ ob.data.bones["Eye"].head_local
            print("CHECK armature bones", len(ob.data.bones), "eye", tuple(round(v, 3) for v in eye))
    print("CHECK actions", sorted(a.name for a in bpy.data.actions))
    if grip is not None:
        ob = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        for wanted, bone, at in grip:
            action = next(a for a in bpy.data.actions if a.name.endswith(wanted))
            ob.animation_data_create()
            ob.animation_data.action = None
            for pose_bone in ob.pose.bones:
                pose_bone.matrix_basis.identity()  # a bone without a curve stands at rest
            ob.animation_data.action = action
            ob.animation_data.action_slot = action.slots[0]
            bpy.context.scene.frame_set(11)  # the importer puts frame 0 at 1
            got = ob.matrix_world @ ob.pose.bones[bone].head
            print("CHECK pose", name, wanted, bone, "off by", round((got - at).length * 100, 2), "cm")


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps = RATE
material = bpy.data.materials.new("Solid")
material.use_nodes = True
nodes = material.node_tree.nodes
bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
colour = nodes.new("ShaderNodeAttribute")
colour.attribute_name = "Col"
material.node_tree.links.new(colour.outputs["Color"], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.85
bsdf.inputs["Specular IOR Level"].default_value = 0.15

rig = Rig()
rig.object.animation_data_create()
arms = make_lods("PlayerArms", build_arms(rig), rig, material)
body = make_lods("PlayerBody", build_body(rig), rig, material)
actions = bake(rig)
measure(OUT, rig, actions)
render_all(OUT, rig, arms, body, actions)
# Each file only carries the movement of what it shows, or the two would weigh far too much.
LEGS = ("thigh_", "calf_", "foot_", "ball_")
ARMS = ("upperarm_", "lowerarm_", "hand_", "index_", "middle_", "ring_", "pinky_", "thumb_", "Grip")
for name, meshes, skip in (("PlayerArms", arms, LEGS), ("PlayerBody", body, ARMS)):
    frames = {action: value[2] for action, value in actions.items()}
    rig.object.animation_data.action = None
    for action in list(bpy.data.actions):
        bpy.data.actions.remove(action)
    for bone in rig.object.pose.bones:
        bone.matrix_basis.identity()
    for action, poses in frames.items():
        write(rig, action, poses, skip)
    export(name, meshes, rig)
def held(bone, action):
    return action, bone, actions_at[action][bone].translation.copy()


actions_at = {name: value[2][10] for name, value in actions.items()}
check("PlayerArms", [held("GripR", "HoldRod"), held("index_03_r", "HoldMug"), held("Eye", "WarmHands"), held("GripL", "Mine")])
check("PlayerBody", [held("foot_r", "Walk"), held("calf_l", "Run"), held("Eye", "Walk")])
