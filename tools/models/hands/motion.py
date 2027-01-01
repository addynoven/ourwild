"""Every action. A pose is a flat dictionary of numbers; keys are joined by a smooth curve, arms and
legs are solved from where the wrists and ankles should be, and the result is written bone by bone.

Hand places are given per hand in "eye space": out (to that hand's own side), up, forward, in metres
from the camera. f = where the fingers point, b = where the back of the hand faces.
"""
import math

import bpy
from mathutils import Matrix, Quaternion, Vector

import grips
from rig import FINGERS, SIDES, smooth

FPS = 30


def hand(at, f, b, shape="relax", pole=(0.75, -0.65, -0.15), tool=False):
    """tool=True: "at" is the middle of the grip and "f" the way the held handle points."""
    return {"at": at, "f": f, "b": b, "shape": shape, "pole": pole, "tool": 1.0 if tool else 0.0}


ARM = [0.28, 0.26]  # upper arm and forearm, read from the rig before the actions are sampled
SHOULDER = (0.175, -0.235, -0.135)  # out, up, forward of the eye
MOST_BEND = 56.0  # degrees at the wrist; past this the elbow moves, and then the hand gives


def hang(flex, elbow, out=6.0, shoulder=SHOULDER, shape="hang"):
    """An arm by the side: the upper arm swung forward by flex degrees, the elbow bent, the palm to the thigh."""
    a, c, o = math.radians(flex), math.radians(flex + elbow), math.radians(out)
    upper = (math.sin(o), -math.cos(a) * math.cos(o), math.sin(a) * math.cos(o))
    fore = (math.sin(o) * 0.3, -math.cos(c), math.sin(c))
    at = tuple(shoulder[i] + ARM[0] * upper[i] + ARM[1] * fore[i] for i in range(3))
    # a resting palm faces a little backward too, so from above one sees the hand's back and not spread fingers
    back = (0.87, 0.0, 0.5) if shape == "hang" else (1.0, 0.0, 0.0)
    return hand(at, fore, back, shape, pole=(0.3, -0.1, -1.0))


REST = None  # hang(3, 20), once the arm's length is known


def pose(r=None, l=None, **body):
    """Numbers only; the finger shapes are looked up per hand in write time (see Solver)."""
    r, l = r or REST, l or REST
    out = {"slack": 0.97, "drop": 0.0, "back": 0.0, "sway": 0.0, "lean": 0.0, "twist": 0.0, "eyex": 0.0, "eyey": 0.0,
           "eyez": 0.0, "fry": 0.0, "frz": 0.0, "fly": 0.0, "flz": 0.0, "pr": 0.0, "pl": 0.0,
           "shback": 0.135, "shdown": 0.235, "two": 0.0, "gap": 0.2, "ground": 0.0, "height": 0.05}
    out.update(body)
    for s, h in (("r", r), ("l", l)):
        for k in ("at", "f", "b", "pole"):
            for i in range(3):
                out[f"{s}.{k}{i}"] = h[k][i]
        out[f"{s}.tool"] = h["tool"]
        shape = SHAPES[s][h["shape"]]
        for i, a in enumerate(shape["a"]):
            out[f"{s}.a{i}"] = a
        for i in range(3):
            out[f"{s}.c{i}"] = shape["c"][i]
            out[f"{s}.x{i}"] = shape["axis"][i]
    return out


SHAPES = {}  # filled from the rig before the actions are sampled


def move(h, at=(0, 0, 0), **change):
    out = dict(h, at=tuple(a + b for a, b in zip(h["at"], at)))
    out.update(change)
    return out


