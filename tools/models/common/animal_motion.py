"""Actions for four-legged animals: gaits by inverse kinematics, gestures by joint angles.

All angles are in the side plane, degrees, positive = the bone's far end swings forward and up.
"""
import math

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

from animal_rig import spine_leg

FPS = 30
LEGS = (("Hind", "L"), ("Front", "L"), ("Hind", "R"), ("Front", "R"))


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def pitch(a):
    return Quaternion((1, 0, 0), -math.radians(a))


class Pose:
    """rot[bone] is a turn in armature axes relative to the parent; shift moves the hips."""

    def __init__(self):
        self.rot = {}
        self.shift = Vector((0, 0, 0))

    def turn(self, bone, a):
        self.rot[bone] = pitch(a) @ self.rot.get(bone, Quaternion())

    def solve(self, bones):
        out = {}
        for n, (parent, head, _) in bones.items():
            q = self.rot.get(n, Quaternion())
            if parent is None:
                out[n] = (head.copy(), q)
                continue
            ph, pq = out[parent]
            h = ph + pq @ (head - bones[parent][1])
            if n == "Hips":
                h += self.shift
            out[n] = (h, pq @ q)
        return out


def fz(v):
    return np.array((-v.y, v.z))


def rot2(a):
    c, s = math.cos(a), math.sin(a)
    return np.array(((c, -s), (s, c)))


def reach(pose, bones, which, side, target, foot_angle, prefer):
    """Turn the leg so the fetlock lands on target (f, z); foot_angle is the pastern's world turn."""
    chain = spine_leg(which, side)
    upper, foot = chain[:-2], chain[-2:]
    solved = pose.solve(bones)
    parent = bones[upper[0]][0]
    ph, pq = solved[parent]
    start = fz(ph + pq @ (bones[upper[0]][1] - bones[parent][1]))
    base = 2 * math.atan2(-pq.x, pq.w)  # parent's own pitch
    vectors = [fz(bones[n][2] - bones[n][1]) for n in upper]
    want = np.radians([prefer.get(n.split(".")[0], (0, 1))[0] for n in upper])
    stiff = np.array([prefer.get(n.split(".")[0], (0, 1))[1] for n in upper]) * 0.014
    d = want.copy()

    def end(d):
        p, a = start.copy(), base
        for v, x in zip(vectors, d):
            a += x
            p = p + rot2(a) @ v
        return p

    goal = np.array(target)
    for _ in range(40):
        r = np.concatenate((end(d) - goal, stiff * (d - want)))
        jac = np.zeros((len(r), len(d)))
        for k in range(len(d)):
            e = d.copy()
            e[k] += 1e-5
            jac[:, k] = (np.concatenate((end(e) - goal, stiff * (e - want))) - r) / 1e-5
        step = np.linalg.solve(jac.T @ jac + 1e-6 * np.eye(len(d)), -jac.T @ r)
        d += np.clip(step, -0.3, 0.3)
    total = base
    for n, x in zip(upper, d):
        pose.rot[n] = pitch(math.degrees(x))
        total += x
    pose.rot[foot[0]] = pitch(foot_angle - math.degrees(total))
    pose.rot[foot[1]] = Quaternion()
    return float(np.linalg.norm(end(d) - goal))


def fetlock(bones, which, side):
    return fz(bones[spine_leg(which, side)[-2]][1])


def stand(pose, bones, offsets=None):
    """All four feet where they rest (moved by offsets[(which, side)] in f)."""
    for which, side in LEGS:
        t = fetlock(bones, which, side) + np.array(((offsets or {}).get((which, side), 0.0), 0.0))
        straight = {"Scapula": (0, 8), "Forearm": (0, 3), "FrontCannon": (0, 5)} if which == "Front" else {}
        reach(pose, bones, which, side, t, 0.0, straight)


