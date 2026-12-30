"""Builds the caves' FBX files in Blender, checks them and renders previews:  tools/models/mac.sh cave
The shape is in shape.py (shared with plan.py, which needs no Blender), the pieces are in kit.py."""
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import Part, frame, unit
from shape import AMBER, BLUE, CAVES, DAY, FRONT, HOLE, TEAL, VIOLET, WATER_Y, broken, layers, nets, smooth, whole

OUT = sys.argv[sys.argv.index("--") + 1]
ORDER = ["Solid", "Glow", "Glass"]
STONE = (0.105, 0.105, 0.125)
REPORT = []


# ---------------------------------------------------------------- Blender: meshes in and out

def material(name, fog=(0.012, 0.022, 0.055), reach=60.0, sun=0.0):
    """Lights a face as the game's Model.shader does, so that a preview tells the truth."""
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N, L = nt.nodes.new, nt.links.new
    out, e, col = N("ShaderNodeOutputMaterial"), N("ShaderNodeEmission"), N("ShaderNodeAttribute")
    col.attribute_name = "Col"

    def mix(kind, a, b, f=1.0):
        n = N("ShaderNodeMix")
        n.data_type, n.blend_type = "RGBA", kind
        n.inputs[0].default_value = 1.0
        if hasattr(f, "is_output"):
            L(f, n.inputs[0])
        else:
            n.inputs[0].default_value = f
        for v, s in ((a, n.inputs[6]), (b, n.inputs[7])):
            if hasattr(v, "is_output"):
                L(v, s)
            else:
                s.default_value = (*v, 1)
        return n.outputs[2]

    if name == "Solid":
        geo, sep, half = N("ShaderNodeNewGeometry"), N("ShaderNodeSeparateXYZ"), N("ShaderNodeMath")
        L(geo.outputs["Normal"], sep.inputs[0])
        half.operation = "MULTIPLY_ADD"
        half.inputs[1].default_value = half.inputs[2].default_value = .5
        L(sep.outputs[2], half.inputs[0])
        light = mix("MIX", tuple(v ** 2.2 for v in (.17, .21, .40)), tuple(v ** 2.2 for v in (.50, .60, .80)), half.outputs[0])
        if sun:
            dot = N("ShaderNodeVectorMath")
            dot.operation = "DOT_PRODUCT"
            dot.inputs[1].default_value = Vector(bl((-.62, .42, .66))).normalized()
            L(geo.outputs["Normal"], dot.inputs[0])
            ramp = N("ShaderNodeMapRange")
            ramp.interpolation_type = "SMOOTHSTEP"
            ramp.inputs[1].default_value, ramp.inputs[2].default_value, ramp.inputs[4].default_value = -.05, .6, sun
            L(dot.outputs["Value"], ramp.inputs[0])
            light = mix("ADD", light, (1.0, .42, .16), ramp.outputs[0])
        done = mix("MULTIPLY", col.outputs["Color"], light)
    elif name == "Glow":
        done = mix("MULTIPLY", col.outputs["Color"], (1.35, 1.35, 1.35))
    else:
        done = col.outputs["Color"]
    cam, far = N("ShaderNodeCameraData"), N("ShaderNodeMapRange")
    far.inputs[2].default_value, far.inputs[4].default_value = reach, .9
    L(cam.outputs["View Distance"], far.inputs[0])
    L(mix("MIX", done, fog, far.outputs[0]), e.inputs[0])
    if name == "Glass":
        t, g, both = N("ShaderNodeBsdfTransparent"), N("ShaderNodeBsdfGlossy"), N("ShaderNodeMixShader")
        both.inputs[0].default_value = .55
        L(t.outputs[0], both.inputs[1])
        L(e.outputs[0], both.inputs[2])
        L(both.outputs[0], out.inputs[0])
        m.surface_render_method = "BLENDED"
    else:
        L(e.outputs[0], out.inputs[0])
    return m


def bl(p):
    """Unity space to Blender space; the FBX export turns it back."""
    return (-p[0], -p[2], p[1])


def to_object(part, name):
    pts = np.array(part.pts, float).reshape(-1, 3)
    keys, index = np.unique(np.round(pts, 4), axis=0, return_inverse=True)
    tri = index.reshape(-1, 3)
    good = (tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 0] != tri[:, 2])
    _, one = np.unique(np.sort(tri, axis=1), axis=0, return_index=True)      # a face only once
    first = np.zeros(len(tri), bool)
    first[one] = True
    good &= first
    col, mat = np.array(part.col, float).reshape(-1, 3, 4)[good], [m for m, g in zip(part.mat, good) if g]
    used = [n for n in ORDER if n in mat]
    me = bpy.data.meshes.new(name)
    verts = np.stack([-keys[:, 0], -keys[:, 2], keys[:, 1]], axis=1)
    me.from_pydata(verts.tolist(), [], tri[good].tolist())
    for n in used:
        me.materials.append(material(n))
    me.polygons.foreach_set("material_index", [used.index(m) for m in mat])
    attr = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    col = np.round(np.clip(col, 0, 1) * 250) / 250
    attr.data.foreach_set("color", col.astype(np.float32).ravel())
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)


def drop_materials():
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)


MODELS = {}


def export(name, lods):
    MODELS[name] = lods
    clear()
    drop_materials()
    obs = [to_object(p, "%s_LOD%d" % (name, i)) for i, p in enumerate(lods)]
    for o in obs:
        o.select_set(True)
    tris = [len(o.data.polygons) for o in obs]
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
    clear()
    bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
    back = sorted(bpy.data.objects, key=lambda o: o.name)
    assert [o.name for o in back] == ["%s_LOD%d" % (name, i) for i in range(len(lods))], [o.name for o in back]
    for o, want in zip(back, tris):
        assert abs(len(o.data.polygons) - want) <= 3 + want // 100, (o.name, len(o.data.polygons), want)
        assert o.data.color_attributes.get("Col"), o.name + " lost its colour"
    pts = [back[0].matrix_world @ v.co for v in back[0].data.vertices]
    lo, hi = ([round(f(p[i] for p in pts), 2) for i in range(3)] for f in (min, max))
    line = "MODEL %-18s %-20s %5.0f kB  x %.1f..%.1f y %.1f..%.1f z %.1f..%.1f" % (
        name, "/".join(map(str, tris)), os.path.getsize(path) / 1024, -hi[0], -lo[0], lo[2], hi[2], -hi[1], -lo[1])
    REPORT.append(line)
    print(line)
    clear()
    drop_materials()


