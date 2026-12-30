"""Makes PlanBedroom.json and PlanPier.json from the real meshes and walks every step like the game would.
Plain Python: python3 -B tools/models/bedpier/walk.py"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kit
import bedroom
import pier

CELL = 0.08
MODELS = os.path.join(HERE, "../../../Assets/Wildbrush/Features/Scenery/Models/Resources/Models")
WALKER = {"eye": 1.65, "radius": 0.3, "maxStep": 0.42}
SPACE = "Unity axes, metres, origin of the cabin: x right, y up, z forward to the lake"
RULE = ("Ground is y=0. A floor or box more than maxStep above the feet and lower than the eye blocks. "
        "An entry with `step` belongs to that step only.")
F, D = bedroom.F, pier.D


def box(name, x0, x1, y0, y1, z0, z1, step=None):
    b = kit.box_of(name, (x0, x1, y0, y1, z0, z1))
    if step:
        b["step"] = step
    return b


def floor(name, x0, x1, z0, z1, y, step=None):
    f = {"name": name, "x0": x0, "x1": x1, "z0": z0, "z1": z1, "y": y}
    if step:
        f["step"] = step
    return f


def from_meshes(mod, step):
    mod.build_step(step, 0)
    return ([dict(b, step=step) for b in kit.blocks], [dict(l, step=step) for l in kit.lamps])


def station(name, kind, x, y, z, yaw, step, **more):
    return dict({"name": name, "kind": kind, "x": x, "y": round(y, 3), "z": z, "yaw": yaw, "step": step}, **more)


def sit(name, x, y, z, yaw, step):
    return {"name": name, "x": x, "y": round(y, 3), "z": z, "yaw": yaw, "step": step}


def bedroom_plan():
    top = 4.95
    plan = {"space": SPACE, "walker": WALKER, "rule": RULE,
            "floors": [floor("bedroom", -2.83, 2.83, -6.83, -3.03, F), floor("bedroom_door", -0.45, 0.45, -3.1, -2.75, F)],
            "walls": [box("bed_wall_left", -3.0, -2.83, F, 4.1, -7.0, -3.03), box("bed_wall_right", 2.83, 3.0, F, 4.1, -7.0, -3.03),
                      box("bed_wall_back", -3.0, 3.0, F, top, -7.0, -6.83),
                      box("bed_wall_front_left", -3.0, -0.45, F, top, -3.03, -2.8), box("bed_wall_front_right", 0.45, 3.0, F, top, -3.03, -2.8),
                      box("eave_left", -2.83, -1.75, 4.2, top, -6.83, -3.03), box("eave_right", 1.75, 2.83, 4.2, top, -6.83, -3.03)],
            "furniture": [], "lamps": [], "sit": [],
            "openings": [box("main_back_gable", -0.45, 0.45, F, 4.75, -3.03, -2.8)],
            "plugs": [box("CabinPlugLoft", -0.45, 0.45, F, 4.75, -3.03, -2.8)],
            "stations": []}
    for step in (1, 2, 3):
        furniture, lamps = from_meshes(bedroom, step)
        plan["furniture"] += furniture
        plan["lamps"] += lamps
        for name, x, z, yaw, lx, lz, ly in bedroom.sleepers(step):
            plan["stations"].append(station(name, "sleep", round(x, 3), F, z, yaw, step,
                                            lie={"x": lx, "y": round(ly, 3), "z": lz, "headX": lx, "headZ": round(lz - 0.78, 3)}))
    plan["sit"].append(sit("hanging_chair", 0.0, F + 0.65, -6.0, 0, 3))
    return plan


def pier_plan():
    plan = {"space": SPACE, "walker": WALKER, "rule": RULE, "floors": [
        floor("pier_walk", -0.72, 0.92, 6.8, 11.3, D, 1), floor("pier_platform", -1.45, 1.65, 11.3, 13.3, D, 1),
        floor("pier_walk", -0.85, 1.05, 6.8, 10.4, D, 2), floor("pier_platform", -2.35, 2.55, 10.4, 13.55, D, 2),
        floor("pier_walk", -0.95, 1.15, 6.8, 9.55, D, 3), floor("pier_platform", -3.0, 3.18, 9.55, 13.92, D, 3)],
        "walls": [], "furniture": [], "lamps": [], "sit": [],
        "openings": [box("deck_front", -1.0, 1.2, D, 2.6, 6.8, 6.81)], "plugs": [], "stations": []}
    for step in (1, 2, 3):
        furniture, lamps = from_meshes(pier, step)
        plan["furniture"] += furniture
        plan["lamps"] += lamps
        z, xs = pier.FISH[step]
        xs = xs if step != 2 else (-1.0, 0.3, 1.6)
        for i, x in enumerate(xs):
            plan["stations"].append(station("fish_%d" % (i + 1), "fish", x, D, z, 0, step))
    plan["sit"] += [sit("pier_bench", -0.86, D + 0.45, 12.15, 90, 1), sit("pier_bench", -1.73, D + 0.45, 11.7, 90, 2),
                    sit("pier_bench", -1.25, D + 0.45, 10.15, 0, 3), sit("hammock", -2.30, D + 0.55, 11.15, 0, 3)]
    return plan


def only(plan, step):
    return {k: ([e for e in v if e.get("step", step) == step] if isinstance(v, list) else v) for k, v in plan.items()}


def stand(plan, x, z, feet):
    w = plan["walker"]
    best = 0.0
    for f in plan["floors"]:
        if f["x0"] <= x <= f["x1"] and f["z0"] <= z <= f["z1"]:
            if f["y"] <= feet + w["maxStep"] + 1e-6:
                best = max(best, f["y"])
            elif f["y"] < feet + w["eye"]:
                return None
    if best < feet - 0.5:  # off the edge: nobody jumps into the lake or down the house
        return None
    for b in plan["walls"] + plan["furniture"]:
        if b["y1"] > best + w["maxStep"] and b["y0"] < best + w["eye"]:
            dx = x - min(max(x, b["x0"]), b["x1"])
            dz = z - min(max(z, b["z0"]), b["z1"])
            if math.hypot(dx, dz) < w["radius"] - 1e-6:
                return None
    return best


def walk(plan, start, feet):
    first = (round(start[0] / CELL), round(start[1] / CELL), feet)
    seen, todo = {first}, [first]
    while todo:
        i, k, y = todo.pop()
        for di, dk in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            a, b = i + di, k + dk
            if not (-60 <= a <= 60 and -100 <= b <= 200):
                continue
            h = stand(plan, a * CELL, b * CELL, y)
            if h is not None and (a, b, h) not in seen:
                seen.add((a, b, h))
                todo.append((a, b, h))
    return [(i * CELL, y, k * CELL) for i, k, y in seen]


ROOMS = {"Bedroom": (bedroom_plan, (0.0, -2.88), F), "Pier": (pier_plan, (0.1, 6.96), D)}


def main():
    lost = []
    for room, (make, start, feet) in ROOMS.items():
        plan = make()
        for step in (1, 2, 3):
            places = walk(only(plan, step), start, feet)
            goals = [s for s in plan["stations"] if s["step"] == step]
            miss = [s["name"] for s in goals if not any(math.hypot(x - s["x"], z - s["z"]) < 0.2 for x, _, z in places)]
            print("%s step %d: places %d, stations %d, cannot reach %s" % (room, step, len(places), len(goals), miss))
            lost += miss
        with open(os.path.join(MODELS, "Plan%s.json" % room), "w") as out:
            json.dump(plan, out, indent=1)
            out.write("\n")
    return 1 if lost else 0


if __name__ == "__main__":
    sys.exit(main())
