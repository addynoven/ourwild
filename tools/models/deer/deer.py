"""The doe and the stag: proportions, colours and behaviour. A fox or a bear is another file like this."""
import copy
import math
import random

from mathutils import Quaternion, Vector

import animal_motion as motion
from animal_motion import FPS, LEGS, Pose, smooth
from animal_shape import P, ball, carve, hollow, loft, mirrored, new_object, side_hit, union

# Points are (f, z): forward and up, metres.
DOE = {
    "name": "Deer",
    "scale": 1.0,
    "leg_x": {"front": 0.092, "hind": 0.098},
    "joints": {
        "spine": [(-0.33, 0.89), (-0.17, 0.88), (0.0, 0.86), (0.17, 0.85), (0.34, 0.86)],
        "neck": [(0.34, 0.86), (0.44, 1.005), (0.525, 1.14), (0.60, 1.255)],
        "nose": (0.897, 1.131),
        "jaw": [(0.649, 1.187), (0.859, 1.104)],
        "tail": [(-0.50, 0.93), (-0.548, 0.87), (-0.575, 0.80)],
        "ear": [(0.60, 1.31, 0.052), (0.546, 1.49, 0.162)],
        # shoulder blade top, shoulder, elbow, carpus ("knee"), fetlock, coronet, toe
        "front": [(0.24, 0.93), (0.36, 0.745), (0.255, 0.60), (0.285, 0.335), (0.275, 0.105), (0.305, 0.045), (0.335, 0.0)],
        # hip, stifle, hock, fetlock, coronet, toe
        "hind": [(-0.34, 0.875), (-0.22, 0.64), (-0.455, 0.43), (-0.42, 0.11), (-0.39, 0.047), (-0.36, 0.0)],
    },
}


HEAD = 1.08


def head_at(f, z):
    """Head, ears and antlers are drawn around one point; this puts them on the neck."""
    return 0.60 + (f - 0.615) * HEAD, 1.255 + (z - 1.285) * HEAD


def head_from(f, z):
    return 0.615 + (f - 0.60) / HEAD, 1.285 + (z - 1.255) / HEAD


def on_head(rows):
    return [(*head_at(f, z), x * HEAD, w * HEAD, h * HEAD) for f, z, x, w, h in rows]


def stag_spec():
    spec = copy.deepcopy(DOE)
    spec["name"] = "Stag"
    return spec