def reduce(points, faces, want):
    """Fewer triangles, big flat ones where the rock is flat: (n, 3, 3) corners."""
    me = bpy.data.meshes.new("r")
    me.from_pydata(points.tolist(), [], faces.tolist())
    ob = bpy.data.objects.new("r", me)
    bpy.context.collection.objects.link(ob)
    mod = ob.modifiers.new("d", "DECIMATE")
    mod.use_collapse_triangulate = True
    ratio = min(1.0, want / (2.0 * len(faces)))
    for _ in range(5):
        mod.ratio = ratio
        got = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        got.calc_loop_triangles()
        if len(got.loop_triangles) <= want * 1.04:
            break
        ratio *= .97 * want / len(got.loop_triangles)
    v = np.array([p.co for p in got.vertices])
    t = np.array([l.vertices for l in got.loop_triangles])
    out = v[t]
    bpy.data.objects.remove(ob)
    return out


# ---------------------------------------------------------------- colour

def normals(tris):
    n = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    return n / np.maximum(1e-9, np.linalg.norm(n, axis=1))[:, None]


def mixed(a, b, t):
    return np.asarray(a) * (1 - t)[..., None] + np.asarray(b) * t[..., None]


def light_on(cave, p, n):
    """The light of the glows and of the day at the points p with the normals n."""
    out = np.zeros(p.shape)
    for x, y, z, col, radius in cave.lights():
        d = np.array((x, y, z)) - p
        far = np.linalg.norm(d, axis=-1)
        facing = np.clip((d * n).sum(-1) / np.maximum(far, .05), 0, 1) * .7 + .3
        fall = np.clip(1 - far / radius, 0, 1) ** 1.5 * 5.0
        if col is DAY:          # a shaft: it falls straight down and lies on what is below
            side = np.hypot((p[..., 0] - x) * .8, p[..., 2] - z)
            fall = np.clip(1 - side / 7.0, 0, 1) ** 1.5 * np.where(n[..., 1] > .2, 7.5, 3.0)
            facing = np.ones(far.shape)
        out += (fall * facing)[..., None] * np.array(col)
    day = np.clip(1 + (p[..., 2] - .5) / 9.5, 0, 1) ** 2 * (.45 + .55 * np.clip(n[..., 2] * .7 + n[..., 1] * .4 + .3, 0, 1))
    return out + day[..., None] * np.array((.80, .95, 1.15)) * 1.5


def rock_part(cave, tris, seed):
    """Colours the bare rock: beds of stone, cold and dark with depth, tinted by what glows near it."""
    n, c = normals(tris), tris.mean(axis=1)
    floor, s, _, group = cave.ground(c[:, 0], c[:, 2])
    deep = np.clip((-c[:, 2] - 3) / 14, 0, 1)
    deeper = np.clip((-c[:, 2] - 20 - .3 * c[:, 0]) / 18, 0, 1) * (.25 if cave.water else 1)
    base = mixed(mixed((.215, .195, .175), (.105, .150, .235), deep), (.135, .105, .235), deeper)
    bed = layers(c[:, 1] + .10 * c[:, 0] + .06 * c[:, 2], cave.seed)
    r = np.random.default_rng(seed)
    base = base * (1 + .42 * np.round(bed * 2) / 2 + .12 * r.choice((-1, -.3, .3, 1), len(c)))[:, None]
    up = n[:, 1] > .72
    low = c[:, 1] < floor + .6
    base[up & low] = base[up & low] * (1.30, 1.22, 1.10)
    base[n[:, 1] < -.3] *= 1.55
    moss = up & (c[:, 2] > -6.5) & (s > -.9) & (broken(c[:, 0], c[:, 1], c[:, 2], 1.3, 77) > -.1)
    base[moss] = (.075, .135, .045)
    if cave.water:
        wet = (c[:, 1] < cave.water["y"] + .22) & (c[:, 2] < -20)
        base[wet] *= (.55, .72, .72)
        base[wet & (c[:, 1] < cave.water["y"] - .3)] *= (.40, 1.25, 1.35)
    p, nn = tris.reshape(-1, 3), np.repeat(n, 3, axis=0)
    open_ = np.clip(-cave.rock(*(p + nn * .75).T) / .62, 0, 1)
    shade = (.45 + .55 * open_)[:, None]
    lit = light_on(cave, p, nn)
    col = np.repeat(base, 3, axis=0) * shade * (.95 + lit)
    col = np.clip(col, 0, .72).reshape(-1, 3, 3)
    parts = {}
    for g in np.unique(group):
        w = group == g
        part = Part(seed)
        part.pts = [tuple(map(tuple, t)) for t in tris[w]]
        part.col = [tuple((*k, 0.0) for k in t) for t in col[w]]
        part.mat = ["Solid"] * int(w.sum())
        parts[int(g)] = part
    return parts


def tint(cave, part, amount=1.0):
    """Lays the cave's light on pieces that stand in it (their Solid faces only)."""
    if not part.pts:
        return part
    pts, col = np.array(part.pts), np.array(part.col)
    n = np.repeat(normals(pts), 3, axis=0)
    lit = light_on(cave, pts.reshape(-1, 3), n).reshape(-1, 3, 3)
    solid = np.array([m == "Solid" for m in part.mat])
    col[solid, :, :3] = np.clip(col[solid, :, :3] * (.95 + amount * lit[solid]), 0, .62)
    part.col = [tuple(map(tuple, t)) for t in col]
    return part


# ---------------------------------------------------------------- single pieces

