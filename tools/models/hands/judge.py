"""Strips to judge by: twelve frames through the game's lens, lit, with the real models in the hand.

The thing in the hand is placed as HeldThing does it (Features/Explore/Body/HeldThing.cs). The game turns
raised arms with the camera, so a deed looks the same at any pitch: "down" only changes what lies behind.
Empty hands stay level with the ground, and looking down sees them by the body.

The models come from ../../r4-real beside the source folder, or from JUDGE_MODELS:
    scp Assets/Wildbrush/Features/Scenery/Models/Resources/Models/{Axe,Pick,Lantern,ItemWood}.fbx mac:wb-models/r4-real/
Without them nothing is rendered.
"""
import json
import math
import os

import bpy
from mathutils import Matrix, Vector

from preview import cylinder, flat, look, sheet, shoot
from body import rgb
from rig import smooth

MODELS = os.environ.get("JUDGE_MODELS") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "r4-real")
# action, what is held, how it lies, the action whose first frame says how, the views
STRIPS = (("Idle", None, "", "", ("level", "down")), ("Walk", None, "", "", ("level", "down")),
          ("Run", None, "", "", ("level", "down")), ("HoldAxe", "Axe", "haft", "Chop", ("level",)),
          ("HoldLantern", "Lantern", "hang", "", ("level",)), ("Chop", "Axe", "haft", "Chop", ("level", "down")),
          ("Mine", "Pick", "haft", "Mine", ("level",)), ("PickUp", None, "", "", ("level", "down")),
          ("Stoke", "ItemWood", "log", "Stoke", ("level", "down")), ("Water", None, "", "", ("level",)),
          ("CastRod", None, "", "", ("level",)))


# as Deed.cs has them: where the hand meets the thing, from, hit, end, degrees it may turn
AIMS = {"PickUp": ((0.07, -0.28, 0.45), 0.1, 1.02, 2.25, 30), "Stoke": ((0.09, -0.33, 0.46), 0.0, 0.9, 1.7, 28)}


def frame(a, b):
    a = a.normalized()
    b = (b - a * b.dot(a)).normalized()
    return Matrix((a, b, a.cross(b))).transposed()


def load(name):
    """The first level of detail of a model as one object, its points in metres, Z up."""
    path = os.path.join(MODELS, name + ".fbx")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == "MESH" and not o.name.endswith(("LOD1", "LOD2"))]
    points = []
    for ob in meshes:
        ob.data.transform(ob.matrix_world)
        ob.parent = None
        ob.matrix_world = Matrix.Identity(4)
        col = ob.data.color_attributes.get("Col")
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        bsdf.inputs["Roughness"].default_value = 0.8
        if col:
            at = nodes.new("ShaderNodeAttribute")
            at.attribute_name = "Col"
            mat.node_tree.links.new(at.outputs["Color"], bsdf.inputs["Base Color"])
        ob.data.materials.clear()
        ob.data.materials.append(mat)
        points += [v.co for v in ob.data.vertices]
    for ob in new:
        if ob not in meshes:
            bpy.data.objects.remove(ob)
    low = Vector([min(p[i] for p in points) for i in range(3)])
    high = Vector([max(p[i] for p in points) for i in range(3)])
    return meshes, low, high


def longest(low, high, but):
    centre, size = (low + high) / 2, high - low
    best, most = None, -1.0
    for i in range(3):
        if but is not None and abs(but[i]) > 0.5:
            continue
        reach = size[i] + 2 * abs(centre[i])
        if reach > most:
            most = reach
            best = Vector((0, 0, 0))
            best[i] = -1.0 if centre[i] < 0 else 1.0
    return best