def tubes(spec):
    """name -> loft. Rows are (f, z, x, half width, half height across the path)."""
    stag = spec["name"] == "Stag"
    neck = 1.5 if stag else 1.0
    chest = 1.08 if stag else 1.0
    out = {}

    def add(name, rows, sides=24, across=(1, 0, 0)):
        out[name] = loft(rows, sides, across=across)

    add("torso", [
        (-0.505, 0.875, 0, 0.055, 0.075),
        (-0.44, 0.860, 0, 0.125, 0.140),
        (-0.32, 0.842, 0, 0.152, 0.165),
        (-0.18, 0.828, 0, 0.130, 0.140),
        (-0.04, 0.815, 0, 0.122, 0.142),
        (0.11, 0.778, 0, 0.146 * chest, 0.188),
        (0.25, 0.755, 0, 0.150 * chest, 0.208),
        (0.36, 0.775, 0, 0.122 * chest, 0.170),
        (0.42, 0.780, 0, 0.060, 0.080)])
    add("neck", [
        (0.29, 0.800, 0, 0.090 * neck, 0.150),
        (0.385, 0.910, 0, 0.082 * neck, 0.135 * (1 + (neck - 1) * 0.7)),
        (0.47, 1.045, 0, 0.061 * neck, 0.097 * neck),
        (0.54, 1.158, 0, 0.051 * neck, 0.078 * neck),
        (0.605, 1.240, 0, 0.052 * neck, 0.070 * neck)])
    add("head", on_head([
        (0.590, 1.278, 0, 0.048, 0.058),
        (0.645, 1.288, 0, 0.076, 0.078),
        (0.710, 1.260, 0, 0.066, 0.068),
        (0.775, 1.222, 0, 0.042, 0.050),
        (0.845, 1.188, 0, 0.033, 0.041),
        (0.890, 1.170, 0, 0.030, 0.033)]))
    add("tail", [
        (-0.48, 0.940, 0, 0.040, 0.035),
        (-0.535, 0.895, 0, 0.048, 0.032),
        (-0.565, 0.830, 0, 0.038, 0.024),
        (-0.578, 0.778, 0, 0.012, 0.010)], 16)
    for side, s in (("L", 1), ("R", -1)):
        flip = (lambda r: r) if s > 0 else mirrored
        add("ear." + side, flip(on_head([
            (0.622, 1.318, 0.040, 0.022, 0.020),
            (0.608, 1.362, 0.074, 0.040, 0.021),
            (0.590, 1.420, 0.112, 0.055, 0.019),
            (0.575, 1.468, 0.139, 0.038, 0.015),
            (0.564, 1.505, 0.158, 0.005, 0.006)])), 16, (0.78, 0.62 * s, 0))
        add("front." + side, flip([
            (0.230, 0.905, 0.070, 0.036, 0.070),
            (0.320, 0.780, 0.092, 0.058, 0.092),
            (0.290, 0.670, 0.095, 0.052, 0.082),
            (0.255, 0.590, 0.092, 0.040, 0.064),
            (0.270, 0.480, 0.090, 0.029, 0.040),
            (0.284, 0.365, 0.090, 0.021, 0.026),
            (0.290, 0.325, 0.090, 0.025, 0.031),
            (0.282, 0.280, 0.090, 0.017, 0.021),
            (0.276, 0.170, 0.090, 0.0155, 0.019),
            (0.275, 0.108, 0.090, 0.022, 0.027),
            (0.298, 0.058, 0.090, 0.017, 0.021),
            (0.305, 0.045, 0.090, 0.022, 0.024)]))
        add("hind." + side, flip([
            (-0.350, 0.900, 0.072, 0.050, 0.100),
            (-0.305, 0.795, 0.094, 0.066, 0.135),
            (-0.270, 0.690, 0.100, 0.052, 0.112),
            (-0.300, 0.600, 0.100, 0.038, 0.076),
            (-0.385, 0.505, 0.098, 0.027, 0.047),
            (-0.452, 0.435, 0.096, 0.024, 0.038),
            (-0.448, 0.370, 0.096, 0.018, 0.026),
            (-0.432, 0.240, 0.096, 0.0165, 0.021),
            (-0.421, 0.118, 0.096, 0.023, 0.028),
            (-0.396, 0.060, 0.096, 0.018, 0.022),
            (-0.389, 0.047, 0.096, 0.023, 0.025)]))
        # cloven hoofs: two toes with a gap between them
        for name, f0, x in (("front", 0.305, 0.090), ("hind", -0.389, 0.096)):
            for k, dx in (("in", -0.0145), ("out", 0.0145)):
                add(f"{name}.{side}.{k}", [
                    ((f0 - 0.006), 0.046, s * (x + dx * 0.8), 0.0125, 0.020),
                    ((f0 + 0.014), 0.026, s * (x + dx), 0.0125, 0.022),
                    ((f0 + 0.038), 0.007, s * (x + dx * 1.15), 0.0080, 0.011)], 12)
    return out


def antler_parts(spec):
    """Labels only: tells paint and weights which points are antler."""
    if spec["name"] != "Stag":
        return {}
    return {f"antler.{s}.{i}": loft([(*head_at(f, z), s * x, r, r) for f, z, x, r in tine], sides=6, steps=10)
            for s in (1, -1) for i, tine in enumerate(ANTLER)}


def ear_rows():
    return on_head([(0.622, 1.318, 0.040, 0.022, 0.020), (0.608, 1.362, 0.074, 0.040, 0.021),
                    (0.590, 1.420, 0.112, 0.055, 0.019), (0.575, 1.468, 0.139, 0.038, 0.015),
                    (0.564, 1.505, 0.158, 0.005, 0.006)])


def ear_front(s):
    """The way the hollow of an ear looks, in Blender axes."""
    return Vector((0.62 * s, -0.78, 0)).normalized()


# mouth: points along the left jaw, nostrils at the front of the muzzle, both before the head is placed
MOUTH = [(0.892, 1.158), (0.868, 1.154), (0.842, 1.160), (0.815, 1.170), (0.790, 1.181)]


