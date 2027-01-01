"""Smooth over rounded edges, sharp at corners (as the cabin's build does)."""
import math

import bpy


def soften(ob):
    me = ob.data
    me.shade_smooth()
    me.set_sharp_from_angle(angle=math.radians(50))
    mod = ob.modifiers.new("weighted", "WEIGHTED_NORMAL")
    mod.keep_sharp = True
    mod.weight = 60
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=mod.name)
