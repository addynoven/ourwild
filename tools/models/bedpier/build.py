"""Builds BedroomShell, Bedroom1..3 and Pier1..3, checks them and renders previews.
    tools/models/mac.sh bedpier
The plans are written by walk.py, which needs no Blender. shell.py is a copy of the cabin's, for the pictures."""
import math
import os
import random
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bedroom
import pier
import walk as walking
from shell import build_shell as cabin_shell, build_deck as cabin_deck
sys.path[:0] = [os.path.join(os.path.dirname(os.path.abspath(__file__)), *up, "common") for up in (("..",), ("..", ".."))]
import unstack

OUT = sys.argv[sys.argv.index("--") + 1]
MATS = ["Solid", "Glow", "Glass"]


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
    verts, index, seen = [], {}, {}
    used = [n for n in MATS if any(f[2] == n for f in model.faces)]
    for pts, col, mat in model.faces:
        ids = []
        for p in pts:
            key = tuple(round(v, 5) for v in p)
            if key not in index:
                index[key] = len(verts)
                verts.append(bl(p))
            ids.append(index[key])
        if len(set(ids)) == len(ids):
            seen.setdefault(frozenset(ids), []).append((ids, col, mat))
    # two faces on the same corners are where two pieces touch: nobody sees them
    kept = [same[0] for same in seen.values() if len(same) == 1]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], [k[0] for k in kept])
    for n in used:
        me.materials.append(material(n))
    me.polygons.foreach_set("material_index", [used.index(k[2]) for k in kept])
    attr = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    data = []
    for poly, (_, col, _) in zip(me.polygons, kept):
        data.extend((col[0], col[1], col[2], col[3] if len(col) > 3 else 0.0) * poly.loop_total)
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


BUILDERS = {"BedroomShell": bedroom.build_shell}
for _s in (1, 2, 3):
    BUILDERS["Bedroom%d" % _s] = lambda lod, s=_s: bedroom.build_step(s, lod)
    BUILDERS["Pier%d" % _s] = lambda lod, s=_s: pier.build_step(s, lod)


def export():
    for name, build in BUILDERS.items():
        clear()
        obs = [to_object(build(lod), "%s_LOD%d" % (name, lod)) for lod in (0, 1)]
        for o in obs:
            o.select_set(True)
        tris = [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs]
        limit = (10000, 1000) if name.endswith("Shell") else (16000, 5000)
        assert tris[0] <= limit[0] and tris[1] <= limit[1], (name, tris)
        path = os.path.join(OUT, name + ".fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                                 colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
        clear()
        bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
        back = sorted(bpy.data.objects, key=lambda o: o.name)
        assert [o.name for o in back] == ["%s_LOD0" % name, "%s_LOD1" % name], [o.name for o in back]
        for o, want in zip(back, tris):
            assert sum(len(p.vertices) - 2 for p in o.data.polygons) == want, o.name
            attr = o.data.color_attributes.get("Col")
            assert attr and max(max(d.color[:3]) for d in attr.data) > 0.05, o.name + " lost its colour"
            assert all(m.name.split(".")[0] in MATS for m in o.data.materials)
        pts = [back[0].matrix_world @ v.co for v in back[0].data.vertices]
        lo = [round(min(p[i] for p in pts), 2) for i in range(3)]
        hi = [round(max(p[i] for p in pts), 2) for i in range(3)]
        print("MODEL %-14s LOD0 %6d LOD1 %6d  %5.0f kB  blender bounds %s %s" % (name, tris[0], tris[1], os.path.getsize(path) / 1024, lo, hi))
        for m in list(bpy.data.materials):
            bpy.data.materials.remove(m)


def check():
    """Walks each step's plan through the real meshes: nothing may stand in the body."""
    for room, (make, start, feet) in walking.ROOMS.items():
        plan = make()
        for step in (1, 2, 3):
            clear()
            obs = [to_object(BUILDERS["%s%d" % (room, step)](0), "things")]
            if room == "Bedroom":
                obs.append(to_object(bedroom.build_shell(0), "shell"))
            verts, faces, owner = [], [], []
            for o in obs:
                start_i = len(verts)
                verts.extend(v.co.copy() for v in o.data.vertices)
                for p in o.data.polygons:
                    faces.append([start_i + i for i in p.vertices])
                    owner.append(o.name)
            tree = BVHTree.FromPolygons(verts, faces)
            bad, where = 0, {}
            places = walking.walk(walking.only(plan, step), start, feet)
            for x, y, z in places[::3]:
                for h in (0.75, 1.1, 1.5):
                    hit = tree.find_nearest(Vector(bl((x, y + h, z))), 0.17)
                    if hit[0] is not None:
                        bad += 1
                        key = (owner[hit[2]], round(x, 1), round(y + h, 1), round(z, 1))
                        where[key] = where.get(key, 0) + 1
                        break
            print("CHECK %s %d: places %d, body in a mesh %d" % (room, step, len(places[::3]), bad))
            for key, n in sorted(where.items(), key=lambda kv: -kv[1])[:5]:
                print("CHECK   in", key, n)


# ---------------------------------------------------------------- previews

def flat(name, col):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (*col, 1)
    nt.links.new(e.outputs[0], out.inputs[0])
    return m


def poly(pts, mat):
    me = bpy.data.meshes.new("p")
    me.from_pydata([bl(p) for p in pts], [], [list(range(len(pts)))])
    me.materials.append(mat)
    o = bpy.data.objects.new("p", me)
    bpy.context.collection.objects.link(o)
    return o


def lit(name, col, rough):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*col, 1)
    b.inputs["Roughness"].default_value = rough
    return m


