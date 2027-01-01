"""Builds the kitchen's FBX files in Blender, checks them, and renders previews.
    tools/models/mac.sh kitchen
PlanKitchen.json is written by walk.py, which needs no Blender. Export and previews follow the cabin's build.py."""
import math
import os
import random
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from shell import build_shell, build_plug_left, build_plug_right
from steps import build_step
from house import build_shell as build_house, build_deck
from walk import make_plan, walk, missed
sys.path[:0] = [os.path.join(os.path.dirname(os.path.abspath(__file__)), *up, "common") for up in (("..",), ("..", ".."))]
import unstack

OUT = sys.argv[sys.argv.index("--") + 1]


def bl(p):
    """Unity space to Blender space; the FBX export turns it back."""
    return (-p[0], -p[2], p[1])


def material(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    col = nt.nodes.new("ShaderNodeAttribute")
    col.attribute_name = "Col"
    if name == "Glow":
        e = nt.nodes.new("ShaderNodeEmission")
        e.inputs["Strength"].default_value = 3.0
        nt.links.new(col.outputs["Color"], e.inputs["Color"])
        nt.links.new(e.outputs[0], out.inputs[0])
    elif name == "Glass":
        t = nt.nodes.new("ShaderNodeBsdfTransparent")
        g = nt.nodes.new("ShaderNodeBsdfGlossy")
        g.inputs["Roughness"].default_value = 0.05
        mix = nt.nodes.new("ShaderNodeMixShader")
        mix.inputs[0].default_value = 0.08
        nt.links.new(col.outputs["Color"], g.inputs["Color"])
        nt.links.new(t.outputs[0], mix.inputs[1])
        nt.links.new(g.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs[0])
        m.surface_render_method = "BLENDED"
    else:
        b = nt.nodes.new("ShaderNodeBsdfPrincipled")
        b.inputs["Roughness"].default_value = 0.85
        b.inputs["Specular IOR Level"].default_value = 0.2
        nt.links.new(col.outputs["Color"], b.inputs["Base Color"])
        nt.links.new(b.outputs[0], out.inputs[0])
    return m


def to_object(model, name):
    verts, index, faces, mats, cols = [], {}, [], [], []
    order = ["Solid", "Glow", "Glass"]
    used = [n for n in order if any(f[2] == n for f in model.faces)]
    seen = {}
    for pts, col, mat in model.faces:
        ids = []
        for p in pts:
            key = tuple(round(v, 5) for v in p)
            if key not in index:
                index[key] = len(verts)
                verts.append(bl(p))
            ids.append(index[key])
        if len(set(ids)) != len(ids):
            continue
        # two faces on the same corners are where two pieces touch: nobody sees them
        seen.setdefault(frozenset(ids), []).append((ids, col, mat))
    for same in seen.values():
        if len(same) > 1:
            continue
        ids, col, mat = same[0]
        faces.append(ids)
        mats.append(used.index(mat))
        cols.append(col)
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    for n in used:
        me.materials.append(material(n))
    me.polygons.foreach_set("material_index", mats)
    attr = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    data = []
    for poly, col in zip(me.polygons, cols):
        data.extend((col[0], col[1], col[2], 0.0) * poly.loop_total)
    attr.data.foreach_set("color", data)
    me.update()
    unstack.mesh(me)
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)


BUILDERS = {"KitchenShell": build_shell,
            "Kitchen1": lambda lod: build_step(1, lod), "Kitchen2": lambda lod: build_step(2, lod), "Kitchen3": lambda lod: build_step(3, lod),
            "KitchenPlugLeft": build_plug_left, "KitchenPlugRight": build_plug_right}
LIMITS = {"KitchenShell": (10000, 1000), "Kitchen1": (16000, 5000), "Kitchen2": (16000, 5000), "Kitchen3": (16000, 5000),
          "KitchenPlugLeft": (10000, 1000), "KitchenPlugRight": (10000, 1000)}


