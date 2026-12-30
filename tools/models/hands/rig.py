"""The base data, scaled to our eye height, and the armature both models share."""
import gzip
import json
import os

import bpy
from mathutils import Vector

EYE_HEIGHT = 1.65
SIDES = ("r", "l")
FINGERS = ("index", "middle", "ring", "pinky", "thumb")


def smooth(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


class Rig:
    def __init__(self):
        with gzip.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "base.json.gz")) as f:
            data = json.load(f)
        scale = EYE_HEIGHT / data["eye"][2]
        self.verts = [Vector(v) * scale for v in data["verts"]]
        self.faces = data["faces"]
        self.weights = [{} for _ in self.verts]
        for bone, pairs in data["weights"].items():
            for i, w in pairs:
                self.weights[i][bone] = w
        self.bones = {n: (b["parent"], Vector(b["head"]) * scale, Vector(b["tail"]) * scale)
                      for n, b in data["bones"].items() if n != "Root"}
        self.bones = {"Root": ("", Vector((0, 0, 0)), Vector((0, -0.2, 0))), **self.bones}
        # The camera sits a little in front of the eyeballs, so the chest does not fill a look down.
        self.eye = Vector((0, data["eye"][1] * scale - 0.11, EYE_HEIGHT))
        self.bones["Eye"] = ("Root", self.eye, self.eye + Vector((0, -0.08, 0)))
        self.hand = {s: self._hand_frame(s) for s in SIDES}
        for s in SIDES:
            self._add_twist(s)
            self._add_grip(s)
        self._build_armature()

    def head(self, name):
        return self.bones[name][1]

    def tail(self, name):
        return self.bones[name][2]

    def _hand_frame(self, s):
        """F: along the fingers, T: to the thumb side, B: out of the back of the hand."""
        wrist = self.head(f"hand_{s}")
        f = (self.head(f"middle_01_{s}") - wrist).normalized()
        t = self.head(f"index_01_{s}") - self.head(f"pinky_01_{s}")
        t = (t - f * t.dot(f)).normalized()
        b = f.cross(t).normalized()
        if b.dot(self.head(f"thumb_03_{s}") - wrist) > 0:  # the thumb lies on the palm side
            b = -b
        return f, t, b

    def _add_twist(self, s):
        """A second forearm bone takes the turn of the hand gradually, so the wrist never wrings."""
        elbow, wrist = self.head(f"lowerarm_{s}"), self.head(f"hand_{s}")
        name = f"lowerarm_twist_{s}"
        self.bones[name] = (f"lowerarm_{s}", elbow.lerp(wrist, 0.5), wrist.copy())
        axis = wrist - elbow
        for v, w in zip(self.verts, self.weights):
            have = w.get(f"lowerarm_{s}", 0)
            if have:
                part = smooth(((v - elbow).dot(axis) / axis.length_squared - 0.1) / 0.75)
                w[f"lowerarm_{s}"] = have * (1 - part)
                w[name] = have * part

    def _add_grip(self, s):
        """Y of the grip bone is the axis of a held rod or handle, out of the fist on the thumb side."""
        f, t, b = self.hand[s]
        wrist = self.head(f"hand_{s}")
        knuckle = self.head(f"middle_01_{s}")
        at = wrist.lerp(knuckle, 0.82) - b * 0.030
        axis = (t * 0.82 + f * 0.57).normalized()
        self.bones[f"Grip{s.upper()}"] = (f"hand_{s}", at, at + axis * 0.07)

    def _build_armature(self):
        arm = bpy.data.armatures.new("PlayerRig")
        self.object = bpy.data.objects.new("PlayerRig", arm)
        bpy.context.collection.objects.link(self.object)
        bpy.context.view_layer.objects.active = self.object
        bpy.ops.object.mode_set(mode="EDIT")
        for name, (_, head, tail) in self.bones.items():
            bone = arm.edit_bones.new(name)
            bone.head, bone.tail = head, tail
        for name, (parent, _, _) in self.bones.items():
            if parent:
                arm.edit_bones[name].parent = arm.edit_bones[parent]
        bpy.ops.object.mode_set(mode="OBJECT")
        self.rest = {b.name: b.matrix_local.copy() for b in arm.bones}
        # parents before children
        self.order = []
        while len(self.order) < len(self.bones):
            self.order += [n for n, (p, _, _) in self.bones.items()
                           if n not in self.order and (not p or p in self.order)]
