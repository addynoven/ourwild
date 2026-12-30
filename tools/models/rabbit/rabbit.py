"""The rabbit: 25 cm to the top of its back, sitting on long hind feet."""
from mathutils import Vector

import animal_acts as acts
import animal_motion as motion
from animal_acts import breathe, bump, ears, mix, neck, ramp, srgb, wave
from animal_motion import Pose
from animal_shape import hollow, loft, mirrored

RABBIT = {
    "name": "Rabbit",
    "scale": 0.27,
    "frame": 0.31,
    "mid_z": 0.175,
    "mid_f": 0.02,
    "tall": 1.2,
    "voxel": 0.0024,
    "leg_x": {"front": 0.033, "hind": 0.052},
    "joints": {
        "spine": [(-0.075, 0.135), (-0.040, 0.150), (-0.005, 0.145), (0.030, 0.135), (0.062, 0.135)],
        "neck": [(0.062, 0.135), (0.078, 0.158), (0.094, 0.180), (0.108, 0.198)],
        "nose": (0.200, 0.180),
        "jaw": [(0.165, 0.182), (0.197, 0.170)],
        "tail": [(-0.120, 0.120), (-0.142, 0.132), (-0.158, 0.148)],
        "ear": [(0.112, 0.232, 0.022), (0.070, 0.345, 0.048)],
        "front": [(0.050, 0.150), (0.075, 0.112), (0.048, 0.080), (0.072, 0.036), (0.080, 0.018), (0.093, 0.011), (0.110, 0.005)],
        "hind": [(-0.072, 0.128), (0.005, 0.088), (-0.092, 0.038), (-0.028, 0.016), (-0.010, 0.010), (0.012, 0.005)],
    },
}

EAR = [(0.114, 0.228, 0.020, 0.011, 0.0085), (0.102, 0.255, 0.028, 0.022, 0.0085), (0.087, 0.295, 0.038, 0.024, 0.0075),
       (0.076, 0.330, 0.045, 0.017, 0.0065), (0.070, 0.352, 0.049, 0.003, 0.003)]


def ear_front(s):
    return Vector((0.55 * s, -0.83, 0)).normalized()


def tubes(spec):
    out = {}

    def add(name, rows, sides=24, across=(1, 0, 0)):
        out[name] = loft(rows, sides, across=across)

    add("torso", [(-0.120, 0.105, 0, 0.033, 0.040), (-0.090, 0.118, 0, 0.066, 0.078), (-0.045, 0.135, 0, 0.068, 0.082),
                  (0.000, 0.128, 0, 0.055, 0.068), (0.040, 0.120, 0, 0.047, 0.056), (0.075, 0.125, 0, 0.033, 0.040)])
    add("neck", [(0.050, 0.130, 0, 0.040, 0.048), (0.082, 0.165, 0, 0.038, 0.042), (0.108, 0.197, 0, 0.037, 0.038)])
    add("head", [(0.095, 0.205, 0, 0.033, 0.035), (0.122, 0.210, 0, 0.047, 0.045), (0.150, 0.202, 0, 0.042, 0.040),
                 (0.175, 0.190, 0, 0.028, 0.028), (0.196, 0.182, 0, 0.017, 0.018)])
    add("tail", [(-0.115, 0.120, 0, 0.018, 0.018), (-0.142, 0.134, 0, 0.033, 0.033), (-0.160, 0.150, 0, 0.014, 0.014)], 20)
    for side, s in (("L", 1), ("R", -1)):
        flip = (lambda r: r) if s > 0 else mirrored
        add("ear." + side, flip(EAR), 16, (0.83, 0.55 * s, 0))
        add("front." + side, flip([
            (0.048, 0.145, 0.024, 0.014, 0.024), (0.068, 0.112, 0.031, 0.018, 0.026), (0.053, 0.082, 0.033, 0.014, 0.017),
            (0.070, 0.038, 0.033, 0.0095, 0.011), (0.080, 0.019, 0.033, 0.0095, 0.011), (0.096, 0.011, 0.033, 0.013, 0.010),
            (0.108, 0.008, 0.033, 0.010, 0.007)]))
        # the big haunch and the long foot
        add("hind." + side, flip([
            (-0.070, 0.130, 0.040, 0.030, 0.050), (-0.040, 0.100, 0.052, 0.028, 0.052), (-0.004, 0.086, 0.054, 0.019, 0.032),
            (-0.055, 0.058, 0.054, 0.016, 0.022), (-0.090, 0.034, 0.053, 0.013, 0.018), (-0.055, 0.022, 0.053, 0.012, 0.014),
            (-0.028, 0.016, 0.053, 0.013, 0.013), (-0.008, 0.011, 0.053, 0.015, 0.011), (0.012, 0.008, 0.053, 0.011, 0.007)]))
    return out


def labels_extra(spec):
    return {}


def shape_up(spec, ob, labels, parts):
    hollow(ob, labels, {"ear.L": EAR, "ear.R": mirrored(EAR)}, {"ear.L": ear_front(1), "ear.R": ear_front(-1)}, 0.009)


def refine(spec, labels):
    return lambda p: -p.y > 0.14 and 0.14 < p.z < 0.25


def spare(spec, level):
    return (540, 110, 40)[level]


