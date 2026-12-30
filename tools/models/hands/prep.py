#!/usr/bin/env python3
"""Cuts the CC0 MakeHuman data down to what build.py needs (run once, the result is committed).

    python3 -I tools/models/hands/prep.py <folder with base.obj, rig and weights json> <out base.json.gz>

Sources and licence: docs/credits/hands.md. No program code of MPFB or MakeHuman is used.
"""
import gzip, json, sys

src, out = sys.argv[1], sys.argv[2]
verts, faces, group = [], [], None
for line in open(f"{src}/base.obj"):
    part = line.split()
    if not part:
        continue
    if part[0] == "v":
        x, y, z = (float(n) * 0.1 for n in part[1:4])  # decimetres, Y up -> metres, Z up
        verts.append((x, -z, y))
    elif part[0] == "g":
        group = part[1]
    elif part[0] == "f":
        faces.append((group, [int(p.split("/")[0]) - 1 for p in part[1:]]))

body = [f for g, f in faces if g == "body"]
used = sorted({i for f in body for i in f})
new = {old: i for i, old in enumerate(used)}
ground = min(verts[i][2] for i in used)


def lifted(p):
    return [round(p[0], 5), round(p[1], 5), round(p[2] - ground, 5)]


def centre(name):
    ids = {i for g, f in faces if g == name for i in f}
    return lifted([sum(verts[i][k] for i in ids) / len(ids) for k in range(3)])


rig = json.load(open(f"{src}/rig.game_engine.json"))
rig = rig.get("bones", rig)
weights = json.load(open(f"{src}/weights.game_engine.json"))["weights"]
data = {
    "verts": [lifted(verts[i]) for i in used],
    "faces": [[new[i] for i in f] for f in body],
    "weights": {b: [[new[i], round(w, 4)] for i, w in pairs if i in new and w > 0.001]
                for b, pairs in weights.items()},
    "bones": {name: {"parent": b.get("parent") or "",
                     "head": centre(b["head"]["cube_name"]),
                     "tail": centre(b["tail"]["cube_name"]) if b["tail"].get("cube_name")
                     else lifted(b["tail"]["default_position"])}
              for name, b in rig.items()},
    "eye": centre("helper-l-eye"),
}
with gzip.GzipFile(out, "wb", mtime=0) as f:
    f.write(json.dumps(data, separators=(",", ":")).encode())
print(len(used), "vertices,", len(body), "faces")
for name in ("upperarm_r", "lowerarm_r", "hand_r", "index_01_r", "pinky_01_r", "thumb_01_r", "thigh_r", "calf_r", "foot_r"):
    print(name, data["bones"][name]["head"], data["bones"][name]["tail"])
print("eye", data["eye"])
