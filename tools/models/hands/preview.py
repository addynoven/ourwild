"""Evening pictures from the Eye bone (60 degrees up and down) and a few from outside."""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector

from body import rgb


def flat(name, colour, glow=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*colour, 1)
    b.inputs["Roughness"].default_value = 0.9
    if glow:
        b.inputs["Emission Color"].default_value = (*colour, 1)
        b.inputs["Emission Strength"].default_value = glow
    return m


def cylinder(a, b, r0, r1, material, sides=9):
    d = b - a
    u = d.orthogonal().normalized()
    v = d.normalized().cross(u)
    verts = [p + (u * math.cos(i / sides * 6.283) + v * math.sin(i / sides * 6.283)) * r
             for p, r in ((a, r0), (b, r1)) for i in range(sides)]
    faces = [(i, (i + 1) % sides, (i + 1) % sides + sides, i + sides) for i in range(sides)]
    faces += [tuple(range(sides - 1, -1, -1)), tuple(range(sides, 2 * sides))]
    mesh = bpy.data.meshes.new("prop")
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(material)
    ob = bpy.data.objects.new("prop", mesh)
    bpy.context.collection.objects.link(ob)
    return ob


def props(kind, matrices, rig):
    """Plain stand-ins of the real sizes, only to judge the grip."""
    made = []
    wood = flat("prop_wood", rgb(0.30, 0.18, 0.08))
    metal = flat("prop_metal", rgb(0.35, 0.38, 0.42))
    red = flat("prop_red", rgb(0.60, 0.22, 0.14))
    paper = flat("prop_paper", rgb(0.78, 0.72, 0.55))

    def grip(side):
        m = matrices[f"Grip{side}"]
        return m.translation.copy(), m.to_3x3().col[1].normalized()

    def rod_(a, b, r, mat, sides=12):
        made.append(cylinder(a, b, r, r, mat, sides))

    at, axis = grip("R")
    down, up = Vector((0, 0, -1)), Vector((0, 0, 1))
    forward = Vector((0, -1, 0))
    if kind == "rod":
        rod_(at - axis * 0.10, at + axis * 0.16, 0.015, wood)
        made.append(cylinder(at + axis * 0.16, at + axis * 1.6, 0.009, 0.002, wood))
        reel = at + axis * 0.05 - Vector((0, 0, 0.055))
        rod_(reel + Vector((-0.02, 0, 0)), reel + Vector((0.02, 0, 0)), 0.026, metal)
        rod_(reel, at + axis * 0.05, 0.006, metal)
        left, _ = grip("L")
        if (left - reel).length < 0.11:
            rod_(reel + Vector((0.02, 0, 0)), left, 0.005, metal)
            rod_(left - Vector((0.018, 0, 0)), left + Vector((0.012, 0, 0)), 0.008, red)
    elif kind in ("axe", "pick"):
        head = at + axis * 0.48
        rod_(at - axis * 0.24, head + axis * 0.03, 0.0175, wood)
        side = axis.cross(Vector((1, 0, 0))).normalized()
        if side.z > 0:
            side = -side
        made.append(cylinder(head - side * 0.04, head + side * 0.13, 0.035, 0.004, metal, 4))
        if kind == "pick":
            made.append(cylinder(head, head - side * 0.15, 0.025, 0.004, metal, 4))
    elif kind == "oar":
        for side in "RL":
            c, a = grip(side)
            out = a if (a.x < 0) == (side == "R") else -a
            rod_(c - out * 0.07, c + out * 0.9, 0.018, wood)
    elif kind == "lantern":
        for k in range(14):
            p0, p1 = (at + Vector((0, math.sin(t) * 0.028, math.cos(t) * 0.028 - 0.028))
                      for t in (k / 14 * 6.283, (k + 1) / 14 * 6.283))
            rod_(p0, p1, 0.004, metal, 6)
        top = at + down * 0.056
        made.append(cylinder(top, top + down * 0.035, 0.02, 0.055, wood))
        rod_(top + down * 0.035, top + down * 0.14, 0.045, flat("prop_glow", rgb(1.0, 0.65, 0.25), 3.0))
        made.append(cylinder(top + down * 0.14, top + down * 0.165, 0.058, 0.05, wood))
    elif kind == "mug":
        rest = bpy.data.objects["PlayerRig"].data.bones["hand_r"].matrix_local.to_3x3()
        way = matrices["hand_r"].to_3x3() @ rest.inverted() @ rig.hand["r"][0]
        way = (way - axis * way.dot(axis)).normalized()
        body = at + way * 0.058
        rod_(body - axis * 0.05, body + axis * 0.05, 0.038, red)
        rod_(at - axis * 0.032, at + axis * 0.032, 0.007, red)
        for k in (-0.032, 0.032):
            rod_(at + axis * k, body + axis * k - way * 0.036, 0.007, red)
    elif kind == "map":
        rod_(at - axis * 0.14, at + axis * 0.20, 0.020, paper)
    elif kind == "can":
        rod_(at - axis * 0.06, at + axis * 0.06, 0.011, metal)
        body = at + down * 0.12
        for k in (-0.06, 0.06):
            rod_(at + axis * k, body + axis * k, 0.008, metal)
        rod_(body - axis * 0.085, body + axis * 0.085, 0.065, red)
        rod_(body + axis * 0.07, body + axis * 0.24 + up * 0.07, 0.012, red)
    elif kind == "bite":
        rod_(at - axis * 0.035, at + axis * 0.035, 0.014, red)
    elif kind == "sheet":
        left, right = matrices["GripL"].translation, matrices["GripR"].translation
        across = (left - right).normalized()
        middle = (left + right) / 2
        away = grip("R")[1]
        corners = [middle + across * x + away * y for x, y in ((-0.2, -0.12), (0.2, -0.12), (0.2, 0.18), (-0.2, 0.18))]
        mesh = bpy.data.meshes.new("sheet")
        mesh.from_pydata(corners, [], [(0, 1, 2, 3)])
        mesh.materials.append(paper)
        ob = bpy.data.objects.new("prop", mesh)
        bpy.context.collection.objects.link(ob)
        made.append(ob)
    return made