def kimodo(rig, actions):
    """Kimodo's motion on our arms and grips, to stand beside ours; from ../../r4-real/kimo.json, never exported."""
    path = os.path.join(MODELS, "kimo.json")
    if not os.path.isfile(path):
        return []
    import motion
    with open(path) as f:
        takes = json.load(f)
    solver = motion.Solver(rig)
    for name, take in takes.items():
        def keyed(key):
            r, l = key["r"], key["l"]
            if name == "KimoChop":
                right = Vector(r["at"]) + Vector(r["fore"]) * 0.07
                left = Vector(l["at"]) + Vector(l["fore"]) * 0.07
                left.x = -left.x
                return motion.two_handed(tuple(right), tuple((right - left).normalized()), (0.93, 0.18, 0.30), twist=key["twist"])
            def free(h, shape):
                return motion.hand(tuple(h["at"]), tuple(h["fore"]), (1.0, 0.0, 0.0), shape, pole=tuple(h["pole"]))
            if name == "KimoPick":
                return motion.pose(free(r, "open" if key["t"] < 1.0 else "fist"), None, twist=key["twist"])
            return motion.pose(free(r, "hang"), free(l, "hang"), twist=key["twist"], slack=0.999)
        keys = [(k["t"], keyed(k)) for k in take["keys"]]
        loop = name != "KimoPick"
        count = round(take["seconds"] * 30)
        poses = [solver.solve(motion.spline(keys[:-1] if loop else keys, i / 30, loop, take["seconds"]), name)
                 for i in range(count + 1)]
        action, slot = motion.write(rig, name, poses)
        actions[name] = (action, slot, poses)
    return [(n, "Axe", "haft", "Chop", ("level",)) if n == "KimoChop" else
            (n, None, "", "", ("level",) if n == "KimoPick" else ("level", "down")) for n in takes]


