"""The PC's finer fox, deer, stag and rabbit: today's shapes, bones and movements, cut from the same skin
with about twice the triangles, smooth, and with fur at the outline. At most 15k triangles near by.

    tools/models/mac.sh fineanimals
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PARTS = [os.path.join(HERE, "..", p) for p in ("fox", "deer", "rabbit", "common")]
sys.path[:0] = PARTS + [os.path.join(HERE, "..", "..", "common")]
sys.dont_write_bytecode = True

import animal_build  # noqa: E402
import animal_shape as shape  # noqa: E402
import finefur  # noqa: E402

FUR = {"Fox": 0.045, "Deer": 0.028, "Stag": 0.03, "Rabbit": 0.022}

finish = shape.finish
shape.finish = lambda ob, angle=34.0: finish(ob, 75.0)


def furred(export):
    def run(name, rig, meshes, *rest):
        made = finefur.tufts(meshes[0], FUR[name])
        print(f"FINE {name} tufts={made} tris={[finefur.tris(m) for m in meshes]}")
        assert finefur.tris(meshes[0]) <= 15000
        export(name, rig, meshes, *rest)
    return run


animal_build.export = furred(animal_build.export)

import deer  # noqa: E402
import fox  # noqa: E402
import rabbit  # noqa: E402

animal_build.run(fox, (fox.FOX,), (8600, 2400, 400))
animal_build.run(deer, (deer.DOE, deer.stag_spec()), (11000, 3000, 500))
animal_build.run(rabbit, (rabbit.RABBIT,), (6500, 1600, 250))

