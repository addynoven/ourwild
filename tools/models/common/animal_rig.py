"""Skeleton and skin weights for any four-legged animal described by a spec (see deer.py)."""
import bpy
from mathutils import Vector

from animal_shape import P, activate


def skeleton(spec):
    """Returns ordered bones: name -> (parent, head, tail). Points are Blender vectors."""
    j = spec["joints"]
    bones = {}

    def add(name, parent, head, tail):
        bones[name] = (parent, P(*head), P(*tail))

    add("Root", None, (0, 0), (0, 0.15))
    spine = j["spine"]  # hips .. neck base
    names = ["Hips", "Spine1", "Spine2", "Chest"]
    for i, n in enumerate(names):
        add(n, names[i - 1] if i else "Root", spine[i], spine[i + 1])
    neck = j["neck"]
    for i in range(3):
        add(f"Neck{i + 1}", f"Neck{i}" if i else "Chest", neck[i], neck[i + 1])
    add("Head", "Neck3", neck[3], j["nose"])
    add("Jaw", "Head", j["jaw"][0], j["jaw"][1])
    for i in range(len(j["tail"]) - 1):
        add(f"Tail{i + 1}", f"Tail{i}" if i else "Hips", j["tail"][i], j["tail"][i + 1])
    for side, s in (("L", 1), ("R", -1)):
        ear = j["ear"]
        add(f"Ear.{side}", "Head", (ear[0][0], ear[0][1], ear[0][2] * s), (ear[1][0], ear[1][1], ear[1][2] * s))
        for chain, parent in ((spine_leg("Front", side), "Chest"), (spine_leg("Hind", side), "Hips")):
            pts = j["front" if parent == "Chest" else "hind"]
            x = spec["leg_x"]["front" if parent == "Chest" else "hind"] * s
            for i, name in enumerate(chain):
                add(name, chain[i - 1] if i else parent, (*pts[i], x), (*pts[i + 1], x))
    return bones


def spine_leg(which, side):
    parts = ["Scapula", "UpperArm", "Forearm", "FrontCannon", "FrontPastern", "FrontHoof"] if which == "Front" \
        else ["Thigh", "Shin", "HindCannon", "HindPastern", "HindHoof"]
    return [f"{p}.{side}" for p in parts]


def armature(name, bones):
    arm = bpy.data.armatures.new(name + "Rig")
    ob = bpy.data.objects.new(name + "Rig", arm)
    bpy.context.collection.objects.link(ob)
    activate(ob)
    bpy.ops.object.mode_set(mode="EDIT")
    for n, (parent, head, tail) in bones.items():
        b = arm.edit_bones.new(n)
        b.head, b.tail = head, tail
        b.roll = 0
        if parent:
            b.parent = arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    arm.bones["Root"].use_deform = False
    return ob


def segment_distance(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (p - a - ab * t).length


SPINE = ["Hips", "Spine1", "Spine2", "Chest"]


def allowed(part, co, spec):
    side = "L" if co.x > 0 else "R"
    front, hind = spine_leg("Front", side), spine_leg("Hind", side)
    kind = part.split(".")[0]
    if kind == "antler":
        return ["Head"]
    if kind == "torso":
        return SPINE + ["Neck1"] + front[:1] + hind[:1]
    if kind == "front":
        return front + ["Chest"]
    if kind == "hind":
        return hind + ["Hips"]
    if kind == "neck":
        return ["Chest", "Neck1", "Neck2", "Neck3", "Head"]
    if kind == "ear":
        return [f"Ear.{side}", "Head"]
    if kind == "tail":
        return [f"Tail{i + 1}" for i in range(len(spec["joints"]["tail"]) - 1)] + ["Hips"]
    jaw_f, jaw_z = spec["joints"]["jaw"][0]
    tip_f, tip_z = spec["joints"]["jaw"][1]
    f, z = -co.y, co.z
    if f > jaw_f and z < jaw_z + (tip_z - jaw_z) * (f - jaw_f) / (tip_f - jaw_f) + 0.004:
        return ["Jaw"]
    return ["Head", "Neck3"]


def skin(ob, rig, bones, labels, spec, smooth=5):
    """Distance weights inside the allowed bones, smoothed over the surface, at most 4 each."""
    me = ob.data
    weights = []
    for v in me.vertices:
        part, _ = labels.at(v.co)
        names = allowed(part, v.co, spec)
        blade_f, blade_z = spec["joints"]["front"][0]
        if part == "torso" and v.co.z > blade_z - 0.07 * spec.get("scale", 1):
            names = [n for n in names if not n.startswith("Scapula")]
        w = {n: (segment_distance(v.co, bones[n][1], bones[n][2]) + 0.012 * spec.get("scale", 1)) ** -5 for n in names}
        base, end = bones["Neck1"][1], bones["Head"][1]
        along = (v.co - base).dot((end - base).normalized())
        for n in w:
            if n.startswith("Neck"):
                w[n] *= max(0.002, min(1.0, (along / spec.get("scale", 1) + 0.04) / 0.28))
        total = sum(w.values())
        weights.append({n: x / total for n, x in w.items()})
    near = [[] for _ in me.vertices]
    for e in me.edges:
        a, b = e.vertices
        near[a].append(b)
        near[b].append(a)
    for _ in range(smooth):
        new = []
        for i, w in enumerate(weights):
            out = {n: x * 0.5 for n, x in w.items()}
            for o in near[i]:
                for n, x in weights[o].items():
                    out[n] = out.get(n, 0) + x * 0.5 / len(near[i])
            new.append(out)
        weights = new
    for centre, radius, rounds in spec.get("soft", []):
        inside = [v.index for v in me.vertices if (v.co - P(*centre)).length < radius]
        for _ in range(rounds):
            for i in inside:
                out = {n: x * 0.5 for n, x in weights[i].items()}
                for o in near[i]:
                    for n, x in weights[o].items():
                        out[n] = out.get(n, 0) + x * 0.5 / len(near[i])
                weights[i] = out
    ob.vertex_groups.clear()
    groups = {n: ob.vertex_groups.new(name=n) for n in bones if n != "Root"}
    for i, w in enumerate(weights):
        top = sorted(w.items(), key=lambda kv: -kv[1])[:4]
        top = [(n, x) for n, x in top if x > 0.01]
        total = sum(x for _, x in top)
        for n, x in top:
            groups[n].add([i], x / total, "REPLACE")
    ob.parent = rig
    ob.modifiers.new("Armature", "ARMATURE").object = rig
