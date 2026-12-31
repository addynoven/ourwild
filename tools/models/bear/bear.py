"""The brown bear: proportions, fur, colours and behaviour."""
import math

import bpy
import numpy as np
from mathutils import Quaternion, Vector

import animal_motion as motion
import animal_shape as shape
from animal_motion import LEGS, Pose, smooth
from animal_shape import P, ball, loft, mirrored, new_object, side_hit, union

shape.VOXEL = 0.011

# Points are (f, z): forward and up, metres. 1.15 m at the shoulder, 2.1 m from nose to rump.
BEAR = {
    "name": "Bear",
    "leg_x": {"front": 0.21, "hind": 0.205},
    "neck_blend": 0.2,
    "joints": {
        "spine": [(-0.72, 0.92), (-0.42, 0.95), (-0.12, 0.97), (0.18, 0.99), (0.46, 0.95)],
        "neck": [(0.46, 0.95), (0.58, 0.94), (0.69, 0.925), (0.80, 0.90)],
        "nose": (1.12, 0.775),
        "jaw": [(0.86, 0.785), (1.09, 0.737)],
        "tail": [(-0.96, 0.86), (-1.02, 0.80), (-1.05, 0.74)],
        "ear": [(0.80, 1.00, 0.125), (0.787, 1.12, 0.165)],
        # shoulder blade top, shoulder, elbow, wrist, heel of the palm, mid paw, toes
        "front": [(0.30, 1.08), (0.46, 0.80), (0.28, 0.57), (0.34, 0.17), (0.34, 0.06), (0.43, 0.04), (0.52, 0.02)],
        # hip, knee, heel, ball of the foot, mid paw, toes
        "hind": [(-0.70, 0.90), (-0.50, 0.58), (-0.76, 0.17), (-0.68, 0.055), (-0.59, 0.04), (-0.50, 0.02)],
    },
}


def jaw_line(f):
    (f0, z0), (f1, z1) = BEAR["joints"]["jaw"]
    return z0 + (z1 - z0) * (f - f0) / (f1 - f0)


def tuft(base, tip, width=0.055, thick=0.036):
    """A flat pointed lock of fur from base (inside the body) to tip; points are (f, z, x)."""
    rows = [tuple(b + (e - b) * t for b, e in zip(base, tip)) + (width * k, thick * k)
            for t, k in ((0, 1.0), (0.45, 0.82), (0.8, 0.5), (1, 0.2))]
    return loft(rows, 8, steps=2)


# (owner tube, base, tip, width): chest, belly, elbows, thighs, throat, cheeks, hump
TUFTS = [
    ("torso", (0.50, 0.58, 0.0), (0.44, 0.45, 0.0), 0.09),
    ("torso", (0.57, 0.67, 0.08), (0.54, 0.55, 0.09), 0.075),
    ("torso", (0.40, 0.54, 0.10), (0.31, 0.44, 0.11), 0.075),
    ("torso", (0.24, 0.50, 0.0), (0.11, 0.40, 0.0), 0.09),
    ("torso", (0.10, 0.51, 0.13), (-0.03, 0.42, 0.14), 0.08),
    ("torso", (-0.08, 0.50, 0.0), (-0.22, 0.40, 0.0), 0.09),
    ("torso", (-0.26, 0.50, 0.13), (-0.40, 0.41, 0.14), 0.08),
    ("torso", (-0.44, 0.47, 0.0), (-0.58, 0.37, 0.0), 0.09),
    ("torso", (-0.58, 0.49, 0.12), (-0.70, 0.40, 0.13), 0.075),
    ("torso", (-0.90, 0.60, 0.12), (-1.00, 0.50, 0.13), 0.07),
    ("torso", (0.30, 1.12, 0.0), (0.14, 1.165, 0.0), 0.10),
    ("torso", (0.04, 1.02, 0.0), (-0.10, 1.045, 0.0), 0.09),
    ("neck", (0.70, 0.73, 0.08), (0.65, 0.63, 0.09), 0.075),
    ("neck", (0.62, 0.70, 0.0), (0.57, 0.59, 0.0), 0.08),
    ("head", (0.84, 0.83, 0.15), (0.78, 0.75, 0.19), 0.06),
    ("front", (0.22, 0.63, 0.22), (0.10, 0.55, 0.23), 0.075),
    ("front", (0.22, 0.50, 0.215), (0.13, 0.41, 0.22), 0.07),
    ("front", (0.26, 0.34, 0.21), (0.20, 0.26, 0.215), 0.055),
    ("hind", (-0.72, 0.57, 0.20), (-0.86, 0.48, 0.21), 0.075),
    ("hind", (-0.73, 0.42, 0.205), (-0.85, 0.34, 0.21), 0.065),
]


