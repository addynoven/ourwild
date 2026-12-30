"""The whole way from a species file to FBX, previews and checks. See deer/README.md."""
import os
import sys

import bpy

import animal_motion as motion
import animal_rig as rigging
import animal_shape as shape
import animal_view as view


def keep_held_poses():
    """The FBX exporter is told to leave unchanging channels out, which also loses a pose that is held
    away from rest (a sitting tail). Those keep a key at each end."""
    from io_scene_fbx.fbx_utils import AnimationCurveNodeWrapper as Curves

    plain = Curves.simplify
    if getattr(plain, "held", False):
        return

    def simplify(self, fac, step, force_keep=False):
        plain(self, fac, step, force_keep)
        if self._frame_times_array is None:
            return
        for values, mask, default in zip(self._frame_values_array, self._frame_write_mask_array, self.default_values):
            if not mask.any() and abs(values - default).max() > 1e-3:
                mask[0] = mask[-1] = True

    simplify.held = True
    Curves.simplify = simplify


def run(species, specs, lods):
    out = sys.argv[sys.argv.index("--") + 1]
    for spec in specs:
        build(species, spec, lods, out)


def build(species, spec, lods, out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = motion.FPS
    name = spec["name"]
    parts = species.tubes(spec)
    labels = shape.Labels({**parts, **species.labels_extra(spec)})
    high = shape.surface(name + "_high", parts, spec.get("voxel", shape.VOXEL))
    species.shape_up(spec, high, labels, parts)
    bones = rigging.skeleton(spec)
    rig = rigging.armature(name, bones)
    meshes = []
    previous = high
    for level, target in enumerate(lods):
        ob = shape.copy_of(previous, f"{name}_LOD{level}")
        shape.decimate(ob, max(target - species.spare(spec, level), target // 3))
        shape.close(ob)
        # the next level starts from this one, before face and extras
        previous = shape.copy_of(ob, f"{name}_bare{level}")
        if level == 0:
            shape.refine(ob, species.refine(spec, labels))
        colour = species.dress(spec, ob, labels, (2, 1, 0)[level])
        shape.close(ob)
        shape.paint(ob, colour, blend=(3, 1, 0)[level])
        shape.finish(ob)
        rigging.skin(ob, rig, bones, labels, spec, smooth=(12, 5, 1)[level])
        bad, shells = shape.open_edges(ob)
        print(f"MODEL {name} LOD{level} tris={shape.tris(ob)} verts={len(ob.data.vertices)} open_edges={bad} shells={shells}")
        meshes.append(ob)
    for o in [o for o in bpy.data.objects if "_bare" in o.name or o is high]:
        bpy.data.objects.remove(o)
    made, slide = species.actions(rig, bones)
    for n, e in slide.items():
        print(f"SLIDE {name} {n}: planted foot misses its place by at most {e * 1000:.1f} mm; speed {species.GAITS[n]['speed']} m/s")
    wanted = poses(rig, {a.name: a for a in made.values()})
    keep_held_poses()
    export(name, rig, meshes, out)
    previews(species, spec, rig, meshes, made, out)
    check(name, out, wanted)


def rest(rig):
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.scene.frame_set(0)


def export(name, rig, meshes, out):
    rest(rig)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in [rig] + meshes:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=f"{out}/{name}.fbx", use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        use_space_transform=True, bake_space_transform=False, mesh_smooth_type="EDGE", colors_type="LINEAR",
        add_leaf_bones=False, use_armature_deform_only=False, bake_anim=True, bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=False, bake_anim_simplify_factor=1.6)
    print(f"SIZE {name}.fbx {os.path.getsize(f'{out}/{name}.fbx')} bytes, bones={len(rig.data.bones)}")


def previews(species, spec, rig, meshes, made, out):
    studio = view.Studio()
    name, P = spec["name"], shape.P
    s = spec.get("scale", 1.0)
    tall = spec.get("tall", 1.0)
    lod0, lod1, lod2 = meshes
    low = name.lower()
    motion.use(rig, made["Idle"])
    bpy.context.scene.frame_set(0)
    mid_f = spec.get("mid_f", 0.08 * s)
    mid = P(mid_f, spec.get("mid_z", 0.82 * s * tall))
    head = spec["joints"]["neck"][3]
    studio.shot(f"{out}/preview-{low}-side.png", [lod0], P(mid_f, 1.05 * s, 7.4 * s * tall), mid, lens=85)
    studio.shot(f"{out}/preview-{low}-front.png", [lod0], P(7.4 * s * tall, 1.1 * s, 0), P(0, mid.z), lens=85)
    studio.shot(f"{out}/preview-{low}-quarter.png", [lod0], P(5.2 * s * tall, 1.7 * s, 4.5 * s * tall), mid, lens=85)
    studio.shot(f"{out}/preview-{low}-15m.png", [lod0], P(8.0, 1.7, 13.0), mid, lens=55 if s > 0.7 else 110)
    studio.shot(f"{out}/preview-{low}-silhouette.png", [lod0], P(mid_f, 1.05 * s, 7.4 * s * tall), mid, lens=85, silhouette=True)
    studio.shot(f"{out}/preview-{low}-head.png", [lod0], P(head[0] + 1.3 * s, head[1] + 0.2 * s, 0.9 * s), P(head[0] + 0.07 * s, head[1]), lens=105)
    for level, ob in ((1, lod1), (2, lod2)):
        studio.shot(f"{out}/preview-{low}-lod{level}.png", [ob], P(5.2 * s * tall, 1.7 * s, 4.5 * s * tall), mid, lens=85, size=(640, 360))
    for act in species.SHEETS.get(name, []):
        frames = made[act].frame_range[1]
        if act in ("LieDown", "Sit"):
            frames *= 8 / 7  # the last cell is the last frame
        view.sheet(f"{out}/preview-{low}-sheet-{act.lower()}.png", studio, lod0, rig, made[act], frames, out, motion.use, spec.get("frame", s), spec.get("mid_f"))


def poses(rig, actions, frames=None):
    """Where every bone head is at a third and two thirds of each action."""
    got = {}
    for name, action in actions.items():
        for part in (1, 2):
            rest(rig)
            motion.use(rig, action)
            first, last = action.frame_range
            at = frames[name, part] if frames else round(first + (last - first) * part / 3)
            bpy.context.scene.frame_set(at)
            bpy.context.view_layer.update()
            got[name, part] = {b.name: rig.matrix_world @ b.head for b in rig.pose.bones}
            got.setdefault("frames", {})[name, part] = at
    return got


def check(name, out, wanted):
    """Import the FBX again: colours, actions and size must have arrived."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f"{out}/{name}.fbx", anim_offset=0.0)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    cols = {o.name: [a.name for a in o.data.color_attributes] for o in meshes}
    lod0 = next(o for o in meshes if o.name.endswith("LOD0"))
    pts = [lod0.matrix_world @ v.co for v in lod0.data.vertices]
    size = [max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3)]
    worst = max(sum(1 for g in v.groups if g.weight > 0) for v in lod0.data.vertices)
    print(f"CHECK {name} colours={cols} materials={[m.name for m in lod0.data.materials]}")
    print(f"CHECK {name} actions={sorted(a.name for a in bpy.data.actions)}")
    print(f"CHECK {name} size x y z = {size[0]:.2f} {size[1]:.2f} {size[2]:.2f}, lowest {min(p.z for p in pts):.3f}, influences<={worst}")


    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    back = poses(rig, {a.name.split("|")[-1]: a for a in bpy.data.actions}, wanted["frames"])
    worst, where = max(((back[k][b] - v).length, f"{k[0]} {b}") for k, bones in wanted.items() if k != "frames" for b, v in bones.items())
    print(f"CHECK {name} clips after import differ by at most {worst * 1000:.1f} mm ({where})")