def stalactite(part, at, length, wide, col, tip, up=False, n=7):
    """A drip stone. `up`: it grows from the floor, stouter, in stages."""
    r = part.r
    s = 1 if up else -1
    k = 4
    path, radii = [], []
    bend = np.array([r.uniform(-.06, .06), 0, r.uniform(-.06, .06)]) * length
    for i in range(k + 1):
        t = i / k
        path.append(np.array(at) + (0, s * length * t, 0) + bend * math.sin(t * 2.4))
        w = (1 - t) ** (.75 if up else 1.25)
        radii.append(wide * (w * (1 + (.16 if i % 2 else -.10)) + (.03 if t < 1 else 0)))
    radii[0] *= 1.25
    part.limb(path, radii, col, n, "Solid", tip, .16, (False, False), flute=.14)


def prop_stalactite(lod):
    p = Part(11)
    for x, z, l, w in ((0, 0, 1.55, .24), (.30, .10, .85, .15), (-.25, .16, .62, .13), (.04, -.27, 1.02, .14), (-.33, -.12, .34, .09))[:(5, 3)[lod]]:
        stalactite(p, (x, .10, z), l + .1, w, (.10, .115, .165), (.26, .30, .38), n=(7, 4)[lod])
    p.rock((0, .02, 0), (.95, .22, .80), (.10, .11, .155), 9)
    return p


def prop_stalagmite(lod):
    p = Part(12)
    p.rock((0, .05, 0), (1.0, .26, .85), (.10, .11, .155), 10)
    for x, z, l, w in ((0, 0, 1.25, .30), (.36, .12, .62, .19), (-.30, .20, .42, .16), (-.12, -.34, .74, .17))[:(4, 3)[lod]]:
        stalactite(p, (x, -.05, z), l, w, (.105, .12, .17), (.30, .33, .40), True, (7, 4)[lod])
    return p


CLUSTER = ((0, 0, .06, .05, .95, .135), (.17, .08, .42, .16, .66, .10), (-.18, .05, -.46, .10, .72, .105), (.03, -.17, .08, -.52, .55, .09),
           (-.06, .19, -.16, .55, .50, .085), (.25, -.12, .80, -.30, .40, .07), (-.24, -.13, -.75, -.38, .38, .065), (.12, .24, .45, .75, .30, .055))


def crystals(part, at, up, size, col, core, count=8, rocky=True):
    """A druse of crystals that leans out of the rock along `up`."""
    a, b = frame(up)
    up = unit(up)
    at = np.asarray(at, float)
    for x, z, lx, lz, l, w in CLUSTER[:count]:
        k = part.r.uniform(.85, 1.15)
        part.crystal(at + (a * x + b * z) * size - up * .05 * size, up + a * lx * .8 + b * lz * .8, l * size * k, w * size, tuple(c * part.r.uniform(.8, 1.1) for c in col), core)


def prop_crystal(lod):
    p = Part(13)
    p.rock((0, .03, 0), (.78, .24, .68), (.075, .08, .15), 11)
    p.rock((.27, .0, .22), (.32, .20, .30), (.085, .085, .16), 9, yaw=.6)
    crystals(p, (0, .10, 0), (0, 1, 0), .82, (.30, .20, .95), (.75, .68, 1.0), (8, 4)[lod])
    return p


def prop_iron(lod):
    p = Part(14)
    r = p.r
    p.rock((0, .20, 0), (.85, .52, .66), (.115, .095, .10), (13, 8)[lod], yaw=.3)
    p.rock((.38, .10, .24), (.46, .34, .40), (.10, .085, .09), 10, yaw=1.0)
    if lod == 0:
        p.rock((-.42, .07, .20), (.30, .22, .28), (.12, .09, .085), 9, yaw=.4)
    # ore: angular lumps that break out of the rock, rust on the outside, bright where it is cut
    for x, y, z, s in ((-.12, .42, .10, .21), (.14, .40, -.06, .17), (.02, .27, .32, .18), (-.30, .26, .20, .15), (.42, .24, .30, .17), (.30, .22, -.18, .14), (-.36, .30, -.12, .16), (.22, .13, .42, .11))[:(8, 5)[lod]]:
        p.rock((x, y, z), (s, s * .85, s), r.choice(((.36, .115, .035), (.44, .165, .045), (.27, .085, .04))), (10, 7)[lod], top=(.62, .36, .18), yaw=r.uniform(0, 3), flat=.6)
    return p


def prop_mushroom(lod):
    p = Part(15)
    many = ((0, 0, .34, .125, .02, .03), (.15, .06, .23, .090, .07, .02), (-.13, .09, .26, .095, -.06, .05), (.05, -.15, .19, .080, .02, -.07),
            (-.11, -.10, .13, .060, -.05, -.04), (.20, -.08, .12, .052, .06, -.03), (-.21, .0, .10, .045, -.05, 0), (.06, .19, .09, .042, .02, .05))
    for x, z, h, w, lx, lz in many[:(8, 4)[lod]]:
        p.mushroom((x, 0, z), h, w, (lx, lz), (.05, .50, .44), (.45, 1.0, .72), (.20, .62, .52), (9, 6)[lod])
    if lod == 0:
        for i in range(7):
            t = i * .9
            p.rock((math.cos(t) * .2, .0, math.sin(t) * .17), (.13, .06, .11), (.05, .085, .085), 8, yaw=t)
    return p


