"""The PC's finer herbs, blueberry bush, clay bank and crops: the plants part's own, same places, seeds and heights,
with rounded leaves in place of the folded points and saw teeth, round berries and fruit, and a smooth clay bank.

    tools/models/mac.sh fineherbs
"""
import math
import os
import sys

from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
PLANTS = os.path.join(HERE, "..", "plants")
sys.path[:0] = [PLANTS, os.path.join(HERE, "..", "people"), os.path.join(HERE, "..", "common"),
                os.path.join(HERE, "..", "..", "common")]
import finefur  # noqa: E402
import soft  # noqa: E402
from fine import rounder  # noqa: E402

ns = {"__file__": os.path.join(PLANTS, "build.py"), "__name__": "plants_build"}
source = open(ns["__file__"]).read().rstrip()
assert source.endswith("export()\npreviews()")
exec(compile(source[:-len("export()\npreviews()")], ns["__file__"], "exec"), ns)
TAU, UP, polar, rgba, mix, k = ns["TAU"], ns["UP"], ns["polar"], ns["rgba"], ns["mix"], ns["k"]
plain = {n: ns[n] for n in ("leaf", "octa", "stem", "to_object")}


def leaf(m, base, a, ln, w, rise, col, wind=(0.2, 0.6), droop=0.0, teeth=0, tipcol=None):
    """An oval leaf with a blunt point, bent along its midrib."""
    base = Vector(base)
    fw = polar(a, 1.0)
    side = Vector((-fw.y, fw.x, 0))
    tipcol = tipcol or k(col, 1.35)

    def spine(t):
        return base + fw * ln * t + UP * (rise * t - droop * t * t)

    middle = (wind[0] + wind[1]) / 2
    for s in (-1.0, 1.0):
        c = col if s < 0 else k(col, 1.18)
        near = spine(0.30) + side * s * w * 0.46 + UP * w * 0.14
        far = spine(0.70) + side * s * w * 0.40 + UP * w * 0.11
        if ln < 0.14:
            m.two([base, near, far, spine(1.0)], [rgba(c, wind[0]), rgba(c, middle), rgba(c, middle), rgba(tipcol, wind[1])])
            continue
        m.two([base, near, spine(0.5)], [rgba(c, wind[0]), rgba(c, middle), rgba(k(c, 0.9), middle)])
        m.two([spine(0.5), near, far], [rgba(k(c, 0.9), middle), rgba(c, middle), rgba(c, middle)])
        m.two([spine(0.5), far, spine(1.0)], [rgba(k(c, 0.9), middle), rgba(c, middle), rgba(tipcol, wind[1])])


def octa(m, c, r, col, wind=0.0, squash=1.0, sides=4):
    """A round berry or lump instead of two pyramids."""
    c = Vector(c)
    n = sides + 1
    m.group()
    levels = ((0.85, -0.5), (0.85, 0.5)) if r > 0.022 else ((1.0, 0.0),)
    rings = [[c + polar(i * TAU / n + 0.4, r * across, r * squash * high) for i in range(n)] for across, high in levels]
    top, bottom = c + UP * r * squash, c - UP * r * squash
    for i in range(n):
        j = (i + 1) % n
        middle = [([rings[0][i], rings[0][j], rings[1][j], rings[1][i]], 1.0)] if len(rings) > 1 else []
        for q, f in [([bottom, rings[0][j], rings[0][i]], 0.7), ([rings[-1][i], rings[-1][j], top], 1.22)] + middle:
            m.face(q, rgba(k(col, f), wind), sum(q, Vector()) / len(q) - c, True)


def stem(m, pts, radii, n, col, wind=(0.0, 0.0), smooth=True, tip=True):
    plain["stem"](m, pts, radii, n + 1, col, wind, smooth, tip)


NEW = {"leaf": leaf, "octa": octa, "stem": stem}


def to_object(m, name):
    ob = plain["to_object"](m, name)
    own = name.removeprefix("p_").split("_LOD")[0]
    if own == "ClayBank":
        if name.endswith("_LOD0"):
            rounder(ob)                     # the bank's facets swell into beds and lumps; the old points stay
        soft.smooth(ob, 80.0)
        finefur.soften(ob, 0.08)            # the beds keep their colours, the steps inside one go
    else:
        me = ob.data
        normals = [Vector(n.vector) for n in me.corner_normals]
        for p in me.polygons:
            if p.use_smooth:
                continue                    # stems and fruit keep their own roundness
            n = Vector(p.normal)
            if n.z < 0:
                n = -n
            for i in p.loop_indices:
                normals[i] = (n * 0.45 + UP * 0.55).normalized()
        me.normals_split_custom_set(normals)
    return ob


WANTED = ["HerbMint", "HerbYarrow", "BushBlueberry", "ClayBank"] + [name for _, name in ns["CROPS"]]
OURS = [(fn, name) for fn, name in ns["ALL"] if name in WANTED]
assert len(OURS) == len(WANTED)


def triangles(fn, name, lod, maker):
    ns["clear"]()
    return soft.count(maker(ns["build"](fn, name, lod), "%s_LOD%d" % (name, lod)))


OLD = {name: [triangles(fn, name, lod, plain["to_object"]) for lod in (0, 1)] for fn, name in OURS}
ns.update(NEW)
ns["to_object"] = to_object
ns["ALL"], ns["BIG"] = OURS, []
ns["export"]()
for fn, name in OURS:
    print("COUNT", name, "old", OLD[name], "new", [triangles(fn, name, lod, to_object) for lod in (0, 1)])

# pictures: herbs, bush and bank in front, the ripe crops behind
ns["clear"]()
bg, co = ns["setup"]()
ns["ground_mesh"](60)
by = {name: fn for fn, name in OURS}
for i, name in enumerate(("HerbMint", "HerbYarrow", "BushBlueberry", "ClayBank")):
    ns["put"](by[name], name, (-1.9, -1.0, 0.1, 1.9)[i], 0.0)
for i, name in enumerate(("CropCarrot3", "CropPotato3", "CropTomato3", "CropHerb3")):
    ns["put"](by[name], name, (i - 1.5) * 0.8, 1.6)
ns["shot"](co, bg, "preview-herbs.png", (0, -3.6, 2.0), (0, 0.5, 0.2), 45)
