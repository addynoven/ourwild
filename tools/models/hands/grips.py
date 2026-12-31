"""Finger poses. A held thing is a cylinder of its real size: the palm is brought against it, every
finger joint closes until its skin touches, and the thumb is searched for the place where it meets them.

Everything is worked out in the rest pose, with the same hinges motion.py turns the bones about.
A shape is {"a": 16 angles in degrees (4 fingers x 3, thumb x 4), "c": grip point, "axis": its direction}.
"""
import itertools
import math

import numpy as np
from mathutils import Matrix, Vector

from rig import FINGERS, SIDES

# name: (radius in metres, lean of the handle from across the palm towards the fingers)
CYLINDERS = {"rod": (0.015, 0.55), "axe": (0.0175, 0.50), "oar": (0.018, 0.40), "lantern": (0.004, 0.10),
             "mug": (0.007, 0.05), "map": (0.020, 0.30), "can": (0.011, 0.15), "bite": (0.014, 0.05),
             "crank": (0.008, 0.10), "log": (0.035, 0.15)}
# angles for hands that hold nothing round: fingers (knuckle, middle, tip), then the thumb
FREE = {
    "loose": [8, 12, 8, 10, 14, 10, 13, 18, 11, 16, 20, 13, 6, 0, 6, 6],
    "relax": [20, 26, 18, 23, 30, 20, 26, 34, 22, 30, 38, 24, 8, 0, 8, 10],
    "flat": [4, 6, 4, 6, 8, 5, 8, 10, 6, 10, 12, 8, 0, -8, 4, 4],
    "open": [10, 14, 8, 8, 10, 6, 12, 16, 8, 16, 20, 10, 0, -14, 0, 0],
    "fist": [78, 96, 62, 80, 98, 64, 82, 100, 66, 84, 100, 68, 26, 0, 34, 40],
    "knock": [62, 100, 66, 68, 102, 68, 74, 102, 68, 78, 102, 70, 24, 0, 32, 42],
    "under": [16, 14, 8, 18, 16, 10, 22, 20, 12, 26, 24, 14, 18, 10, 14, 18],
    # by the side: loosely curled, each finger a little more than the one before it
    "hang": [22, 30, 18, 26, 35, 21, 30, 39, 24, 34, 43, 27, 12, 4, 14, 16],
    "easy": [48, 66, 40, 54, 72, 46, 60, 78, 50, 66, 82, 52, 18, 0, 24, 28],
    "latch": [30, 44, 30, 56, 70, 46, 64, 80, 52, 70, 84, 56, 4, -6, 6, 8],
}
LIMITS = (88, 104, 90)


def hinge(rig, s, bone):
    b = rig.hand[s][2]
    return (rig.tail(bone) - rig.head(bone)).normalized().cross(-b).normalized()


def thumb_hinge(rig, s, j):
    f, t, b = rig.hand[s]
    bone = f"thumb_0{j}_{s}"
    d = (rig.tail(bone) - rig.head(bone)).normalized()
    if j == 1:  # opposition: the thumb comes round in front of the palm
        aim = (-b * 0.9 + f * 0.45 - t * 0.1).normalized()
    else:
        aim = (rig.head(f"ring_01_{s}") - b * 0.035 - rig.head(bone)).normalized()
    return d.cross(aim).normalized()


def turn(rig, s, bone, angle, extra=None):
    """The turn of one finger joint in rest space, as motion.py applies it."""
    if bone.startswith("thumb"):
        q = Matrix.Rotation(math.radians(angle), 3, thumb_hinge(rig, s, int(bone[7])))
        if extra is not None:
            q = Matrix.Rotation(math.radians(extra), 3, rig.hand[s][0]) @ q
        return q
    return Matrix.Rotation(math.radians(angle), 3, hinge(rig, s, bone))


def about(pivot, q):
    return Matrix.Translation(pivot) @ q.to_4x4() @ Matrix.Translation(-pivot)


class Hand:
    def __init__(self, rig, s):
        self.rig, self.s = rig, s
        owner = [max(w, key=w.get) if w else "" for w in rig.weights]
        self.verts = {}
        for bone in [f"{n}_0{j}_{s}" for n in FINGERS for j in (1, 2, 3)] + [f"hand_{s}"]:
            ids = [i for i, o in enumerate(owner) if o == bone]
            self.verts[bone] = np.array([[*rig.verts[i], 1.0] for i in ids])

    def placed(self, bone, m):
        return (self.verts[bone] @ np.array(m).T)[:, :3]


