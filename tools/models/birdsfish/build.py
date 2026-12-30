import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True

import bpy
from mathutils import Vector

import fish
import kit
from kit import P

OUT = sys.argv[sys.argv.index("--") + 1]


def start():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = kit.FPS


def build_fish():
    side, quarter, moving, black, far, lod1 = [], [], [], [], [], []
    for name, s in fish.FISH.items():
        start()
        L = s["length"]
        bones = fish.skeleton(name, L)
        rig = kit.armature(name, bones)
        meshes = [fish.build_mesh(name, lod).object(f"{name}_LOD{lod}", rig) for lod in (0, 1)]
        acts = {n: kit.action(rig, bones, n, frames, m) for n, frames, m in fish.motions(name, L)}
        kit.export(OUT, name, rig, meshes)

        studio = kit.Studio()
        lod0 = meshes[0]
        mid = P(-0.24 * L, 0)
        if name == "FishEel":
            mid = P(-0.40 * L, 0)
        beside = mid + Vector((4 * L, 0, 0))
        side.append(studio.shot(lod0, beside, mid, ortho=1.12 * L, mode="page"))
        black.append(studio.shot(lod0, beside, mid, ortho=1.12 * L, mode="silhouette"))
        near = mid + Vector((0.75, -0.62, 0.28)).normalized() * 2.0 * L
        quarter.append(studio.shot(lod0, near, mid, lens=62, mode="page"))
        lod1.append(studio.shot(meshes[1], near, mid, lens=62, mode="page"))
        # as large as it would look from 40 cm
        far.append(studio.shot(lod0, mid + Vector((0.4, -0.05, 0.04)), mid, lens=45, mode="page"))
        kit.use(rig, acts["Fight"])
        bpy.context.scene.frame_set(4)
        moving.append(studio.shot(lod0, mid + Vector((0.5, -0.5, 1.6)).normalized() * 2.2 * L, mid, lens=62, mode="page"))
        kit.check(OUT, name)
    for label, cells in (("side", side), ("quarter", quarter), ("silhouette", black), ("fight", moving),
                         ("40cm", far), ("lod1", lod1)):
        kit.sheet(f"{OUT}/preview-fish-{label}.png", cells, 2)


build_fish()
if os.path.exists(os.path.join(os.path.dirname(os.path.abspath(__file__)), "birds.py")):
    import birds
    birds.build_all(OUT, start)