def scene_setup():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 16
    sc.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("sky")
    sc.world = world
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (*rgb(0.34, 0.45, 0.62), 1)
    bg.inputs["Strength"].default_value = 0.85
    for name, colour, strength, rot in (("warm", rgb(1.0, 0.62, 0.34), 3.6, (math.radians(62), 0, math.radians(-55))),
                                        ("cold", rgb(0.45, 0.6, 1.0), 1.0, (math.radians(35), 0, math.radians(120)))):
        light = bpy.data.lights.new(name, "SUN")
        light.color, light.energy, light.angle = colour, strength, math.radians(8)
        ob = bpy.data.objects.new(name, light)
        ob.rotation_euler = rot
        sc.collection.objects.link(ob)
    mesh = bpy.data.meshes.new("ground")
    mesh.from_pydata([(-30, -30, -0.001), (30, -30, -0.001), (30, 30, -0.001), (-30, 30, -0.001)], [], [(0, 1, 2, 3)])
    mesh.materials.append(flat("ground", rgb(0.16, 0.22, 0.22)))
    ground = bpy.data.objects.new("ground", mesh)
    sc.collection.objects.link(ground)
    cam = bpy.data.cameras.new("cam")
    cam.sensor_fit = "VERTICAL"
    cam.clip_start = 0.03
    camera = bpy.data.objects.new("cam", cam)
    sc.collection.objects.link(camera)
    sc.camera = camera
    return sc, camera, ground


def look(camera, at, target, fov=60):
    camera.location = at
    camera.rotation_euler = (target - at).to_track_quat("-Z", "Y").to_euler()
    camera.data.angle_y = math.radians(fov)


def shoot(path, size=(1280, 720)):
    r = bpy.context.scene.render
    r.resolution_x, r.resolution_y = size
    r.filepath = path
    bpy.ops.render.render(write_still=True)


