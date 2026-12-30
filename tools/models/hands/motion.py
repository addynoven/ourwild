"""Every action. A pose is a flat dictionary of numbers; keys are joined by a smooth curve, arms and
legs are solved from where the wrists and ankles should be, and the result is written bone by bone.

Hand places are given per hand in "eye space": out (to that hand's own side), up, forward, in metres
from the camera. f = where the fingers point, b = where the back of the hand faces.
"""
import math

import bpy
from mathutils import Matrix, Quaternion, Vector

from rig import FINGERS, SIDES, smooth

FPS = 30


def hand(at, f, b, curl=0.25, thumb=0.2, index=None, pole=(0.75, -0.65, -0.15)):
    return {"at": at, "f": f, "b": b, "curl": curl, "thumb": thumb,
            "index": curl if index is None else index, "pole": pole}


REST = hand((0.215, -0.265, 0.395), (-0.22, 0.05, 1.0), (0.80, 0.58, 0.10), 0.30, 0.25)
LOW = hand((0.25, -0.52, 0.16), (-0.05, -0.55, 0.85), (1.0, 0.1, 0.0), 0.35, 0.25)


def pose(r=REST, l=REST, **body):
    out = {"drop": 0.0, "back": 0.0, "sway": 0.0, "lean": 0.0, "twist": 0.0, "eyex": 0.0, "eyey": 0.0,
           "eyez": 0.0, "fry": 0.0, "frz": 0.0, "fly": 0.0, "flz": 0.0, "pr": 0.0, "pl": 0.0}
    out.update(body)
    for s, h in (("r", r), ("l", l)):
        for k in ("at", "f", "b", "pole"):
            for i in range(3):
                out[f"{s}.{k}{i}"] = h[k][i]
        for k in ("curl", "thumb", "index"):
            out[f"{s}.{k}"] = h[k]
    return out


def move(h, at=(0, 0, 0), **change):
    out = dict(h, at=tuple(a + b for a, b in zip(h["at"], at)))
    out.update(change)
    return out


