"""Face marks and behaviour that the small animals share."""
import math

from mathutils import Quaternion, Vector

import animal_motion as motion
from animal_motion import LEGS, Pose, smooth
from animal_shape import ball, carve, loft, new_object, side_hit, union


def srgb(h):
    return tuple(((int(h[i:i + 2], 16) / 255) / 1.055 + 0.055 / 1.055) ** 2.4 for i in (0, 2, 4))


def mix(a, b, t):
    t = smooth(t)
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def face(ob, detail, eye, radius, nose=None, mouth=()):
    """eye = (f, z); nose = (f, z, r); mouth = points (f, z) on the jaw. Returns paint(co) -> colour or None."""
    hit, normal = side_hit(ob, *eye)
    eyes, marks = [], []
    for s in (1, -1):
        centre = Vector((hit.x * s, hit.y, hit.z)) - Vector((normal.x * s, normal.y, normal.z)) * radius * 0.3
        glint = centre + Vector((s * radius * 0.7, -radius * 0.38, radius * 0.38))
        union(ob, ball("eye", centre, radius, (0.75, 1.1, 0.95), 2 if detail else 1))
        if detail > 1:
            union(ob, ball("glint", glint, radius * 0.22, detail=1))
        eyes.append((centre, glint))
    if nose:
        f, z, r = nose
        marks.append((Vector((0, -f, z)), r))
    if detail > 1 and mouth:
        for s in (1, -1):
            points = []
            for f, z in mouth:
                h, _ = side_hit(ob, f, z)
                if h:
                    points.append(Vector((h.x * s, h.y, h.z)))
            width = radius * 0.2
            v, fc, _ = loft([(-p.y, p.z, p.x, width, width) for p in points], sides=6, steps=3)
            carve(ob, new_object("mouth", v, fc))
            marks += [(a.lerp(b, k / 4), width * 1.5) for a, b in zip(points, points[1:]) for k in range(5)]

    def paint(co):
        for centre, glint in eyes:
            if (co - glint).length < radius * 0.3:
                return srgb("f4f6ff")
            d = co - centre
            if Vector((d.x / 0.8, d.y / 1.15, d.z)).length < radius * 1.1:
                return srgb("0c0807")
        for at, r in marks:
            if (co - at).length < r:
                return srgb("140c0a")
        return None

    return paint


# ---------------------------------------------------------------- poses

NECK = ("Neck1", "Neck2", "Neck3")


def wave(t, k=1.0, shift=0.0):
    return math.sin(2 * math.pi * (k * t + shift))


def bump(t, at, width):
    return max(0.0, 1 - ((t - at) / width) ** 2) ** 2


def ramp(t, a, b):
    return smooth((t - a) / (b - a))


def neck(pose, a, head=0.0, turn=0.0, shares=(0.5, 0.32, 0.18)):
    for n, share in zip(NECK, shares):
        pose.turn(n, a * share)
    pose.turn("Head", head)
    if turn:
        for n in NECK + ("Head",):
            motion.yaw(pose, n, turn / 4)


def ears(pose, forward=0.0, out=0.0, only=None):
    for side, s in (("L", 1), ("R", -1)):
        if only and side != only:
            continue
        pose.turn("Ear." + side, forward)
        pose.rot["Ear." + side] = Quaternion((0, 1, 0), math.radians(out * s)) @ pose.rot["Ear." + side]


def breathe(pose, t, amount=1.0):
    pose.turn("Spine2", 1.0 * wave(t) * amount)
    pose.turn("Chest", -1.0 * wave(t) * amount)
    neck(pose, 1.4 * wave(t, 1, -0.1) * amount)


def folded(bones, pose, which, side, angles):
    """Sets every leg bone to an absolute direction in the side plane (0 = forward, -90 = down)."""
    chain = motion.spine_leg(which, side)
    q = pose.solve(bones)[bones[chain[0]][0]][1]
    total = math.degrees(2 * math.atan2(-q.x, q.w))
    for name, a in zip(chain, angles):
        v = bones[name][2] - bones[name][1]
        d = (a - math.degrees(math.atan2(v.z, -v.y)) - total + 180) % 360 - 180
        pose.turn(name, d)
        total += d


def blend_legs(bones, pose, target_body, which, angles, w):
    """Both legs of one pair go from standing (w = 0) to the folded angles (w = 1)."""
    for side in "LR":
        chain = motion.spine_leg(which, side)
        motion.reach(pose, bones, which, side, motion.fetlock(bones, which, side), 0.0, {})
        folded(bones, target_body, which, side, angles)
        for name in chain:
            pose.rot[name] = pose.rot[name].slerp(target_body.rot.get(name, Quaternion()), w)


def gaits(rig, bones, table):
    made, slide = {}, {}
    for name, g in table.items():
        frames = [motion.gait(bones, i / g["frames"], g) for i in range(g["frames"] + 1)]
        slide[name] = max(w for _, w in frames)
        made[name] = motion.write(rig, bones, name, [p for p, _ in frames])
    return made, slide


def clip(rig, bones, name, frames, pose_at):
    return motion.write(rig, bones, name, [pose_at(i / frames) for i in range(frames + 1)])