def sheet(paths, out, cols):
    images = [bpy.data.images.load(p) for p in paths]
    w, h = images[0].size
    rows = math.ceil(len(images) / cols)
    canvas = np.zeros((h * rows, w * cols, 4), np.float32)
    for k, im in enumerate(images):
        px = np.empty(w * h * 4, np.float32)
        im.pixels.foreach_get(px)
        y = (rows - 1 - k // cols) * h
        canvas[y:y + h, (k % cols) * w:(k % cols + 1) * w] = px.reshape(h, w, 4)
        os.remove(paths[k])
    big = bpy.data.images.new("sheet", w * cols, h * rows, alpha=True)
    big.pixels.foreach_set(canvas.ravel())
    big.filepath_raw, big.file_format = out, "PNG"
    big.save()


def render_all(out, rig, arms, body, actions):
    sc, camera, ground = scene_setup()
    for ob in arms[1:] + body[1:]:
        ob.hide_render = True
    data = rig.object.animation_data_create()

    def set_frame(name, frame_no):
        action, slot, frames = actions[name]
        data.action = action
        data.action_slot = slot
        sc.frame_set(frame_no)
        return frames[frame_no]

    def from_eye(name, frame_no, pitch, path, held=None, size=(1280, 720)):
        matrices = set_frame(name, frame_no)
        eye = matrices["Eye"].translation
        p = math.radians(pitch)
        look(camera, eye, eye + Vector((0, -math.cos(p), math.sin(p))))
        made = props(held, matrices, rig) if held else []
        shoot(path, size)
        for ob in made:
            bpy.data.objects.remove(ob)

    def path(n):
        return os.path.join(out, f"preview-{n}.png")

    def strip(name, shots, held, pitch, cols=4, label=None):
        paths = []
        for k, frame_no in enumerate(shots):
            q = os.path.join(out, f"tmp-{name}-{k}.png")
            from_eye(name, frame_no, pitch, q, held, (640, 360))
            paths.append(q)
        sheet(paths, path(label or f"sheet-{name}"), cols)

    # ten frames of what is seen most, evenly over the action, through the game's own lens
    for name, held, pitch in (("Idle", None, -45), ("Walk", None, -45), ("Run", None, -30), ("HoldAxe", "axe", -8),
                              ("HoldLantern", "lantern", -8), ("Chop", "axe", -12), ("PickUp", None, -45),
                              ("Eat", "bite", -8), ("OpenDoor", None, -12)):
        if name not in actions:
            continue
        end = len(actions[name][2]) - 1
        strip(name, [round(end * k / 10) for k in range(10)], held, pitch, 5, f"judge-{name}")
    from_eye("Idle", 0, 0, path("idle"))
    strip("Walk", (0, 8, 16, 25), None, -6)
    from_eye("Idle", 0, -72, path("look-down"))
    from_eye("Walk", 8, -62, path("walk-down"))
    strip("CastRod", (0, 14, 27, 32, 36, 41, 49, 66), "rod", -8)
    strip("ReelRod", (0, 6, 12, 18), "rod", -28)
    strip("Chop", (0, 9, 17, 23, 26, 28, 30, 40), "axe", -14)
    strip("Mine", (0, 9, 15, 20, 25, 28, 34, 40), "pick", -10)
    strip("PickUp", (0, 12, 23, 29, 33, 45, 56, 66), None, -52)
    strip("OpenDoor", (0, 12, 19, 26, 32, 39, 48, 58), None, -18)
    strip("Knock", (0, 11, 14, 17), None, -8)
    strip("Row", (0, 15, 30, 45), "oar", -30)
    strip("Water", (0, 21, 48, 72), "can", -26)
    strip("Eat", (0, 17, 24, 30), "bite", -12)
    strip("Pet", (0, 14, 29, 44), None, -48)
    strip("Run", (0, 5, 10, 16), None, -15)
    from_eye("HoldMap", 0, -30, path("map"), "sheet")
    from_eye("WarmHands", 6, -16, path("warm"))
    from_eye("HoldLantern", 0, -14, path("lantern"), "lantern")
    from_eye("HoldMug", 0, -18, path("mug"), "mug")
    from_eye("HoldRod", 0, 0, path("rod"), "rod")

    # every grip, seen from the Eye through a narrow lens
    paths = []
    for name, frame_no, held in (("HoldRod", 0, "rod"), ("Chop", 0, "axe"), ("HoldLantern", 0, "lantern"),
                                 ("HoldMug", 0, "mug"), ("HoldRod", 0, "map"), ("Water", 0, "can"),
                                 ("Row", 0, "oar"), ("Eat", 0, "bite")):
        matrices = set_frame(name, frame_no)
        if held == "map":
            continue
        made = props(held, matrices, rig)
        look(camera, matrices["Eye"].translation, matrices["GripR"].translation, 24)
        q = os.path.join(out, f"tmp-grip-{len(paths)}.png")
        shoot(q, (480, 400))
        paths.append(q)
        for ob in made:
            bpy.data.objects.remove(ob)
    sheet(paths, path("grips"), 4)