def prop_bones(lod):
    p = Part(16)
    old, dark = (.50, .46, .36), (.24, .20, .16)
    n = (5, 3)[lod]
    spine = [(-.62 + .19 * i, .10 + .055 * math.sin(i * .7), .05 * math.sin(i * .9)) for i in range(8)]
    for i, (x, y, z) in enumerate(spine):
        p.rock((x, y, z), (.13, .10, .11), old, 8, yaw=.2 * i)
        if lod == 0:
            p.poly([(x - .03, y + .04, z), (x + .04, y + .04, z), (x + .05, y + .15, z + .01)], old)
            p.poly([(x + .04, y + .04, z - .006), (x - .03, y + .04, z - .006), (x + .05, y + .15, z + .004)], dark)
    for i in range(1, 7 if lod == 0 else 5):
        x, y, z = spine[i]
        w = .27 * math.sin(.55 + i * .37)
        for s in (-1, 1):
            if (i, s) in ((3, 1), (5, -1)):
                p.limb([(x + .05, .02, z + s * w * 1.5), (x + .16, .035, z + s * w * 1.75), (x + .30, .02, z + s * w * 1.7)], (.018, .015, .006), old, max(3, n - 1), uneven=.25)
                continue
            p.limb([(x, y + .02, z), (x + .03, y + .14, z + s * w * .75), (x + .05, y + .07, z + s * w * 1.15), (x + .09, .01, z + s * w * 1.0)], (.021, .019, .016, .007), old, max(3, n - 1), uneven=.22)
    # skull: a long head with a brow, eye holes, and two short horns
    sx = .92
    p.rock((sx, .13, .02), (.26, .22, .22), old, 12, yaw=.35)
    p.rock((sx + .19, .085, -.05), (.26, .13, .13), old, 10, yaw=.35)
    p.rock((sx + .17, .02, -.04), (.27, .055, .12), tuple(c * .8 for c in old), 8, yaw=.35)
    for s in (-1, 1):
        p.rock((sx + .09, .155, .0 + s * .078), (.075, .065, .06), (.03, .025, .03), 8, yaw=.35)
        p.limb([(sx - .04, .21, .03 + s * .07), (sx - .10, .30, .04 + s * .15), (sx - .08, .40, .05 + s * .19)], (.030, .021, .003), dark, n, tip=old)
    p.limb([(-.85, .03, .30), (-.62, .045, .36), (-.38, .03, .33)], (.040, .022, .038), old, n, uneven=.25)
    p.limb([(-.30, .03, -.42), (-.12, .045, -.50), (.10, .03, -.47)], (.036, .020, .034), old, n, uneven=.25)
    return p


PROPS = {"CaveStalactite": prop_stalactite, "CaveStalagmite": prop_stalagmite, "CaveCrystal": prop_crystal, "CaveIron": prop_iron,
         "CaveMushroomGlow": prop_mushroom, "CaveBones": prop_bones}


# ---------------------------------------------------------------- inside

def to_wall(cave, q, n):
    """From q against the direction n until the rock begins."""
    line = np.asarray(q)[None] - np.linspace(0, 1.3, 27)[:, None] * np.asarray(n)[None]
    hit = np.nonzero(cave.rock(*line.T) > 0)[0]
    return line[hit[0]] if len(hit) else None


def furnish(cave, seed):
    """What grows, hangs and lies in a cave, by the part it stands in."""
    r = random.Random(seed)
    parts = {}

    def of(x, z):
        g = int(cave.ground(x, z)[3])
        return parts.setdefault(g, Part(seed + g))

    for i, (x, z, rad, h) in enumerate(cave.blocks):
        y = float(cave.ground(x, z)[0])
        of(x, z).rock((x, y + h * .5 - .14, z), (rad * 1.9, h + .28, rad * 1.7), (.135, .15, .205), 21, top=(.19, .20, .25), yaw=r.uniform(0, 3))
    # drip stones where the ceiling is high, and their partners on the floor beside the walls
    for v in cave.volumes:
        if not hasattr(v, "c") or min(v.r) < 3:
            continue
        many = int(v.r[0] * v.r[1] * .20) + 13
        t, k = np.array([r.uniform(0, 6.28) for _ in range(many)]), np.array([math.sqrt(r.uniform(.12, .92)) for _ in range(many)])
        x, z = v.c[0] + np.cos(t) * k * v.r[0], v.c[1] + np.sin(t) * k * v.r[1]
        keep = np.array([r.choice((1, 1, 2, 3)) for _ in range(many)])
        x, z = np.repeat(x, keep), np.repeat(z, keep)
        first = np.append(True, np.diff(x) != 0)
        x, z = x + np.where(first, 0, [r.uniform(-.45, .45) for _ in x]), z + np.where(first, 0, [r.uniform(-.45, .45) for _ in x])
        floor, s, _, _ = cave.ground(x, z)
        top = cave.ceiling(x, z, floor)
        ok = (top - floor > 2.6) & (s < -.5)
        if cave.crack:
            ok &= np.hypot(x - cave.crack[0], z - cave.crack[1]) > 4.6
        for a, b, f, t2, one in zip(x[ok], z[ok], floor[ok], top[ok], first[ok]):
            l = min(r.uniform(.35, 1.0) * (1.7 if one else 1), t2 - f - 2.3)
            stalactite(of(a, b), (a, t2 + .22, b), l + .22, r.uniform(.10, .17) * (1.6 if one else 1), (.12, .135, .20), (.27, .30, .40), n=6 if one else 5)
    for x, z, h in cave.stones:
        stalactite(of(x, z), (x, float(cave.ground(x, z)[0]) - .1, z), h, h * .20 + .07, (.125, .14, .205), (.30, .32, .42), True, 6)
    # what glows: shelves of mushrooms on the wall, or druses of crystal
    for g in cave.glows:
        if g[3] in (DAY, AMBER):
            continue
        p, n = cave.lamp(g)
        part = of(*(p + n * .3)[[0, 2]])
        big = g[4] / 5.0
        a, b = frame(n)
        if g[3] == TEAL:
            for j in range(int(5 + 5 * big)):
                q = p + (a * r.uniform(-.75, .75) + b * r.uniform(-.75, .75)) * big + n * .5
                q = to_wall(cave, q, n)
                if q is None:
                    continue
                part.bracket(q + n * .03, n, r.uniform(.09, .24) * (.7 + .4 * big), (.10, .80, .58))
        else:
            violet = g[3] == VIOLET
            crystals(part, p - n * .1, n + (0, 1.9, 0), 1.35 * big, (.34, .16, .95) if violet else (.10, .36, .95), (.80, .62, 1.0) if violet else (.60, .85, 1.0))
            for j in range(3):
                q = p + (a * r.uniform(-1, 1) + b * r.uniform(-1, 1)) * big * 1.1 + n * .5
                q = to_wall(cave, q, n)
                if q is None:
                    continue
                crystals(part, q, n + (r.uniform(-.6, .6), 2.4, 0), .62 * big, (.34, .16, .95) if violet else (.10, .36, .95), (.80, .62, 1.0) if violet else (.60, .85, 1.0), 4)
    # roots of the wood above, near the entrance
    way = cave.volumes[0]
    part = parts.setdefault(1, Part(seed + 1))
    for j in range(15):
        z = -.7 - 7.0 * j / 15 + r.uniform(-.2, .2)
        k = np.interp(-z, -way.p[:, 1], np.arange(len(way.p)))
        mid = np.interp(-z, -way.p[:, 1], way.p[:, 0])
        side = r.choice((-1, 1))
        x = mid + side * r.uniform(.45, 1.15)
        floor = float(cave.ground(x, z)[0])
        top = float(cave.ceiling(np.array([x]), np.array([z]), np.array([floor]))[0])
        if top != top:
            continue
        l = r.uniform(.35, .95) * (1.25 if abs(x - mid) > .9 else .55)
        x2, z2 = x + side * .15 * l, z + r.uniform(-.2, .2)
        part.root((x, top + .15, z), [(x + r.uniform(-.1, .1), top - l * .3, z + r.uniform(-.1, .1)), (x2, top - l * .65, z2), (x2 + r.uniform(-.12, .12), top - l, z2 + r.uniform(-.1, .1))],
                  r.uniform(.025, .055), (.085, .058, .042), 3)
    if cave.fire:
        hearth(parts, of, cave, r)
    if cave.crack:
        crack_light(of, cave)
    for g, part in parts.items():
        tint(cave, part)
    return parts


