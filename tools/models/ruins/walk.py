"""Walks each plan like the game would (from cabin/walk.py) and writes Plan<Name>.json.
Plain Python: python3 -B tools/models/ruins/walk.py"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
CELL = 0.08
WALKER = {"eye": 1.65, "radius": 0.3, "maxStep": 0.42}


def stand(plan, x, z, feet):
    """The floor a walker with feet at `feet` gets at (x, z), or None. The ground is y=0 outside `hole`; nobody jumps down."""
    h = plan.get("hole")
    heights = [] if h and h["x0"] <= x <= h["x1"] and h["z0"] <= z <= h["z1"] else [0.0]
    heights += [f["y"] for f in plan["floors"] if f["x0"] <= x <= f["x1"] and f["z0"] <= z <= f["z1"]]
    reach = [y for y in heights if y <= feet + WALKER["maxStep"] + 1e-6]
    if not reach:
        return None
    best = max(reach)
    if feet - best > 0.7 or any(best + WALKER["maxStep"] < y < best + WALKER["eye"] for y in heights):
        return None
    for b in plan["walls"] + plan["furniture"]:
        if b["y1"] > best + WALKER["maxStep"] and b["y0"] < best + WALKER["eye"]:
            dx = x - min(max(x, b["x0"]), b["x1"])
            dz = z - min(max(z, b["z0"]), b["z1"])
            if math.hypot(dx, dz) < WALKER["radius"] - 1e-6:
                return None
    return best


def walk(plan, start):
    first = (round(start[0] / CELL), round(start[1] / CELL), 0.0)
    seen, todo = {first}, [first]
    while todo:
        i, k, y = todo.pop()
        for di, dk in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            a, b = i + di, k + dk
            if not (-110 <= a <= 110 and -110 <= b <= 110):
                continue
            h = stand(plan, a * CELL, b * CELL, y)
            if h is None:
                continue
            state = (a, b, round(h, 3))
            if state not in seen:
                seen.add(state)
                todo.append(state)
    return [(i * CELL, y, k * CELL) for i, k, y in seen]


START = {"RuinChapel": (0.0, 8.0), "RuinHouse": (0.1, 5.0), "RadioTower": (-0.5, -4.0), "BridgeSmall": (0.0, -5.5)}


def check(name, plan):
    """Every spot must be reached from outside."""
    places = walk(plan, START[name])
    lost = [s for s in plan["spots"]
            if not any(abs(y - s["y"]) < 0.06 and math.hypot(x - s["x"], z - s["z"]) < 0.45 for x, y, z in places)]
    print("WALK %-12s places %6d, highest %.2f lowest %.2f, spots not reached: %s" %
          (name, len(places), max(p[1] for p in places), min(p[1] for p in places), lost))
    return places, lost


def write(out):
    from places import PLANS
    bad = []
    for name, make in PLANS.items():
        plan = {"space": "Unity axes, metres, origin of %s; ground y=0 except inside `hole`" % name, "walker": WALKER}
        plan.update(make())
        _, lost = check(name, plan)
        if name == "BridgeSmall" and not any(z > 4.2 for _, _, z in walk(plan, START[name])):
            lost.append("far bank")
        bad += [(name, lost)] if lost else []
        with open(os.path.join(out, "Plan%s.json" % name), "w") as f:
            json.dump(plan, f, indent=1)
            f.write("\n")
    return bad


if __name__ == "__main__":
    # mac.sh brings back only .fbx and .png, so the plans are written here
    sys.exit(1 if write(os.path.join(HERE, "../../../Assets/Wildbrush/Features/Scenery/Models/Resources/Models")) else 0)
