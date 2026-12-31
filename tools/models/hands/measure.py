"""What every action does, frame by frame.

motion.json   for the eye: the wrists as the eye sees them and the angle of each arm joint from rest.
poses.bin.gz  for HandMotionTests: the turn of every arm and finger bone against its parent, and where the
              two grips are. tools/models/mac.sh brings it back beside this file.
"""
import gzip
import json
import math
import os
import struct

from mathutils import Vector

ARM = ("clavicle_", "upperarm_", "lowerarm_", "hand_", "index_", "middle_", "ring_", "pinky_", "thumb_")


def text(value):
    raw = value.encode()
    assert len(raw) < 128
    return struct.pack("<B", len(raw)) + raw  # as .NET's BinaryReader reads a string


def measure(out, rig, actions):
    bones = [b for b in rig.order if b.startswith(ARM)]
    packed = [struct.pack("<i", len(bones)), *map(text, bones), struct.pack("<i", len(actions))]
    seen = {}
    for name, (_, _, frames) in actions.items():
        packed += [text(name), struct.pack("<i", len(frames))]
        rows = []
        for poses in frames:
            row = {}
            for bone in bones:
                parent = rig.bones[bone][0]
                rel = rig.rest[parent].inverted() @ rig.rest[bone]
                q = (rel.inverted() @ poses[parent].inverted() @ poses[bone]).to_quaternion().normalized()
                packed.append(struct.pack("<4f", q.x, q.y, q.z, q.w))
                if bone.startswith(("upperarm_", "lowerarm_r", "lowerarm_l", "hand_")):
                    row[bone] = math.degrees(2 * math.acos(min(1.0, abs(q.w))))
            eye = poses["Eye"].translation
            grips = []
            for side in "RL":
                m = poses[f"Grip{side}"]
                grips += [m.translation - eye, m.to_3x3().col[1].normalized()]
            for v in grips:
                packed.append(struct.pack("<3f", *v))
            packed.append(struct.pack("<2f", *poses["bends"]))
            row["bend_r"], row["bend_l"] = poses["bends"]
            for side in "rl":
                at = poses[f"hand_{side}"].translation - eye
                row[f"at_{side}"] = [at.x, at.z, -at.y]
            off = grips[2] - grips[0]
            row["gap"] = (off - grips[1] * off.dot(grips[1])).length
            rows.append(row)
        seen[name] = rows
    with open(os.path.join(out, "poses.bin.gz"), "wb") as raw, gzip.GzipFile(fileobj=raw, mode="wb", mtime=0) as f:
        f.write(b"".join(packed))
    with open(os.path.join(out, "motion.json"), "w") as f:
        json.dump(seen, f)