def tubes(spec):
    """name -> loft. Rows are (f, z, x, half width, half height across the path)."""
    out = {}

    def add(name, rows, sides=24, across=(1, 0, 0)):
        out[name] = loft(rows, sides, across=across)

    add("torso", [
        (-1.00, 0.74, 0, 0.09, 0.10),
        (-0.93, 0.72, 0, 0.22, 0.24),
        (-0.76, 0.72, 0, 0.31, 0.32),
        (-0.50, 0.73, 0, 0.33, 0.31),
        (-0.18, 0.72, 0, 0.33, 0.29),
        (0.10, 0.76, 0, 0.31, 0.33),
        (0.30, 0.81, 0, 0.30, 0.37),
        (0.46, 0.82, 0, 0.25, 0.32),
        (0.58, 0.82, 0, 0.14, 0.20)])
    add("torso.hump", [
        (0.00, 1.00, 0, 0.12, 0.06),
        (0.20, 1.075, 0, 0.20, 0.10),
        (0.37, 1.07, 0, 0.19, 0.095),
        (0.50, 1.00, 0, 0.11, 0.06)])
    add("neck", [
        (0.42, 0.86, 0, 0.22, 0.28),
        (0.56, 0.88, 0, 0.20, 0.25),
        (0.68, 0.88, 0, 0.175, 0.21),
        (0.78, 0.88, 0, 0.16, 0.185)])
    # broad skull, dished face, blunt muzzle; the lower jaw is its own tube so there is a real mouth
    add("head", [
        (0.74, 0.900, 0, 0.130, 0.140),
        (0.82, 0.905, 0, 0.172, 0.155),
        (0.90, 0.885, 0, 0.160, 0.128),
        (0.97, 0.842, 0, 0.105, 0.088),
        (1.04, 0.822, 0, 0.076, 0.060),
        (1.10, 0.805, 0, 0.068, 0.054),
        (1.128, 0.798, 0, 0.052, 0.044)])
    add("head.jaw", [
        (0.84, 0.785, 0, 0.115, 0.050),
        (0.95, 0.748, 0, 0.080, 0.034),
        (1.03, 0.726, 0, 0.058, 0.026),
        (1.07, 0.720, 0, 0.042, 0.020)])
    add("tail", [
        (-0.95, 0.86, 0, 0.050, 0.040),
        (-1.02, 0.80, 0, 0.045, 0.035),
        (-1.05, 0.74, 0, 0.022, 0.018)], 16)
    counts = {}
    for side, s in (("L", 1), ("R", -1)):
        flip = (lambda r: r) if s > 0 else mirrored
        add("ear." + side, flip([
            (0.800, 1.000, 0.125, 0.050, 0.030),
            (0.795, 1.050, 0.145, 0.064, 0.027),
            (0.790, 1.100, 0.160, 0.052, 0.023),
            (0.787, 1.126, 0.167, 0.026, 0.017)]), 16)
        add("front." + side, flip([
            (0.30, 1.02, 0.16, 0.090, 0.160),
            (0.40, 0.82, 0.20, 0.120, 0.180),
            (0.33, 0.62, 0.22, 0.110, 0.160),
            (0.31, 0.45, 0.215, 0.100, 0.130),
            (0.33, 0.28, 0.21, 0.090, 0.110),
            (0.34, 0.16, 0.21, 0.085, 0.100),
            (0.36, 0.075, 0.21, 0.088, 0.105)]))
        add(f"front.{side}.paw", flip([
            (0.29, 0.062, 0.21, 0.080, 0.056),
            (0.40, 0.056, 0.212, 0.097, 0.052),
            (0.49, 0.046, 0.215, 0.092, 0.041),
            (0.53, 0.040, 0.215, 0.072, 0.031)]))
        add("hind." + side, flip([
            (-0.72, 0.95, 0.15, 0.100, 0.200),
            (-0.62, 0.76, 0.20, 0.140, 0.260),
            (-0.55, 0.58, 0.22, 0.130, 0.210),
            (-0.62, 0.42, 0.215, 0.105, 0.150),
            (-0.72, 0.27, 0.21, 0.088, 0.115),
            (-0.75, 0.16, 0.205, 0.080, 0.100),
            (-0.73, 0.075, 0.205, 0.080, 0.100)]))
        add(f"hind.{side}.paw", flip([
            (-0.81, 0.062, 0.205, 0.068, 0.052),
            (-0.68, 0.056, 0.207, 0.090, 0.052),
            (-0.57, 0.047, 0.21, 0.094, 0.042),
            (-0.50, 0.040, 0.21, 0.072, 0.031)]))
    for owner, base, tip, width in TUFTS:
        for s in ((1, -1) if base[2] else (1,)):
            n = counts[owner] = counts.get(owner, 0) + 1
            side = ("L." if s > 0 else "R.") if owner in ("front", "hind") else ""
            out[f"{owner}.{side}tuft{n}"] = tuft((base[0], base[1], base[2] * s), (tip[0], tip[1], tip[2] * s), width)
    return out