def scenery():
    """Stand-ins for the lake, the shore and layers of forest in fog, for the pictures only."""
    r = random.Random(3)
    ground, water = lit("ground", (0.008, 0.014, 0.022), 1.0), lit("water", (0.015, 0.035, 0.085), 0.16)
    poly([(-70, 0, -70), (70, 0, -70), (70, 0, 3.2), (14, 0, 3.6), (6, 0, 2.9), (-7, 0, 3.3), (-70, 0, 6)], ground)
    poly([(-90, -0.22, -2), (90, -0.22, -2), (90, -0.22, 90), (-90, -0.22, 90)], water)
    for layer, (dist, col) in enumerate(((24, (0.012, 0.025, 0.055)), (38, (0.035, 0.070, 0.135)), (56, (0.10, 0.15, 0.25)))):
        mat = flat("trees%d" % layer, col)
        for side in ("back", "front", "left", "right"):
            if side == "front" and layer == 0:
                continue
            d = dist + (16 if side == "front" else 0)
            u = -d - 10
            while u < d + 10:
                h, w = r.uniform(5, 11), r.uniform(1.2, 2.3)
                dd = d + r.uniform(-3, 3)
                outline = [(-w, 0)]
                for k in range(4):
                    outline += [(-w * (1 - k / 4.4) * 0.45, h * (k / 4 + 0.17)), (-w * (1 - (k + 1) / 4.6), h * (k / 4 + 0.13))]
                outline += [(0, h * 1.12)] + [(-a, b * r.uniform(0.94, 1.04)) for a, b in reversed(outline)]
                at = {"back": lambda a: (u + a, -dd), "front": lambda a: (u + a, dd), "left": lambda a: (-dd, u + a), "right": lambda a: (dd, u + a)}[side]
                poly([(at(a)[0], b - 0.2, at(a)[1]) for a, b in outline], mat)
                u += w * r.uniform(0.9, 1.5)


def sky(top, horizon):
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


def evening(lamps, power):
    sun = light("SUN", (0, 10, 0), 1.5, (1.0, 0.45, 0.18))
    sun.rotation_euler = Vector(bl((-0.55, -0.30, -0.55))).to_track_quat("-Z", "Y").to_euler()
    fill = light("SUN", (0, 10, 0), 0.7, (0.25, 0.42, 1.0))
    fill.rotation_euler = Vector(bl((0.5, -0.7, 0.4))).to_track_quat("-Z", "Y").to_euler()
    for l in lamps:
        light("POINT", (l["x"], l["y"], l["z"]), power, (1.0, 0.55, 0.22), 0.05)
    sky((0.012, 0.030, 0.095), (0.30, 0.22, 0.26))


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


def scene(pairs):
    clear()
    for build, name in pairs:
        to_object(build(0), name)
    bpy.context.view_layer.update()


def silhouette(name, eye, look, lens):
    black = flat("black", (0.002, 0.003, 0.006))
    for o in bpy.data.objects:
        if o.type == "LIGHT":
            o.hide_render = True
        elif o.type == "MESH" and not o.name.startswith("p"):
            o.data.materials.clear()
            o.data.materials.append(black)
        elif o.type == "MESH" and o.data.materials[0].name.startswith(("trees", "ground", "water")):
            o.hide_render = True
    sky((0.45, 0.55, 0.70), (0.70, 0.74, 0.80))
    shot(name, eye, look, lens)


