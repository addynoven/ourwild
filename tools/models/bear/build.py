import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True

import bpy

import animal_motion as motion
import animal_rig as rigging
import animal_shape as shape
import animal_view as view
import bear

OUT = sys.argv[sys.argv.index("--") + 1]
LODS = (7700, 2150, 550)
SPARE = (760, 420, 60)


def build(spec):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = motion.FPS
    name = spec["name"]
    parts = bear.tubes(spec)
    labels = shape.Labels({**parts, **bear.claw_parts(spec)})
    high = shape.surface(name + "_high", parts)
    bones = rigging.skeleton(spec)
    rig = rigging.armature(name, bones)
    meshes = []
    previous = high
    for level, target in enumerate(LODS):
        ob = shape.copy_of(previous, f"{name}_LOD{level}")
        shape.decimate(ob, target - SPARE[level])
        shape.close(ob)
        # the next level starts from this one, before eyes, ears and claws
        previous = shape.copy_of(ob, f"{name}_bare{level}")
        eyes = bear.additions(spec, ob, (2, 1, 0)[level])
        shape.close(ob)
        shape.close(ob)
        shape.paint(ob, bear.painter(spec, labels, eyes))  # eyes: all marks
        shape.finish(ob, angle=(24.0, 30.0, 40.0)[level])
        rigging.skin(ob, rig, bones, labels, spec, smooth=(10, 4, 1)[level])
        bad, shells = shape.open_edges(ob)
        print(f"MODEL {name} LOD{level} tris={shape.tris(ob)} verts={len(ob.data.vertices)} open_edges={bad} shells={shells}")
        meshes.append(ob)
    for o in [o for o in bpy.data.objects if "_bare" in o.name or o is high]:
        bpy.data.objects.remove(o)
    made, slide = bear.actions(rig, bones)
    for n, e in slide.items():
        print(f"SLIDE {name} {n}: planted foot misses its place by at most {e * 1000:.1f} mm; speed {bear.GAITS[n]['speed']} m/s")
    for act, frame in PROBES:
        motion.use(rig, made[act])
        probe("WANT", rig, act, frame)
    export(name, rig, meshes, made)
    previews(name, rig, meshes, made)
    check(name)


PROBES = (("Sleep", 0), ("Sleep", 60), ("StandUp", 80), ("Swim", 10), ("Walk", 8), ("Growl", 30), ("Eat", 20))


def probe(tag, rig, act, frame):
    """Heights of a few joints in a pose: the same lines before export and after import must agree."""
    bpy.context.scene.frame_set(frame)
    bpy.context.view_layer.update()
    z = {n: (rig.matrix_world @ rig.pose.bones[n].head).z for n in ("Head", "Jaw", "FrontHoof.L", "HindHoof.R", "Forearm.R", "Chest")}
    for n in ("Jaw", "Head", "Neck2", "Chest", "UpperArm.L", "Ear.L"):  # how far each is turned from rest, degrees
        z["turn" + n] = math.degrees(rig.pose.bones[n].matrix_basis.to_quaternion().angle)
    z["ElbowSide"] = (rig.matrix_world @ rig.pose.bones["Forearm.L"].head).x
    print(f"{tag} {act}@{frame} " + " ".join(f"{n}={v:.3f}" for n, v in z.items()))


def rest(rig):
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.scene.frame_set(0)


def export(name, rig, meshes, made):
    rest(rig)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in [rig] + meshes:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=f"{OUT}/{name}.fbx", use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        use_space_transform=True, bake_space_transform=False, mesh_smooth_type="EDGE", colors_type="LINEAR",
        add_leaf_bones=False, use_armature_deform_only=False, bake_anim=True, bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=False, bake_anim_simplify_factor=0.02, bake_anim_step=2)
    print(f"SIZE {name}.fbx {os.path.getsize(f'{OUT}/{name}.fbx')} bytes, bones={len(rig.data.bones)}")


def previews(name, rig, meshes, made):
    studio = view.Studio()
    lod0, lod1, lod2 = meshes
    P = shape.P
    low = name.lower()
    motion.use(rig, made["Idle"])
    bpy.context.scene.frame_set(0)
    mid = P(0.05, 0.62)
    studio.shot(f"{OUT}/preview-{low}-side.png", [lod0], P(0.05, 0.9, 8.6), mid, lens=85)
    studio.shot(f"{OUT}/preview-{low}-quarter.png", [lod0], P(6.6, 1.7, 5.6), mid, lens=85)
    studio.shot(f"{OUT}/preview-{low}-15m.png", [lod0], P(8.0, 1.7, 13.0), mid, lens=55)
    studio.shot(f"{OUT}/preview-{low}-silhouette.png", [lod0], P(0.05, 0.9, 8.6), mid, lens=85, silhouette=True)
    studio.shot(f"{OUT}/preview-{low}-head.png", [lod0], P(2.9, 1.15, 1.5), P(0.95, 0.88), lens=110)
    for level, ob in ((1, lod1), (2, lod2)):
        studio.shot(f"{OUT}/preview-{low}-lod{level}.png", [ob], P(6.6, 1.7, 5.6), mid, lens=85, size=(640, 360))
    for act, frame, eye, to in (("StandUp", 80, P(7.0, 1.6, 5.5), P(-0.4, 1.2)), ("Sleep", 0, P(4.5, 3.2, 5.0), P(0.0, 0.3))):
        motion.use(rig, made[act])
        bpy.context.scene.frame_set(frame)
        studio.shot(f"{OUT}/preview-{low}-pose-{act.lower()}.png", [lod0], eye, to, lens=85, size=(960, 540))
    for act, frames in (("Walk", 36), ("StandUp", 160), ("Growl", 76)):
        view.sheet(f"{OUT}/preview-{low}-sheet-{act.lower()}.png", studio, lod0, rig, made[act], frames, OUT, motion.use,
                   ortho=3.7, centre=(0.0, 1.1))


def check(name):
    """Import the FBX again: colours, actions and size must have arrived."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f"{OUT}/{name}.fbx")
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    cols = {o.name: [a.name for a in o.data.color_attributes] for o in meshes}
    lod0 = next(o for o in meshes if o.name.endswith("LOD0"))
    pts = [lod0.matrix_world @ v.co for v in lod0.data.vertices]
    size = [max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3)]
    worst = max(sum(1 for g in v.groups if g.weight > 0) for v in lod0.data.vertices)
    print(f"CHECK {name} colours={cols} materials={[m.name for m in lod0.data.materials]}")
    print(f"CHECK {name} actions={sorted(a.name for a in bpy.data.actions)}")
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    arm.animation_data_create()
    for act, frame in PROBES:
        motion.use(arm, next(a for a in bpy.data.actions if a.name.endswith("|" + act)))
        probe("GOT ", arm, act, frame)
    print(f"CHECK {name} size x y z = {size[0]:.2f} {size[1]:.2f} {size[2]:.2f}, lowest {min(p.z for p in pts):.3f}, influences<={worst}")


build(bear.BEAR)
