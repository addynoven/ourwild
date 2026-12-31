"""Builds the forest: blender --background --python build.py -- <out folder>."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import leaves
import pack
import preview
import shapes
sys.path[:0] = [os.path.join(os.path.dirname(os.path.abspath(__file__)), *up, "common") for up in (("..",), ("..", ".."))]
import unstack
import doubles

OUT = sys.argv[sys.argv.index("--") + 1]


def save_png(path, rgba):
    pack.save_png(path, rgba)
    img = bpy.data.images.load(path)
    img.pack()
    return img


def to_object(name, mesh, mats):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(round(x, 3) for x in v) for v in mesh.verts], [], [f[0] for f in mesh.faces])
    assert len(me.polygons) == len(mesh.faces), name
    col = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    uv = me.uv_layers.new(name="UVMap")
    colours, uvs = [], []
    for idx, cols, fuv, _ in mesh.faces:
        for i, c, t in zip(idx, cols, fuv):
            colours.extend(round(x, 3) for x in (c[0], c[1], c[2], mesh.wind[i]))
            uvs.extend(t)
    col.data.foreach_set("color", colours)
    uv.data.foreach_set("uv", uvs)
    for m in mats:
        me.materials.append(m)
    me.polygons.foreach_set("material_index", [f[3] for f in mesh.faces])
    # bark keeps its hard ridges, leaf cards shade softly
    me.polygons.foreach_set("use_smooth", [f[3] == shapes.LEAF for f in mesh.faces])
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def far_atlas(objects, mats_far):
    """Renders each tree's LOD0 from the front into one picture, returns name -> (uv box, size in metres)."""
    size = 1024
    names = [n for n in objects if n not in shapes.NO_FAR]
    tall = [n for n in names if "Young" not in n and n != "PineBroken"]
    rest = [n for n in names if n not in tall]
    atlas = np.zeros((size, size, 4), np.float32)
    boxes = {}
    for row, y0, h in ((tall, 320, 704), (rest, 0, 320)):
        w = size // len(row)
        for i, name in enumerate(row):
            co = [v.co for v in objects[name][0].data.vertices]
            half = max(max(abs(v.x) for v in co), 0.1)
            top = max(v.z for v in co)
            fit = min((w - 4) / (2 * half), (h - 4) / top)  # pixels per metre
            pw, ph = max(8, int(2 * half * fit)), max(8, int(top * fit))
            pic = preview.render_card(objects[name][0], mats_far, half, top, pw, ph)
            x = i * w + (w - pw) // 2
            atlas[y0 + 2:y0 + 2 + ph, x:x + pw] = pic
            boxes[name] = ((x / size, (y0 + 2) / size, (x + pw) / size, (y0 + 2 + ph) / size), (half, top))
    hard = atlas[..., 3] > 0.5
    rgb = atlas[..., :3]
    rgb[~hard] = rgb[hard].mean(0)
    atlas[..., :3] = np.round(rgb * 40) / 40  # flat steps also pack far smaller
    atlas[..., 3] = hard
    return atlas, boxes


def far_mesh(box, extent, bottom=0.0):
    (u0, v0, u1, v1), (half, top) = box, extent
    m = shapes.Mesh()
    low = v0 + (v1 - v0) * bottom / top
    for axis, flip in ((Vector((1, 0, 0)), False), (Vector((0, 1, 0)), True)):
        a = m.v(-axis * half + Vector((0, 0, bottom)), 0.0)
        b = m.v(axis * half + Vector((0, 0, bottom)), 0.0)
        c = m.v(axis * half + Vector((0, 0, top)), 0.3)
        d = m.v(-axis * half + Vector((0, 0, top)), 0.3)
        left, right = (u1, u0) if flip else (u0, u1)
        m.face([a, b, c, d], (1.0, 1.0, 1.0), shapes.LEAF, [(left, low), (right, low), (right, v1), (left, v1)])
    return m


def export(name, obs):
    for o in obs:
        unstack.mesh(o.data)   # here, where the colours are the ones that are written
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        colors_type="LINEAR", mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False, bake_anim=False)
    return path