def claw(f0, x, length, radius):
    """A curved horn point of 14 triangles."""
    verts, faces = [], []
    for f, z, r in ((f0, 0.044, radius), (f0 + length * 0.55, 0.036, radius * 0.7)):
        verts += [P(f, z + r, x), P(f, z, x + r), P(f, z - r, x), P(f, z, x - r)]
    verts.append(P(f0 + length, 0.006, x))
    faces.append((3, 2, 1, 0))
    for i in range(4):
        j = (i + 1) % 4
        faces.append((i, j, j + 4, i + 4))
        faces.append((i + 4, j + 4, 8))
    return verts, faces, [1.0] * 9


def claw_parts(spec, detail=2):
    """Five claws a paw (three wide ones on the middle level)."""
    out = {}
    spread = (-0.062, -0.031, 0.0, 0.031, 0.062) if detail > 1 else (-0.05, 0.0, 0.05)
    for which, tip, x0, length in (("front", 0.515, 0.215, 0.095), ("hind", -0.515, 0.21, 0.07)):
        for s, side in ((1, "L"), (-1, "R")):
            for i, dx in enumerate(spread):
                back = 0.03 * (abs(dx) / 0.062) ** 2
                out[f"claw.{which}.{side}.{i}"] = claw(tip - back, s * (x0 + dx), length - back * 0.5,
                                                       0.013 if detail > 1 else 0.018)
    return out


NOSE, NOSE_R, NOSE_SQUASH = (1.135, 0.822), 0.046, (1.0, 0.85, 0.8)
EYE_R, RIM_R = 0.0185, 0.026


def cut(ob, other):
    shape.apply_modifier(ob, "BOOLEAN", operation="DIFFERENCE", solver="EXACT", object=other)
    bpy.data.objects.remove(other)


def additions(spec, ob, detail):
    """Eyes in a dark rim, the nose with its nostrils, hollow ears and claws: joined into the one surface."""
    hit, normal = side_hit(ob, 0.965, 0.898)
    marks = {"eyes": [], "nose": P(*NOSE), "nostrils": []}
    for s in (1, -1):
        out = Vector((normal.x * s, normal.y, normal.z))
        skin = Vector((hit.x * s, hit.y, hit.z))
        centre, rim = skin - out * 0.011, skin - out * 0.020
        if detail:
            union(ob, ball("rim", rim, RIM_R, detail=2))
        union(ob, ball("eye", centre, EYE_R, detail=2 if detail else 1))
        spark = centre + (out + Vector((0, -0.45, 0.55))).normalized() * EYE_R
        marks["eyes"].append((centre, rim, spark))
    union(ob, ball("nose", P(*NOSE), NOSE_R, NOSE_SQUASH, 2 if detail else 1))
    if detail > 1:
        for s in (1, -1):
            hole = P(NOSE[0] + 0.035, NOSE[1] - 0.008, s * 0.018)
            cut(ob, ball("nostril", hole, 0.0115, detail=1))
            marks["nostrils"].append(hole)
    if detail:
        for s in (1, -1):
            cut(ob, ball("scoop", P(0.834, 1.066, s * 0.149), 0.043, (1.0, 0.62, 1.0), 2 if detail > 1 else 1))
        for verts, faces, _ in claw_parts(spec, detail).values():
            union(ob, new_object("claw", verts, faces))
    return marks


