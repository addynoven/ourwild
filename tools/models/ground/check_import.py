"""Re-imports FBX files and prints what survived: colour layer Col with its wind alpha,
material names, triangle counts. Run on the Mac by hand, never on this PC:
    blender --background --factory-startup --python check_import.py -- <file.fbx> ...
"""
import bpy
import sys

files = sys.argv[sys.argv.index("--") + 1:]
for path in files:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    print("FILE", path)
    for ob in bpy.data.objects:
        if ob.type != "MESH":
            continue
        me = ob.data
        cols = [a.name for a in me.color_attributes]
        alphas = []
        if "Col" in me.color_attributes:
            ca = me.color_attributes["Col"]
            alphas = [d.color[3] for d in ca.data]
        mats = [m.name if m else None for m in me.materials]
        tris = sum(max(0, len(p.vertices) - 2) for p in me.polygons)
        amin = min(alphas) if alphas else None
        amax = max(alphas) if alphas else None
        print("  OBJ", ob.name, "tris", tris, "colour layers", cols,
              "alpha", amin, amax, "materials", mats)