def face_marks(ob, detail):
    """Cuts nostrils and a mouth line; returns the points to paint dark."""
    marks = []
    if detail < 2:
        return marks
    for s in (1, -1):
        hit, normal = side_hit(ob, *head_at(0.877, 1.180))
        centre = Vector((hit.x * s, hit.y - 0.004, hit.z))
        carve(ob, ball("nostril", centre, 0.0085, (0.9, 1.3, 0.8), 2))
        marks.append((centre, 0.012))
    for s in (1, -1):
        points = []
        for f, z in MOUTH:
            hit, _ = side_hit(ob, *head_at(f, z))
            if hit:
                points.append(Vector((hit.x * s, hit.y, hit.z)))
        rows = [(-p.y, p.z, p.x, 0.0042, 0.0042) for p in points]
        v, f, _ = loft(rows, sides=6, steps=3)
        carve(ob, new_object("mouth", v, f))
        marks += [(a.lerp(b, k / 4), 0.0065) for a, b in zip(points, points[1:]) for k in range(5)]
    return marks


def additions(spec, ob, detail):
    """Eyes with their light point, and antlers: joined into the one surface."""
    hit, normal = side_hit(ob, *head_at(0.695, 1.280))
    eyes = []
    for s in (1, -1):
        m = Vector((s, 1, 1))
        centre = Vector((hit.x * m.x, hit.y, hit.z)) - Vector((normal.x * s, normal.y, normal.z)) * 0.006
        glint = centre + Vector((s * 0.0132, -0.007, 0.007))
        union(ob, ball("eye", centre, 0.0188, (0.75, 1.15, 0.95), 2 if detail else 1))
        if detail > 1:
            union(ob, ball("glint", glint, 0.0036, detail=1))
        eyes.append((centre, glint))
    if spec["name"] == "Stag" and detail:
        for s in (1, -1):
            for tine in ANTLER:
                rows = [(*head_at(f, z), s * x, r, r) for f, z, x, r in tine]
                v, f, _ = loft(rows, sides=6 if detail > 1 else 4, steps=3 if detail > 1 else 1)
                union(ob, new_object("antler", v, f))
    return eyes


# (f, z, x, radius): main beam, brow tine, middle tine, crown fork
ANTLER = [
    [(0.650, 1.335, 0.038, 0.024), (0.625, 1.450, 0.075, 0.019), (0.560, 1.565, 0.150, 0.016),
     (0.530, 1.690, 0.215, 0.014), (0.565, 1.800, 0.225, 0.011), (0.630, 1.880, 0.195, 0.006)],
    [(0.642, 1.385, 0.050, 0.015), (0.730, 1.440, 0.085, 0.011), (0.775, 1.525, 0.095, 0.005)],
    [(0.555, 1.575, 0.153, 0.013), (0.635, 1.660, 0.190, 0.009), (0.660, 1.735, 0.190, 0.004)],
    [(0.530, 1.685, 0.213, 0.011), (0.450, 1.770, 0.255, 0.008), (0.425, 1.855, 0.262, 0.004)],
]


def srgb(h):
    return tuple(((int(h[i:i + 2], 16) / 255) / 1.055 + 0.055 / 1.055) ** 2.4 for i in (0, 2, 4))