def hearth(parts, of, cave, r):
    """The resting place: a ring of stones with embers, a log to sit on and a bed of moss."""
    x, z = cave.fire
    part = of(x, z)
    y = float(cave.ground(x, z)[0])
    for i in range(9):
        t = 6.2832 * i / 9 + r.uniform(-.1, .1)
        part.rock((x + math.cos(t) * .42, y + .06, z + math.sin(t) * .40), (.24, .22 + r.uniform(0, .07), .19), (.16, .13, .13), 9, yaw=-t)
    for i in range(6):
        t = i * 1.05
        part.limb([(x + math.cos(t) * .30, y + .05, z + math.sin(t) * .30), (x - math.cos(t) * .06, y + .20 + .03 * (i % 3), z - math.sin(t) * .06)], (.045, .032), (.05, .035, .03), 5)
    for i in range(9):
        t, k = r.uniform(0, 6.28), r.uniform(0, .22)
        part.poly([(x + math.cos(t) * k + math.cos(t + a) * .075, y + .075 + r.uniform(0, .03), z + math.sin(t) * k + math.sin(t + a) * .075) for a in (0, 1.4, 2.9, 4.5)],
                  r.choice(((1.0, .34, .05), (.85, .16, .03), (1.0, .55, .12))), "Glow")
    for i, (h, w) in enumerate(((.46, .12), (.32, .10), (.36, .09))):       # flames: bent, pointed, each of two leaves
        t = i * 2.1
        fx, fz = x + math.cos(t) * .09 * i, z + math.sin(t) * .09 * i
        for a in (t, t + 1.57):
            dx, dz = math.cos(a) * w, math.sin(a) * w
            pts = [(fx - dx * .5, y + .07, fz - dz * .5), (fx + dx * .5, y + .07, fz + dz * .5), (fx + dx, y + .07 + h * .38, fz + dz),
                   (fx + dx * .15 + .04, y + .07 + h, fz + dz * .15), (fx - dx * .75, y + .07 + h * .30, fz - dz * .75)]
            part.poly(pts, (1.0, .42 + .1 * i, .07), "Glow")
    a = Part(5)
    a.limb([(-.85, .17, 0), (-.25, .19, .03), (.35, .18, -.02), (.9, .16, .03)], (.17, .185, .175, .16), (.15, .095, .06), 8, tip=(.17, .11, .07), uneven=.10)
    part.add(a.moved((x + 1.45, float(cave.ground(x + 1.45, z + .5)[0]) - .03, z + .5), 1.9))


def crack_light(of, cave):
    """The sky seen through the crack: a bright, uneven sheet closing it at the top, its rim deep in the rock."""
    cx, cz, length, wide, turn, top = cave.crack
    part = of(cx, cz)
    c, s = math.cos(turn), math.sin(turn)
    n = 14
    row = []
    for i in range(n + 1):
        u = -length - .3 + (2 * length + .6) * i / n
        bend = -(.25 * math.sin(u * 2.3) + .12 * math.sin(u * 5.1))
        row.append([(cx + u * c - v * s, top - .12, cz + u * s + v * c) for v in (bend - wide - .25, bend, bend + wide + .25)])
    for a, b in zip(row, row[1:]):
        for k in (0, 1):
            part.poly([a[k], b[k], b[k + 1], a[k + 1]], (.62, .86, 1.0) if (row.index(a) + k) % 2 else (.50, .78, 1.0), "Glow", (cx, top + 5, cz))


def shaft(cave):
    """Light that falls from the crack on the water: a few broad, broken blades. Its own model, so that the game can fade it."""
    cx, cz, length, wide, turn, top = cave.crack
    c, s = math.cos(turn), math.sin(turn)
    p = Part(31)
    low = WATER_Y + .02
    for i, (u0, u1, lean) in enumerate(((-3.3, -2.5, -.5), (-1.9, -.4, -.25), (.1, .7, .05), (1.2, 2.7, .3), (3.0, 3.4, .55))):
        g = lambda u, v, y: (cx + u * c - v * s, y, cz + u * s + v * c)
        v0 = -.25 * math.sin(u0 * 2.3)
        hi, lo = (.42, .66, .86), (.10, .22, .34)
        q = [g(u0, v0, top - .2), g(u1, v0 + .1, top - .2), g(u1 * 1.25 + lean, v0 + .75, low), g(u0 * 1.25 + lean, v0 + .55, low)]
        p.tri(q[0], q[1], q[2], (hi, hi, lo), "Glow")
        p.tri(q[0], q[2], q[3], (hi, lo, lo), "Glow")
    return p