def dress(spec, ob, labels, detail):
    marks = acts.face(ob, detail, (0.146, 0.215), 0.0090, nose=(0.201, 0.186, 0.009))
    fur, back, pale, white = srgb("8f7052"), srgb("6b5240"), srgb("d9c6a6"), srgb("f4efe6")

    def colour(co, normal, vi):
        got = marks(co)
        if got:
            return got, True
        f, z, x = -co.y, co.z, abs(co.x)
        part, t = labels.at(co)
        kind = part.split(".")[0]
        c = mix(fur, back, (z - 0.165) / 0.05)
        if kind in ("torso", "neck"):
            c = mix(c, pale, (0.098 - z) / 0.03)
            c = mix(c, pale, (f - (0.070 + (z - 0.13) * 0.8)) / 0.015 * ramp(0.04 - x, 0, 0.02))
        if kind in ("front", "hind"):
            c = mix(c, pale, (0.040 - z) / 0.025)
        if kind == "head":
            c = mix(c, pale, (0.185 - z) / 0.014)
            # a pale ring round the eye
            d = ((f - 0.146) ** 2 + (z - 0.215) ** 2) ** 0.5
            c = mix(c, pale, 1 - abs(d - 0.0135) / 0.006)
        if kind == "ear":
            if normal.dot(ear_front(1 if co.x > 0 else -1)) > 0.2:
                c = srgb("c58d7c")
            c = mix(c, srgb("2a1c14"), (t - 0.78) / 0.14)
        if kind == "tail":
            c = mix(white, back, (normal.z - 0.55) / 0.3)
        return c, False

    return colour


# ---------------------------------------------------------------- behaviour

HOP = {("Hind", "L"): 0.0, ("Hind", "R"): 0.0, ("Front", "L"): 0.5, ("Front", "R"): 0.5}
BONES = {}


def cock(p, a):
    motion.tail(p, BONES, (a, a + 6), (0, 0))


def hop_body(height, rock, ear):
    def body(p, t):
        p.shift = Vector((0, 0, height * max(0.0, wave(t, 1, -0.12)) - 0.006))
        p.turn("Hips", rock * wave(t, 1, 0.14))
        p.turn("Spine2", -rock * 0.8 * wave(t, 1, -0.05))
        neck(p, -rock * 0.4 * wave(t, 1, 0.14), -rock * 0.3 * wave(t, 1, 0.14))
        ears(p, ear + 8 * wave(t, 1, -0.3))
        cock(p, 45)
    return body


GAITS = {
    "Walk": {"frames": 18, "speed": 0.22, "duty": 0.62, "lift": 0.022, "fold": 0.45, "body": hop_body(0.022, 7, -8),
             "centre": {"Front": 0.0, "Hind": 0.0}, "offset": HOP},
    "Run": {"frames": 11, "speed": 2.2, "duty": 0.17, "lift": 0.05, "fold": 0.8, "body": hop_body(0.055, 11, -55),
            "centre": {"Front": 0.012, "Hind": 0.012},
            "offset": {("Hind", "L"): 0.0, ("Hind", "R"): 0.03, ("Front", "L"): 0.46, ("Front", "R"): 0.56}},
}


def actions(rig, bones):
    BONES.clear()
    BONES.update(bones)

    def idle(t):
        p = Pose()
        breathe(p, t, 1.2)
        sniffing = ramp(t, 0.05, 0.12) - ramp(t, 0.4, 0.47) + ramp(t, 0.6, 0.66) - ramp(t, 0.9, 0.96)
        p.turn("Jaw", 9 * sniffing * wave(t, 18))
        p.turn("Head", 2.2 * sniffing * wave(t, 18, 0.2))
        ears(p, -14 * bump(t, 0.52, 0.06), 14 * bump(t, 0.52, 0.06), only="R")
        cock(p, 40)
        motion.stand(p, bones)
        return p

    def look(t):
        up = ramp(t, 0, 0.2) - ramp(t, 0.78, 1)
        p = Pose()
        breathe(p, t, 0.6)
        p.shift = Vector((0, -0.008 * up, 0.012 * up))
        p.turn("Hips", 46 * up)
        neck(p, -14 * up, -30 * up)
        ears(p, 26 * up, -6 * up)
        p.turn("Jaw", 7 * up * wave(t, 12))
        cock(p, 40 - 45 * up)
        for side in "LR":
            motion.reach(p, bones, "Hind", side, motion.fetlock(bones, "Hind", side), 0.0, {"HindCannon": (0, 6)})
            # paws leave the ground and hang in front of the chest
            home = motion.fetlock(bones, "Front", side)
            motion.reach(p, bones, "Front", side, home + (-0.012 * up, 0.085 * up), -55 * up,
                         {"Forearm": (30 * up, 1), "FrontCannon": (-45 * up, 1)})
        return p

    def graze(t):
        down = ramp(t, 0, 0.22) - ramp(t, 0.8, 1)
        eating = ramp(t, 0.24, 0.3) - ramp(t, 0.72, 0.78)
        p = Pose()
        p.shift = Vector((0, 0, -0.012 * down))
        p.turn("Chest", -14 * down)
        neck(p, -68 * down, 26 * down, shares=(0.5, 0.3, 0.2))
        p.turn("Jaw", -10 * eating * abs(wave(t, 14)))
        ears(p, -18 * down, 6 * down)
        cock(p, 40)
        motion.stand(p, bones)
        return p

    made, slide = acts.gaits(rig, bones, GAITS)
    for name, frames, pose in (("Idle", 90, idle), ("Look", 75, look), ("Graze", 90, graze)):
        made[name] = acts.clip(rig, bones, name, frames, pose)
    return made, slide


SHEETS = {"Rabbit": ["Walk", "Run", "Look", "Graze"]}
