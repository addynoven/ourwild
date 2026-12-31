"""The fox, the player's friend: 38 cm at the shoulder."""
import math

import bmesh
from mathutils import Quaternion, Vector
from mathutils.bvhtree import BVHTree

import animal_acts as acts
import animal_motion as motion
from animal_acts import blend_legs, breathe, bump, ears, mix, neck, ramp, srgb, wave
from animal_motion import Pose, smooth
from animal_shape import ball, hollow, loft, mirrored, union

FOX = {
    "name": "Fox",
    "scale": 0.45,
    "frame": 0.66,
    "mid_f": -0.14,
    "mid_z": 0.27,
    "tall": 1.2,
    "voxel": 0.0038,
    "leg_x": {"front": 0.060, "hind": 0.066},
    "joints": {
        "spine": [(-0.215, 0.322), (-0.110, 0.325), (0.0, 0.320), (0.100, 0.322), (0.190, 0.340)],
        "neck": [(0.190, 0.340), (0.215, 0.368), (0.238, 0.393), (0.258, 0.412)],
        "nose": (0.432, 0.385),
        "jaw": [(0.305, 0.388), (0.418, 0.368)],
        "tail": [(-0.270, 0.340), (-0.395, 0.305), (-0.525, 0.260), (-0.655, 0.235), (-0.780, 0.245)],
        "ear": [(0.268, 0.455, 0.054), (0.255, 0.535, 0.092)],
        "front": [(0.140, 0.370), (0.205, 0.292), (0.142, 0.215), (0.156, 0.095), (0.163, 0.042), (0.181, 0.023), (0.205, 0.006)],
        "hind": [(-0.210, 0.322), (-0.132, 0.232), (-0.262, 0.135), (-0.228, 0.042), (-0.208, 0.022), (-0.182, 0.006)],
    },
}

EAR = [(0.270, 0.448, 0.052, 0.030, 0.016), (0.266, 0.475, 0.062, 0.035, 0.013), (0.261, 0.500, 0.074, 0.024, 0.010),
       (0.257, 0.520, 0.084, 0.012, 0.007), (0.254, 0.537, 0.092, 0.002, 0.003)]
TAIL = [(-0.250, 0.340, 0, 0.040, 0.040), (-0.350, 0.318, 0, 0.062, 0.062), (-0.470, 0.278, 0, 0.086, 0.084),
        (-0.590, 0.245, 0, 0.090, 0.088), (-0.700, 0.234, 0, 0.066, 0.066), (-0.800, 0.248, 0, 0.008, 0.008)]


def ear_front(s):
    return Vector((0.42 * s, -0.91, 0)).normalized()


def tubes(spec):
    out = {}

    def add(name, rows, sides=24, across=(1, 0, 0)):
        out[name] = loft(rows, sides, across=across)

    add("torso", [(-0.288, 0.318, 0, 0.045, 0.052), (-0.230, 0.313, 0, 0.082, 0.086), (-0.120, 0.308, 0, 0.082, 0.088),
                  (0.000, 0.303, 0, 0.086, 0.094), (0.110, 0.296, 0, 0.096, 0.104), (0.190, 0.300, 0, 0.090, 0.100),
                  (0.240, 0.305, 0, 0.050, 0.064)])
    add("neck", [(0.170, 0.320, 0, 0.078, 0.090), (0.215, 0.366, 0, 0.066, 0.072), (0.258, 0.405, 0, 0.060, 0.058)])
    # broad at the cheeks, then a short pointed muzzle
    add("head", [(0.245, 0.415, 0, 0.056, 0.048), (0.285, 0.418, 0, 0.082, 0.058), (0.322, 0.412, 0, 0.066, 0.050),
                 (0.355, 0.398, 0, 0.034, 0.033), (0.395, 0.389, 0, 0.022, 0.022), (0.430, 0.385, 0, 0.010, 0.011)])
    add("tail", TAIL, 24)
    for side, s in (("L", 1), ("R", -1)):
        flip = (lambda r: r) if s > 0 else mirrored
        add("ear." + side, flip(EAR), 16, (0.91, 0.42 * s, 0))
        # cheek ruff: two points that stand out sideways and back
        add("ruff." + side, flip([(0.318, 0.400, 0.040, 0.020, 0.026), (0.288, 0.386, 0.078, 0.014, 0.022),
                                  (0.262, 0.374, 0.112, 0.003, 0.004)]), 10)
        add("ruff." + side + ".low", flip([(0.305, 0.385, 0.035, 0.018, 0.022), (0.272, 0.362, 0.064, 0.012, 0.018),
                                           (0.246, 0.342, 0.086, 0.003, 0.004)]), 10)
        add("front." + side, flip([
            (0.135, 0.362, 0.050, 0.028, 0.048), (0.188, 0.295, 0.060, 0.038, 0.056), (0.160, 0.235, 0.060, 0.029, 0.040),
            (0.147, 0.190, 0.060, 0.022, 0.027), (0.155, 0.098, 0.060, 0.019, 0.021), (0.163, 0.046, 0.060, 0.019, 0.021),
            (0.182, 0.025, 0.060, 0.025, 0.023), (0.202, 0.016, 0.060, 0.022, 0.016)]))
        add("hind." + side, flip([
            (-0.215, 0.335, 0.052, 0.040, 0.070), (-0.182, 0.288, 0.064, 0.045, 0.078), (-0.140, 0.238, 0.068, 0.035, 0.056),
            (-0.205, 0.183, 0.067, 0.025, 0.035), (-0.260, 0.138, 0.066, 0.020, 0.026), (-0.248, 0.100, 0.066, 0.018, 0.020),
            (-0.228, 0.046, 0.066, 0.019, 0.021), (-0.208, 0.025, 0.066, 0.025, 0.023), (-0.186, 0.016, 0.066, 0.022, 0.016)]))
    return out