def lake(cave):
    """The still surface, a little under the rock at the shore, with the colour of what lights it."""
    w = cave.water
    p = Part(32)
    step = 1.0
    xs, zs = np.arange(w["x0"], w["x1"] + .1, step), np.arange(w["z0"], w["z1"] + .1, step)
    r = np.random.default_rng(3)
    gx, gz = np.meshgrid(xs, zs, indexing="ij")
    gx, gz = gx + r.uniform(-.3, .3, gx.shape), gz + r.uniform(-.3, .3, gx.shape)
    floor, s, _, _ = cave.ground(gx, gz)
    wet = (floor < w["y"] + .12) & (s < .6)
    pt = np.stack([gx, np.full(gx.shape, w["y"]), gz], axis=-1)
    lit = light_on(cave, pt, np.broadcast_to((0., 1., 0.), pt.shape))
    deep = np.clip((w["y"] - floor) / 1.5, 0, 1)
    col = mixed((.030, .200, .250), (.008, .050, .130), deep) + lit * (.020, .085, .100)
    for i in range(len(xs) - 1):
        for k in range(len(zs) - 1):
            q = [(i, k), (i, k + 1), (i + 1, k + 1), (i + 1, k)]
            if not any(wet[a] for a in q):
                continue
            for t in ((0, 1, 2), (0, 2, 3)):
                p.tri(*[pt[q[j]] for j in t], [tuple(col[q[j]]) for j in t], "Glass")
    return p


def halves(part, most):
    """Cuts a part in two along its longer side until each is small enough for a file."""
    if len(part.pts) <= most:
        return [part]
    c = np.array(part.pts).mean(axis=1)
    axis = 0 if np.ptp(c[:, 0]) > np.ptp(c[:, 2]) else 2
    first = c[:, axis] < np.median(c[:, axis])
    out = []
    for w in (~first, first):
        h = Part()
        h.pts, h.col, h.mat = ([v for v, k in zip(a, w) if k] for a in (part.pts, part.col, part.mat))
        out += halves(h, most)
    return out


WANT = {"CaveSmall": 13500, "CaveWater": 18000, "CaveDeep": 16500}


def inside(name, cave):
    points, faces = whole(*cave.mesh())
    extras = furnish(cave, 7)
    tris = reduce(points, faces, min(WANT[name], 23600 - sum(len(e.pts) for e in extras.values())))
    parts = rock_part(cave, tris, 5)
    for g, extra in extras.items():
        parts.setdefault(g, Part()).add(extra)
    count, total = 0, 0
    for g in sorted(parts):
        for piece in halves(parts[g], 8200):
            count += 1
            total += len(piece.pts)
            export("%sInside%d" % (name, count), [piece])
    print("INSIDE %s %d triangles in %d models" % (name, total, count))
    assert total <= 24000, name + " is too heavy"
    if cave.water:
        export(name + "Water", [lake(cave)])
        export(name + "Shaft", [shaft(cave)])
    check(name, cave, count)
    return count


def check(name, cave, count):
    """Stands at many walkable places of the real mesh: is the floor where the plan says, and does any look go past the rock?"""
    import plan as walkplan
    tris = np.concatenate([np.array(MODELS["%sInside%d" % (name, i + 1)][0].pts) for i in range(count)])
    tree = BVHTree.FromPolygons([tuple(p) for p in tris.reshape(-1, 3)], [(i, i + 1, i + 2) for i in range(0, len(tris) * 3, 3)])
    xs, zs, floor, top = walkplan.heights(cave, .5)
    ok = walkplan.standing(cave, xs, zs, floor, top)
    r = random.Random(1)
    off, worst, lost, looks, low = [], 0, 0, 0, 0
    for k, i in np.argwhere(ok):
        x, y, z = float(xs[i]), float(floor[k, i]), float(zs[k])
        hit = tree.ray_cast(Vector((x, y + .9, z)), Vector((0, -1, 0)), 3)[0]
        if hit is None:
            if z < 0.2:
                lost += 1
            continue
        off.append(abs(hit.y - y))
        up = tree.ray_cast(Vector((x, y + .9, z)), Vector((0, 1, 0)), 20)[0]
        if up is not None and up.y - y < 1.72:
            low += 1
        for _ in range(60):
            d = Vector((r.gauss(0, 1), r.gauss(0, 1), r.gauss(0, 1))).normalized()
            eye = Vector((x, y + 1.6, z))
            looks += 1
            if tree.ray_cast(eye, d, 90)[0] is None:
                t = (FRONT - .02 - z) / d.z if d.z > 1e-6 else -1
                p = eye + d * t
                if not (t > 0 and abs(p.x) < 2.6 and p.y < 3.4):        # not through the mouth: into the void
                    lost += 1
    line = "CHECK %s: %d places, floor off by %.3f m in the middle, %.2f at 99 of 100, %.2f at most; head too low %d; looks into the void %d of %d" % (
        name, len(off), np.median(off), np.quantile(off, .99), max(off), low, lost, looks)
    REPORT.append(line)
    print(line)


# ---------------------------------------------------------------- mouth