def mix(a, b, t):
    t = smooth(t)
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def painter(spec, labels, eyes, spots, marks):
    stag = spec["name"] == "Stag"
    back = srgb("6f4530" if stag else "875338")
    flank = srgb("86593c" if stag else "a26c48")
    dark = srgb("24170f")
    pale = srgb("d9c3a2")
    rump = srgb("e9dcc2")
    spot = srgb("c99f74")

    def colour(co, normal, vi):
        for eye, glint in eyes:
            if (co - glint).length < 0.0042:
                return srgb("f4f6ff"), True
            d = co - eye
            if Vector((d.x / 0.8, d.y / 1.15, d.z / 0.95)).length < 0.0205:
                return srgb("0b0706"), True
        for at, radius in marks:
            if (co - at).length < radius:
                return srgb("150c0a"), True
        return soft(co, normal, vi), False

    def soft(co, normal, vi):
        f, z, x = -co.y, co.z, abs(co.x)
        part, t = labels.at(co)
        kind = part.split(".")[0]
        c = mix(flank, back, (z - 0.82) / 0.14)
        if kind in ("torso", "tail"):
            belly = 0.66 + 0.10 * smooth((-f - 0.02) / 0.3)
            c = mix(c, pale, (belly + 0.035 - z) / 0.08)
            # rump patch and the underside of the tail
            d = math.hypot((-f - 0.52) / 0.11, (z - 0.85) / 0.17)
            c = mix(c, rump, (1.25 - d) / 0.45)
            if kind == "tail":
                c = mix(rump, back, (z - (0.93 - (-f - 0.48) * 0.95)) / 0.03 + 0.5) if x < 0.03 else rump
        if kind in ("neck", "torso") and f > 0.3:
            # throat and chest front
            under = (f - (0.375 + (z - 0.86) * 0.66)) / 0.07
            c = mix(c, pale, under * smooth((0.085 - x) / 0.05) * smooth((z - 0.66) / 0.1))
        if kind == "neck" and stag:
            c = mix(c, dark, 0.35 * smooth((1.12 - z) / 0.2) * smooth((f - 0.3) / 0.1))
        if kind in ("front", "hind"):
            c = mix(c, dark, (0.50 - z) / 0.34)
            if x < spec["leg_x"]["front"] - 0.012 and z > 0.4:
                c = mix(c, pale, (0.75 - z) / 0.2)
            if z < 0.052:
                c = srgb("1c120e")
        if kind == "head":
            f, z = head_from(f, z)
            c = mix(c, srgb("6e432c"), (z - 1.265) / 0.05 * smooth((f - 0.66) / 0.08))
            jaw = 1.222 - (f - 0.66) * 0.40
            c = mix(c, pale, (jaw + 0.012 - z) / 0.022)
            c = mix(c, pale, 1 - abs(f - 0.828) / 0.026)  # pale band behind the nose
            c = mix(c, dark, (f - 0.842) / 0.022)
            if f > 0.868 and z > 1.158:
                c = srgb("140d0b")
        if kind == "ear":
            facing = normal.dot(ear_front(1 if co.x > 0 else -1))
            if facing > 0.15 and t > 0.12:
                c = mix(srgb("d0a58a"), srgb("5a382a"), (t - 0.2) / 0.7)
            c = mix(c, dark, (t - 0.74) / 0.18)
        if kind == "antler" and co.z > head_at(0.64, 1.355)[1]:
            c = mix(srgb("7a5a40"), srgb("eadbb8"), (co.z - 1.55) / 0.35)
        return c

    def over(co, c):
        if co.z < 0.82 or labels.at(co)[0] != "torso":
            return c
        glow = max((w * smooth((0.036 - (co - at).length) / 0.022) for at, w in spots), default=0)
        return tuple(x + (y - x) * glow * (0.45 if spec["name"] == "Stag" else 1.0) for x, y in zip(c, spot))

    colour.over = over
    return colour


def spot_places(ob, labels):
    """Soft fawn spots on the back, in loose rows: (point on the surface, strength)."""
    rng = random.Random(7)
    out = []
    for side in (1, -1):
        for row, z in enumerate((0.975, 0.915, 0.858)):
            for i in range(7):
                f = -0.36 + i * 0.098 + row * 0.047 + rng.uniform(-0.02, 0.02)
                t = Vector((side * (0.08 + 0.035 * row), -f, z + rng.uniform(-0.012, 0.012)))
                best = min((v.co for v in ob.data.vertices if v.co.x * side > 0), key=lambda c: (c - t).length)
                if labels.at(best)[0] == "torso":
                    out.append((best.copy(), rng.uniform(0.7, 1.0)))
    return out


# ---------------------------------------------------------------- behaviour

NECK = ("Neck1", "Neck2", "Neck3")
TROT_OFFSET = {("Hind", "L"): 0.0, ("Front", "R"): 0.0, ("Hind", "R"): 0.5, ("Front", "L"): 0.5}


def wave(t, k=1.0, shift=0.0):
    return math.sin(2 * math.pi * (k * t + shift))


def neck(pose, a, head=0.0):
    for n, share in zip(NECK, (0.5, 0.32, 0.18)):
        pose.turn(n, a * share)
    pose.turn("Head", head)


def ears(pose, forward=0.0, out=0.0, only=None):
    for side, s in (("L", 1), ("R", -1)):
        if only and side != only:
            continue
        pose.turn("Ear." + side, forward)
        pose.rot["Ear." + side] = Quaternion((0, 1, 0), math.radians(out * s)) @ pose.rot["Ear." + side]


def breathe(pose, t, amount=1.0):
    pose.turn("Spine2", 0.7 * wave(t) * amount)
    pose.turn("Chest", -0.7 * wave(t) * amount)
    neck(pose, 1.2 * wave(t, 1, -0.1) * amount)


def bump(t, at, width):
    return max(0.0, 1 - ((t - at) / width) ** 2) ** 2


