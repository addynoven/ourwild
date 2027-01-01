"""The PC's finer piers (Pier1..3): today's planks, piles and things with every sharp edge struck off. The walk plan
is today's and the deck stands where it stood.

    tools/models/mac.sh finepier
"""
import math
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
BEDPIER = os.path.join(HERE, "..", "bedpier")
sys.path[:0] = [BEDPIER, os.path.join(HERE, "..", "common"), os.path.join(HERE, "..", "..", "common")]
sys.dont_write_bytecode = True
import soft  # noqa: E402

# bedpier/build.py without its run lines, allowed more triangles
ns = {"__file__": os.path.join(BEDPIER, "build.py"), "__name__": "bedpier_build"}
source = open(ns["__file__"]).read()
source = source[:source.rindex("\nexport()\n")]
assert source.count("(16000, 5000)") == 1
source = source.replace("(16000, 5000)", "(60000, 5000)")
exec(compile(source, ns["__file__"], "exec"), ns)

to_object = ns["to_object"]


def worn(model, name):
    ob = to_object(model, name)
    if not name.endswith("_LOD1"):          # far away the plain blocks do
        mod = ob.modifiers.new("worn", "BEVEL")
        mod.width, mod.segments, mod.limit_method, mod.angle_limit = 0.012, 1, "ANGLE", math.radians(40)
        mod.use_clamp_overlap = False
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier=mod.name)
    soft.smooth(ob, 65.0)
    return ob


ns["to_object"] = worn
for name in [n for n in ns["BUILDERS"] if not n.startswith("Pier")]:
    del ns["BUILDERS"][name]
del ns["walking"].ROOMS["Bedroom"]
ns["export"]()
ns["check"]()

sc = bpy.context.scene
engines = [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
sc.eevee.taa_render_samples = 16
sc.render.resolution_x, sc.render.resolution_y = 1280, 720
sc.view_settings.view_transform = "Standard"
plan = ns["walking"].pier_plan()
ns["scene"]([(ns["cabin_shell"], "cabinshell"), (ns["cabin_deck"], "cabindeck"), (lambda lod: ns["pier"].build_step(3, lod), "pier")])
ns["scenery"]()
ns["evening"](ns["walking"].only(plan, 3)["lamps"], 14)
ns["shot"]("pier3-near", (7.0, 3.6, 16.6), (-0.3, 0.9, 10.8), 34)
ns["shot"]("pier3-deck", (0.3, 2.3, 6.4), (-0.3, 0.9, 12.0), 20)