def mouth(name, cave, seed, lean):
    """A back of layered rock that rises towards the opening and covers hole and ramp from every side."""
    def mound(x, y, z):
        t = np.clip((z + 10.0) / 11.0, 0, 1)
        wide = 1.3 + 3.7 * smooth(-.12, .52, t) + .35 * np.sin(z * 1.1 + seed)
        tilt = y - .22 * z - .10 * lean * x                     # the beds rise to the front
        bed = layers(tilt, seed + 3, .95)
        n1, n2 = broken(x, y, z, 2.3, seed + 5), broken(x, y, z, .9, seed + 9)
        push = .55 * bed + .62 * n1 + .16 * n2
        foot = smooth(1.0, -.4, y)
        push = push * (1 - .75 * foot)
        side = np.abs(x - .25 * lean) - wide - .9 * foot + .34 * np.maximum(y, 0) + push
        front = z - .75 - .34 * np.clip(y - 1.9, 0, 1.7) - .35 * foot + .5 * push + .085 * x * x
        back = -9.9 - z - 1.2 * foot + .5 * push
        high = .9 + 3.1 * smooth(0, .92, t) + .30 * lean * x * (.3 + t) - .085 * (x - .5 * lean) ** 2 * (.5 + t)
        roof = (y - high) * .85 + .55 * push
        return np.maximum(np.maximum(side, front), np.maximum(back, roof))

    def air(x, y, z):
        return cave.rock(x, np.maximum(y, cave.ground(x, z)[0] + .45), z)

    def value(x, y, z):
        off = np.where(z > -.6, .13 - np.clip(z - .35, 0, 3) * .55, -.38)
        return -np.maximum(mound(x, y, z), -(air(x, y, z) + off))

    def surface(step):
        xs, ys, zs = np.arange(-7.5, 7.5, step), np.arange(-1.0, 6.4, step), np.arange(-12.0, 3.4, step)
        v = value(*np.meshgrid(xs, ys, zs, indexing="ij"))
        v[v == 0] = 1e-6
        points, faces = nets(v, (xs[0], ys[0], zs[0]), step)
        c = points[faces].mean(axis=1)
        hidden = (c[:, 2] < -.85) & (mound(*c.T) < -.16) & (air(*c.T) < .85)
        return whole(points, faces[~hidden])

    fine, coarse = surface(.22), surface(.5)       # the far level from a coarse net: the fine one does not go below 400
    lods = []
    for lod, want in enumerate((3400, 900, 285)):
        tris = reduce(*(coarse if lod == 2 else fine), want)
        n, c = normals(tris), tris.mean(axis=1)
        bed = layers(c[:, 1] - .22 * c[:, 2] - .10 * lean * c[:, 0], seed + 3, .95)
        rng = np.random.default_rng(seed)
        base = mixed((.085, .092, .125), (.175, .175, .195), np.clip(c[:, 1] / 3.6, 0, 1))
        base = base * (1 + .36 * np.round(bed * 2) / 2 + .10 * rng.choice((-1, -.3, .3, 1), len(c)))[:, None]
        moss = (n[:, 1] > .52) & (broken(c[:, 0], c[:, 1], c[:, 2], 1.5, seed + 21) > -.42)
        base[moss] = np.array((.085, .200, .045)) * rng.choice((.78, 1.0, 1.2), moss.sum())[:, None]
        p, nn = tris.reshape(-1, 3), np.repeat(n, 3, axis=0)
        open_ = np.clip(value(*(p + nn * .8).T) / -.66, 0, 1)
        dark = np.where((p[:, 2] < .7) & (air(*p.T) < .35), .55, 1.0)       # the throat
        col = np.repeat(base, 3, axis=0) * ((.40 + .60 * open_) * dark * (.62 + .38 * np.clip(p[:, 1] / 1.0, 0, 1)))[:, None]
        part = Part(seed + 1)
        part.pts = [tuple(map(tuple, t)) for t in tris]
        part.col = [tuple((*k, 0.0) for k in t) for t in col.reshape(-1, 3, 3)]
        part.mat = ["Solid"] * len(tris)
        dress(part, mound, air, seed, lod, lean)
        lods.append(part)
    export(name + "Mouth", lods)


def dress(part, mound, air, seed, lod, lean):
    """Ferns on the ledges and at the foot, roots that come over the brow and frame the opening."""
    if lod == 2:
        return
    r = random.Random(seed)

    def on_top(x, z):
        ys = np.arange(6.2, -.3, -.06)
        solid = mound(np.full(ys.shape, x), ys, np.full(ys.shape, z)) < 0
        return float(ys[np.argmax(solid)]) if solid.any() else 0.0

    places = [(-2.5, 1.7), (2.6, 1.65), (-2.15, 1.25), (3.3, 1.2), (-3.6, .6), (3.8, .3), (-1.7, .1), (1.5, .3), (.1, -.6), (-3.0, -2.6), (2.7, -3.2), (4.6, -2.4), (-4.7, -3.6), (.6, -4.2), (-1.4, -6.6), (3.6, -7.2)]
    for i, (x, z) in enumerate(places[:(16, 8)[lod]]):
        x, z = x + r.uniform(-.25, .25), z + r.uniform(-.2, .2)
        y = on_top(x, z)
        around = np.array([(x + a, y - .30, z + b) for a in (-.3, 0, .3) for b in (-.3, 0, .3)])
        if y > .05 and (mound(*around.T) > .05).any():
            continue
        size = r.uniform(.75, 1.2) * (1 if y > .4 else 1.15)
        part.fern((x, y - .05, z), (0, .9, 0), (7, 4)[lod], size, r.choice(((.075, .230, .055), (.110, .260, .050), (.055, .190, .075))), (6, 2)[lod])
    for i in range((9, 4)[lod]):
        x = (-1.9, 1.95, -1.35, 1.45, -2.4, .8, 2.5, -.55, .15)[i] + r.uniform(-.1, .1)
        # from a hold on the brow over its edge and down
        top = on_top(x, .2)
        zs = np.arange(2.4, .2, -.05)
        solid = mound(np.full(zs.shape, x), np.full(zs.shape, top - .5), zs) < 0
        edge = zs[np.argmax(solid)] if solid.any() else .8
        low = r.uniform(.25, .9) if abs(x) > 1.25 else r.uniform(2.0, 2.3)
        mid = (edge + .2) / 2
        path = [(x * .97, top - .03, .2), (x, on_top(x, mid) + .02, mid), (x + r.uniform(-.1, .1), top - .35, edge + .06)]
        steps = (5, 2)[lod]
        sway = r.uniform(-.55, .55) if abs(x) > 1.6 else math.copysign(r.uniform(.0, .3), x)
        for k in range(1, steps + 1):
            y = top - .35 - (top - .35 - low) * k / steps
            zs = np.arange(2.6, .1, -.05)
            xx, yy = np.full(zs.shape, x), np.full(zs.shape, y)
            solid = np.maximum(mound(xx, yy, zs), -air(xx, yy, zs)) < 0
            face = zs[np.argmax(solid)] if solid.any() else edge
            path.append((x + sway * k / steps + r.uniform(-.17, .17), y + r.uniform(-.12, .12) * (k < steps), max(face, edge - .35) + .06))
        part.root((x * .9, on_top(x * .9, -.7) - .08, -.7), path, r.choice((.035, .055, .08, .12)), (.075, .050, .036), (5, 0)[lod], (5, 3)[lod], .05)


# ---------------------------------------------------------------- previews

