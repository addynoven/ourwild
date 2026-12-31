"""Walks the plan like the game would and writes plan.json. Plain Python: python3 -B tools/models/cabin/walk.py"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
CELL = 0.08


def stand(plan, x, z, feet, radius=None):
    """The floor height a walker whose feet are at `feet` gets at (x, z), or None when it cannot be there."""
    w = plan["walker"]
    radius = radius or w["radius"]
    best = 0.0
    for f in plan["floors"]:
        if f["x0"] <= x <= f["x1"] and f["z0"] <= z <= f["z1"]:
            if f["y"] <= feet + w["maxStep"] + 1e-6:
                best = max(best, f["y"])
            elif f["y"] < feet + w["eye"]:
                return None
    for b in plan["walls"] + plan["furniture"] + plan.get("plugs", []):
        if b["y1"] > best + w["maxStep"] and b["y0"] < best + w["eye"]:
            dx = x - min(max(x, b["x0"]), b["x1"])
            dz = z - min(max(z, b["z0"]), b["z1"])
            if math.hypot(dx, dz) < radius - 1e-6:
                return None
    return best


def walk(plan, start=(4.72, -0.8), radius=None, feet=0.0):
    """Every place reachable from the ground beside the deck steps, as (x, y, z)."""
    first = (round(start[0] / CELL), round(start[1] / CELL), feet)
    seen, todo = {first}, [first]
    while todo:
        i, k, y = todo.pop()
        for di, dk in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            a, b = i + di, k + dk
            if not (-80 <= a <= 90 and -60 <= b <= 100):
                continue
            h = stand(plan, a * CELL, b * CELL, y, radius)
            if h is None:
                continue
            state = (a, b, round(h, 3))
            if state not in seen:
                seen.add(state)
                todo.append(state)
    return [(i * CELL, y, k * CELL) for i, k, y in seen]


GOALS = {  # name: x, floor y, z; reached within 0.35 m
    "doorway": (3.7, 0.6, 1.95), "front_deck": (0.0, 0.56, 5.0), "stove": (-2.3, 0.6, 1.25),
    "sofa_front": (-1.2, 0.6, 0.8), "window": (1.2, 0.6, 2.4), "desk_chair": (-2.4, 0.6, 1.7),
    "kitchen": (1.8, 0.6, -1.7), "back_bay": (-1.2, 0.6, -2.2), "alcove_left": (-2.55, 0.6, -1.6),
    "alcove_right": (2.55, 0.6, -1.1), "loft": (0.0, 2.9, -0.5), "loft_left": (-1.3, 2.9, -1.7),
    "loft_right": (1.3, 2.9, -1.7), "bench_front": (-2.6, 0.56, 4.55),
}
# Where two walkers must get past each other: the same walk with room for both.
PASS = ["window", "kitchen", "back_bay"]
PASS_FROM = (1.1, 0.3)


def missed(plan, places):
    return [n for n, (x, y, z) in GOALS.items()
            if not any(abs(py - y) < 0.01 and math.hypot(px - x, pz - z) < 0.35 for px, py, pz in places)]


def main():
    from room import build_room, plan as make
    from shell import build_shell, build_deck, build_door
    room = build_room(0)
    plan = make()
    places = walk(plan)
    lost = missed(plan, places)
    wide = walk(plan, PASS_FROM, 0.6, 0.6)
    narrow = [n for n in missed(plan, wide) if n in PASS]
    print("two abreast: places", len(wide), "cannot reach:", narrow)
    here = os.path.dirname(os.path.abspath(__file__))
    for path in (os.path.join(here, "plan.json"), os.path.join(here, "../../../Assets/Wildbrush/Features/Scenery/Models/Resources/Models/CabinPlan.json")):
        with open(path, "w") as out:
            json.dump(plan, out, indent=1)
            out.write("\n")
    # plugs keep walkers in; without them each opening lets one through
    beyond = {"kitchen": (-1.47, 0.6, -3.15), "reading": (-4.15, 0.6, -0.08), "bedroom": (0.0, 2.9, -3.15)}
    for name, shut, unplugged in (("shut", places, False), ("open", walk(dict(plan, plugs=[])), True)):
        for room, (x, y, z) in beyond.items():
            through = any(math.hypot(px - x, pz - z) < 0.2 and abs(py - y) < 0.7 and (abs(py - y) < 0.01 or unplugged) for px, py, pz in shut)
            if through != unplugged:
                lost.append(name + " " + room)
    from shell import build_plug, PLUG_NAMES
    wall = {f[1] for f in build_shell(0).faces}
    for room in PLUG_NAMES:
        _, _, u0, u1, v0, v1 = next(o for o in __import__("shell").OPENINGS if o[0] == room)
        own = [f for f in build_plug(room).faces if all(-3.02 < p[2] < -2.79 or -4.02 < p[0] < -3.79 for p in f[0])]
        other = {f[1] for f in own} - wall
        if other:
            lost.append("%s plug has %d colours the wall has not" % (room, len(other)))
    print("places", len(places), "missed goals:", lost)
    from places import PLACES, build_place, build_stool
    for name in PLACES:
        print(name, build_place(name, 0).tris(), build_place(name, 1).tris(),
              "size", [round(max(p[i] for f in build_place(name).faces for p in f[0]) - min(p[i] for f in build_place(name).faces for p in f[0]), 3) for i in range(3)])
    print("stool", build_stool(0).tris(), build_stool(1).tris())
    for lod in (0, 1):
        print("LOD%d" % lod, "shell", build_shell(lod).tris(), "deck", build_deck(lod).tris(),
              "door", build_door(lod).tris(), "room", build_room(lod).tris())
    return 1 if lost else 0


if __name__ == "__main__":
    sys.exit(main())