def gait(bones, phase, g):
    """One frame of a gait; phase 0..1. Planted feet move back at exactly g['speed']."""
    pose = Pose()
    g["body"](pose, phase)
    worst = 0.0
    sweep = g["speed"] * g["frames"] / FPS * g["duty"]
    for which, side in LEGS:
        p = (phase - g["offset"][which, side]) % 1.0
        home = fetlock(bones, which, side) + np.array((g["centre"][which], 0.0))
        prefer, foot = {}, 0.0
        if p < g["duty"]:
            f, up = sweep * (0.5 - p / g["duty"]), 0.0
        else:
            s = (p - g["duty"]) / (1 - g["duty"])
            # leaves and lands moving backwards with the ground, so no jerk and no skid
            m = -sweep / g["duty"] * (1 - g["duty"])
            h1, h2 = 2 * s ** 3 - 3 * s ** 2 + 1, -2 * s ** 3 + 3 * s ** 2
            f = h1 * -sweep / 2 + h2 * sweep / 2 + m * ((s ** 3 - 2 * s ** 2 + s) + (s ** 3 - s ** 2))
            fold = math.sin(math.pi * s ** 0.8) ** 1.5
            up = g["lift"] * math.sin(math.pi * s ** 0.8)
            k = g["fold"] * fold
            if which == "Front":
                prefer = {"Scapula": (8 * fold, 2), "Forearm": (28 * k, 0.6), "FrontCannon": (-95 * k, 0.5)}
            else:
                prefer = {"Thigh": (18 * k, 0.8), "Shin": (-28 * k, 0.6), "HindCannon": (40 * k, 0.6)}
            foot = -70 * fold * g["fold"] + 15 * math.sin(math.pi * max(0, s - 0.6) / 0.4)
        err = reach(pose, bones, which, side, home + np.array((f, up)), foot, prefer)
        if p < g["duty"]:
            worst = max(worst, err)
    return pose, worst


def aim(pose, bones, name, direction):
    """Points a bone along `direction` (armature axes), whatever its parents do."""
    parent = bones[name][0]
    turned = pose.solve(bones)[parent][1]
    rest = (bones[name][2] - bones[name][1]).normalized()
    pose.rot[name] = turned.inverted() @ rest.rotation_difference(direction.normalized())


def tail(pose, bones, elevations, yaws):
    """One angle up and one to the animal's left (degrees, 0 = straight back) for each tail bone."""
    for i, (e, y) in enumerate(zip(elevations, yaws)):
        e, y = math.radians(e), math.radians(y)
        aim(pose, bones, f"Tail{i + 1}", Vector((math.sin(y) * math.cos(e), math.cos(y) * math.cos(e), math.sin(e))))


def yaw(pose, bone, a):
    """Turn to the animal's left for bones that point forward."""
    pose.rot[bone] = Quaternion((0, 0, 1), math.radians(a)) @ pose.rot.get(bone, Quaternion())


def write(rig, bones, name, poses):
    """Keys a list of Pose as an action."""
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = action
    rest = {n: rig.data.bones[n].matrix_local for n in bones}
    last = {}
    for frame, pose in enumerate(poses):
        solved = pose.solve(bones)
        world = {n: Matrix.Translation(h) @ (q.to_matrix() @ rest[n].to_3x3()).to_4x4() for n, (h, q) in solved.items()}
        for n, (parent, _, _) in bones.items():
            if parent is None:
                continue
            basis = (rest[parent].inverted() @ rest[n]).inverted() @ (world[parent].inverted() @ world[n])
            pb = rig.pose.bones[n]
            pb.rotation_mode = "QUATERNION"
            q = basis.to_quaternion()
            if n in last:
                q.make_compatible(last[n])
            last[n] = q
            pb.rotation_quaternion = q
            pb.keyframe_insert("rotation_quaternion", frame=frame)
            if n == "Hips":
                pb.location = basis.to_translation()
                pb.keyframe_insert("location", frame=frame)
    return action


def use(rig, action):
    rig.animation_data.action = action
    if action.slots:
        rig.animation_data.action_slot = action.slots[0]