def scene(parts, fog, reach, sun=0.0, back=None):
    clear()
    drop_materials()
    for n in ORDER:
        material(n, fog, reach, sun)
    obs = [to_object(p, "p%d" % i) for i, p in enumerate(parts)]
    w = bpy.data.worlds.get("w") or bpy.data.worlds.new("w")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (*(back or fog), 1)
    bpy.context.scene.world = w
    return obs


def shot(name, eye, look, lens):
    cam = bpy.data.cameras.new(name)
    cam.lens, cam.clip_start = lens, .05
    o = bpy.data.objects.new(name, cam)
    bpy.context.collection.objects.link(o)
    o.location = bl(eye)
    o.rotation_euler = (Vector(bl(look)) - Vector(bl(eye))).to_track_quat("-Z", "Y").to_euler()
    sc = bpy.context.scene
    sc.camera = o
    sc.render.filepath = os.path.join(OUT, "preview-%s.png" % name)
    bpy.ops.render.render(write_still=True)


LOOKS = {   # eye (x, z), what it looks at (x, height over the eye's floor, z), lens
    "CaveSmall": [("way", (0, .3), (.4, -2.4, -7.5), 18), ("hall", (2.6, -13.2), (5.4, .9, -19.5), 15), ("back", (6.0, -18.0), (1.0, 1.4, -14.5), 15)],
    "CaveWater": [("way", (0, .3), (-.6, -2.4, -7.5), 18), ("tunnel", (-4.4, -14.6), (-3.2, -.4, -20), 17), ("enter", (-1.8, -23.9), (5.0, 1.4, -34), 14),
                  ("path", (-6.8, -36.6), (6.5, 1.6, -31.5), 15), ("island", (5.6, -33.0), (-6, 2.2, -30), 15)],
    "CaveDeep": [("way", (0, .3), (.3, -2.4, -7.5), 18), ("one", (.6, -21.4), (-4.4, 1.2, -27.5), 14), ("squeeze", (-7.0, -28.5), (-11.5, .6, -30.6), 16),
                 ("two", (-15.6, -33.8), (-20.6, .6, -37.2), 14), ("rest", (-18.0, -35.4), (-22.6, .8, -38), 15)]}


def render(counts, caves, only):
    sc = bpy.context.scene
    engines = [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 16
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = "Standard"
    prop = {n: MODELS[n][0] for n in PROPS}
    for name, cave in caves.items():
        parts = [MODELS["%sInside%d" % (name, i + 1)][0] for i in range(counts[name])] + [MODELS[name + "Mouth"][0]]
        parts += [MODELS[n][0] for n in (name + "Water",) if n in MODELS]
        for i, (kind, x, z) in enumerate(cave.spots):
            model = {"glow": "CaveMushroomGlow", "crystal": "CaveCrystal", "iron": "CaveIron", "find": "CaveBones"}.get(kind)
            if model:
                parts.append(prop[model].moved((x, float(cave.ground(x, z)[0]), z), i * 1.3))
        scene(parts, (.010, .020, .050), 75, 0, (.35, .30, .36))
        for view, (x, z), look, lens in LOOKS[name]:
            y = float(cave.ground(x, z)[0])
            shot("%s-%s" % (name[4:].lower(), view), (x, y + 1.65, z), (look[0], y + 1.65 + look[1] - .6, look[2]), lens)
    ground = Part()
    for a, b, c, d in ((-40, 40, .0, 40), (-40, 40, -40, HOLE["z0"]), (-40, HOLE["x0"], HOLE["z0"], .0), (HOLE["x1"], 40, HOLE["z0"], .0)):
        ground.poly([(a, 0, c), (a, 0, d), (b, 0, d), (b, 0, c)], (.030, .050, .030))
    for name in caves:
        group = [MODELS[name + "Mouth"][0], ground, MODELS[name + "Inside1"][0]]
        scene(group, (.30, .24, .30), 60, .75)
        n = name[4:].lower()
        shot("mouth-%s-near" % n, (2.6, 1.65, 7.2), (-.1, 1.5, 0), 26)
        if name == "CaveSmall" or not only:
            shot("mouth-%s-15m" % n, (-11, 2.6, 10.5), (0, 1.2, -3), 38)
            shot("mouth-%s-behind" % n, (8.5, 4.2, -16), (0, .8, -4), 34)
        clear()
        drop_materials()
    # shape alone, and all the props side by side
    line = [MODELS[n + "Mouth"][0].moved((i * 13 - 13, 0, 0), .5) for i, n in enumerate(caves)]
    for p in line:
        p.col = [((0, 0, 0, 0),) * 3] * len(p.col)
    scene(line, (.42, .46, .54), 400)
    shot("mouth-silhouettes", (0, 2.0, 32), (0, 1.8, 0), 32)
    row = []
    for i, n in enumerate(("CaveStalagmite", "CaveCrystal", "CaveIron", "CaveMushroomGlow", "CaveBones", "CaveStalactite")):
        size = 2.4 if n == "CaveMushroomGlow" else 1.0
        row.append(MODELS[n][0].moved(((i % 3) * 1.75 - 1.75, 1.75 if n == "CaveStalactite" else 0, (i // 3) * 1.7 - .8), 0, size))
        row.append(MODELS[n][1].moved(((i % 3) * 1.75 - 1.75, 1.75 if n == "CaveStalactite" else 0, (i // 3) * 1.7 - 9.8), 0, size))
    floor = Part()
    floor.poly([(-30, 0, -30), (-30, 0, 30), (30, 0, 30), (30, 0, -30)], (.10, .115, .17))
    scene(row + [floor], (.03, .05, .10), 40, .35)
    shot("props", (0, 2.1, 5.2), (0, .55, 0), 32)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    counts = {}
    for name, make in PROPS.items():
        export(name, [make(0), make(1)])
    caves = {n: b() for n, b in CAVES.items()}
    for i, (name, cave) in enumerate(caves.items()):
        mouth(name, cave, 50 + 7 * i, (1, -1, .4)[i])
        counts[name] = inside(name, cave)
    render(counts, caves, os.environ.get("CAVE_FEW"))
    print("\n".join(["==== report"] + REPORT))


main()
