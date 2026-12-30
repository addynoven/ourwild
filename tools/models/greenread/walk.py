"""Writes PlanGreenhouse.json and PlanReading.json and walks every step of them. No Blender:
    python3 -B tools/models/greenread/walk.py"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import green
import reading

CELL = 0.05
ROOMS = {"Greenhouse": (green, (-3.85, -5.02)), "Reading": (reading, (-3.85, -0.08))}
MODELS = os.path.join(HERE, "../../../Assets/Wildbrush/Features/Scenery/Models/Resources/Models")


def stand(plan, x, z, feet):
    w = plan["walker"]
    best = None
    for f in plan["floors"]:
        if f["x0"] <= x <= f["x1"] and f["z0"] <= z <= f["z1"] and f["y"] <= feet + w["maxStep"]:
            best = max(best or 0.0, f["y"])
    if best is None:
        return None
    for b in plan["walls"] + plan["furniture"]:
        if b["y1"] > best + w["maxStep"] and b["y0"] < best + w["eye"]:
            if math.hypot(x - min(max(x, b["x0"]), b["x1"]), z - min(max(z, b["z0"]), b["z1"])) < w["radius"] - 1e-6:
                return None
    return best


def walk(plan, start):
    first = (round(start[0] / CELL), round(start[1] / CELL))
    seen, todo = {first}, [first]
    while todo:
        i, k = todo.pop()
        for a, b in ((i + 1, k), (i - 1, k), (i, k + 1), (i, k - 1)):
            if (a, b) not in seen and stand(plan, a * CELL, b * CELL, 0.6) is not None:
                seen.add((a, b))
                todo.append((a, b))
    return [(i * CELL, 0.6, k * CELL) for i, k in seen]


def at_step(plan, step):
    return dict(plan, **{k: [e for e in plan[k] if e.get("step", step) == step] for k in ("floors", "walls", "furniture", "lamps", "sit", "stations")})


def main():
    os.makedirs(MODELS, exist_ok=True)
    bad = 0
    for name, (room, start) in ROOMS.items():
        plan = room.plan()
        with open(os.path.join(MODELS, "Plan%s.json" % name), "w") as out:
            json.dump(plan, out, indent=1)
            out.write("\n")
        for step in (1, 2, 3):
            now = at_step(plan, step)
            places = walk(now, start)
            lost = [s["name"] for s in now["stations"] if not any(math.hypot(x - s["x"], z - s["z"]) < 0.15 for x, _, z in places)]
            seats = [s["name"] for s in now["sit"] if not any(math.hypot(x - s["x"], z - s["z"]) < 0.9 for x, _, z in places)]
            print(name, step, "places", len(places), "stations", len(now["stations"]), "lost", lost, "seats out of reach", seats)
            bad += len(lost) + len(seats)
        for lod in (0, 1):
            print(name, "LOD%d tris" % lod, "shell", room.build_shell(lod).tris(), "steps", [room.build_step(s, lod).tris() for s in (1, 2, 3)])
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