def eyes(ob, detail):
    """Amber almonds set forward; pupil and one flat highlight are colour, not geometry."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    tree = BVHTree.FromBMesh(bm)
    found = []
    for s in (1, -1):
        ray = Vector((-0.72 * s, 0.69, -0.04)).normalized()
        hit = tree.ray_cast(Vector((0.020 * s, -0.318, 0.430)) - ray, ray)[0]
        out = -ray
        along = Vector((0, 0, 1)).cross(out).normalized() * s  # to the outer corner
        up = out.cross(along).normalized() * (1 if out.cross(along).z > 0 else -1)
        along = (along + up * 0.22).normalized()
        up = (up - along * up.dot(along)).normalized()
        found.append((hit - out * 0.0035, along, up, out))
    bm.free()
    for centre, along, up, out in found:
        eye = ball("eye", Vector((0, 0, 0)), 0.0125, detail=3 if detail > 1 else 2)
        for v in eye.data.vertices:
            x, y, z = v.co
            taper = 1 - 0.45 * (x / 0.0125) ** 2
            v.co = centre + along * x * 1.25 + up * y * 0.82 * taper + out * z * 0.55
        union(ob, eye)
    return found


def eye_colour(co, found):
    for centre, along, up, out in found:
        d = co - centre
        u, v, w = d.dot(along), d.dot(up), d.dot(out)
        r = math.hypot(u / (0.0125 * 1.25), v / (0.0125 * 0.82 * max(0.55, 1 - 0.45 * (u / 0.0156) ** 2)))
        if r < 1.12 and -0.004 < w < 0.011:
            if (u + 0.0032) ** 2 + (v - 0.0032) ** 2 < 0.0025 ** 2:
                return srgb("fdfbf2")
            if r > 0.80 or math.hypot(u / 0.0046, v / 0.0068) < 1:
                return srgb("130b07")
            return srgb("d99a1f")
    return None


def labels_extra(spec):
    return {}


def shape_up(spec, ob, labels, parts):
    hollow(ob, labels, {"ear.L": EAR, "ear.R": mirrored(EAR)}, {"ear.L": ear_front(1), "ear.R": ear_front(-1)}, 0.012)


def refine(spec, labels):
    return lambda p: (-p.y > 0.25 and p.z > 0.34) or p.y > 0.66


def spare(spec, level):
    return (2800, 130, 40)[level]


def dress(spec, ob, labels, detail):
    nose = Vector((0, -0.434, 0.388))
    found = eyes(ob, detail) if detail else []
    orange, deep, white, black = srgb("c2581c"), srgb("9c3f17"), srgb("efe4d2"), srgb("1c1210")

    def colour(co, normal, vi):
        got = eye_colour(co, found)
        if got:
            return got, True
        if (co - nose).length < 0.019:
            return srgb("140c0a"), True
        f, z, x = -co.y, co.z, abs(co.x)
        part, t = labels.at(co)
        kind = part.split(".")[0]
        c = mix(orange, deep, (z - 0.350) / 0.05)
        if kind in ("torso", "neck"):
            c = mix(c, white, (0.232 - z) / 0.03)
            # the chest ruff
            c = mix(c, white, (f - (0.212 + (z - 0.33) * 0.75) + 0.006 * math.sin(z * 300)) / 0.022 * smooth((0.095 - x) / 0.03))
        if kind in ("front", "hind"):
            c = mix(c, black, (0.215 - z) / 0.045)
        if kind == "head":
            line = 0.392 + (0.415 - f) * 0.12 if f > 0.34 else 0.401 + (f - 0.34) * 0.10
            c = mix(c, white, (line - z) / 0.012 + 0.5)
        if kind == "ruff":
            c = mix(orange, white, (0.402 - z) / 0.016)
        if kind == "ear":
            if normal.dot(ear_front(1 if co.x > 0 else -1)) > 0.62:
                c = mix(srgb("e6d2bc"), srgb("7a3a20"), (t - 0.40) / 0.4)
            else:
                c = mix(deep, black, (t + 0.06) / 0.12)
        if kind == "tail":
            c = mix(orange, deep, (normal.z - 0.3) / 0.6)
            c = mix(c, white, (-f - 0.665 + 0.014 * math.sin(x * 220 + z * 160)) / 0.03 + 0.5)
        return c, False

    return colour


# ---------------------------------------------------------------- behaviour

def swish(p, bones, t, lift, swing, k=1.0):
    """The brush follows the body late: each bone a little after the one before."""
    motion.tail(p, bones, [lift[i] + 4 * wave(t, 2 * k, -0.14 * i) * min(1, swing / 8) for i in range(4)],
                [swing * (0.5 + 0.25 * i) * wave(t, k, -0.13 * i) for i in range(4)])


HANG = (-24, -26, -16, 4)


def gait_body(bob, rock, lift, swing, head=0.0, flight=False):
    def body(p, t):
        k = 1 if flight else 2
        p.shift = Vector((0, 0, -bob + bob * 0.7 * wave(t, 1 if flight else 2, -0.25)))
        p.turn("Hips", rock * wave(t, k, 0.12))
        p.turn("Spine2", -rock * wave(t, k, -0.1))
        neck(p, head + 2 * wave(t, k), -head * 0.6 - 2 * wave(t, k))
        ears(p, -20 if flight else 0)
        swish(p, GAIT_BONES, t, lift, swing)
    return body


GAIT_BONES = {}
TROT = {("Hind", "L"): 0.0, ("Front", "R"): 0.0, ("Hind", "R"): 0.5, ("Front", "L"): 0.5}
GAITS = {
    "Walk": {"frames": 22, "speed": 0.55, "duty": 0.62, "lift": 0.035, "fold": 0.7,
             "body": gait_body(0.012, 1.5, (-20, -22, -12, 6), 11, -6),
             "centre": {"Front": 0.0, "Hind": 0.012},
             "offset": {("Hind", "L"): 0.0, ("Front", "L"): 0.25, ("Hind", "R"): 0.5, ("Front", "R"): 0.75}},
    "Trot": {"frames": 12, "speed": 1.5, "duty": 0.40, "lift": 0.05, "fold": 1.0,
             "body": gait_body(0.015, 2, (-8, -8, 0, 12), 9, -8),
             "centre": {"Front": 0.0, "Hind": 0.01}, "offset": TROT},
    "Run": {"frames": 11, "speed": 3.6, "duty": 0.19, "lift": 0.085, "fold": 1.05,
            "body": gait_body(0.028, 9, (4, 0, -2, 2), 6, -14, flight=True),
            "centre": {"Front": 0.015, "Hind": 0.02},
            "offset": {("Hind", "L"): 0.0, ("Hind", "R"): 0.07, ("Front", "L"): 0.48, ("Front", "R"): 0.58}},
}

LIE_FRONT = (-55, -140, -6, -2, -2, -2)
LIE_HIND = (-15, -165, -6, -2, -2)
SIT_HIND = (10, -150, -4, -2, -2)


def stand(bones, t, head=0.0):
    p = Pose()
    breathe(p, t, 0.8)
    swish(p, bones, t, HANG, 5)
    motion.stand(p, bones)
    return p


def sit_pose(bones, w, t=0.0):
    """w = 0 standing, 1 sitting with the brush round the feet."""
    def body(k):
        p = Pose()
        p.shift = Vector((0, 0.01 * k, -0.222 * k))
        p.turn("Hips", 48 * k)
        p.turn("Spine2", 6 * k + 1.0 * wave(t))
        p.turn("Chest", 4 * k - 1.0 * wave(t))
        neck(p, -18 * k, -28 * k, shares=(0.4, 0.35, 0.25))
        return p

    p, full = body(w), body(1)
    blend_legs(bones, p, full, "Hind", SIT_HIND, w)
    for side in "LR":
        motion.reach(p, bones, "Front", side, motion.fetlock(bones, "Front", side) + (-0.075 * w, 0), 0.0,
                     {"Forearm": (0, 3), "FrontCannon": (0, 4)})
    # down, out to the left and round to the front
    down = [HANG[i] + ((-3, 0, 2, 4)[i] - HANG[i]) * w for i in range(4)]
    motion.tail(p, bones, down, [w * a for a in (45, 105, 150, 188)])
    return p


def lie_pose(bones, w, t=0.0):
    def body(k):
        p = Pose()
        p.shift = Vector((0, 0, -0.232 * k))
        p.turn("Spine2", 1.0 * wave(t) * k)
        neck(p, -8 * k, 4 * k)
        return p

    p, full = body(w), body(1)
    blend_legs(bones, p, full, "Front", LIE_FRONT, w)
    blend_legs(bones, p, full, "Hind", LIE_HIND, w)
    motion.tail(p, bones, [HANG[i] * (1 - w) + (-8, 0, 1, 2)[i] * w for i in range(4)], [w * a for a in (10, 35, 60, 85)])
    return p


CURL_FRONT = (-66, -166, -8, -4, -3, -3)
CURL_HIND = (4, -166, -5, -3, -3)


def tail_points(p, bones):
    solved = p.solve(bones)
    out = [solved[f"Tail{i + 1}"][0] for i in range(4)]
    head, turn = solved["Tail4"]
    return out + [head + turn @ (bones["Tail4"][2] - bones["Tail4"][1])]


def lay_tail(p, bones):
    """Finds the turns that carry the brush round the body and over the nose."""
    head, turn = p.solve(bones)["Head"]
    nose = head + turn @ (bones["Head"][2] - bones["Head"][1])
    over = nose + Vector((0, 0, 0.045))
    base = p.solve(bones)["Tail1"][0]

    def cost(a):
        motion.tail(p, bones, a[:4], a[4:])
        pts = tail_points(p, bones)
        last = (pts[3] + pts[4]) / 2
        miss = (last - over).length_squared * 6 + (pts[4] - over).length_squared
        bends = sum((a[5 + i] - a[4 + i] - 45) ** 2 for i in range(3)) + (a[4] - 60) ** 2
        heights = sum(max(0.0, 0.05 - q.z) ** 2 + max(0.0, q.z - (base.z + 0.07)) ** 2 for q in pts[1:])
        return miss + bends * 2e-6 + heights * 8

    a = [0.0, 2.0, 2.0, 0.0, 60.0, 105.0, 150.0, 195.0]
    best, step = cost(a), 24.0
    while step > 0.5:
        better = False
        for i in range(8):
            for d in (step, -step):
                trial = list(a)
                trial[i] += d
                c = cost(trial)
                if c < best:
                    best, a, better = c, trial, True
        if not better:
            step /= 2
    motion.tail(p, bones, a[:4], a[4:])
    print(f"CURL tail ends {((tail_points(p, bones)[4] - nose).length) * 100:.1f} cm from the nose")
    return a


CURL_TAIL = []


def curl_pose(bones, t):
    """Asleep on its belly: back arched and bent round, legs folded under, nose tucked, brush over it."""
    p = Pose()
    p.shift = Vector((0, 0, -0.232))
    for name, a in (("Spine1", 22), ("Spine2", 28), ("Chest", 30)):
        motion.yaw(p, name, a)
    p.turn("Hips", 9)
    p.turn("Spine1", 1)
    p.turn("Spine2", -2 + 2.0 * wave(t))
    p.turn("Chest", -2 - 1.4 * wave(t))
    neck(p, -38, -16, turn=112, shares=(0.55, 0.3, 0.15))
    ears(p, -72, 30)
    full = Pose()
    full.shift = Vector(p.shift)
    blend_legs(bones, p, full, "Front", CURL_FRONT, 1)
    blend_legs(bones, p, full, "Hind", CURL_HIND, 1)
    if not CURL_TAIL:
        CURL_TAIL.extend(lay_tail(p, bones))
    motion.tail(p, bones, CURL_TAIL[:4], CURL_TAIL[4:])
    return p


def actions(rig, bones):
    GAIT_BONES.clear()
    CURL_TAIL.clear()
    GAIT_BONES.update(bones)

    def idle(t):
        p = Pose()
        breathe(p, t)
        flick = bump(t, 0.3, 0.06) - 0.6 * bump(t, 0.39, 0.05)
        ears(p, -12 * flick, 25 * flick, only="L")
        neck(p, 0, 0, turn=14 * (ramp(t, 0.5, 0.65) - ramp(t, 0.8, 0.95)))
        swish(p, bones, t, HANG, 9)
        motion.stand(p, bones)
        return p

    def look(t):
        up = ramp(t, 0, 0.18) - ramp(t, 0.8, 1)
        p = stand(bones, t)
        neck(p, 18 * up, -12 * up)
        ears(p, 14 * up, -8 * up)
        return p

    def graze(t):
        down = ramp(t, 0, 0.22) - ramp(t, 0.8, 1)
        sniff = ramp(t, 0.24, 0.3) - ramp(t, 0.72, 0.78)
        p = Pose()
        p.shift = Vector((0, 0, -0.035 * down))
        p.turn("Chest", -10 * down)
        neck(p, -92 * down, 46 * down, turn=16 * sniff * wave(t, 3), shares=(0.55, 0.3, 0.15))
        p.turn("Head", 3 * sniff * wave(t, 14))
        swish(p, bones, t, HANG, 6)
        motion.stand(p, bones)
        return p

    def beg(t):
        up = ramp(t, 0.08, 0.28) - ramp(t, 0.82, 0.96)
        p = sit_pose(bones, 1, t)
        neck(p, 6 * up, 4 * up)
        tilt = Quaternion((0, 1, 0), math.radians(24 * up - 8 * bump(t, 0.6, 0.1)))
        p.rot["Head"] = tilt @ p.rot.get("Head", Quaternion())
        ears(p, 16 * up, -10 * up)
        return p

    def play(t):
        bow = ramp(t, 0.03, 0.18) - ramp(t, 0.42, 0.52)
        air = math.sin(math.pi * min(1, max(0, (t - 0.52) / 0.3))) ** 0.8 if 0.52 < t < 0.82 else 0.0
        land = bump(t, 0.85, 0.07)
        p = Pose()
        p.shift = Vector((0, 0.0, -0.045 * bow + 0.19 * air - 0.05 * land - 0.04 * bump(t, 0.5, 0.05)))
        p.turn("Hips", -20 * bow + 16 * math.sin(2 * math.pi * min(1, max(0, (t - 0.5) / 0.34))))
        p.turn("Chest", -8 * bow)
        neck(p, 14 * bow - 8 * air, 22 * bow - 4 * air)
        ears(p, 12 * bow - 18 * air)
        motion.tail(p, bones, [HANG[i] + bow * (75, 80, 75, 70)[i] + air * (25, 22, 15, 5)[i] for i in range(4)],
                    [(10 + 9 * i) * wave(t, 6, -0.12 * i) * bow for i in range(4)])
        for which in ("Front", "Hind"):
            for side in "LR":
                home = motion.fetlock(bones, which, side)
                if air > 0:
                    # tucked, and carried up with the body
                    off = (0.03 if which == "Front" else -0.02, 0.19 * air + 0.055 * air)
                    prefer = {"FrontCannon": (-60 * air, 0.5)} if which == "Front" else {"HindCannon": (30 * air, 0.5)}
                    motion.reach(p, bones, which, side, home + off, -40 * air, prefer)
                else:
                    motion.reach(p, bones, which, side, home + ((0.06 * bow, 0) if which == "Front" else (0, 0)), 0.0, {})
        return p

    made, slide = acts.gaits(rig, bones, GAITS)
    for name, frames, pose in (("Idle", 90, idle), ("Look", 75, look), ("Graze", 90, graze),
                               ("LieDown", 60, lambda t: lie_pose(bones, smooth(t / 0.85))),
                               ("Sit", 36, lambda t: sit_pose(bones, smooth(t))), ("Beg", 75, beg),
                               ("Curl", 90, lambda t: curl_pose(bones, t * 1.0)), ("Play", 60, play)):
        made[name] = acts.clip(rig, bones, name, frames, pose)
    return made, slide


SHEETS = {"Fox": ["Walk", "Run", "Sit", "Beg", "LieDown", "Play"]}
GROUNDED = ["Curl"]