def judge(out, rig, arms, body, actions, camera, ground):
    if not os.path.isdir(MODELS):
        print("JUDGE no models at", MODELS)
        return
    sc = bpy.context.scene
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (*rgb(0.66, 0.76, 0.86), 1)
    bg.inputs["Strength"].default_value = 1.15
    ground.data.materials[0] = flat("lit_ground", rgb(0.42, 0.44, 0.30))
    for ob in sc.collection.objects:
        if ob.type == "LIGHT":
            ob.data.energy *= 1.15
    fill = bpy.data.lights.new("fill", "SUN")
    fill.energy, fill.color = 1.6, (1.0, 0.95, 0.9)
    lamp = bpy.data.objects.new("fill", fill)
    lamp.rotation_euler = (math.radians(65), 0, math.radians(175))  # from behind the player
    sc.collection.objects.link(lamp)
    held = {name: load(name) for name in ("Axe", "Pick", "Lantern", "ItemWood")}
    for meshes, _, _ in held.values():
        for ob in meshes:
            ob.hide_render = True
    bark = flat("bark", rgb(0.36, 0.26, 0.18))
    data = rig.object.animation_data_create()

    def pose(name, number):
        action, slot, frames = actions[name]
        data.action = action
        data.action_slot = slot
        sc.frame_set(number)
        return frames[number]

    def turn_of(m):
        return m.to_3x3().normalized()

    def lies_in_fist(thing, how, rest_of):
        meshes, low, high = held[thing]
        along = longest(low, high, None)
        side = longest(low, high, along)
        matrices = pose(rest_of, 0)
        fist = turn_of(matrices["GripR"])
        up = fist.col[1]
        face = Vector((0, -1, 0)) if how == "log" else Vector((0.24, -0.68, -0.70))
        world = frame(up, face - up * face.dot(up)) @ frame(along, side).transposed()
        return fist.inverted() @ world, along

    def place(thing, how, kept, matrices, raised_rest):
        meshes, low, high = held[thing]
        fist, at = turn_of(matrices["GripR"]), matrices["GripR"].translation
        if how == "hang":
            turn = Matrix.Identity(3)
            at = at - Vector((0, 0, high.z - 0.015 if low.z > -0.05 else 0.0))
        else:
            turn = fist @ kept[0]
            if how == "haft":
                turn = turn @ Matrix.Rotation(math.radians(31) * raised_rest, 3, kept[1])
            else:
                along = kept[1]
                inward = -1.0 if (turn @ along).x < 0 else 1.0  # +X is the camera's left
                length = sum(abs(along[i]) * (high - low)[i] for i in range(3))
                at = at - turn @ ((low + high) / 2 - along * (inward * length * 0.36)) + Vector((0, -0.06, 0))
        m = turn.to_4x4()
        m.translation = at
        return m

    # a trunk where the axe lands, so that one sees the blade stand in wood
    wood = None
    if "Chop" in actions:
        kept = lies_in_fist("Axe", "haft", "Chop")
        matrices = pose("Chop", round(0.95 * 30))
        m = place("Axe", "haft", kept, matrices, 0.0)
        _, low, high = held["Axe"]
        along, side = longest(low, high, None), longest(low, high, longest(low, high, None))
        reach = high.dot(along) if sum(along) > 0 else -low.dot(along)
        blade = m @ (along * (reach - 0.07) + side * 0.09)
        print("JUDGE axe blade at the hit, right up forward of the eye:",
              [round(v, 2) for v in (-(blade.x - matrices["Eye"].translation.x), blade.z - matrices["Eye"].translation.z,
                                     -(blade.y - matrices["Eye"].translation.y))])
        middle = blade + Vector((0, -0.11, 0))
        wood = cylinder(Vector((middle.x, middle.y, 0)), Vector((middle.x, middle.y, 2.6)), 0.13, 0.11, bark, 14)

    taken = kimodo(rig, actions)
    for name, thing, how, rest_of, views in taken or STRIPS:
        if name not in actions:
            continue
        frames = actions[name][2]
        kept = lies_in_fist(thing, how, rest_of) if thing and how != "hang" else None
        end = len(frames) - 1
        empty = name in ("Idle", "Walk", "Run", "KimoWalk")
        if wood:
            wood.hide_render = not name.endswith("Chop")
        if thing:
            for ob in held[thing][0]:
                ob.hide_render = False
        for view in views:
            paths = []
            for k in range(12):
                number = round(end * k / (12 if empty or name.startswith("Hold") else 11))
                matrices = pose(name, number)
                if name == "Stoke" and number > 0.9 * 30:  # it has left the hand
                    for ob in held[thing][0]:
                        ob.hide_render = True
                elif thing:
                    for ob in held[thing][0]:
                        ob.hide_render = False
                eye = matrices["Eye"].translation
                pitch = 0.0 if view == "level" else -62.0 if empty else -42.0
                for ob in body:
                    ob.hide_render = not (empty and view == "down" and ob.name.endswith("LOD0"))
                swing = Matrix.Identity(4) if empty else (
                    Matrix.Translation(eye) @ Matrix.Rotation(math.radians(-pitch), 4, "X") @ Matrix.Translation(-eye))
                if name in AIMS or name == "KimoPick":  # the game turns the arm to the thing, here in the middle of the picture
                    meets, start, hit, stop, most = AIMS["PickUp" if name == "KimoPick" else name]
                    t = number / 30.0
                    near = smooth((t - start) / (hit - start)) * (1 - smooth((t - hit - 0.08) / (stop - hit - 0.08)))
                    down = math.degrees(math.atan2(-meets[1], math.hypot(meets[0], meets[2])))
                    swing = swing @ Matrix.Translation(eye) @ Matrix.Rotation(math.radians(-min(most, down) * near), 4, "X") \
                        @ Matrix.Translation(-eye)
                if how == "hang" and name.startswith("Hold"):  # HeldThing.Lift: held up to be seen
                    swing = Matrix.Translation((0.03, -0.17, 0.17)) @ swing
                if name == "Run" and view == "down":  # WalkerBody: held back and lower when one looks down running
                    swing = Matrix.Translation((0.0, 0.12, -0.07)) @ swing
                rig.object.matrix_world = swing
                if thing:
                    m = swing @ place(thing, how, kept, matrices, 1.0 if name.startswith("Hold") else 0.0)
                    for ob in held[thing][0]:
                        ob.matrix_world = m
                p = math.radians(pitch)
                look(camera, eye, eye + Vector((0, -math.cos(p), math.sin(p))))
                q = os.path.join(out, f"tmp-judge-{k}.png")
                shoot(q, (480, 270))
                paths.append(q)
            sheet(paths, os.path.join(out, f"preview-judge-{name}-{view}.png"), 4)
        if thing:
            for ob in held[thing][0]:
                ob.hide_render = True
    rig.object.matrix_world = Matrix.Identity(4)
    if wood:
        bpy.data.objects.remove(wood)