def srgb(h):
    return tuple(((int(h[i:i + 2], 16) / 255) / 1.055 + 0.055 / 1.055) ** 2.4 for i in (0, 2, 4))


def mix(a, b, t):
    t = smooth(t)
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def painter(spec, labels, marks):
    """Coat shades run smoothly from point to point over wide bands; eyes, nose, mouth, ears and claws
    are whole planes of one colour."""
    coat, top, light = srgb("634029"), srgb("7a5838"), srgb("8a6843")
    dark, under = srgb("2c1b11"), srgb("46291a")
    pale, horn = srgb("c4a377"), srgb("b8ac96")

    def colour(co, centre, vi):
        for hole in marks["nostrils"]:
            if (centre - hole).length < 0.0128:
                return srgb("040303")
        d = centre - marks["nose"]
        if Vector((d.x / NOSE_SQUASH[0], d.y / NOSE_SQUASH[1], d.z / NOSE_SQUASH[2])).length < NOSE_R * 1.03:
            return srgb("19120f")
        for eye, rim, spark in marks["eyes"]:
            if (centre - eye).length < EYE_R * 1.02:
                return srgb("f4f6ff") if (centre - spark).length < 0.0062 else srgb("3a2312")
            if (centre - rim).length < RIM_R * 1.02:
                return srgb("0c0706")
        part, t = labels.at(centre)
        kind = part.split(".")[0]
        if kind == "claw":
            return horn
        f, z, x = -co.y, co.z, abs(co.x)
        c = mix(under, coat, (z - 0.50) / 0.22)
        c = mix(c, top, (z - 0.88) / 0.24)
        hump = 1.2 - math.hypot((f - 0.25) / 0.42, (z - 1.16) / 0.28)
        c = mix(c, light, hump / 1.0)
        if kind not in ("head", "ear"):
            c = mix(c, dark, (0.66 - z) / 0.36)
        if kind == "head":
            c = mix(c, top, (f - 0.78) / 0.14)
            c = mix(c, pale, (f - 0.89) / 0.17)
            fc, zc = -centre.y, centre.z
            # only the planes inside the mouth, not the lips seen from the side: no ragged dark edge
            inside = 0.083 - (fc - 0.97) * 0.285
            if 0.985 < fc < 1.075 and abs(centre.x) < inside and abs(zc - jaw_line(fc) - 0.004) < 0.011:
                return srgb("4a2c1c")
        if kind == "ear":
            fc, zc, xc = -centre.y, centre.z, abs(centre.x)
            c = mix(coat, dark, 0.35)
            axis = 0.125 + (zc - 1.0) * 0.33
            if fc > 0.80 - (zc - 1.0) * 0.1 + 0.006 and abs(xc - axis) < 0.043 and 1.02 < zc < 1.115:
                c = srgb("241610")
        return c

    return colour


# ---------------------------------------------------------------- behaviour

NECK = ("Neck1", "Neck2", "Neck3")


def wave(t, k=1.0, shift=0.0):
    return math.sin(2 * math.pi * (k * t + shift))


def bump(t, at, width):
    return max(0.0, 1 - ((t - at) / width) ** 2) ** 2


def yaw(pose, bone, a):
    """Turn to the bear's left (degrees), on top of the bone's pitch."""
    pose.rot[bone] = Quaternion((0, 0, 1), math.radians(a)) @ pose.rot.get(bone, Quaternion())


