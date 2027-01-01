"""The PC's finer bear: as tools/models/fineanimals, on the bear's own build (it has its own copies of the
animal helpers, so it cannot share a run with the others).

    tools/models/mac.sh finebear
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
BEAR = os.path.join(HERE, "..", "bear")
sys.path[:0] = [BEAR, os.path.join(HERE, "..", "common"), os.path.join(HERE, "..", "..", "common")]
sys.dont_write_bytecode = True

# bear/build.py without its run line
ns = {"__file__": os.path.join(BEAR, "build.py"), "__name__": "bear_build"}
source = open(ns["__file__"]).read().rstrip()
assert source.endswith("\nbuild(bear.BEAR)")
exec(compile(source[:-len("build(bear.BEAR)")], ns["__file__"], "exec"), ns)

import finefur  # noqa: E402

shape, export = ns["shape"], ns["export"]
finish = shape.finish
shape.finish = lambda ob, angle=34.0: finish(ob, angle=75.0)


def furred(name, rig, meshes, made):
    count = finefur.tufts(meshes[0], 0.07, most=1100)
    print(f"FINE {name} tufts={count} tris={[finefur.tris(m) for m in meshes]}")
    assert finefur.tris(meshes[0]) <= 15000
    export(name, rig, meshes, made)


ns["export"], ns["LODS"] = furred, (11500, 3400, 550)
ns["build"](ns["bear"].BEAR)
