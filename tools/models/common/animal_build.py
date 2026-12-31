"""The whole way from a species file to FBX, previews and checks. See deer/README.md."""
import os
import sys

import bpy
from mathutils import Vector

import animal_motion as motion
import animal_rig as rigging
import animal_shape as shape
import animal_view as view


def keep_held_poses():
    """The FBX exporter is told to leave unchanging channels out, but what a reader puts in a missing
    one differs. Only scale, which no action touches, is left out: turning and moving always have keys."""
    from io_scene_fbx.fbx_utils import AnimationCurveNodeWrapper as Curves

    plain = Curves.simplify
    if getattr(plain, "held", False):
        return

    def simplify(self, fac, step, force_keep=False):
        plain(self, fac, step, force_keep)
        if self._frame_times_array is None or all(abs(d - 1) < 1e-6 for d in self.default_values):
            return
        # moving: only the hips ever leave their place
        if "T" in self.fbx_gname and "Hips" not in str(self.elem_keys):
            return
        if "T" in self.fbx_gname:
            # the hips carry the whole body: every frame
            self._frame_write_mask_array[:] = True
            return
        for mask in self._frame_write_mask_array:
            if not mask.any():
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
    for action in getattr(species, "GROUNDED", []):
        ground(rig, meshes, made[action])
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
    for act in getattr(species, "GROUNDED", []):
        motion.use(rig, made[act])
        bpy.context.scene.frame_set(int(made[act].frame_range[1]) // 4)
        near = P(mid_f, 0.1)
        for view_name, eye, size in (("side", P(mid_f, 0.12, 4), 1.0), ("front", P(mid_f + 4, 0.12, 0), 1.0),
                                     ("top", P(mid_f - 0.01, 4, 0), 1.0), ("quarter", P(mid_f + 1.8, 1.3, 2.4), None),
                                     ("game", P(mid_f - 0.6, 0.5, 1.3), None)):
            studio.shot(f"{out}/preview-{low}-{act.lower()}-{view_name}.png", [lod0], eye, near, lens=105,
                        ortho=size, size=(800, 600), background=(0.45, 0.52, 0.66))
    for act in species.SHEETS.get(name, []):
        frames = made[act].frame_range[1]
        if act in ("LieDown", "Sit"):
            frames *= 8 / 7  # the last cell is the last frame
        view.sheet(f"{out}/preview-{low}-sheet-{act.lower()}.png", studio, lod0, rig, made[act], frames, out, motion.use, spec.get("frame", s), spec.get("mid_f"))


def shape_at(mesh):
    deps = bpy.context.evaluated_depsgraph_get()
    got = mesh.evaluated_get(deps)
    return [got.matrix_world @ v.co for v in got.data.vertices]


def ground(rig, meshes, action):
    """Moves the hips on every frame so that the lowest point of the skin rests 2 mm above the ground."""
    rest(rig)
    motion.use(rig, action)
    hips = rig.pose.bones["Hips"]
    up = rig.data.bones["Hips"].matrix_local.to_3x3().inverted() @ Vector((0, 0, 1))
    first, last = (int(round(x)) for x in action.frame_range)
    for frame in range(first, last + 1):
        bpy.context.scene.frame_set(frame)
        low = min(p.z for p in shape_at(meshes[0]))
        hips.location += up * (0.001 - low)
        hips.keyframe_insert("location", frame=frame)
    bpy.context.scene.frame_set(first)
    bpy.context.view_layer.update()
    for mesh in meshes:
        pts = shape_at(mesh)
        body = {g.index for g in mesh.vertex_groups if g.name.startswith(("Spine", "Hips", "Chest"))}
        belly = min(p.z for p, v in zip(pts, mesh.data.vertices) if v.groups and max(v.groups, key=lambda g: g.weight).group in body)
        print(f"GROUND belly {belly * 100:.1f} cm")
        print(f"GROUND {action.name} {mesh.name}: lowest {min(p.z for p in pts) * 100:.2f} cm, highest {max(p.z for p in pts):.3f} m, "
              f"long {max(p.y for p in pts) - min(p.y for p in pts):.2f} wide {max(p.x for p in pts) - min(p.x for p in pts):.2f}")
    rest(rig)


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