def neck(pose, a, head=0.0):
    for n, share in zip(NECK, (0.45, 0.33, 0.22)):
        pose.turn(n, a * share)
    pose.turn("Head", head)


def neck_yaw(pose, a):
    for n, share in zip(NECK + ("Head",), (0.22, 0.26, 0.26, 0.26)):
        yaw(pose, n, a * share)


def ears(pose, forward=0.0, out=0.0, only=None):
    for side, s in (("L", 1), ("R", -1)):
        if only and side != only:
            continue
        pose.turn("Ear." + side, forward)
        pose.rot["Ear." + side] = Quaternion((0, 1, 0), math.radians(out * s)) @ pose.rot["Ear." + side]


def breathe(pose, t, amount=1.0):
    pose.turn("Spine2", 0.9 * wave(t) * amount)
    pose.turn("Chest", -0.9 * wave(t) * amount)
    neck(pose, 1.0 * wave(t, 1, -0.1) * amount)


def roll(pose, a):
    """Tips the shoulders (left one up for a < 0); the legs are set upright again by unroll."""
    pose.rot["Chest"] = pose.rot.get("Chest", Quaternion()) @ Quaternion((0, 1, 0), math.radians(a))
    pose.rolled = a


def unroll(pose):
    a = getattr(pose, "rolled", 0.0)
    if a:
        for bone, share in (("Scapula.L", 1.0), ("Scapula.R", 1.0), ("Neck1", 0.55)):
            pose.rot[bone] = Quaternion((0, 1, 0), math.radians(-a * share)) @ pose.rot.get(bone, Quaternion())
    return pose


def idle(bones, n=100):
    out = []
    for i in range(n + 1):
        t = i / n
        p = Pose()
        p.shift = Vector((0, 0, 0.004 * wave(t)))
        breathe(p, t, 1.3)
        neck(p, -2 + 2.5 * wave(t, 1, 0.15), 1.5 * wave(t, 1, 0.3))
        neck_yaw(p, 7 * wave(t, 1, 0.05))
        flick = bump(t, 0.36, 0.06) - 0.6 * bump(t, 0.45, 0.05)
        ears(p, -12 * flick, 20 * flick, only="R")
        shut(p, t)
        motion.stand(p, bones)
        out.append(p)
    return out


def look(bones, n=100):
    out = []
    for i in range(n + 1):
        t = i / n
        up = smooth(t / 0.16) * (1 - smooth((t - 0.84) / 0.16))
        s = min(max((t - 0.12) / 0.76, 0.0), 1.0)
        p = Pose()
        breathe(p, t, 0.6)
        neck(p, 24 * up, -9 * up)
        neck_yaw(p, 38 * math.sin(2 * math.pi * s) * up)
        ears(p, 14 * up, -6 * up)
        shut(p, t)
        motion.stand(p, bones)
        out.append(p)
    return out


def growl(bones, n=76):
    out = []
    for i in range(n + 1):
        t = i / n
        g = smooth(t / 0.2) * (1 - smooth((t - 0.72) / 0.28))
        p = Pose()
        p.shift = Vector((0, -0.07 * g, -0.05 * g))
        p.turn("Spine2", 3.5 * g)
        p.turn("Chest", -5 * g)
        neck(p, -13 * g, 15 * g)
        neck_yaw(p, 5 * g * wave(t, 4))
        p.turn("Jaw", SHUT * (1 - g) - 30 * g * (0.82 + 0.18 * abs(wave(t, 5))))
        ears(p, -28 * g, 10 * g)
        motion.stand(p, bones)
        out.append(p)
    return out


def eat(bones, n=120):
    """Picks berries off a bush in front of it at nose height: three pulls, chewing between."""
    out = []
    for i in range(n + 1):
        t = i / n
        ph = (t * 3) % 1.0
        r = 0.5 - 0.5 * math.cos(2 * math.pi * ph)
        p = Pose()
        p.shift = Vector((0, -0.06 * r, -0.025 * r))
        p.turn("Chest", -2 * r)
        neck(p, 9 * r - 5, 9 * r)
        neck_yaw(p, 12 * wave(t) + 9 * bump(ph, 0.68, 0.16))
        p.turn("Jaw", SHUT - 28 * bump(ph, 0.42, 0.16) - 12 * abs(wave(t, 13)) * (1 - r))
        ears(p, 5 * r)
        motion.stand(p, bones, {("Front", "R"): 0.05})
        out.append(p)
    return out