def clean(name, obs):
    """Exports, then drops the odd face the file still has lying on another (what unstack could not part)."""
    for _ in range(4):
        path = export(name, obs)
        found = False
        for mesh, verts, tris, colours in doubles.meshes_of(path):
            pairs = doubles.find_pairs(verts, tris, colours, doubles.DEFAULT_GAP_MM / 1000, doubles.DEFAULT_COLOUR)
            if not pairs:
                continue
            me = next(o for o in obs if o.name == mesh).data
            owner = [p.index for p in me.polygons for _ in range(len(p.vertices) - 2)]
            drop = {owner[j] for _, j, _, _ in pairs}
            bm = bmesh.new()
            bm.from_mesh(me)
            bm.faces.ensure_lookup_table()
            bmesh.ops.delete(bm, geom=[bm.faces[i] for i in drop], context="FACES")
            bm.to_mesh(me)
            bm.free()
            found = True
        if not found:
            break
    return path


def check(path, obs):
    """Imports the file again: meshes, triangle counts, colour with its wind alpha."""
    want = {o.name: (sum(len(p.vertices) - 2 for p in o.data.polygons),
                     max(d.color[3] for d in o.data.color_attributes["Col"].data)) for o in obs}
    for o in obs:
        o.name = "src_" + o.name
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
    got = [o for o in bpy.data.objects if o not in before]
    assert sorted(o.name for o in got) == sorted(want), (path, [o.name for o in got])
    for o in got:
        tris, wind = want[o.name]
        attrs = o.data.color_attributes
        assert "Col" in attrs, (o.name, list(attrs.keys()))
        assert abs(max(d.color[3] for d in attrs["Col"].data) - wind) < 0.02, (o.name, "wind lost")
        assert sum(len(p.vertices) - 2 for p in o.data.polygons) == tris, o.name
        assert all(s.material.name.split(".")[0] in ("Solid", "Leaf") for s in o.material_slots), o.name
    for o in got:
        bpy.data.objects.remove(o)
    for o in obs:
        o.name = o.name[4:]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    pack.shrink_fbx()
    leaf_img = save_png(os.path.join(OUT, "TreesLeaves.png"), leaves.atlas())
    solid = bpy.data.materials.new("Solid")
    leaf = bpy.data.materials.new("Leaf")
    mats = [solid, leaf]
    objects = {}
    for name, make in shapes.all_models().items():
        objects[name] = [to_object(f"{name}_LOD{i}", m, mats) for i, m in enumerate(make())]
    flat = preview.materials(leaf_img, flat=True)
    atlas, boxes = far_atlas(objects, flat)
    far_img = save_png(os.path.join(OUT, "TreesFar.png"), atlas)
    for name, box in boxes.items():
        objects[name].append(to_object(f"{name}_LOD3", far_mesh(box[0], box[1]), mats))
    # The felled tree wears PineBroken's far picture from the cut up, so that the pictures stay as they are.
    felled = [to_object(f"PineFelled_LOD{i}", m, mats) for i, m in enumerate(shapes.felled())]
    felled.append(to_object("PineFelled_LOD3", far_mesh(*boxes["PineBroken"], shapes.CUT), mats))
    objects["PineFelled"] = felled
    for name, cut in shapes.FELLED.items():
        full = sum(len(p.vertices) - 2 for p in objects[name][0].data.polygons)
        obs = [to_object(f"{name}Felled_LOD{i}", m, mats) for i, m in enumerate(shapes.felled_of(name, int(full * 0.58)))]
        obs.append(to_object(f"{name}Felled_LOD3", far_mesh(*boxes[name], cut), mats))
        objects[name + "Felled"] = obs
        print("BARK", name, " ".join(f"{r:.3f}" for r in shapes.BARKS[name]))
    print("BARK PineBroken", " ".join(f"{r:.3f}" for r in shapes.bark_round(shapes.broken()[0], shapes.CUT)))
    for name, obs in objects.items():
        path = clean(name, obs) if name.removesuffix("Felled") in shapes.FELLED else export(name, obs)
        check(path, obs)
        tris = [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs]
        print(f"MODEL {name} tris={tris} bytes={os.path.getsize(path)}")
    print("TOTAL", sum(os.path.getsize(os.path.join(OUT, f)) for f in os.listdir(OUT) if not f.startswith("preview-")))
    preview.render_all(OUT, objects, leaf_img, far_img)
    preview.render_felled(OUT, objects, leaf_img)
    preview.render_sheet(OUT, objects, leaf_img, list(shapes.FELLED))


main()
