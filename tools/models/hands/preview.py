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
    """Plain stand-ins for the held things, only to judge the grip."""
    made = []
    grip = matrices["GripR"]
    at = grip.translation
    axis = grip.to_3x3().col[1].normalized()
    wood = flat("prop_wood", rgb(0.30, 0.18, 0.08))
    if kind == "rod":
        made.append(cylinder(at - axis * 0.16, at + axis * 0.10, 0.015, 0.014, wood))
        made.append(cylinder(at + axis * 0.10, at + axis * 1.5, 0.008, 0.002, wood))
    elif kind == "mug":
        up = Vector((0, 0, 1))
        hand_rest = bpy.data.objects["PlayerRig"].data.bones["hand_r"].matrix_local.to_3x3()
        back = matrices["hand_r"].to_3x3() @ hand_rest.inverted() @ rig.hand["r"][2]
        centre = at - back * 0.014
        made.append(cylinder(centre - up * 0.05, centre + up * 0.05, 0.034, 0.036, flat("prop_mug", rgb(0.65, 0.25, 0.15)), 12))
    elif kind == "lantern":
        down = Vector((0, 0, -1))
        made.append(cylinder(at, at + down * 0.07, 0.004, 0.004, wood))
        made.append(cylinder(at + down * 0.07, at + down * 0.10, 0.02, 0.055, wood))
        made.append(cylinder(at + down * 0.10, at + down * 0.21, 0.045, 0.045, flat("prop_glow", rgb(1.0, 0.65, 0.25), 3.0)))
        made.append(cylinder(at + down * 0.21, at + down * 0.235, 0.058, 0.05, wood))
    return made


def scene_setup():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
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

    from_eye("Idle", 0, -12, path("idle"))
    from_eye("Walk", 8, -68, path("walk-down"))
    from_eye("Idle", 0, -80, path("straight-down"))
    from_eye("PickUp", 23, -48, path("pickup"))
    from_eye("HoldRod", 0, -16, path("rod"), "rod")
    from_eye("WarmHands", 6, -16, path("warm"))
    from_eye("WarmHands", 33, -16, path("warm-rub"))
    from_eye("HoldMug", 0, -16, path("mug"), "mug")
    from_eye("HoldLantern", 0, -8, path("lantern"), "lantern")
    for name, shots, held in (("CastRod", (0, 8, 14, 20, 24, 27, 33, 48), "rod"),
                              ("PickUp", (0, 11, 19, 24, 30, 36, 43, 52), None),
                              ("Chop", (0, 8, 15, 20, 25, 28, 33, 40), "rod"),
                              ("OpenDoor", (0, 12, 18, 23, 30, 39, 47, 55), None),
                              ("Run", (0, 3, 6, 9, 11, 14, 17, 20), None),
                              ("ReadMap", (0, 60), None)):
        paths = []
        for k, frame_no in enumerate(shots):
            p = os.path.join(out, f"tmp-{name}-{k}.png")
            from_eye(name, frame_no, -10 if name == "CastRod" else -22, p, held, (640, 360))
            paths.append(p)
        sheet(paths, path(f"sheet-{name}"), 4 if len(paths) > 2 else 2)

    # the right hand from close by, to judge shape and bent fingers
    paths = []
    for name, frame_no in (("Idle", 0), ("HoldRod", 0), ("Chop", 25), ("WarmHands", 6)):
        matrices = set_frame(name, frame_no)
        wrist = matrices["hand_r"].translation
        aim = wrist.lerp(matrices["middle_02_r"].translation, 0.6)
        made = props("rod", matrices, rig) if name in ("HoldRod", "Chop") else []
        for k, direction in enumerate(((-0.8, 0.3, 0.6), (0.8, -0.2, 0.5), (-0.1, -0.5, 0.9), (0.1, 0.8, -0.5))):
            p = os.path.join(out, f"tmp-close-{name}-{k}.png")
            look(camera, aim + Vector(direction).normalized() * 0.42, aim, 34)
            shoot(p, (480, 400))
            paths.append(p)
        for ob in made:
            bpy.data.objects.remove(ob)
    sheet(paths, path("close-hands"), 4)

    matrices = set_frame("Idle", 0)
    for name, at, target, fov in (("outside", Vector((-1.5, -2.2, 1.45)), Vector((0, 0, 0.82)), 42),
                                  ("boots", Vector((-0.45, -0.75, 0.6)), Vector((0, -0.05, 0.12)), 36),
                                  ("15m", Vector((-6, -13.7, 1.65)), Vector((0, 0, 0.9)), 30)):
        look(camera, at, target, fov)
        shoot(path(name))
    # black silhouette on pale fog
    black = flat("black", (0, 0, 0))
    b = next(n for n in black.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Specular IOR Level"].default_value = 0
    for ob in (arms[0], body[0]):
        ob.data.materials[0] = black
    ground.hide_render = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (*rgb(0.80, 0.82, 0.85), 1)
    bg.inputs["Strength"].default_value = 1.0
    look(camera, Vector((-1.5, -2.2, 1.3)), Vector((0, 0, 0.82)), 42)
    shoot(path("silhouette"))
    for ob in (arms[0], body[0]):
        ob.data.materials[0] = bpy.data.materials["Solid"]
    for ob in arms[1:] + body[1:]:
        ob.hide_render = False
