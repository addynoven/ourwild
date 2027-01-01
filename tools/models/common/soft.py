"""Smooth shading for the PC's finer models (tools/models/fine*)."""
import math

import bpy


def smooth(ob, angle=55.0):
    """Every face smooth; edges folded more than `angle` degrees stay crisp."""
    me = ob.data
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.set_sharp_from_angle(angle=math.radians(angle))
    me.update()
    return ob


def rounded(ob):
    """After a bevel: normals weighted by face size, so big planes stay flat and readable and the edges round."""
    smooth(ob, 80.0)
    mod = ob.modifiers.new("planes", "WEIGHTED_NORMAL")
    mod.mode = "FACE_AREA"
    mod.weight = 80
    mod.keep_sharp = True
    return ob


def count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)
