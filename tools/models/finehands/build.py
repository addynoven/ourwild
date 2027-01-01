"""The PC's rounder arms and body: tools/models/hands as it is (same bones, grips and actions), with the nearest
level halved, rounded and shaded smooth. Into Resources/ModelsFine.
    tools/models/mac.sh finehands
The far levels are collapsed from the plain mesh, as today's are."""
import os

HERE = os.path.dirname(os.path.abspath(__file__))
HANDS = os.path.join(HERE, "..", "hands")
if not os.path.isdir(HANDS):
    raise SystemExit("no hands part beside this one (the file 'uses')")
code = open(os.path.join(HANDS, "build.py")).read()


def put(old, new):
    global code
    assert code.count(old) == 1, old
    code = code.replace(old, new)


put('    for ob in lods:\n        unstack.mesh(ob.data)',
    '    print("TRIS plain", name, triangles(lods[0]))\n    rounder(lods[0])\n    under(lods[0])\n    smooth(lods[0])\n'
    '    for ob in lods:\n        unstack.mesh(ob.data)')
# the measurements and pictures belong to today's build (the game's tables are written there)
put('measure(OUT, rig, actions)\nrender_all(OUT, rig, arms, body, actions)\n', '')
put('def triangles(ob):',
    'import sys as _s\n_s.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "people"))\n'
    'from fine import rounder, smooth  # noqa: E402\n\n\ndef triangles(ob):')
put('def make_lods(', 'def under(ob, most=24000):\n    """Halving overshoots the budget: collapsed back under it, which keeps the round shape."""\n'
    '    if triangles(ob) > most:\n        bpy.context.view_layer.objects.active = ob\n'
    '        mod = ob.modifiers.new("fine", "DECIMATE")\n        mod.ratio = most / triangles(ob)\n'
    '        bpy.ops.object.modifier_apply(modifier=mod.name)\n\n\ndef make_lods(')
exec(compile(code, os.path.join(HANDS, "build.py"), "exec"), {"__file__": os.path.join(HANDS, "build.py"), "__name__": "__main__"})
