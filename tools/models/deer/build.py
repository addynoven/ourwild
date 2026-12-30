import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True

import bpy

import animal_motion as motion
import animal_rig as rigging
import animal_shape as shape
import animal_view as view
import deer

OUT = sys.argv[sys.argv.index("--") + 1]
LODS = (7000, 2000, 500)


def build(spec):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = motion.FPS
    name = spec["name"]
    parts = deer.tubes(spec)
    labels = shape.Labels({**parts, **deer.antler_parts(spec)})
    high = shape.surface(name + "_high", parts)
    bones = rigging.skeleton(spec)
    rig = rigging.armature(name, bones)
    meshes = []
    previous = high
    for level, target in enumerate(LODS):
        ob = shape.copy_of(previous, f"{name}_LOD{level}")
        antlered = name == "Stag"
        spare = (1420, 700, 90)[level] if antlered else (300, 160, 40)[level]
        if level == 0:
            spare += 1340  # the finer back and muzzle, for spots and markings
        shape.decimate(ob, target - spare)
        shape.close(ob)
        # the next level starts from this one, before eyes and antlers
        previous = shape.copy_of(ob, f"{name}_bare{level}")
        if level == 0:
            shape.refine(ob, lambda p: (p.z > 0.86 and -0.42 < -p.y < 0.3 and labels.at(p)[0] == "torso")
                         or (-p.y > 0.76 and p.z > 1.0))
        eyes = deer.additions(spec, ob, (2, 1, 0)[level])
        shape.close(ob)
        spots = deer.spot_vertices(ob, labels) if level == 0 else {}
        shape.paint(ob, deer.painter(spec, labels, eyes, spots))
        shape.finish(ob)
        rigging.skin(ob, rig, bones, labels, spec, smooth=(12, 5, 1)[level])
        bad, shells = shape.open_edges(ob)
        print(f"MODEL {name} LOD{level} tris={shape.tris(ob)} verts={len(ob.data.vertices)} open_edges={bad} shells={shells}")
        meshes.append(ob)
    for o in [o for o in bpy.data.objects if "_bare" in o.name or o is high]:
        bpy.data.objects.remove(o)
    made, slide = deer.actions(rig, bones)
    for n, e in slide.items():
        print(f"SLIDE {name} {n}: planted foot misses its place by at most {e * 1000:.1f} mm; speed {deer.GAITS[n]['speed']} m/s")
    export(name, rig, meshes, made)
    previews(name, rig, meshes, made)
    check(name)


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
        bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.6)
    print(f"SIZE {name}.fbx {os.path.getsize(f'{OUT}/{name}.fbx')} bytes, bones={len(rig.data.bones)}")


def previews(name, rig, meshes, made):
    studio = view.Studio()
    lod0, lod1, lod2 = meshes
    P = shape.P
    low = name.lower()
    motion.use(rig, made["Idle"])
    bpy.context.scene.frame_set(0)
    tall = name == "Stag"
    mid = P(0.12, 0.99 if tall else 0.80)
    far = 1.22 if tall else 1.0
    studio.shot(f"{OUT}/preview-{low}-side.png", [lod0], P(0.12, 1.1, 7.6 * far), mid, lens=85)
    studio.shot(f"{OUT}/preview-{low}-front.png", [lod0], P(7.6 * far, 1.1, 0), P(0, mid.z), lens=85)
    studio.shot(f"{OUT}/preview-{low}-quarter.png", [lod0], P(5.7 * far, 1.8, 5.0 * far), mid, lens=85)
    studio.shot(f"{OUT}/preview-{low}-15m.png", [lod0], P(8.0, 1.7, 13.0), mid, lens=55)
    studio.shot(f"{OUT}/preview-{low}-silhouette.png", [lod0], P(0.12, 1.1, 7.6 * far), mid, lens=85, silhouette=True)
    studio.shot(f"{OUT}/preview-{low}-head.png", [lod0], P(1.9, 1.45, 1.1), P(0.68, 1.27), lens=110)
    for level, ob in ((1, lod1), (2, lod2)):
        studio.shot(f"{OUT}/preview-{low}-lod{level}.png", [ob], P(5.7 * far, 1.8, 5.0 * far), mid, lens=85, size=(640, 360))
    if name == "Stag":
        view.sheet(f"{OUT}/preview-stag-sheet-graze.png", studio, lod0, rig, made["Graze"], 150, OUT, motion.use)
    if name == "Deer":
        for act, frames in (("Walk", 34), ("Run", 15), ("Trot", 19), ("LieDown", 90 * 8 / 7), ("Graze", 150), ("Look", 90)):
            view.sheet(f"{OUT}/preview-{low}-sheet-{act.lower()}.png", studio, lod0, rig, made[act], frames, OUT, motion.use)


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
    print(f"CHECK {name} size x y z = {size[0]:.2f} {size[1]:.2f} {size[2]:.2f}, lowest {min(p.z for p in pts):.3f}, influences<={worst}")


for spec in (deer.DOE, deer.stag_spec()):
    build(spec)