def spline(keys, t, loop, length):
    """Catmull-Rom through (time, pose) keys; loops close on themselves."""
    times = [k for k, _ in keys]
    n = len(keys)

    def key(i):
        if loop:
            return times[i % n] + length * (i // n), keys[i % n][1]
        i = min(n - 1, max(0, i))
        return times[i], keys[i][1]

    i = 0
    while i < n - 1 and times[i + 1] <= t:
        i += 1
    (t0, p0), (t1, p1), (t2, p2), (t3, p3) = key(i - 1), key(i), key(i + 1), key(i + 2)
    if t2 <= t1:
        return dict(p1)
    u = min(1.0, max(0.0, (t - t1) / (t2 - t1)))
    out = {}
    for k in p1:
        m1 = (p2[k] - p0[k]) / (t2 - t0) * (t2 - t1) if t2 > t0 else 0.0
        m2 = (p3[k] - p1[k]) / (t3 - t1) * (t2 - t1) if t3 > t1 else 0.0
        if not loop and i == 0:
            m1 = 0.0
        if not loop and i >= n - 2:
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
    return pose(move(REST, (0.002 * drift, 0.006 * late, 0.002 * b), curl=0.30 + 0.04 * late),
                move(REST, (-0.002 * drift, 0.005 * wave(t, n, shift=-0.2), 0), curl=0.30 + 0.03 * b),
                drop=0.002 * (1 - b), lean=0.006 * b, eyez=0.0025 * b, sway=0.004 * wave(t, n, shift=0.25))


def gait(t, n, stride, lift, swing, bob, raise_, lean, curl):
    phase = t / n
    a = math.sin(2 * math.pi * phase)
    lag = math.sin(2 * math.pi * (phase - 0.08))

    def foot(p):
        p %= 1.0
        if p < 0.55:  # on the ground, going back
            return -stride / 2 + stride * (p / 0.55), 0.0, 0.0
        u = (p - 0.55) / 0.45
        return stride / 2 - stride * smooth(u), lift * math.sin(math.pi * u), math.sin(2 * math.pi * u)

    ry, rz, rp = foot(phase)
    ly, lz, lp = foot(phase + 0.5)
    base = move(REST, (0.06, raise_ - 0.17, -0.13), curl=curl, thumb=curl * 0.7)
    tilt = 0.45 if raise_ > 0.1 else 0.0  # running fists point up, which eases the wrist
    hands = []
    for sign in (1, -1):
        v = -lag * sign  # the arm goes opposite to its leg
        hands.append(move(base, (-0.012 * v, 0.028 * abs(v) * swing / 0.07 - 0.012, swing * v),
                          f=(-0.22, 0.05 + tilt + 0.25 * v * swing / 0.07, 1.0)))
    up = -math.cos(4 * math.pi * phase)
    return pose(*hands, drop=0.018 + bob * (1 - up) * 0.5, sway=0.018 * a, lean=lean, twist=0.05 * a,
                eyez=bob * 0.55 * up, eyex=0.010 * a, fry=ry, frz=rz, pr=rp, fly=ly, flz=lz, pl=lp)


def walk(t, n):
    return gait(t, n, 0.56, 0.085, 0.070, 0.030, 0.0, 0.035, 0.34)


def run(t, n):
    return gait(t, n, 0.80, 0.20, 0.150, 0.055, 0.225, 0.17, 0.72)


def keyed(keys, loop=False):
    def at(t, n):
        return spline(keys, t, loop, n)
    at.loop = loop
    return at


CROUCHED = dict(drop=0.55, lean=0.42, back=0.14, eyez=-0.60, eyey=-0.04)
crouch = keyed([
    (0.0, pose()),
    (0.25, pose(move(REST, (0.02, -0.05, -0.02)), move(REST, (0.02, -0.05, -0.02)),
                drop=0.30, lean=0.30, back=0.08, eyez=-0.33)),
    (0.55, pose(move(REST, (0.02, 0.02, 0)), move(REST, (0.02, 0.02, 0)), **CROUCHED)),
    (0.80, pose(**CROUCHED)),
])

REACH = hand((0.08, -0.36, 0.56), (-0.20, -0.75, 0.65), (0.35, 0.65, 0.68), 0.05, 0.0)
GRAB = hand((0.07, -0.42, 0.55), (-0.20, -0.80, 0.55), (0.35, 0.55, 0.76), 0.80, 0.70)
BRING = hand((0.10, -0.17, 0.38), (-0.55, 0.25, 0.80), (0.80, -0.55, 0.15), 0.62, 0.55)
STOOP = dict(drop=0.30, lean=0.52, back=0.12, eyez=-0.42, eyey=0.10)
pick_up = keyed([
    (0.0, pose()),
    (0.35, pose(move(REACH, (0.05, 0.12, -0.06)), move(REST, (0.04, -0.08, -0.04)),
                drop=0.14, lean=0.28, eyez=-0.19, eyey=0.04)),
    (0.62, pose(REACH, move(REST, (0.06, -0.14, -0.06)), **STOOP)),
    (0.80, pose(GRAB, move(REST, (0.06, -0.14, -0.06)), **STOOP)),
    (1.20, pose(move(BRING, (0.02, -0.06, 0)), move(REST, (0.02, -0.04, 0)), drop=0.05, lean=0.09, eyez=-0.06)),
    (1.45, pose(move(BRING, (0, 0.015, 0)), REST)),
    (1.75, pose()),
])

# rod: right hand on the butt of the rod, left hand near the reel below it
ROD_R = hand((0.17, -0.235, 0.43), (-0.62, -0.10, 0.78), (0.76, 0.22, 0.61), 0.86, 0.55, index=0.70)
ROD_L = hand((-0.07, -0.345, 0.42), (-0.75, 0.05, 0.66), (0.75, -0.65, 0.20), 0.55, 0.35)


def hold_rod(t, n):
    b, late = wave(t, n), wave(t, n, shift=-0.15)
    return pose(move(ROD_R, (0.002 * late, 0.007 * b, 0)), move(ROD_L, (0, 0.006 * late, 0.002 * b)),
                drop=0.004, lean=0.02 + 0.005 * b, eyez=0.0025 * b)


BACK = hand((0.25, -0.05, 0.31), (-0.25, 0.78, 0.55), (1.0, 0.10, 0.20), 0.90, 0.60, index=0.75,
            pole=(0.85, -0.50, 0.0))
THROW = hand((0.09, -0.13, 0.57), (-0.35, -0.30, 0.90), (0.92, 0.30, 0.25), 0.88, 0.55, index=0.15)
cast_rod = keyed([
    (0.0, pose(ROD_R, ROD_L)),
    (0.22, pose(move(ROD_R, (0.04, 0.06, -0.04)), move(ROD_L, (0.03, 0.04, -0.04)), twist=-0.08, lean=-0.01)),
    (0.50, pose(BACK, move(ROD_L, (-0.02, 0.10, -0.06), curl=0.3), twist=-0.20, lean=-0.07, eyey=0.015)),
    (0.66, pose(move(BACK, (0.01, -0.01, -0.03)), move(ROD_L, (0.0, 0.09, -0.04), curl=0.3),
                twist=-0.21, lean=-0.08)),
    (0.86, pose(THROW, move(ROD_L, (-0.01, -0.02, -0.02)), twist=0.12, lean=0.13, eyey=-0.035, eyez=-0.012)),
    (1.08, pose(move(THROW, (-0.01, -0.12, -0.02), f=(-0.40, -0.45, 0.80)), ROD_L, twist=0.08, lean=0.10,
                eyey=-0.02)),
    (1.35, pose(move(ROD_R, (0, 0.015, 0.01)), ROD_L, lean=0.03)),
    (1.60, pose(ROD_R, ROD_L)),
])


def reel_rod(t, n):
    a = 2 * math.pi * t / n
    crank = move(ROD_L, (0.030 * math.cos(a), 0.030 * math.sin(a) + 0.005, 0.012 * math.sin(a)), curl=0.70, thumb=0.6,
                 f=(-0.78, 0.05 - 0.16 * math.sin(a), 0.62))
    return pose(move(ROD_R, (0.003 * math.sin(a), 0.005 * math.sin(a - 0.8), 0)), crank,
                drop=0.005, lean=0.03 + 0.006 * math.sin(a), eyez=0.0015 * math.sin(a))


LANTERN = hand((0.215, -0.135, 0.46), (-0.58, 0.05, 0.82), (0.55, 0.35, 0.72), 0.90, 0.60)


def hold_lantern(t, n):
    b, late = wave(t, n), wave(t, n, shift=-0.2)
    return pose(move(LANTERN, (0.006 * late, 0.008 * b, 0)), move(REST, (0.02, -0.07 + 0.005 * late, -0.02)),
                drop=0.003, lean=0.008 * b, eyez=0.0025 * b)


AXE_UP_R = hand((0.16, 0.02, 0.30), (-0.70, 0.55, 0.45), (0.70, 0.55, -0.45), 0.92, 0.70, pole=(0.9, -0.4, 0))
AXE_UP_L = hand((0.01, -0.09, 0.32), (-0.80, 0.45, 0.40), (0.45, 0.20, -0.85), 0.92, 0.70, pole=(0.9, -0.4, 0))
AXE_HIT_R = hand((0.04, -0.34, 0.46), (-0.60, -0.55, 0.58), (0.80, 0.10, 0.59), 0.95, 0.75)
AXE_HIT_L = hand((0.06, -0.41, 0.38), (-0.75, -0.40, 0.53), (0.55, 0.35, 0.75), 0.95, 0.75)
chop = keyed([
    (0.0, pose(move(AXE_HIT_R, (0.04, 0.09, -0.02)), move(AXE_HIT_L, (0.02, 0.09, 0)), lean=0.10)),
    (0.50, pose(AXE_UP_R, AXE_UP_L, lean=-0.08, twist=-0.16, eyey=0.02)),
    (0.66, pose(move(AXE_UP_R, (0.01, 0.015, -0.03)), move(AXE_UP_L, (0, 0.015, -0.03)), lean=-0.10, twist=-0.18)),
    (0.84, pose(AXE_HIT_R, AXE_HIT_L, lean=0.27, twist=0.10, drop=0.05, eyez=-0.09, eyey=-0.05)),
    (0.95, pose(move(AXE_HIT_R, (0, 0.025, -0.008)), move(AXE_HIT_L, (0, 0.02, -0.008)), lean=0.24, twist=0.09,
                drop=0.045, eyez=-0.075, eyey=-0.04)),
], loop=True)
CHOP_SECONDS = 1.33

MUG = hand((0.125, -0.225, 0.39), (-0.72, 0.02, 0.69), (0.69, 0.05, 0.72), 0.55, 0.20)
SIP = hand((0.075, -0.125, 0.25), (-0.80, 0.18, 0.55), (0.55, 0.05, 0.83), 0.74, 0.30, pole=(0.8, -0.6, 0))
MUG_L = move(REST, (0.02, -0.08, -0.03))
hold_mug = keyed([
    (0.0, pose(MUG, MUG_L)),
    (1.0, pose(move(MUG, (0, 0.007, 0)), move(MUG_L, (0, 0.005, 0)), eyez=0.002, lean=0.006)),
    (2.0, pose(MUG, MUG_L)),
    (2.7, pose(SIP, MUG_L, lean=-0.02)),
    (3.3, pose(move(SIP, (0, 0.012, -0.005), b=(0.5, 0.32, 0.80)), MUG_L, lean=-0.035, eyez=0.008)),
    (4.0, pose(move(MUG, (0, -0.008, 0)), MUG_L)),
], loop=True)

WARM = hand((0.125, -0.165, 0.46), (-0.20, 0.55, 0.81), (0.10, 0.82, -0.56), 0.10, 0.05)


def warm_hands(t, n):
    b = wave(t, n, 1)
    rub = smooth((math.sin(2 * math.pi * t / n - 0.6) - 0.2) / 0.6)  # part of the loop the palms rub
    quick = math.sin(2 * math.pi * 7 * t / n) * rub
    hands = []
    for sign, shift in ((1, 0.0), (-1, 0.15)):
        h = move(WARM, (-0.095 * rub, 0.008 * wave(t, n, 1, shift) - 0.03 * rub, 0.022 * quick * sign),
                 curl=0.10 + 0.06 * wave(t, n, 2, shift), thumb=0.05 + 0.1 * rub)
        h["b"] = tuple(a + (c - a) * rub for a, c in zip(WARM["b"], (0.95, 0.25, -0.15)))
        h["f"] = tuple(a + (c - a) * rub for a, c in zip(WARM["f"], (0.02, 0.55, 0.83)))  # fingers side by side
        hands.append(h)
    return pose(*hands, drop=0.03, lean=0.10 + 0.012 * b, eyez=-0.035 + 0.004 * b)


KNOB = hand((0.07, -0.20, 0.53), (-0.35, 0.02, 0.94), (0.55, 0.83, 0.05), 0.40, 0.25)
open_door = keyed([
    (0.0, pose()),
    (0.40, pose(move(KNOB, (0.02, 0.0, -0.05), curl=0.10, thumb=0.0), REST, lean=0.07)),
    (0.60, pose(KNOB, REST, lean=0.12, eyey=-0.03)),
    (0.78, pose(move(KNOB, curl=0.85, thumb=0.65), REST, lean=0.12, eyey=-0.03)),
    (1.00, pose(move(KNOB, (-0.01, -0.015, 0.0), curl=0.85, thumb=0.65, b=(-0.35, 0.93, 0.05)), REST,
                lean=0.12, eyey=-0.03)),
    (1.30, pose(move(KNOB, (0.03, -0.01, 0.08), curl=0.80, thumb=0.6, b=(-0.20, 0.97, 0.05)), REST,
                lean=0.18, twist=-0.05, eyey=-0.07)),
    (1.65, pose(move(REST, (0, -0.02, 0.01)), REST, lean=0.03)),
    (1.85, pose()),
])

MAP = hand((0.185, -0.215, 0.43), (-0.55, 0.60, 0.58), (0.45, -0.20, 0.87), 0.55, 0.05)


def read_map(t, n):
    b, late = wave(t, n), wave(t, n, shift=-0.2)
    return pose(move(MAP, (0.003 * late, 0.008 * b, 0)), move(MAP, (0.003 * b, 0.008 * late, 0)),
                lean=0.05 + 0.008 * b, eyez=0.003 * b, twist=0.012 * wave(t, n, shift=0.3))


# name, function, seconds, loops
ACTIONS = [
    ("Idle", idle, 4.0, True), ("Walk", walk, 1.1, True), ("Run", run, 0.7, True),
    ("Crouch", crouch, 0.8, False), ("PickUp", pick_up, 1.75, False), ("HoldRod", hold_rod, 3.0, True),
    ("CastRod", cast_rod, 1.6, False), ("ReelRod", reel_rod, 0.8, True),
    ("HoldLantern", hold_lantern, 3.0, True), ("Chop", chop, CHOP_SECONDS, True), ("HoldMug", hold_mug, 5.0, True),
    ("WarmHands", warm_hands, 4.0, True), ("OpenDoor", open_door, 1.85, False), ("ReadMap", read_map, 4.0, True),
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

    def solve(self, p, name):
        """Bone name -> pose matrix in armature space."""
        rig, rest = self.rig, self.rig.rest
        rot, pos = {}, {}  # turn of each bone from rest, and where its head is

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
            want = eye + Vector((sign * 0.175, 0.150, -0.235))
            want = Matrix.Rotation(twist * 0.6, 3, "Z") @ (want - eye) + eye
            # a long reach brings the shoulder forward with it, as a real one does
            goal = eye + Vector((sign * p[f"{s}.at0"], -p[f"{s}.at2"], p[f"{s}.at1"]))
            full = (rig.head(f"hand_{s}") - rig.head(f"lowerarm_{s}")).length + (
                rig.head(f"lowerarm_{s}") - rig.head(f"upperarm_{s}")).length
            over = (goal - want).length - full * 0.97
            if over > 0:
                want += (goal - want).normalized() * min(over, 0.13)
            clavicle = f"clavicle_{s}"
            pos[clavicle] = want - rot[clavicle] @ (rig.head(f"upperarm_{s}") - rig.head(clavicle))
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
        return out

    def _arm(self, p, s, eye, place, rot, pos, name):
        rig = self.rig
        sign = -1 if s == "r" else 1

        def vec(key):
            v = [p[f"{s}.{key}{i}"] for i in range(3)]
            return Vector((sign * v[0], -v[2], v[1]))  # out, up, forward -> armature space

        upper, lower, wrist = f"upperarm_{s}", f"lowerarm_{s}", f"hand_{s}"
        place(upper)
        start = pos[upper]
        l1 = (rig.head(lower) - rig.head(upper)).length
        l2 = (rig.head(wrist) - rig.head(lower)).length
        goal = eye + vec("at")
        elbow, end = two_bone(start, goal, l1, l2, vec("pole"))
        f0, t0, b0 = rig.hand[s]
        hand_turn = frame(vec("f"), vec("b")) @ frame(f0, b0).transposed()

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
        worst = self.report.setdefault(name, [0.0, 0.0, 0.0])
        worst[0] = max(worst[0], bend)
        worst[1] = max(worst[1], abs(math.degrees(roll)))
        worst[2] = max(worst[2], (goal - end).length)

        # fingers
        for k, finger in enumerate(FINGERS[:4]):
            curl = p[f"{s}.index"] if finger == "index" else p[f"{s}.curl"] * (1 + 0.05 * k)
            turn = rot[wrist]
            spread = (1.5 - k) * 0.05 * (1 - min(1.0, max(0.0, curl)))
            for j, full in enumerate((72, 88, 58), 1):
                bone = f"{finger}_0{j}_{s}"
                d = (rig.tail(bone) - rig.head(bone)).normalized()
                hinge = d.cross(-b0).normalized()
                q = Matrix.Rotation(math.radians(full) * curl, 3, hinge)
                if j == 1:
                    towards = 1 if (t0.cross(d)).dot(b0) < 0 else -1
                    q = Matrix.Rotation(spread * towards, 3, b0) @ q
                turn = turn @ q
                place(bone, turn)
        amount = p[f"{s}.thumb"]
        turn = rot[wrist]
        palm_aim = (rig.head(f"ring_01_{s}") - b0 * 0.035)
        for j, full in enumerate((30, 34, 48), 1):
            bone = f"thumb_0{j}_{s}"
            d = (rig.tail(bone) - rig.head(bone)).normalized()
            aim = (palm_aim - rig.head(bone)).normalized()
            if j == 1:  # opposition: the thumb comes round in front of the palm
                aim = (-b0 * 0.9 + f0 * 0.45 - t0 * 0.1).normalized()
            hinge = d.cross(aim).normalized()
            turn = turn @ Matrix.Rotation(math.radians(full) * amount, 3, hinge)
            place(bone, turn)
        place(f"Grip{s.upper()}")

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
        if bone in ("Eye", "pelvis", "clavicle_r", "clavicle_l"):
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
    solver = Solver(rig)
    out = {}
    for name, fn, seconds, loop in ACTIONS:
        count = round(seconds * FPS)
        length = count / FPS
        frames = []
        for i in range(count + 1):
            t = 0.0 if loop and i == count else i / FPS
            if fn in (crouch, pick_up, cast_rod, hold_mug, chop, open_door):
                t_scaled = t * (seconds / length)
                p = fn(t_scaled, seconds)
                # fingers trail the wrist a little
                late = fn(max(0.0, t_scaled - 0.06), seconds)
                for k in ("r.curl", "l.curl"):
                    p[k] = late[k]
            else:
                p = fn(t, length)
            frames.append(solver.solve(p, name))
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
