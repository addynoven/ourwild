"""Writes Plan<Cave>.json from shape.py and walks it like the game would. No Blender:
    python3 -B tools/models/cave/plan.py [-v] [CaveSmall ...]"""
import json
import math
import os
import sys
from collections import deque

import numpy as np

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from shape import CAVES, FRONT, HOLE

OUT = os.path.join(HERE, "../../../Assets/Wildbrush/Features/Scenery/Models/Resources/Models")
STEP, RADIUS, UP, HEAD = 0.5, 0.3, 0.42, 1.75


def heights(cave, step):
    lo, hi = cave.box()
    x0, z0 = math.floor(lo[0] * 2) / 2, math.floor(lo[2] * 2) / 2
    xs, zs = np.arange(x0, hi[0] + step, step), np.arange(z0, FRONT + step / 2, step)
    x, z = np.meshgrid(xs, zs)
    floor, _, _, _ = cave.ground(x, z)
    top = cave.ceiling(x, z, floor)
    top[cave.blocked(x, z)] = np.nan
    return xs, zs, floor, top


def standing(cave, xs, zs, floor, top):
    """Where a body of radius 0.3 fits and is not under water."""
    x, z = np.meshgrid(xs, zs)
    ok = (top - floor >= HEAD) & ~cave.blocked(x, z, RADIUS)
    if cave.water:
        ok &= floor > cave.water["y"] - 0.35
    for a in np.linspace(0, 2 * math.pi, 9)[:-1]:
        for h in (0.5, 1.0, 1.45):
            at = np.nonzero(ok)
            ok[at] = cave.rock(x[at] + RADIUS * math.cos(a), floor[at] + h, z[at] + RADIUS * math.sin(a)) < 0
    return ok


def reach(ok, floor, start):
    seen = np.zeros(ok.shape, bool)
    seen[start] = True
    todo = deque([start])
    while todo:
        k, i = todo.popleft()
        for a, b in ((k + 1, i), (k - 1, i), (k, i + 1), (k, i - 1)):
            if 0 <= a < ok.shape[0] and 0 <= b < ok.shape[1] and ok[a, b] and not seen[a, b] and abs(floor[a, b] - floor[k, i]) <= UP:
                seen[a, b] = True
                todo.append((a, b))
    return seen


def make(name, build):
    cave = build()
    good = True
    for step in (0.125, STEP):        # finely, and on the very grid the game gets
        xs, zs, floor, top = heights(cave, step)
        ok = standing(cave, xs, zs, floor, top) if step < STEP else (top - floor >= HEAD) & ((floor > cave.water["y"] - .35) if cave.water else True)
        start = (int(np.argmin(np.abs(zs - 0))), int(np.argmin(np.abs(xs))))
        assert ok[start], name + ": the threshold is blocked"
        seen = reach(ok, floor, start)
        gx, gz = np.meshgrid(xs, zs)
        far = []
        for n, (kind, x, z) in enumerate(cave.spots):
            away = np.where(seen, np.hypot(gx - x, gz - z), 99)
            d = away.min()
            if step < STEP and .2 < d < 1.3:        # a spot stands where one can really go
                k = np.unravel_index(np.argmin(away), away.shape)
                cave.spots[n] = (kind, round(float(gx[k]), 2), round(float(gz[k]), 2))
                d = 0
            if d > (0.45 if step < STEP else 0.75):
                far.append((kind, x, z, round(float(d), 2)))
        print("%s step %.3f: %d places, %.0f m2 walkable, not reached: %s" % (name, step, seen.sum(), seen.sum() * step * step, far))
        good &= not far
        if step < STEP and "-v" in sys.argv:
            for k in range(len(zs) - 1, -1, -5):
                print("%6.1f " % zs[k] + "".join("#" if np.isnan(top[k, i]) else "." if seen[k, i] else "o" if ok[k, i] else "~" for i in range(0, len(xs), 2)))
    steep = 0
    for axis in (0, 1):
        d = np.abs(np.diff(floor, axis=axis))
        both = ~np.isnan(top[1:] if axis == 0 else top[:, 1:]) & ~np.isnan(top[:-1] if axis == 0 else top[:, :-1])
        steep = max(steep, d[both].max())
    z = np.meshgrid(xs, zs)[1]
    print("   steepest %.2f m on 0.5 m, highest ceiling behind 8 m %.2f, tallest place %.1f m" % (
        steep, np.nanmax(np.where(z <= -8, top, np.nan)), np.nanmax(np.where(z <= -8, top - floor, np.nan))))
    num = lambda v: None if np.isnan(v) else round(float(v), 2)
    rock = np.isnan(top)
    spots = []
    centre = [(v.c[0], v.c[1]) for v in cave.volumes if hasattr(v, "c")]
    for kind, sx, sz in cave.spots:
        cx, cz = min(centre, key=lambda c: math.hypot(c[0] - sx, c[1] - sz))
        spots.append(dict(kind=kind, x=sx, y=round(float(cave.ground(sx, sz)[0]), 2), z=sz, yaw=round(math.degrees(math.atan2(cx - sx, cz - sz)) % 360)))
    plan = dict(hole=HOLE, grid=dict(x0=float(xs[0]), z0=float(zs[0]), step=STEP, nx=len(xs), nz=len(zs),
                                     floor=[None if r else num(v) for r, v in zip(rock.ravel(), floor.ravel())], ceiling=[num(v) for v in top.ravel()]),
                glows=[dict(x=x, y=y, z=z_, r=c[0], g=c[1], b=c[2], radius=r) for x, y, z_, c, r in cave.lights()], spots=spots)
    if cave.water:
        plan["water"] = cave.water
    with open(os.path.join(OUT, "Plan%s.json" % name), "w") as out:
        json.dump(plan, out, separators=(",", ":"))
        out.write("\n")
    return good


if __name__ == "__main__":
    only = [a for a in sys.argv[1:] if a in CAVES] or list(CAVES)
    fine = [make(n, CAVES[n]) for n in only]
    sys.exit(0 if all(fine) else 1)