SHUT = 10.5  # the mouth is modelled a little open; this turn of the jaw closes it
ARMS = (("UpperArm", 0), ("Forearm", -30), ("FrontCannon", -28), ("FrontPastern", -42))


def shut(p, t):
    """Mouth closed, with a breath of movement so the file keeps the channel."""
    p.turn("Jaw", SHUT + 0.9 * wave(t, 2))


def stand_up(bones, n=160):
    """Rears up on the hind legs, looks left and right, comes down on the front paws."""
    out = []
    for i in range(n + 1):
        t = i / n
        u = smooth((t - 0.03) / 0.22) * (1 - smooth((t - 0.79) / 0.18))
        s = min(max((t - 0.27) / 0.50, 0.0), 1.0)
        p = Pose()
        p.shift = Vector((0, 0.03 * u, -0.14 * u - 0.05 * math.sin(math.pi * u)))
        p.turn("Hips", 62 * u)
        p.turn("Spine1", 2 * u)
        p.turn("Spine2", -4 * u + 0.8 * wave(t, 4) * u)
        p.turn("Chest", -8 * u)
        p.turn("Jaw", SHUT - 13 * u)
        neck(p, -24 * u - 9 * bump(t, 0.965, 0.035), -16 * u)
        neck_yaw(p, 42 * math.sin(2 * math.pi * s) * u)
        ears(p, 12 * u)
        for side, s2 in (("L", 1), ("R", -1)):
            motion.reach(p, bones, "Hind", side, motion.fetlock(bones, "Hind", side), 0.0, {"Thigh": (-60 * u, 0.5)})
            for name, a in ARMS:
                p.turn(f"{name}.{side}", (a + 5 * s2 * wave(t, 2)) * u)
            # elbows out, round the barrel of the chest
            arm = f"UpperArm.{side}"
            p.rot[arm] = Quaternion((0, 1, 0), math.radians(-17 * s2 * u)) @ p.rot[arm]
        out.append(p)
    return out


def folded(bones, pose, which, side, angles):
    """angles: absolute direction (deg, 0 = forward, -90 = down) of every segment of the leg."""
    chain = motion.spine_leg(which, side)
    solved = pose.solve(bones)
    q = solved[bones[chain[0]][0]][1]
    total = math.degrees(2 * math.atan2(-q.x, q.w))
    for name, a in zip(chain, angles):
        v = bones[name][2] - bones[name][1]
        rest = math.degrees(math.atan2(v.z, -v.y))
        d = (a - rest - total + 180) % 360 - 180
        pose.turn(name, d)
        total += d


LIE_FRONT = (-70, -115, -3, -5, -12, -12)
LIE_HIND = (-45, -172, -30, -10, -10)


def sleep(bones, n=120):
    """Lies curled to its left, the head by the fore paws; one slow breath is the whole clip."""
    out = []
    for i in range(n + 1):
        t = i / n
        b = 0.5 - 0.5 * math.cos(2 * math.pi * t)
        p = Pose()
        p.shift = Vector((0, 0, -0.42 + 0.014 * b))
        for bone, a, lift in (("Spine1", 15, 1.2), ("Spine2", 17, 1.5), ("Chest", 17, -1.5)):
            p.turn(bone, lift * b)
            yaw(p, bone, a)
        for bone, a, down in (("Neck1", 22, -14), ("Neck2", 22, -12), ("Neck3", 20, -8)):
            p.turn(bone, down + 1.0 * b)
            yaw(p, bone, a)
        p.turn("Head", 12 - 2.0 * b)
        yaw(p, "Head", 16 + 1.2 * b)
        ears(p, -10, 10)
        p.turn("Tail1", -10)
        shut(p, t)
        for which, side in LEGS:
            folded(bones, p, which, side, LIE_FRONT if which == "Front" else LIE_HIND)
            # every joint breathes a little, so no channel of this clip is left out of the file
            for k, name in enumerate(motion.spine_leg(which, side)):
                p.turn(name, (1.0 if k % 2 else -1.0) * b)
        out.append(p)
    return out