def render():
    sc = bpy.context.scene
    engines = [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 24
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = "Standard"
    house = [(cabin_shell, "cabinshell"), (cabin_deck, "cabindeck")]
    bed_plan, pier_plan = walking.bedroom_plan(), walking.pier_plan()
    for s in (1, 2, 3):
        lamps = walking.only(bed_plan, s)["lamps"]
        scene([(bedroom.build_shell, "shell"), (lambda lod, s=s: bedroom.build_step(s, lod), "things")])
        evening(lamps, 7)
        light("POINT", (0.0, 4.3, -4.6), 28, (1.0, 0.65, 0.4), 0.5)
        shot("bed%d-inside" % s, (0.15, 4.45, -3.12), (-0.05, 3.35, -6.0), 14)
        # the same seen from above, roof off
        o = bpy.data.objects["shell"]
        o.hide_render = True
        shot("bed%d-top" % s, (2.6, 8.4, -1.6), (0.0, 3.0, -5.0), 34)
    for s in (1, 2, 3):
        lamps = walking.only(pier_plan, s)["lamps"]
        scene(house + [(lambda lod, s=s: pier.build_step(s, lod), "pier")])
        scenery()
        evening(lamps, 14)
        shot("pier%d-near" % s, (7.0, 3.6, 16.6), (-0.3, 0.9, 10.8), 34)
    shot("pier3-15m", (-12.5, 3.2, 20.0), (0.0, 1.2, 9.5), 42)
    shot("pier3-deck", (0.3, 2.3, 6.4), (-0.3, 0.9, 12.0), 20)
    silhouette("pier3-silhouette", (13.0, 2.2, 17.0), (0.0, 1.2, 10.5), 40)
    scene(house + [(bedroom.build_shell, "shell"), (lambda lod: bedroom.build_step(3, lod), "things")])
    scenery()
    evening(walking.only(bed_plan, 3)["lamps"], 8)
    shot("bed-outside-near", (6.5, 5.2, -12.5), (0.0, 3.2, -4.5), 34)
    shot("bed-outside-15m", (-11.0, 4.0, -15.0), (0.0, 2.6, -3.0), 40)
    silhouette("bed-silhouette", (-11.0, 3.0, -14.0), (0.0, 2.8, -3.0), 40)


def gaps():
    """Pictures from the middle of the room against magenta: wherever it shows, the shell is open.
    Panes are painted green so that only real gaps count. `cabin_now.py` is the cabin's current shell.py, copied
    here for this run."""
    import cabin_now

    def paint(name, col=None):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        e = nt.nodes.new("ShaderNodeEmission")
        if col:
            e.inputs["Color"].default_value = (*col, 1)
        else:
            a = nt.nodes.new("ShaderNodeAttribute")
            a.attribute_name = "Col"
            nt.links.new(a.outputs["Color"], e.inputs["Color"])
        nt.links.new(e.outputs[0], out.inputs[0])
        return m

    sc = bpy.context.scene
    engines = [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 8
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = "Standard"
    scene([(bedroom.build_shell, "shell"), (cabin_now.build_shell, "cabinshell")])
    colour, pane = paint("colour"), paint("pane", (0.0, 0.5, 0.1))
    for o in bpy.data.objects:
        for i, m in enumerate(o.data.materials):
            o.data.materials[i] = pane if m.name.startswith("Glass") else colour
    sky((1.0, 0.0, 1.0), (1.0, 0.0, 1.0))
    eye = (0.0, 4.45, -4.6)
    for name, look in (("back-left", (-2.83, 4.0, -6.83)), ("back-right", (2.83, 4.0, -6.83)),
                       ("front-left", (-2.83, 4.0, -3.03)), ("front-right", (2.83, 4.0, -3.03)), ("up", (0.0, 6.0, -4.55))):
        shot("gap-" + name, eye, look, 13)
    shot("gap-door", (0.0, 4.5, -3.2), (0.0, 3.6, -6.0), 14)


export()
check()
if os.path.exists(os.path.join(os.path.dirname(os.path.abspath(__file__)), "cabin_now.py")):
    gaps()
else:
    render()