def spline(keys, t, loop, length):
    """Catmull-Rom through (time, pose[, how]) keys; loops close on themselves.

    how: "stop"  the hand is at rest at this key;
         "whip"  it gathers speed all the way to this key from the one before (the start of a strike);
         "drive" it goes on to this key at an even speed (the end of a strike)."""
    times = [k[0] for k in keys]
    n = len(keys)

    def key(i):
        if loop:
            k = keys[i % n]
            return times[i % n] + length * (i // n), k[1], k[2] if len(k) > 2 else ""
        k = keys[min(n - 1, max(0, i))]
        return times[min(n - 1, max(0, i))], k[1], k[2] if len(k) > 2 else ""

    i = 0
    while i < n - 1 and times[i + 1] <= t:
        i += 1
    (t0, p0, _), (t1, p1, from_), (t2, p2, to), (t3, p3, _) = key(i - 1), key(i), key(i + 1), key(i + 2)
    if t2 <= t1:
        return dict(p1)
    u = min(1.0, max(0.0, (t - t1) / (t2 - t1)))
    if to in ("whip", "drive"):
        share = u * u if to == "whip" else u
        return {k: p1[k] + (p2[k] - p1[k]) * share for k in p1}
    out = {}
    for k in p1:
        m1 = (p2[k] - p0[k]) / (t2 - t0) * (t2 - t1) if t2 > t0 else 0.0
        m2 = (p3[k] - p1[k]) / (t3 - t1) * (t2 - t1) if t3 > t1 else 0.0
        if from_ in ("stop", "drive") or not loop and i == 0:
            m1 = 0.0
        if to == "stop" or not loop and i >= n - 2:
            m2 = 0.0
        u2, u3 = u * u, u * u * u
        out[k] = ((2 * u3 - 3 * u2 + 1) * p1[k] + (u3 - 2 * u2 + u) * m1
                  + (-2 * u3 + 3 * u2) * p2[k] + (u3 - u2) * m2)
    return out


def wave(t, length, cycles=1, shift=0.0):
    return math.sin(2 * math.pi * (cycles * t / length + shift))


# ---------------------------------------------------------------- the actions

def idle(t, n):
    b, late = wave(t, n), wave(t, n, shift=-0.12)
    drift = wave(t, n, 2, 0.2)
    return pose(hang(3 + 1.2 * late, 20 + 1.0 * drift), hang(3 + 1.0 * wave(t, n, shift=-0.3), 20 - 1.0 * drift),
                drop=0.002 * (1 - b), lean=0.006 * b, eyez=0.0025 * b, sway=0.004 * wave(t, n, shift=0.25), slack=0.999)


def gait(t, n, stride, lift, arms, bob, base, lean):
    phase = t / n
    a = math.sin(2 * math.pi * phase)

    def foot(p):
        p %= 1.0
        if p < 0.55:  # on the ground, going back
            return -stride / 2 + stride * (p / 0.55), 0.0, 0.0
        u = (p - 0.55) / 0.45
        return stride / 2 - stride * smooth(u), lift * math.sin(math.pi * u), math.sin(2 * math.pi * u)

    ry, rz, rp = foot(phase)
    ly, lz, lp = foot(phase + 0.5)
    # the right arm is back when the right foot is forward; the elbow follows a moment late
    v = -math.cos(2 * math.pi * (phase - 0.05))
    late = -math.cos(2 * math.pi * (phase - 0.13))
    up = -math.cos(4 * math.pi * phase)
    return pose(arms(v, late), arms(-v, -late), drop=0.018 + bob * (1 - up) * 0.5, sway=0.018 * a, lean=lean,
                twist=0.085 * a, eyez=bob * 0.55 * up, eyex=0.010 * a, fry=ry, frz=rz, pr=rp, fly=ly, flz=lz, pl=lp, **base)


def walk(t, n):
    return gait(t, n, 0.56, 0.085, lambda v, late: hang(-1 + 13 * v, 22 + 6 * late, 7), 0.030, dict(slack=0.999), 0.035)


def run(t, n):
    high = (0.185, -0.265, -0.085)  # running, the shoulders are up and forward

    def arm(v, late):
        a = hang(9 + 40 * v, 90 + 8 * late, 9, high, "easy")
        a["b"] = (0.9, 0.35, 0.1)
        return a

    return gait(t, n, 0.80, 0.20, arm, 0.055, dict(slack=0.999, shback=0.085, shdown=0.265), 0.17)


def keyed(keys, loop=False):
    def at(t, n):
        return spline(keys(), t, loop, n)
    return at


CROUCHED = dict(drop=0.55, lean=0.42, back=0.14)


def crouch():
    return [(0.0, pose()),
            (0.25, pose(drop=0.30, lean=0.30, back=0.08)),
            (0.55, pose(**CROUCHED)),
            (0.80, pose(**CROUCHED))]


def pick_up():
    ahead = hand((0.17, -0.37, 0.33), (-0.20, -0.45, 0.87), (0.55, 0.75, 0.35), "open")
    there = hand((0.07, -0.28, 0.45), (-0.30, -0.35, 0.89), (0.35, 0.80, 0.48), "open")
    got = dict(there, shape="fist")
    bag = hand((0.27, -0.55, 0.14), (-0.10, -0.80, 0.55), (0.95, 0.20, 0.20), "fist")
    return [(0.0, pose()), (0.45, pose(ahead, lean=0.14)),
            (0.82, pose(there, lean=0.40)), (1.02, pose(dict(there, shape="bite"), lean=0.44), "stop"),
            (1.16, pose(got, lean=0.44), "stop"),
            (1.50, pose(move(got, (0.07, -0.08, -0.08)), lean=0.24)),
            (1.85, pose(bag, lean=0.05), "stop"), (2.05, pose(dict(bag, shape="hang"), lean=0.02)), (2.40, pose())]


def stoke():
    # a log in the palm, carried up, laid into the stove, the hand drawn back empty
    held = hand((0.20, -0.33, 0.36), (-0.35, 0.05, 0.94), (0.25, -0.95, -0.10), "log")
    near = hand((0.14, -0.29, 0.39), (-0.30, 0.00, 0.95), (0.30, -0.94, -0.10), "log")
    laid = hand((0.09, -0.33, 0.46), (-0.25, -0.20, 0.95), (0.45, -0.85, 0.20), "log")
    off = hand((0.13, -0.30, 0.47), (-0.25, -0.05, 0.97), (0.60, 0.70, 0.35), "open")
    return [(0.0, pose(held)), (0.42, pose(near, lean=0.08), "stop"), (0.85, pose(laid, lean=0.34, drop=0.06), "stop"),
            (1.00, pose(dict(laid, shape="open"), lean=0.34, drop=0.06)), (1.25, pose(off, lean=0.20)),
            (1.70, pose(), "stop")]


# rod: the right hand holds the handle, the left turns the crank of the reel under it
ROD = hand((0.09, -0.145, 0.42), (-0.22, 0.62, 0.76), (0.95, 0.10, 0.20), "rod", tool=True)
REEL = (0.085, -0.285, 0.43)  # the crank's centre, in the right hand's eye space
ROD_L = hand((-0.035, -0.215, 0.45), (-0.25, 0.10, 0.97), (0.85, -0.50, 0.10), "crank", pole=(0.9, -0.4, 0))


def hold_rod(t, n):
    b, late = wave(t, n), wave(t, n, shift=-0.15)
    return pose(move(ROD, (0.002 * late, 0.006 * b, 0)), move(ROD_L, (0, 0.006 * late, 0.002 * b)),
                drop=0.004, lean=0.02 + 0.005 * b, eyez=0.0025 * b)


def cast_rod():
    loose = dict(REST, at=(0.22, -0.42, 0.30), shape="loose")
    ready = dict(ROD_L)
    back = hand((0.19, -0.085, 0.36), (0.10, 0.88, -0.46), (0.96, 0.05, 0.25), "rod", tool=True)
    flick = hand((0.11, -0.16, 0.47), (-0.18, 0.28, 0.94), (0.92, 0.35, 0.10), "rod", tool=True)
    through = hand((0.10, -0.25, 0.47), (-0.16, -0.05, 0.98), (0.90, 0.40, 0.05), "rod", tool=True)
    return [(0.0, pose(ROD, ready)),
            (0.45, pose(move(back, (0, -0.06, 0.03), f=(0.0, 0.98, 0.10)), loose, twist=-0.08)),
            (0.90, pose(back, loose, twist=-0.14, lean=-0.05)),
            (1.05, pose(move(back, (0.005, 0.005, -0.01)), loose, twist=-0.15, lean=-0.06), "stop"),
            (1.20, pose(flick, loose, twist=0.07, lean=0.09), "whip"),
            (1.38, pose(through, loose, twist=0.09, lean=0.11)),
            (1.62, pose(move(through, (0, 0.03, -0.005), f=(-0.18, 0.14, 0.97)), loose, lean=0.07)),
            (2.20, pose(ROD, ready))]


def reel_rod(t, n):
    a = 2 * math.pi * t / n
    crank = move(ROD_L, (0.0, 0.032 * math.cos(a), 0.032 * math.sin(a)))
    return pose(move(ROD, (0.002 * math.sin(a), 0.004 * math.sin(a - 0.8), 0)), crank,
                drop=0.005, lean=0.03 + 0.004 * math.sin(a), eyez=0.0015 * math.sin(a))


LANTERN = hand((0.24, -0.17, 0.33), (-0.95, 0.0, 0.30), (0.20, 0.55, 0.80), "lantern", tool=True)


def hold_lantern(t, n):
    b, late = wave(t, n), wave(t, n, shift=-0.2)
    return pose(move(LANTERN, (0.006 * late, 0.008 * b, 0)), REST,
                drop=0.003, lean=0.008 * b, eyez=0.0025 * b)


def two_handed(at, way, back, **body):
    """Both hands on one handle: the right one leads, the left follows it down the shaft."""
    right = hand(at, way, back, "axe", pole=(0.9, -0.45, 0.0), tool=True)
    left = hand(at, way, (0.35, 0.55, -0.75), "axe", pole=(0.85, -0.5, 0.0), tool=True)
    return pose(right, left, two=1.0, gap=body.pop("gap", 0.082), **body)   # the axe's haft ends 10 cm below the right grip


def carried(way, back):
    """A haft carried in the right hand alone, low at the side of the view; it breathes and settles."""
    def at(t, n):
        b, late = wave(t, n), wave(t, n, shift=-0.18)
        right = hand((0.23, -0.225, 0.40), way, back, "axe", pole=(0.9, -0.45, 0.0), tool=True)
        return pose(move(right, (0.004 * late, 0.007 * b, 0.002 * late)),
                    REST,
                    drop=0.003 * (1 - b), lean=0.008 * b, eyez=0.0025 * b)
    return at


hold_axe = carried((-0.34, 0.80, 0.50), (0.95, 0.15, 0.20))
hold_pick = carried((-0.24, 0.88, 0.40), (0.95, 0.15, 0.15))


def chop():
    # start and end: the axe low in front, where the last blow stopped
    low = dict(at=(0.19, -0.26, 0.40), way=(0.00, 0.72, 0.69), back=(0.95, 0.15, 0.20))
    top = dict(at=(0.26, -0.11, 0.33), way=(0.45, 0.83, -0.33), back=(0.95, 0.10, 0.30))
    over = dict(at=(0.27, -0.10, 0.31), way=(0.50, 0.72, -0.48), back=(0.95, 0.10, 0.30))
    hit = dict(at=(0.09, -0.29, 0.43), way=(-0.36, 0.27, 0.89), back=(0.90, 0.25, 0.40))
    bite = dict(hit, at=(0.09, -0.282, 0.425))
    gather = dict(low, at=(0.21, -0.26, 0.39), way=(0.20, 0.78, 0.59))
    mid = dict(at=(0.19, -0.13, 0.43), way=(0.27, 0.86, 0.43), back=(0.93, 0.18, 0.35))
    deep = dict(hit, at=(0.085, -0.298, 0.432))
    tug = dict(deep, at=(0.11, -0.28, 0.41), way=(-0.35, 0.31, 0.88))
    free = dict(at=(0.15, -0.25, 0.39), way=(-0.22, 0.55, 0.81), back=(0.93, 0.20, 0.30))
    return [(0.0, two_handed(**low, lean=0.08)),
            (0.14, two_handed(**gather, lean=0.11, twist=0.03, drop=0.012)),
            (0.58, two_handed(**top, lean=-0.07, twist=-0.16)),
            (0.76, two_handed(**over, lean=-0.11, twist=-0.20), "stop"),
            (0.872, two_handed(**mid, lean=0.05, twist=-0.06, drop=0.01), "whip"),
            (0.93, two_handed(**hit, lean=0.26, twist=0.17, drop=0.05), "drive"),
            (0.98, two_handed(**deep, lean=0.29, twist=0.20, drop=0.062), "stop"),
            (1.14, two_handed(**bite, lean=0.255, twist=0.17, drop=0.048), "stop"),
            (1.25, two_handed(**tug, lean=0.20, twist=0.04, drop=0.04), "stop"),
            (1.31, two_handed(**bite, lean=0.23, twist=0.15, drop=0.042), "stop"),
            (1.45, two_handed(**free, lean=0.10, twist=-0.03, drop=0.015))]


def mine():
    ready = dict(at=(0.18, -0.25, 0.39), way=(0.00, 0.84, 0.54), back=(0.95, 0.15, 0.15))
    cocked = dict(at=(0.26, -0.09, 0.32), way=(0.38, 0.86, -0.34), back=(0.96, 0.05, 0.25))
    hit = dict(at=(0.09, -0.21, 0.45), way=(-0.31, 0.20, 0.93), back=(0.92, 0.30, 0.25))
    recoil = dict(hit, at=(0.10, -0.195, 0.42), way=(-0.28, 0.36, 0.89))
    return [(0.0, two_handed(**ready, lean=0.05)),
            (0.50, two_handed(**cocked, lean=-0.05, twist=-0.15)),
            (0.68, two_handed(**cocked, lean=-0.08, twist=-0.18), "stop"),
            (0.76, two_handed(**dict(at=(0.19, -0.11, 0.42), way=(0.20, 0.87, 0.45), back=(0.95, 0.15, 0.25)),
                              lean=0.04, twist=-0.05), "whip"),
            (0.82, two_handed(**hit, lean=0.19, twist=0.09, drop=0.03), "drive"),
            (0.93, two_handed(**recoil, lean=0.13, twist=0.06)),
            (1.10, two_handed(**recoil, lean=0.12, twist=0.05))]


def row(t, n):
    a = 2 * math.pi * t / n
    pull = math.cos(a)  # +1 far forward, -1 drawn to the body
    dip = math.sin(a)   # the drive is low in the water, the return higher
    hands = [hand((0.17 + 0.03 * (1 - pull), -0.30 + 0.035 * (-dip) + 0.02 * (1 - pull), 0.37 + 0.11 * pull),
                  (-1.0, 0.0, 0.10), (0.05, 0.90, 0.42 - 0.2 * pull), "oar", pole=(0.9, -0.4, -0.2), tool=True)
             for _ in range(2)]
    return pose(*hands, drop=0.46, back=0.10, lean=0.14 + 0.17 * pull, fry=-0.32, fly=-0.32)


def hold_map(t, n):
    b, late = wave(t, n), wave(t, n, shift=-0.2)
    # the sheet's side edges are pinched where the two grip bones are
    sheet = hand((0.20, -0.22, 0.40), (0.0, 0.64, 0.77), (1.0, 0.0, 0.0), "lantern", pole=(0.8, -0.6, 0), tool=True)
    return pose(move(sheet, (0.0, 0.006 * b, 0)), move(sheet, (0.0, 0.006 * late, 0)),
                lean=0.04 + 0.006 * b, eyez=0.003 * b)


read_map = hold_map


def eat():
    """A calm meal: the left hand holds the dish low all along, the right brings a bite up, twice. The mouth is
    under the picture, and no wrist comes nearer to the eye than a third of a metre."""
    dish = hand((0.10, -0.245, 0.38), (-0.55, 0.05, 0.83), (0.45, -0.89, 0.0), "flat", pole=(0.9, -0.5, 0.0))
    food = hand((0.15, -0.225, 0.34), (-0.60, 0.35, 0.72), (0.80, 0.30, 0.30), "bite")
    dip = move(food, (-0.035, -0.012, 0.025))
    mouth = hand((0.050, -0.250, 0.270), (-0.65, 0.45, 0.61), (0.60, 0.35, 0.72), "bite", pole=(0.8, -0.6, 0))
    held = move(dish, (0, 0.008, -0.004))  # the dish comes a little to meet the bite
    return [(0.0, pose(food, dish), "stop"), (0.45, pose(dip, dish), "stop"),
            (1.20, pose(mouth, held, lean=0.012), "stop"), (1.45, pose(mouth, held, lean=0.012), "stop"),
            (2.15, pose(dip, dish), "stop"), (2.80, pose(mouth, held, lean=0.012), "stop"),
            (3.00, pose(mouth, held, lean=0.012), "stop"), (3.60, pose(food, dish), "stop")]


def pet():
    stroke = hand((0.07, -0.45, 0.36), (-0.20, -0.20, 0.96), (0.15, 0.98, 0.10), "flat")
    side = REST
    low = dict(drop=0.66, lean=0.55, back=0.16, shback=0.05, shdown=0.27, ground=1.0)
    near, far = move(stroke, (0, 0, -0.09), shape="relax"), move(stroke, (0, 0, 0.04))
    return [(0.0, pose(far, side, height=0.46, **low)), (0.45, pose(move(stroke, (0, 0, -0.02)), side, height=0.40, **low)),
            (0.95, pose(near, side, height=0.39, **low)), (1.45, pose(near, side, height=0.47, **low)),
            (2.00, pose(far, side, height=0.46, **low))]


def water():
    level = hand((0.17, -0.33, 0.40), (-0.10, 0.30, 0.95), (0.85, 0.52, 0.0), "can", tool=True)
    pour = hand((0.15, -0.29, 0.43), (-0.14, -0.30, 0.94), (0.85, 0.40, 0.33), "can", tool=True)
    other = REST
    return [(0.0, pose(level, other)), (0.70, pose(pour, other, lean=0.09)),
            (1.60, pose(move(pour, (-0.06, 0, 0.01)), other, lean=0.10, twist=0.05)),
            (2.40, pose(move(pour, (0.04, 0, 0)), other, lean=0.09, twist=-0.03)),
            (3.20, pose(level, other))]


def knock():
    cocked = hand((0.11, -0.13, 0.34), (-0.20, 0.92, 0.34), (0.85, -0.15, 0.50), "knock")
    hit = hand((0.10, -0.12, 0.45), (-0.20, 0.80, 0.57), (0.80, -0.35, 0.48), "knock")
    other = REST
    keys = [(0.0, pose(REST, other)), (0.35, pose(cocked, other))]
    for k in range(3):
        keys += [(0.45 + k * 0.24, pose(hit, other, lean=0.03), "whip"), (0.57 + k * 0.24, pose(cocked, other), "stop")]
    return keys + [(1.45, pose(REST, other))]


def hold_mug(t, n):
    mug = hand((0.11, -0.20, 0.37), (-0.04, 1.0, 0.0), (0.75, 0.0, 0.66), "mug", tool=True)
    sip = hand((0.085, -0.13, 0.25), (-0.05, 0.78, -0.62), (0.70, 0.30, 0.65), "mug", pole=(0.8, -0.6, 0), tool=True)
    other = REST
    keys = [(0.0, pose(mug, other)), (1.0, pose(move(mug, (0, 0.007, 0)), other, lean=0.006)),
            (2.0, pose(mug, other)), (2.7, pose(sip, other, lean=-0.02)),
            (3.3, pose(move(sip, (0, 0.01, -0.005)), other, lean=-0.035)),
            (4.0, pose(move(mug, (0, -0.008, 0)), other))]
    return spline(keys, t, True, n)


WARM = hand((0.125, -0.165, 0.43), (-0.20, 0.55, 0.81), (0.10, 0.82, -0.56), "open")


def warm_hands(t, n):
    b = wave(t, n, 1)
    rub = smooth((math.sin(2 * math.pi * t / n - 0.6) - 0.2) / 0.6)  # part of the loop the palms rub
    quick = math.sin(2 * math.pi * 7 * t / n) * rub
    hands = []
    for sign, shift in ((1, 0.0), (-1, 0.15)):
        h = move(WARM, (-0.095 * rub, 0.008 * wave(t, n, 1, shift) - 0.03 * rub, 0.022 * quick * sign),
                 shape="flat" if rub > 0.5 else "open")
        h["b"] = tuple(a + (c - a) * rub for a, c in zip(WARM["b"], (0.95, 0.25, -0.15)))
        h["f"] = tuple(a + (c - a) * rub for a, c in zip(WARM["f"], (0.02, 0.55, 0.83)))  # fingers side by side
        hands.append(h)
    return pose(*hands, drop=0.03, lean=0.10 + 0.012 * b, eyez=-0.035 + 0.004 * b)


def open_door():
    reach = hand((0.09, -0.23, 0.40), (-0.45, 0.10, 0.89), (0.60, 0.78, 0.15), "open")
    on = hand((0.06, -0.23, 0.44), (-0.55, 0.05, 0.83), (0.45, 0.89, 0.05), "latch")
    lifted = move(on, (0.0, -0.035, 0.0), f=(-0.55, -0.22, 0.80), shape="fist")
    pushed = move(lifted, (-0.07, 0.02, 0.07))
    return [(0.0, pose()), (0.12, pose(move(REST, (0, 0.02, -0.03)))),
            (0.40, pose(reach, REST, lean=0.05)), (0.62, pose(on, REST, lean=0.09), "stop"),
            (0.85, pose(lifted, REST, lean=0.09), "stop"),
            (1.30, pose(pushed, REST, lean=0.30, twist=-0.08, drop=0.02, shback=0.10)),
            (1.65, pose(move(reach, (0, -0.02, 0)), REST, lean=0.06)), (2.0, pose())]


# The old car's wheel (tools/models/car) as the driver's eye sees it: its middle below and ahead, leaning back
# 30 degrees. The game turns the wheel by WHEEL_TURN at full lock and picks the moment of this action to match.
WHEEL_AT = (-0.43, 0.38)  # up, forward of the eye
WHEEL_R = 0.19
WHEEL_TURN = 50.0


def drive(t, n):
    """Both hands on the rim at ten and two: the first moment is full left, the middle straight, the last full
    right. Not a loop in time."""
    turned = (2 * t / n - 1) * WHEEL_TURN
    up = (0.0, math.cos(math.radians(30)), math.sin(math.radians(30)))  # out, up, forward
    hands = []
    for side, clock in ((1, 70.0), (-1, -70.0)):  # right, left
        a = math.radians(clock + turned)
        # "out" is towards the hand's own side
        x, y = side * WHEEL_R * math.sin(a), WHEEL_R * math.cos(a)
        at = (x, WHEEL_AT[0] + y * up[1], WHEEL_AT[1] + y * up[2])
        # the rim's own way there, towards the top of this hand's side
        sx, sy = -side * side * math.cos(a), side * math.sin(a)
        way = (sx, sy * up[1], sy * up[2])
        hands.append(hand(at, way, (0.90, 0.20, -0.38), "axe", pole=(0.8, -0.7, 0.0), tool=True))
    return pose(*hands, lean=0.10, slack=0.93)


# name, function or key list, seconds, loops
ACTIONS = [
    ("Idle", idle, 4.0, True), ("Walk", walk, 1.1, True), ("Run", run, 0.7, True),
    ("Crouch", keyed(crouch), 0.8, False), ("PickUp", keyed(pick_up), 2.4, False), ("HoldRod", hold_rod, 3.0, True),
    ("CastRod", keyed(cast_rod), 2.2, False), ("ReelRod", reel_rod, 0.8, True),
    ("HoldLantern", hold_lantern, 3.0, True), ("HoldAxe", hold_axe, 4.0, True),
    ("HoldPick", hold_pick, 4.0, True), ("Chop", keyed(chop, True), 1.6, True), ("HoldMug", hold_mug, 5.0, True),
    ("WarmHands", warm_hands, 4.0, True), ("OpenDoor", keyed(open_door), 2.0, False), ("ReadMap", read_map, 4.0, True),
    ("Row", row, 2.0, True), ("HoldMap", hold_map, 4.0, True), ("Eat", keyed(eat, True), 3.6, True),
    ("Pet", keyed(pet, True), 2.0, True), ("Mine", keyed(mine, True), 1.4, True),
    ("Water", keyed(water), 3.2, False), ("Knock", keyed(knock), 1.45, False), ("Stoke", keyed(stoke), 1.7, False),
    ("Drive", drive, 2.0, False),
]


# ---------------------------------------------------------------- solving

def frame(a, b):
    """A rotation whose first axis is a and whose second lies towards b."""
    a = a.normalized()
    b = (b - a * b.dot(a)).normalized()
    return Matrix((a, b, a.cross(b))).transposed()


def two_bone(start, goal, l1, l2, pole):
    line = goal - start
    d = min(l1 + l2 - 1e-4, max(abs(l1 - l2) + 1e-4, line.length))
    u = line.normalized()
    side = (pole - u * pole.dot(u)).normalized()
    x = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
    mid = start + u * x + side * math.sqrt(max(0.0, l1 * l1 - x * x))
    return mid, start + u * d


class Solver:
    def __init__(self, rig):
        self.rig = rig
        self.report = {}
        self.swung = {}  # (action, side) -> how far the elbow has gone round, degrees

    def solve(self, p, name):
        """Bone name -> pose matrix in armature space."""
        rig, rest = self.rig, self.rig.rest
        rot, pos = {}, {}  # turn of each bone from rest, and where its head is
        self.bends = {}

        def place(bone, turn=None, at=None):
            parent = rig.bones[bone][0]
            up = rot.get(parent, Matrix.Identity(3))
            if at is None:
                at = pos[parent] + up @ (rig.head(bone) - rig.head(parent)) if parent else rig.head(bone)
            rot[bone] = up if turn is None else turn
            pos[bone] = at

        def about_x(a):
            return Matrix.Rotation(a, 3, "X")  # positive leans forward: the player faces -Y

        place("Root")
        lean, twist = p["lean"], p["twist"]
        place("pelvis", about_x(lean * 0.35),
              rig.head("pelvis") + Vector((-p["sway"], p["back"], -p["drop"])))
        for i, bone in enumerate(("spine_01", "spine_02", "spine_03"), 1):
            place(bone, Matrix.Rotation(twist * i / 3, 3, "Z") @ about_x(lean * (0.35 + 0.22 * i)))
        place("neck_01")
        place("head")
        eye = pos["head"] + (rig.eye - rig.head("head")) + Vector(
            (-p["eyex"] * 0.5, -max(0.0, lean) * 0.06 + p["eyey"] * 0.2, p["eyez"] * 0.12))
        rot["Eye"], pos["Eye"] = Matrix.Identity(3), eye
        # The shoulders stay where the camera can believe them, whatever the legs do.
        for s in SIDES:
            sign = -1 if s == "r" else 1
            place(f"clavicle_{s}")
            want = eye + Vector((sign * 0.175, p["shback"], -p["shdown"]))
            want = Matrix.Rotation(twist * 0.6, 3, "Z") @ (want - eye) + eye
            # a long reach brings the shoulder forward with it, as a real one does
            goal = self._goal(p, s, eye, rot, pos)[0]
            full = (rig.head(f"hand_{s}") - rig.head(f"lowerarm_{s}")).length + (
                rig.head(f"lowerarm_{s}") - rig.head(f"upperarm_{s}")).length
            over = (goal - want).length - full * p["slack"]
            if over > 0:
                want += (goal - want).normalized() * min(over, 0.13)
            clavicle = f"clavicle_{s}"
            pos[clavicle] = want - rot[clavicle] @ (rig.head(f"upperarm_{s}") - rig.head(clavicle))
            self._swing(p, s, eye, rot, pos, name)
            self._arm(p, s, eye, place, rot, pos, name)
        for s in SIDES:
            self._leg(p, s, place, rot, pos)
        for bone in rig.order:
            if bone not in rot:
                place(bone)
        out = {}
        for bone in rig.order:
            m = (rot[bone] @ rest[bone].to_3x3()).to_4x4()
            m.translation = pos[bone]
            out[bone] = m
        out["bends"] = (self.bends["r"], self.bends["l"])
        return out

    def _bend(self, p, s, eye, rot, pos, degrees):
        """The wrist's bend when the elbow is turned so far about the line from shoulder to wrist."""
        rig = self.rig
        sign = -1 if s == "r" else 1
        goal, turn = self._goal(p, s, eye, rot, pos, degrees)
        start = pos[f"clavicle_{s}"] + rot[f"clavicle_{s}"] @ (rig.head(f"upperarm_{s}") - rig.head(f"clavicle_{s}"))
        l1 = (rig.head(f"lowerarm_{s}") - rig.head(f"upperarm_{s}")).length
        l2 = (rig.head(f"hand_{s}") - rig.head(f"lowerarm_{s}")).length
        v = [p[f"{s}.pole{i}"] for i in range(3)]
        pole = Matrix.Rotation(math.radians(degrees) * sign, 3, (goal - start).normalized()) @ Vector((sign * v[0], -v[2], v[1]))
        elbow, end = two_bone(start, goal, l1, l2, pole)
        return math.degrees((turn @ rig.hand[s][0]).angle((end - elbow).normalized()))

    def _swing(self, p, s, eye, rot, pos, name):
        """The elbow goes round just so far that the wrist stays easy, and only little from frame to frame."""
        had = self.swung.get((name, s))

        def cost(a):
            return max(0.0, self._bend(p, s, eye, rot, pos, a) - MOST_BEND + 4) + 0.04 * abs(a) \
                + (0.0 if had is None else 0.15 * abs(a - had))

        near = range(-90, 91, 6) if had is None else [had + d for d in (-9, -6, -3, 0, 3, 6, 9) if abs(had + d) <= 90]
        self.swung[(name, s)] = min(near, key=cost)

    def _goal(self, p, s, eye, rot, pos, swung=None):
        """Where the wrist should be and how the hand is turned."""
        rig = self.rig
        sign = -1 if s == "r" else 1

        def vec(key):
            v = [p[f"{s}.{key}{i}"] for i in range(3)]
            return Vector((sign * v[0], -v[2], v[1]))  # out, up, forward -> armature space

        f0, t0, b0 = rig.hand[s]
        wrist = rig.head(f"hand_{s}")
        grip = Vector([p[f"{s}.c{i}"] for i in range(3)])
        axis = Vector([p[f"{s}.x{i}"] for i in range(3)]).normalized()
        tool = p[f"{s}.tool"] > 0.5
        two = s == "l" and p["two"] > 0.5
        way = vec("f")
        if two:  # follow the right hand's handle
            way = rot["hand_r"] @ Vector([p[f"r.x{i}"] for i in range(3)]).normalized()
        hand_turn = frame(way, vec("b")) @ frame(axis if tool else f0, b0).transposed()
        at = eye + vec("at")
        if tool:
            hand_turn = None
        if two:
            held = pos["hand_r"] + rot["hand_r"] @ (Vector([p[f"r.c{i}"] for i in range(3)]) - rig.head("hand_r"))
            at = held - way.normalized() * p["gap"]
        if tool:
            shoulder = pos.get(f"upperarm_{s}", eye + Vector((sign * 0.175, p["shback"], -p["shdown"])))
            l1 = (rig.head(f"lowerarm_{s}") - rig.head(f"upperarm_{s}")).length
            l2 = (wrist - rig.head(f"lowerarm_{s}")).length
            forward = at - shoulder + Vector((0, 0, 0.15))
            for _ in range(4):
                hand_turn = frame(way, forward.normalized() + Vector((0, 0, -0.35))) @ frame(axis, f0).transposed()
                goal = at - hand_turn @ (grip - wrist)
                pole = Matrix.Rotation(math.radians(swung or 0) * sign, 3, (goal - shoulder).normalized()) @ vec("pole")
                elbow, end = two_bone(shoulder, goal, l1, l2, pole)
                forward = end - elbow
            at = goal
        if s == "r" or p["ground"] > 0 and p[f"{s}.at0"] < 0.15:
            at.z += (p["height"] - at.z) * p["ground"]
        return at, hand_turn

    def _arm(self, p, s, eye, place, rot, pos, name):
        rig = self.rig
        sign = -1 if s == "r" else 1

        def vec(key):
            v = [p[f"{s}.{key}{i}"] for i in range(3)]
            return Vector((sign * v[0], -v[2], v[1]))  # out, up, forward -> armature space

        upper, lower, wrist = f"upperarm_{s}", f"lowerarm_{s}", f"hand_{s}"
        swung = self.swung[(name, s)]
        place(upper)
        start = pos[upper]
        l1 = (rig.head(lower) - rig.head(upper)).length
        l2 = (rig.head(wrist) - rig.head(lower)).length
        goal, hand_turn = self._goal(p, s, eye, rot, pos, swung)
        pole = Matrix.Rotation(math.radians(swung) * sign, 3, (goal - start).normalized()) @ vec("pole")
        elbow, end = two_bone(start, goal, l1, l2, pole)
        f0, t0, b0 = rig.hand[s]
        # what the elbow could not take, the hand gives (the left of two follows the handle and keeps it)
        if not (s == "l" and p["two"] > 0.5):
            along, fingers = (end - elbow).normalized(), (hand_turn @ f0).normalized()
            past = fingers.angle(along) - math.radians(MOST_BEND)
            if past > 0:
                hand_turn = Matrix.Rotation(past, 3, fingers.cross(along).normalized()) @ hand_turn

        d1, d2 = rig.head(lower) - rig.head(upper), rig.head(wrist) - rig.head(lower)
        n0 = d1.cross(d2)  # the normal of the elbow's bend at rest
        n1 = (elbow - start).cross(end - elbow)
        upper_turn = frame(elbow - start, n1) @ frame(d1, n0).transposed()
        place(upper, upper_turn, start)
        lower_turn = frame(end - elbow, n1) @ frame(d2, n0).transposed()
        axis = (end - elbow).normalized()
        # how far the hand is turned about the forearm compared with an untwisted forearm
        have = lower_turn @ b0
        want = hand_turn @ b0
        have -= axis * have.dot(axis)
        want -= axis * want.dot(axis)
        roll = math.atan2(axis.dot(have.cross(want)), have.dot(want)) if want.length > 0.05 else 0.0
        signed = roll * (-sign)  # positive and negative mean the same turn on both arms
        low, high = self.report.setdefault(f"{name} {s} roll", [0.0, 0.0])
        self.report[f"{name} {s} roll"] = [min(low, math.degrees(signed)), max(high, math.degrees(signed))]
        place(lower, Matrix.Rotation(roll * 0.30, 3, axis) @ lower_turn)
        place(f"lowerarm_twist_{s}", Matrix.Rotation(roll * 0.90, 3, axis) @ lower_turn)
        place(wrist, hand_turn, end)

        bend = math.degrees((hand_turn @ f0).angle(axis))
        self.bends[s] = bend
        worst = self.report.setdefault(name, [0.0, 0.0, 0.0])
        worst[0] = max(worst[0], bend)
        worst[1] = max(worst[1], abs(math.degrees(roll)))
        worst[2] = max(worst[2], (goal - end).length)

        # fingers
        spread = max(0.0, 1.0 - p[f"{s}.a1"] / 60.0) * 0.05
        for k, finger in enumerate(FINGERS[:4]):
            turn = rot[wrist]
            for j in (1, 2, 3):
                bone = f"{finger}_0{j}_{s}"
                q = grips.turn(rig, s, bone, p[f"{s}.a{k * 3 + j - 1}"])
                if j == 1:
                    d = (rig.tail(bone) - rig.head(bone)).normalized()
                    towards = 1 if (t0.cross(d)).dot(b0) < 0 else -1
                    q = Matrix.Rotation(spread * (1.5 - k) * towards, 3, b0) @ q
                turn = turn @ q
                place(bone, turn)
        turn = rot[wrist]
        for j, key in enumerate((12, 14, 15), 1):
            bone = f"thumb_0{j}_{s}"
            turn = turn @ grips.turn(rig, s, bone, p[f"{s}.a{key}"], p[f"{s}.a13"] if j == 1 else None)
            place(bone, turn)
        # the grip bone goes where this shape holds its handle
        grip = f"Grip{s.upper()}"
        rest_axis = (rig.tail(grip) - rig.head(grip)).normalized()
        axis = Vector([p[f"{s}.x{i}"] for i in range(3)]).normalized()
        here = Vector([p[f"{s}.c{i}"] for i in range(3)])
        place(grip, rot[wrist] @ rest_axis.rotation_difference(axis).to_matrix(),
              pos[wrist] + rot[wrist] @ (here - rig.head(wrist)))

    def _leg(self, p, s, place, rot, pos):
        rig = self.rig
        thigh, calf, foot, ball = f"thigh_{s}", f"calf_{s}", f"foot_{s}", f"ball_{s}"
        place(thigh)
        start = pos[thigh]
        goal = rig.head(foot) + Vector((0, p[f"f{s}y"], p[f"f{s}z"]))
        pitch = p[f"p{s}"]
        l1 = (rig.head(calf) - rig.head(thigh)).length
        l2 = (rig.head(foot) - rig.head(calf)).length
        sign = -1 if s == "r" else 1
        knee, end = two_bone(start, goal, l1, l2, Vector((sign * 0.12, -1.0, 0.0)))
        d1, d2 = rig.head(calf) - rig.head(thigh), rig.head(foot) - rig.head(calf)
        side = Vector((1, 0, 0))
        place(thigh, frame(knee - start, side) @ frame(d1, side).transposed(), start)
        place(calf, frame(end - knee, side) @ frame(d2, side).transposed())
        turn = Matrix.Rotation(pitch * 0.45, 3, "X")
        place(foot, turn, end)
        place(ball, Matrix.Rotation(-max(0.0, pitch) * 0.3, 3, "X") @ turn)


def write(rig, name, frames, skip=()):
    """One action from a list of bone -> pose matrix; bones named in skip are left at rest."""
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    slot = action.slots.new(id_type="OBJECT", name="PlayerRig")
    strip = action.layers.new("Layer").strips.new(type="KEYFRAME")
    bag = strip.channelbag(slot, ensure=True)
    basis, previous = {}, {}
    for poses in frames:
        for bone in rig.order:
            parent = rig.bones[bone][0]
            if parent:
                rel = rig.rest[parent].inverted() @ rig.rest[bone]
                m = rel.inverted() @ poses[parent].inverted() @ poses[bone]
            else:
                m = rig.rest[bone].inverted() @ poses[bone]
            loc, q, _ = m.decompose()
            if bone in previous:
                q.make_compatible(previous[bone])
            previous[bone] = q
            basis.setdefault(bone, []).append((loc, q))
    for bone, keys in basis.items():
        if bone.startswith(skip):
            continue
        channels = [("rotation_quaternion", 4, 1)]
        if bone in ("Eye", "pelvis", "clavicle_r", "clavicle_l", "GripR", "GripL"):
            channels.append(("location", 3, 0))
        for prop, size, which in channels:
            for i in range(size):
                curve = bag.fcurves.new(f'pose.bones["{bone}"].{prop}', index=i)
                curve.keyframe_points.add(len(keys))
                co = []
                for frame_no, key in enumerate(keys):
                    co += [frame_no, key[which][i]]
                curve.keyframe_points.foreach_set("co", co)
                for point in curve.keyframe_points:
                    point.interpolation = "LINEAR"
                curve.update()
    return action, slot


def bake(rig):
    global REST
    ARM[:] = [(rig.head("lowerarm_r") - rig.head("upperarm_r")).length, (rig.head("hand_r") - rig.head("lowerarm_r")).length]
    REST = hang(3, 20)
    SHAPES.update(rig.shapes)
    solver = Solver(rig)
    out = {}
    for name, fn, seconds, loop in ACTIONS:
        count = round(seconds * FPS)
        length = count / FPS
        frames = []
        for i in range(count + 1):
            t = 0.0 if loop and i == count else i / FPS
            frames.append(solver.solve(fn(t * (seconds / length), seconds), name))
        action, slot = write(rig, name, frames)
        out[name] = (action, slot, frames)
    for bone in rig.object.pose.bones:
        bone.rotation_mode = "QUATERNION"
    for name, values in solver.report.items():
        if len(values) == 2:
            print(f"ROLL {name}: {values[0]:.0f} .. {values[1]:.0f}")
            continue
        bend, roll, short = values
        print(f"ARM {name}: wrist bend {bend:.0f} deg, forearm roll {roll:.0f} deg, reach short {short * 100:.1f} cm")
    return out