SWIM = {("Front", "L"): 0.0, ("Hind", "R"): 0.1, ("Front", "R"): 0.5, ("Hind", "L"): 0.6}


def swim(bones, n=40):
    """Paddles like a dog, the head held out of the water (water line at 0.95 m)."""
    out = []
    for i in range(n + 1):
        t = i / n
        p = Pose()
        p.shift = Vector((0, 0, 0.015 * wave(t, 2)))
        p.turn("Hips", 4 + 1.2 * wave(t, 2, 0.2))
        neck(p, 20 + 2 * wave(t, 2, 0.3), -8)
        neck_yaw(p, 3 * wave(t))
        ears(p, -12)
        shut(p, t)
        for which, side in LEGS:
            ph = 2 * math.pi * (t - SWIM[which, side])
            centre = motion.fetlock(bones, which, side) + np.array((0.10 if which == "Front" else 0.03, 0.30))
            target = centre + np.array((0.20 * math.sin(ph), 0.13 * math.cos(ph)))
            motion.reach(p, bones, which, side, target, -45 * max(0.0, math.cos(ph)), {})
        out.append(p)
    return out


def walk_body(p, t):
    p.shift = Vector((0, 0, -0.05 + 0.012 * wave(t, 2, 0.1)))
    p.turn("Hips", 1.4 * wave(t, 2))
    p.turn("Spine2", -1.4 * wave(t, 2))
    neck(p, -8 + 3 * wave(t, 2, 0.3), -3 * wave(t, 2, 0.3))
    neck_yaw(p, 7 * wave(t, 1, 0.1))
    roll(p, -4.5 * math.cos(2 * math.pi * (t - 0.57)))
    p.turn("Tail1", 4 * wave(t, 2))
    shut(p, t)


def run_body(p, t):
    # hinds push at 0..0.3, the bear is in the air, fores land at 0.5; the back folds and stretches
    p.shift = Vector((0, 0, -0.06 + 0.07 * wave(t, 2, -0.3) * (1.0 if 0.2 < t < 0.55 else 0.6)))
    p.turn("Hips", 6.5 * wave(t, 1, 0.12))
    p.turn("Spine1", -4 * wave(t, 1, -0.1))
    p.turn("Spine2", -6 * wave(t, 1, -0.1))
    p.turn("Chest", -3 * wave(t, 1, 0.1))
    neck(p, -10 - 7 * wave(t, 1, 0.1), 6 - 3 * wave(t))
    ears(p, -25, 6)
    shut(p, t)


GAITS = {
    "Walk": {"frames": 36, "speed": 0.9, "duty": 0.64, "lift": 0.09, "fold": 0.5, "body": walk_body,
             "centre": {"Front": 0.0, "Hind": 0.02},
             "offset": {("Hind", "L"): 0.0, ("Front", "L"): 0.25, ("Hind", "R"): 0.5, ("Front", "R"): 0.75}},
    "Run": {"frames": 16, "speed": 7.0, "duty": 0.17, "lift": 0.20, "fold": 0.9, "body": run_body,
            "centre": {"Front": 0.05, "Hind": 0.08},
            "offset": {("Hind", "L"): 0.0, ("Hind", "R"): 0.10, ("Front", "L"): 0.46, ("Front", "R"): 0.58}},
}


def actions(rig, bones):
    made, slide = {}, {}
    for name, fn in (("Idle", idle), ("Look", look), ("StandUp", stand_up), ("Growl", growl), ("Eat", eat),
                     ("Sleep", sleep), ("Swim", swim)):
        made[name] = motion.write(rig, bones, name, fn(bones))
    for name, g in GAITS.items():
        frames = [motion.gait(bones, i / g["frames"], g) for i in range(g["frames"] + 1)]
        slide[name] = max(w for _, w in frames)
        made[name] = motion.write(rig, bones, name, [unroll(p) for p, _ in frames])
    return made, slide