def idle(bones, n=90):
    out = []
    for i in range(n + 1):
        t = i / n
        p = Pose()
        p.shift = Vector((0, 0, 0.003 * wave(t)))
        breathe(p, t)
        flick = bump(t, 0.34, 0.06) - 0.6 * bump(t, 0.43, 0.05)
        ears(p, -10 * flick, 32 * flick, only="L")
        p.turn("Tail1", 18 * bump(t, 0.7, 0.07))
        motion.stand(p, bones)
        out.append(p)
    return out


def look(bones, n=90):
    out = []
    for i in range(n + 1):
        t = i / n
        up = smooth(t / 0.18) * (1 - smooth((t - 0.8) / 0.2))
        p = Pose()
        breathe(p, t, 0.5)
        neck(p, 17 * up, -12 * up)
        ears(p, 24 * up, -8 * up)
        p.turn("Tail1", 25 * up)
        motion.stand(p, bones)
        out.append(p)
    return out


def graze_pose(bones, down, t, chew, reach_to=1.0):
    p = Pose()
    p.shift = Vector((0, 0, -0.075 * down))
    p.turn("Spine2", -4 * down)
    p.turn("Chest", -9 * down)
    for n, share in zip(NECK, (0.54, 0.30, 0.16)):
        p.turn(n, -105 * down * reach_to * share)
    p.turn("Head", 52 * down * reach_to)
    ears(p, -6 * down, 8 * down)
    p.turn("Jaw", -9 * chew)
    motion.stand(p, bones, {("Front", "L"): 0.09 * down, ("Front", "R"): -0.02 * down})
    return p


def muzzle_height(bones, pose):
    head, turn = pose.solve(bones)["Head"]
    return (head + turn @ (bones["Head"][2] - bones["Head"][1])).z


def graze(bones, n=150):
    out = []
    low, high = 0.6, 1.3
    for _ in range(20):
        mid = (low + high) / 2
        low, high = (mid, high) if muzzle_height(bones, graze_pose(bones, 1, 0, 0, mid)) > 0.06 else (low, mid)
    print(f"GRAZE muzzle at {muzzle_height(bones, graze_pose(bones, 1, 0, 0, low)):.3f} m")
    for i in range(n + 1):
        t = i / n
        down = smooth(t / 0.22) * (1 - smooth((t - 0.8) / 0.2))
        eating = smooth((t - 0.24) / 0.05) * (1 - smooth((t - 0.74) / 0.05))
        p = graze_pose(bones, down, t, eating * abs(wave(t, 11)), low)
        neck(p, 3 * eating * wave(t, 4))
        out.append(p)
    return out


def walk_body(p, t):
    p.shift = Vector((0, 0, -0.032 + 0.008 * wave(t, 2, 0.1)))
    p.turn("Hips", 1.2 * wave(t, 2))
    p.turn("Spine2", -1.2 * wave(t, 2))
    neck(p, -5 + 3.5 * wave(t, 2, 0.3), -2.5 * wave(t, 2, 0.3))
    ears(p, 2 * wave(t, 2))
    p.turn("Tail1", 4 * wave(t, 2))


def trot_body(p, t):
    p.shift = Vector((0, 0, -0.035 + 0.026 * wave(t, 2, -0.2)))
    p.turn("Hips", 1.5 * wave(t, 2, 0.1))
    p.turn("Spine2", -1.5 * wave(t, 2, 0.1))
    neck(p, -10 + 2.5 * wave(t, 2), -2 * wave(t, 2))
    ears(p, -8)
    p.turn("Tail1", 20)


def run_body(p, t):
    # hinds push at 0..0.3, the deer flies, fores land at 0.5; the back folds and stretches
    p.shift = Vector((0, 0, -0.065 + 0.08 * wave(t, 2, -0.3) * (1.0 if 0.2 < t < 0.55 else 0.6)))
    p.turn("Hips", 9 * wave(t, 1, 0.12))
    p.turn("Spine1", -5 * wave(t, 1, -0.1))
    p.turn("Spine2", -7 * wave(t, 1, -0.1))
    p.turn("Chest", -3 * wave(t, 1, 0.1))
    neck(p, -20 - 6 * wave(t, 1, 0.1), 10 - 3 * wave(t))
    ears(p, -30, 6)
    p.turn("Tail1", 75)


