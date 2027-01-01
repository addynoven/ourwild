"""The PC's finer kitchen, bedroom, reading corner, greenhouse and workshop: their own scripts, built with the
cabin's fine kit (rounded timbers with grain, round turned things, soft cushions). Same names and places; the
walking plans are not touched. Into Resources/ModelsFine.
    tools/models/mac.sh finerooms
All their geo.py are the cabin's plain one, so the cabin's, which can be fine, stands in for them."""
import importlib.util
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
UP = os.path.join(HERE, "..")
OUT = sys.argv[sys.argv.index("--") + 1]
sys.dont_write_bytecode = True

# near triangles: a room is its shell and one step, together under 60k
BUDGET = {"Shell": 26000, "Plug": 3000, "step": 30000}
ROOMS = {"kitchen": ("Kitchen",), "bedpier": ("Bedroom",), "greenread": ("Greenhouse", "Reading"), "workshop": ("Workshop",)}


def module(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    made = importlib.util.module_from_spec(spec)
    sys.modules[name] = made
    spec.loader.exec_module(made)
    return made


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def room(folder, names):
    at = os.path.join(UP, folder)
    had = set(sys.modules)
    finer = module("fine", os.path.join(UP, "cabin", "fine.py"))
    geo = module("geo", os.path.join(UP, "cabin", "geo.py"))
    sys.path.insert(0, at)
    code = open(os.path.join(at, "build.py")).read()
    # only the script's definitions: it writes today's files and pictures when run to its end
    code = code[:code.index("\nexport()\n")] if "\nexport()\n" in code else code[:code.index("\nbuild_room(")]
    # a colour per corner where the fine kit gives one; the bedroom's colours carry a fourth number
    for old, alpha in (("data.extend((col[0], col[1], col[2], 0.0) * poly.loop_total)", "0.0"),
                       ("data.extend((col[0], col[1], col[2], col[3] if len(col) > 3 else 0.0) * poly.loop_total)", "c[3] if len(c) > 3 else 0.0")):
        if old in code:
            code = code.replace(old, "data.extend(x for c in (col if isinstance(col, list) else [col] * poly.loop_total) for x in (c[0], c[1], c[2], %s))" % alpha)
            break
    else:
        raise SystemExit(folder + ": how it writes colours is not known")
    kit = {"__file__": os.path.join(at, "build.py"), "__name__": folder}
    exec(compile(code, kit["__file__"], "exec"), kit)
    soften = module("cabin_build_part", os.path.join(HERE, "soften.py")).soften
    for name, build in sorted(kit["BUILDERS"].items()):
        if not name.startswith(names):
            continue
        budget = BUDGET["Shell" if "Shell" in name else "Plug" if "Plug" in name else "step"]
        for level in (0, 1, 2, 3):
            kit["clear"]()
            finer.LEVEL, geo.FINE = level, True
            model = build(0)
            geo.FINE = False
            near = kit["to_object"](model, name + "_LOD0")
            if tris(near) <= budget:
                break
        soften(near)
        far = kit["to_object"](build(1), name + "_LOD1")
        for o in (near, far):
            o.select_set(True)
        path = os.path.join(OUT, name + ".fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                                 colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
        print("MODEL %s new %d budget %d level %d far %d" % (name, tris(near), budget, level, tris(far)))
        compare(name, path)
    sys.path.remove(at)
    for name in set(sys.modules) - had:
        if not name.startswith(("bpy", "io_", "mathutils", "bmesh", "addon")):
            del sys.modules[name]


def bounds(path):
    kit_objects = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
    new = [o for o in bpy.data.objects if o not in kit_objects]
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ v.co for o in new if "_LOD0" in o.name for v in o.data.vertices]
    names = sorted(o.name.split(".")[0] for o in new)
    for o in new:
        bpy.data.objects.remove(o)
    return names, [f(p[i] for p in pts) for f in (min, max) for i in range(3)]


def compare(name, path):
    """The same objects, filling the same space as today's."""
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    names, want = bounds(os.path.join(HERE, "..", "in", name + ".fbx"))
    again, got = bounds(path)
    worst = max(abs(a - b) for a, b in zip(want, got))
    print("BOUNDS", name, "same names" if names == again else "NAMES %s %s" % (names, again), "off %.3f" % worst)


for folder, names in ROOMS.items():
    room(folder, names)

# old on the left, new on the right, as the held things are shown
code = open(os.path.join(UP, "finethings", "build.py")).read()
kit = {"__file__": os.path.join(UP, "finethings", "build.py"), "__name__": "shown"}
exec(compile(code[:code.index("\nnames = open")], kit["__file__"], "exec"), kit)
kit["preview"](["Kitchen3", "KitchenShell", "Bedroom3", "Reading3", "Greenhouse3", "Workshop3"])