def clear(points, centre, axis, radius):
    """Distance of each point to the cylinder's surface; below zero is inside."""
    q = points - np.array(centre)
    a = np.array(axis)
    return np.linalg.norm(q - np.outer(q @ a, a), axis=1) - radius


def wrap(rig, s, name):
    radius, lean = CYLINDERS[name]
    hand = Hand(rig, s)
    f, t, b = rig.hand[s]
    wrist = rig.head(f"hand_{s}")
    axis = (t + f * lean).normalized()
    under = sum((rig.head(f"{n}_01_{s}") for n in FINGERS[:3]), Vector()) / 3 - f * 0.014
    # bring the cylinder up until the palm touches it
    palm = hand.placed(f"hand_{s}", Matrix.Identity(4))
    along = (palm - np.array(wrist)) @ np.array(f)
    palm = palm[(along > 0.035)]
    depth = radius + 0.05
    while depth > radius and clear(palm, under - b * depth, axis, radius).min() > 0.0005:
        depth -= 0.0005
    centre = under - b * depth

    angles, gaps, chains = [], {}, {}
    for finger in FINGERS[:4]:
        # if a slanted handle would still cut a joint, the knuckle opens further and the finger tries again
        for open_by in range(0, 41, 4):
            m, found, depth_in = Matrix.Identity(4), [], {}
            for j in (1, 2, 3):
                bone = f"{finger}_0{j}_{s}"
                best, free = 0, False
                for angle in range((-30, -12, -4)[j - 1], LIMITS[j - 1] + 1, 2):
                    pts = hand.placed(bone, m @ about(rig.head(bone), turn(rig, s, bone, angle)))
                    gap = clear(pts, centre, axis, radius).min()
                    if gap < -0.0012:
                        if free:
                            break
                        continue
                    best, free = angle, True
                    if gap <= 0.0003 and angle >= 0:
                        break
                if j == 1:
                    best -= open_by
                found.append(best)
                m = m @ about(rig.head(bone), turn(rig, s, bone, best))
                depth_in[bone] = clear(hand.placed(bone, m), centre, axis, radius).min()
            if min(depth_in.values()) > -0.0025:
                break
        angles += found
        gaps.update(depth_in)
        chains[finger] = m
    # where the index and middle tips ended: the thumb should meet them
    tips = [chains[n] @ rig.tail(f"{n}_03_{s}") for n in ("index", "middle")]
    meet = np.array((tips[0] + tips[1]) / 2)
    tip = np.array([*rig.tail(f"thumb_03_{s}"), 1.0])
    bones = [f"thumb_0{j}_{s}" for j in (1, 2, 3)]
    best = None
    for a1, swing in itertools.product(range(-10, 56, 6), range(-42, 43, 7)):
        m1 = about(rig.head(bones[0]), turn(rig, s, bones[0], a1, swing))
        g1 = clear(hand.placed(bones[0], m1), centre, axis, radius).min()
        for a2 in range(0, 62, 10):
            m2 = m1 @ about(rig.head(bones[1]), turn(rig, s, bones[1], a2))
            g2 = clear(hand.placed(bones[1], m2), centre, axis, radius).min()
            for a3 in range(0, 78, 11):
                m3 = m2 @ about(rig.head(bones[2]), turn(rig, s, bones[2], a3))
                g3 = clear(hand.placed(bones[2], m3), centre, axis, radius).min()
                end = (np.array(m3) @ tip)[:3]
                score = (sum(max(0.0, -g - 0.0012) for g in (g1, g2, g3)) * 40 + max(0.0, g3) * 3
                         + max(0.0, g2) + np.linalg.norm(end - meet) * 0.6)
                if best is None or score < best[0]:
                    best = (score, [a1, swing, a2, a3], (g1, g2, g3), np.linalg.norm(end - meet))
    angles += best[1]
    for bone, gap in zip(bones, best[2]):
        gaps[bone] = gap
    print(f"GRIP {name} {s} r={radius * 100:.1f}cm thumb-to-fingers {best[3] * 100:.1f}cm; skin to surface mm: "
          + " ".join(f"{bone[:-2].replace('_0', '')}={gap * 1000:+.1f}" for bone, gap in gaps.items()))
    return {"a": angles, "c": centre, "axis": axis}


def solve(rig):
    out = {}
    for s in SIDES:
        out[s] = {name: wrap(rig, s, name) for name in CYLINDERS}
        for name, angles in FREE.items():
            out[s][name] = {"a": angles, "c": out[s]["rod"]["c"], "axis": out[s]["rod"]["axis"]}
    return out
