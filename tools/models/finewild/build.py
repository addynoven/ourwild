"""The PC's finer birds and fish: today's shapes, bones and movements on a rounder, smooth surface.

    tools/models/mac.sh finewild
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
WILD = os.path.join(HERE, "..", "birdsfish")
sys.path[:0] = [WILD, os.path.join(HERE, "..", "people"), os.path.join(HERE, "..", "common"),
                os.path.join(HERE, "..", "..", "common")]
sys.dont_write_bytecode = True

import finefur  # noqa: E402
import kit  # noqa: E402
from fine import rounder  # noqa: E402  (the friends' rounding: old points stay, new ones lie on the curve)

export = kit.export


def rounded(out, name, rig, meshes):
    for ob, limit in zip(meshes, (15000, 5000)):
        before = finefur.tris(ob)
        if before * 4 <= limit:
            rounder(ob)
        finefur.smooth(ob)
        finefur.soften(ob)
        print(f"FINE {name} {ob.name} {before} -> {finefur.tris(ob)}")
    export(out, name, rig, meshes)


kit.export = rounded

# birdsfish/build.py as it is: it builds the fish and then the birds
path = os.path.join(WILD, "build.py")
exec(compile(open(path).read(), path, "exec"), {"__file__": path, "__name__": "birdsfish_build"})
