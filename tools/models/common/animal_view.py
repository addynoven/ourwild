"""Preview pictures: foggy evening light, black silhouette, contact sheets."""
import math

import bpy
import numpy as np
from mathutils import Vector

from animal_shape import P

FOG = (0.16, 0.22, 0.36)


def material(name, mode):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    if mode == "black":
        e = nt.nodes.new("ShaderNodeEmission")
        e.inputs["Color"].default_value = (0, 0, 0, 1)
        nt.links.new(e.outputs[0], out.inputs[0])
        return m
    col = nt.nodes.new("ShaderNodeVertexColor")
    col.layer_name = "Col"
    b = nt.nodes.new("ShaderNodeBsdfDiffuse")
    if mode == "ground":
        b.inputs["Color"].default_value = (0.020, 0.028, 0.040, 1)
    else:
        nt.links.new(col.outputs["Color"], b.inputs["Color"])
    cam = nt.nodes.new("ShaderNodeCameraData")
    ramp = nt.nodes.new("ShaderNodeMapRange")
    ramp.inputs["From Min"].default_value = 4.0
    ramp.inputs["From Max"].default_value = 32.0
    nt.links.new(cam.outputs["View Distance"], ramp.inputs["Value"])
    fog = nt.nodes.new("ShaderNodeEmission")
    fog.inputs["Color"].default_value = (*FOG, 1)
    mixer = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(ramp.outputs[0], mixer.inputs[0])
    nt.links.new(b.outputs[0], mixer.inputs[1])
    nt.links.new(fog.outputs[0], mixer.inputs[2])
    nt.links.new(mixer.outputs[0], out.inputs[0])
    return m


class Studio:
    def __init__(self):
        sc = bpy.context.scene
        sc.render.engine = "BLENDER_EEVEE"
        sc.view_settings.view_transform = "Standard"
        sc.world = bpy.data.worlds.new("w")
        sc.world.use_nodes = True
        self.bg = sc.world.node_tree.nodes["Background"]
        self.cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
        sc.collection.objects.link(self.cam)
        sc.camera = self.cam
        self.lights = []
        for name, colour, energy, rot in (("sun", (1.0, 0.55, 0.28), 4.2, (62, 0, 62)),
                                          ("fill", (0.35, 0.5, 1.0), 1.1, (55, 0, -70)),
                                          ("rim", (1.0, 0.6, 0.35), 2.0, (70, 0, 168))):
            light = bpy.data.lights.new(name, "SUN")
            light.color, light.energy = colour, energy
            ob = bpy.data.objects.new(name, light)
            ob.rotation_euler = [math.radians(a) for a in rot]
            sc.collection.objects.link(ob)
            self.lights.append(ob)
        me = bpy.data.meshes.new("floor")
        me.from_pydata([(-60, -60, -0.002), (60, -60, -0.002), (60, 60, -0.002), (-60, 60, -0.002)], [], [(0, 1, 2, 3)])
        self.floor = bpy.data.objects.new("floor", me)
        sc.collection.objects.link(self.floor)
        self.lit, self.black = material("lit", "lit"), material("black", "black")
        me.materials.append(material("ground", "ground"))

    def shot(self, path, meshes, eye, target, lens=70, size=(1280, 720), ortho=None, silhouette=False, background=None):
        sc = bpy.context.scene
        sc.render.resolution_x, sc.render.resolution_y = size
        self.cam.location = eye
        self.cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        self.cam.data.type = "ORTHO" if ortho else "PERSP"
        self.cam.data.lens = lens
        if ortho:
            self.cam.data.ortho_scale = ortho
        col = background or ((0.55, 0.62, 0.72) if silhouette else FOG)
        self.bg.inputs["Color"].default_value = (*col, 1)
        self.floor.hide_render = silhouette
        shown = set(meshes)
        for ob in bpy.data.objects:
            if ob.type == "MESH" and ob is not self.floor:
                ob.hide_render = ob not in shown
        for ob in meshes:
            ob.data.materials[0] = self.black if silhouette else self.lit
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)


def sheet(path, studio, mesh, rig, action, frames, out_dir, use, s=1.0, mid_f=None):
    f = 0.1 * s if mid_f is None else mid_f
    """Eight frames from the side in a 4 x 2 grid."""
    use(rig, action)
    cells = []
    for k in range(8):
        bpy.context.scene.frame_set(round(k * frames / 8))
        cell = f"{out_dir}/cell.png"
        studio.shot(cell, [mesh], P(f, 0.7 * s, 9), P(f, 0.7 * s), size=(480, 360), ortho=2.3 * s,
                    background=(0.45, 0.52, 0.66))
        img = bpy.data.images.load(cell)
        a = np.empty(480 * 360 * 4, dtype=np.float32)
        img.pixels.foreach_get(a)
        bpy.data.images.remove(img)
        cells.append(a.reshape(360, 480, 4).copy())
    for c in cells:
        c[:, :3, :3] = 0
        c[:3, :, :3] = 0
    grid = np.concatenate((np.concatenate(cells[4:], axis=1), np.concatenate(cells[:4], axis=1)), axis=0)
    img = bpy.data.images.new("sheet", 1920, 720, alpha=True)
    img.pixels.foreach_set(grid.ravel())
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()
    import os
    os.remove(f"{out_dir}/cell.png")