GAITS = {
    "Walk": {"frames": 34, "speed": 0.9, "duty": 0.62, "lift": 0.085, "fold": 0.7, "body": walk_body,
             "centre": {"Front": 0.01, "Hind": 0.03},
             "offset": {("Hind", "L"): 0.0, ("Front", "L"): 0.25, ("Hind", "R"): 0.5, ("Front", "R"): 0.75}},
    "Trot": {"frames": 19, "speed": 2.6, "duty": 0.40, "lift": 0.13, "fold": 1.0, "body": trot_body,
             "centre": {"Front": 0.0, "Hind": 0.02}, "offset": TROT_OFFSET},
    "Run": {"frames": 15, "speed": 6.5, "duty": 0.18, "lift": 0.19, "fold": 1.05, "body": run_body,
            "centre": {"Front": 0.05, "Hind": 0.05},
            "offset": {("Hind", "L"): 0.0, ("Hind", "R"): 0.07, ("Front", "L"): 0.48, ("Front", "R"): 0.58}},
}


# Folded legs while lying: the turn of each leg bone from rest, parents first.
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


LIE_FRONT = (-48, -128, -12, 178, 185, 185)
LIE_HIND = (-25, -160, 8, -4, -4)


def lie(bones, n=90):
    """Down on the front knees first, then the hindquarters, as deer do."""
    standing = Pose()
    motion.stand(standing, bones)
    final_drop = -0.555

    def keyed(kneel, sit):
        p = Pose()
        tip = -17 * kneel * (1 - sit)
        p.shift = Vector((0, 0, -0.19 * kneel * (1 - sit) + final_drop * sit))
        p.turn("Hips", tip + 3 * sit)
        p.turn("Spine2", -2 * sit)
        neck(p, -18 * kneel * (1 - sit) - 4 * sit, 6 * kneel * (1 - sit))
        ears(p, 4 * sit, 6 * sit)
        return p

    out = []
    for i in range(n + 1):
        t = i / n
        kneel, sit = smooth(t / 0.45), smooth((t - 0.42) / 0.45)
        p = keyed(kneel, sit)
        target = keyed(1, 1)
        for which, side in LEGS:
            chain = motion.spine_leg(which, side)
            folded(bones, target, which, side, LIE_FRONT if which == "Front" else LIE_HIND)
            w = kneel if which == "Front" else sit
            if which == "Front":
                # first fold the wrist under, keeping the hoof off the ground
                        motion.reach(p, bones, which, side, motion.fetlock(bones, which, side), 0.0, {})
            else:
                motion.reach(p, bones, which, side, motion.fetlock(bones, which, side), 0.0, {})
            for name in chain:
                p.rot[name] = p.rot[name].slerp(target.rot.get(name, Quaternion()), w)
        out.append(p)
    return out


def actions(rig, bones):
    made, slide = {}, {}
    for name, fn in (("Idle", idle), ("Look", look), ("Graze", graze), ("LieDown", lie)):
        made[name] = motion.write(rig, bones, name, fn(bones))
    for name, g in GAITS.items():
        frames = [motion.gait(bones, i / g["frames"], g) for i in range(g["frames"] + 1)]
        slide[name] = max(w for _, w in frames)
        made[name] = motion.write(rig, bones, name, [p for p, _ in frames])
    return made, slide


# ---------------------------------------------------------------- what the common builder asks for

def labels_extra(spec):
    return antler_parts(spec)


def refine(spec, labels):
    return lambda p: ((p.z > 0.82 and -0.44 < -p.y < 0.32 and labels.at(p)[0] == "torso")
                      or (-p.y > 0.62 and p.z > 1.0) or (-p.y > 0.34 and 0.66 < p.z < 0.95 and abs(p.x) < 0.11))


def shape_up(spec, ob, labels, parts):
    hollow(ob, labels, {"ear.L": ear_rows(), "ear.R": mirrored(ear_rows())},
           {"ear.L": ear_front(1), "ear.R": ear_front(-1)}, 0.024)


def dress(spec, ob, labels, detail):
    """Face, eyes, antlers, then what to paint with."""
    marks = face_marks(ob, detail)
    eyes = additions(spec, ob, detail)
    spots = spot_places(ob, labels) if detail == 2 else []
    return painter(spec, labels, eyes, spots, marks)


def spare(spec, level):
    """Triangles the face, antlers and finer colour points will add."""
    stag = spec["name"] == "Stag"
    return ((4300, 700, 90) if stag else (3200, 160, 40))[level]


SHEETS = {"Deer": ["Walk", "Run", "Trot", "Graze", "LieDown", "Look"], "Stag": ["Graze"]}