def export():
    for name, build in BUILDERS.items():
        clear()
        obs = [to_object(build(lod), "%s_LOD%d" % (name, lod)) for lod in (0, 1)]
        for o in obs:
            o.select_set(True)
        tris = [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs]
        path = os.path.join(OUT, name + ".fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                                 colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
        clear()
        bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
        back = sorted((o for o in bpy.data.objects), key=lambda o: o.name)
        assert [o.name for o in back] == ["%s_LOD0" % name, "%s_LOD1" % name], [o.name for o in back]
        for o, want in zip(back, tris):
            got = sum(len(p.vertices) - 2 for p in o.data.polygons)
            assert got == want, (o.name, got, want)
            attr = o.data.color_attributes.get("Col")
            assert attr, o.name + " lost its vertex colour"
            assert max(max(d.color[:3]) for d in attr.data) > 0.05, o.name + " is black"
            assert all(m.name.split(".")[0] in ("Solid", "Glow", "Glass") for m in o.data.materials)
        pts = [back[0].matrix_world @ v.co for v in back[0].data.vertices]
        lo = [round(min(p[i] for p in pts), 2) for i in range(3)]
        hi = [round(max(p[i] for p in pts), 2) for i in range(3)]
        print("MODEL %-18s LOD0 %6d LOD1 %6d  %6.0f kB  blender bounds %s %s" % (name, tris[0], tris[1], os.path.getsize(path) / 1024, lo, hi))
        if os.path.getsize(path) >= 500 * 1024 or any(t > m for t, m in zip(tris, LIMITS[name])):
            print("OVER BUDGET", name, tris)
        for m in list(bpy.data.materials):
            bpy.data.materials.remove(m)


def place(build, name):
    o = to_object(build(0), name)
    o.location = (0, 0, 0)
    return o


def check_meshes(plan):
    """Walks every step's reachable places through the real meshes: nothing in the body, a floor under the feet."""
    for step in (1, 2, 3):
        clear()
        obs = [place(build_shell, "shell"), place(BUILDERS["Kitchen%d" % step], "step")]
        bpy.context.view_layer.update()
        verts, faces, owner = [], [], []
        for o in obs:
            start = len(verts)
            verts.extend(o.matrix_world @ v.co for v in o.data.vertices)
            for p in o.data.polygons:
                faces.append([start + i for i in p.vertices])
                owner.append(o.name)
        tree = BVHTree.FromPolygons(verts, faces)
        bad, hollow, count, where = 0, 0, 0, {}
        for x, y, z in walk(plan, step)[::3]:
            count += 1
            for h in (0.75, 1.1, 1.5):
                hit = tree.find_nearest(Vector(bl((x, y + h, z))), 0.18)
                if hit[0] is not None:
                    bad += 1
                    key = (owner[hit[2]], round(x, 1), round(y + h, 1), round(z, 1))
                    where[key] = where.get(key, 0) + 1
                    break
            if tree.ray_cast(Vector(bl((x, y + 0.4, z))), Vector((0, 0, -1)), 0.75)[0] is None and -6.75 < z < -3.05 and -3.8 < x < 0.8:
                hollow += 1
        print("CHECK step %d places %d, body in a mesh %d, no floor under the feet %d" % (step, count, bad, hollow))
        for key, n in sorted(where.items(), key=lambda kv: -kv[1])[:6]:
            print("CHECK   in", key, n)


def flat(name, col, strength=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (*col, 1)
    e.inputs["Strength"].default_value = strength
    nt.links.new(e.outputs[0], out.inputs[0])
    return m


def poly(name, pts, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata([bl(p) for p in pts], [], [list(range(len(pts)))])
    me.materials.append(mat)
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def scenery():
    """Stand-ins for the lake, the shore and layers of forest in fog, for the pictures only."""
    r = random.Random(3)
    ground = bpy.data.materials.new("ground")
    ground.use_nodes = True
    ground.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.008, 0.014, 0.022, 1)
    ground.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
    water = bpy.data.materials.new("water")
    water.use_nodes = True
    b = water.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.015, 0.035, 0.085, 1)
    b.inputs["Roughness"].default_value = 0.16
    poly("shore", [(-70, 0, -70), (70, 0, -70), (70, 0, 3.2), (14, 0, 3.6), (6, 0, 2.9), (-7, 0, 3.3), (-70, 0, 6)], ground)
    poly("lake", [(-90, -0.22, -2), (90, -0.22, -2), (90, -0.22, 90), (-90, -0.22, 90)], water)
    for layer, (dist, col) in enumerate(((24, (0.012, 0.025, 0.055)), (38, (0.035, 0.070, 0.135)), (56, (0.10, 0.15, 0.25)))):
        mat = flat("trees%d" % layer, col)
        for side in ("back", "front", "left", "right"):
            if side == "front" and layer == 0:
                continue
            d = dist + (14 if side == "front" else 0)
            u = -d - 10
            while u < d + 10:
                h, w = r.uniform(5, 11), r.uniform(1.2, 2.3)
                dd = d + r.uniform(-3, 3)
                outline = [(-w, 0)]
                for k in range(4):
                    outline += [(-w * (1 - k / 4.4) * 0.45, h * (k / 4 + 0.17)), (-w * (1 - (k + 1) / 4.6), h * (k / 4 + 0.13))]
                outline += [(0, h * 1.12)] + [(-a, b * r.uniform(0.94, 1.04)) for a, b in reversed(outline)]
                at = {"back": lambda a: (u + a, 0, -dd), "front": lambda a: (u + a, 0, dd), "left": lambda a: (-dd, 0, u + a), "right": lambda a: (dd, 0, u + a)}[side]
                poly("tree", [(at(a)[0], b - 0.2, at(a)[2]) for a, b in outline], mat)
                u += w * r.uniform(0.9, 1.5)


def sky(top, horizon, strength=1.0):
    w = bpy.data.worlds.new("sky")
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    geo = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.02
    ramp.color_ramp.elements[0].color = (*horizon, 1)
    ramp.color_ramp.elements[1].position = 0.45
    ramp.color_ramp.elements[1].color = (*top, 1)
    nt.links.new(geo.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs["Z"], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = strength
    bpy.context.scene.world = w


def light(kind, pos, energy, col, size=0.08):
    d = bpy.data.lights.new("l", kind)
    d.energy, d.color = energy, col
    if kind == "POINT":
        d.shadow_soft_size = size
    o = bpy.data.objects.new("l", d)
    o.location = bl(pos)
    bpy.context.collection.objects.link(o)
    return o


def lights(plan, step, dusk=1.0):
    for o in [o for o in bpy.data.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    sun = light("SUN", (0, 10, 0), 1.6 * dusk, (1.0, 0.48, 0.2))
    sun.rotation_euler = Vector(bl((0.45, -0.3, 0.75))).to_track_quat("-Z", "Y").to_euler()
    fill = light("SUN", (0, 10, 0), 0.55, (0.25, 0.42, 1.0))
    fill.rotation_euler = Vector(bl((-0.5, -0.7, -0.4))).to_track_quat("-Z", "Y").to_euler()
    warm = (1.0, 0.56, 0.24)
    for l in plan["lamps"]:
        if l["step"] == step:
            n = l["name"]
            power = 14 if n == "stove_fire" else 4 if n.startswith(("candle", "table_candle")) else 24
            light("POINT", (l["x"], l["y"] - 0.04, l["z"]), power, warm, 0.06).data.use_shadow = n == "stove_fire"
    light("POINT", (-1.4, 2.35, -4.4), 22, (1.0, 0.68, 0.42), 0.7).data.use_shadow = False


def shot(name, eye, look, lens):
    cam = bpy.data.cameras.new(name)
    cam.lens = lens
    cam.clip_start = 0.05
    o = bpy.data.objects.new(name, cam)
    bpy.context.collection.objects.link(o)
    o.location = bl(eye)
    o.rotation_euler = (Vector(bl(look)) - Vector(bl(eye))).to_track_quat("-Z", "Y").to_euler()
    sc = bpy.context.scene
    sc.camera = o
    sc.render.filepath = os.path.join(OUT, "preview-%s.png" % name)
    bpy.ops.render.render(write_still=True)


def compose(step, plugs=True):
    clear()
    place(build_house, "house")
    place(build_deck, "deck")
    place(build_shell, "shell")
    place(BUILDERS["Kitchen%d" % step], "step")
    if plugs:
        place(build_plug_left, "plugl")
        place(build_plug_right, "plugr")
    scenery()


def render(plan):
    sc = bpy.context.scene
    engines = [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 12
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = "Standard"
    compose(3)
    lights(plan, 3, 1.4)
    sky((0.012, 0.030, 0.095), (0.34, 0.24, 0.27))
    shot("near", (-6.8, 2.4, -11.8), (-1.2, 1.8, -5.0), 36)
    shot("15m", (9.5, 4.2, -15.0), (-0.6, 1.9, -3.0), 42)
    for step, name, eye, look, lens in ((3, "in-3", (-1.75, 2.50, -3.08), (-1.15, 1.35, -5.7), 15.5),
                                        (1, "store-1", (0.65, 2.25, -5.2), (-3.4, 1.2, -4.2), 17),
                                        (3, "store-3", (0.65, 2.25, -5.2), (-3.4, 1.4, -4.3), 19),
                                        (2, "in-2", (-1.75, 2.50, -3.08), (-1.15, 1.35, -5.7), 15.5)):
        compose(step)
        lights(plan, step)
        sky((0.035, 0.075, 0.19), (0.42, 0.30, 0.30))
        shot(name, eye, look, lens)
    compose(3)
    black = flat("black", (0.002, 0.003, 0.006))
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name in ("house", "deck", "shell", "step", "plugl", "plugr"):
            o.data.materials.clear()
            o.data.materials.append(black)
    for o in [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("tree")]:
        bpy.data.objects.remove(o)
    sky((0.45, 0.55, 0.70), (0.70, 0.74, 0.80))
    shot("silhouette", (-11.0, 2.2, -12.0), (-0.5, 2.2, -2.5), 38)


plan = make_plan()
assert not any(missed(plan, s) for s in (1, 2, 3)), "the plan cannot be walked"
export()
check_meshes(plan)
if not os.environ.get("KITCHEN_NO_RENDER"):
    render(plan)
