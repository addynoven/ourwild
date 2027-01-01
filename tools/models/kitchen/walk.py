"""Makes the kitchen's plan, walks it like the game would at every step and writes PlanKitchen.json.
Plain Python: python3 -B tools/models/kitchen/walk.py  (build.py writes the same file)."""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
CELL = 0.08
WALKER = {"eye": 1.65, "radius": 0.3, "maxStep": 0.42}
PLAN_FILE = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                         "../../../Assets/Wildbrush/Features/Scenery/Models/Resources/Models/PlanKitchen.json")


def box(name, x0, x1, y0, y1, z0, z1):
    return {"name": name, "x0": x0, "x1": x1, "y0": y0, "y1": y1, "z0": z0, "z1": z1}


def floor(name, x0, x1, z0, z1, y):
    return {"name": name, "x0": x0, "x1": x1, "z0": z0, "z1": z1, "y": y}


def make_plan():
    from steps import plan_of
    plan = {
        "space": "Unity axes, metres, origin of the cabin: x right, y up, z forward to the lake",
        "walker": WALKER,
        "rule": "Ground is y=0. A floor or box more than maxStep above the feet and lower than the eye blocks.",
        "floors": [
            floor("kitchen", -3.80, 0.80, -6.75, -3.03, 0.6),
            floor("doorway_main", -1.95, -1.0, -3.10, -2.75, 0.6),
            floor("doorway_left", -4.05, -3.75, -5.50, -4.55, 0.6),
            floor("doorway_right", 0.75, 1.05, -5.50, -4.55, 0.6),
        ],
        "walls": [
            box("kitchen_wall_back", -4.0, 1.0, 0.0, 2.85, -7.0, -6.75),
            box("kitchen_wall_left_back", -4.0, -3.80, 0.0, 2.85, -6.75, -5.50),
            box("kitchen_wall_left_front", -4.0, -3.80, 0.0, 2.85, -4.55, -3.03),
            box("kitchen_wall_right_back", 0.80, 1.0, 0.0, 2.85, -6.75, -5.50),
            box("kitchen_wall_right_front", 0.80, 1.0, 0.0, 2.85, -4.55, -3.03),
        ],
        "furniture": [], "lamps": [], "sit": [], "stations": [],
        "openings": [
            box("to_main", -1.95, -1.0, 0.6, 2.7, -3.03, -2.80),
            box("to_greenhouse", -4.0, -3.80, 0.6, 2.7, -5.50, -4.55),
            box("to_workshop", 0.80, 1.0, 0.6, 2.7, -5.50, -4.55),
        ],
        "plugs": [
            dict(box("KitchenPlugLeft", -4.0, -3.80, 0.6, 2.7, -5.50, -4.55), model="KitchenPlugLeft"),
            dict(box("KitchenPlugRight", 0.80, 1.0, 0.6, 2.7, -5.50, -4.55), model="KitchenPlugRight"),
        ],
    }
    for step in (1, 2, 3):
        for key, items in plan_of(step).items():
            plan[key].extend(items)
    return plan


def stand(plan, step, x, z, feet, plugged):
    best = 0.0
    for f in plan["floors"]:
        if f["x0"] <= x <= f["x1"] and f["z0"] <= z <= f["z1"]:
            if f["y"] <= feet + WALKER["maxStep"] + 1e-6:
                best = max(best, f["y"])
            elif f["y"] < feet + WALKER["eye"]:
                return None
    solid = plan["walls"] + [b for b in plan["furniture"] if b.get("step", step) == step] + (plan["plugs"] if plugged else [])
    for b in solid:
        if b["y1"] > best + WALKER["maxStep"] and b["y0"] < best + WALKER["eye"]:
            dx = x - min(max(x, b["x0"]), b["x1"])
            dz = z - min(max(z, b["z0"]), b["z1"])
            if math.hypot(dx, dz) < WALKER["radius"] - 1e-6:
                return None
    return best


def walk(plan, step, plugged=False, start=(-1.47, -3.0)):
    """Every place on the kitchen floor reachable from the door to the main room, as (x, y, z)."""
    first = (round(start[0] / CELL), round(start[1] / CELL), 0.6)
    seen, todo = {first}, [first]
    while todo:
        i, k, y = todo.pop()
        for di, dk in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            a, b = i + di, k + dk
            if not (-52 <= a <= 14 and -90 <= b <= -36):
                continue
            h = stand(plan, step, a * CELL, b * CELL, y, plugged)
            if h is None or h < 0.5:
                continue
            state = (a, b, round(h, 3))
            if state not in seen:
                seen.add(state)
                todo.append(state)
    return [(i * CELL, y, k * CELL) for i, k, y in seen]


def missed(plan, step):
    goals = {s["name"]: (s["x"], s["z"]) for s in plan["stations"] if s["step"] == step}
    goals.update(left_door=(-3.72, -5.02), right_door=(0.72, -5.02))
    for s in plan["sit"]:
        if s["step"] == step:  # one has to get near a seat, not onto it
            goals[s["name"]] = (s["x"], s["z"])
    places = walk(plan, step)
    reach = lambda n: 1.35 if n.startswith(("bench", "chair")) else 0.35  # a bench behind a table
    return [n for n, (x, z) in goals.items() if not any(math.hypot(px - x, pz - z) < reach(n) for px, _, pz in places)]


def write(plan):
    with open(PLAN_FILE, "w") as out:
        json.dump(plan, out, indent=1)
        out.write("\n")


def main():
    plan = make_plan()
    lost = {step: missed(plan, step) for step in (1, 2, 3)}
    for step in (1, 2, 3):
        print("step", step, "places", len(walk(plan, step)), "plugged", len(walk(plan, step, True)), "missed", lost[step])
    write(plan)
    from shell import build_shell, build_plug_left, build_plug_right
    from steps import build_step
    for name, build in (("shell", build_shell), ("plugL", build_plug_left), ("plugR", build_plug_right),
                        ("k1", lambda l: build_step(1, l)), ("k2", lambda l: build_step(2, l)), ("k3", lambda l: build_step(3, l))):
        print(name, build(0).tris(), build(1).tris())
    return 1 if any(lost.values()) else 0


if __name__ == "__main__":
    sys.exit(main())
