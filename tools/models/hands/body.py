"""The two meshes: skin from the base, clothes and boots built around it."""
import math

import bmesh
import bpy
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

from rig import FINGERS, SIDES, smooth
import os as _os
import sys as _sys
_sys.path[:0] = [_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), *up, "common") for up in (("..",), ("..", ".."))]


def rgb(r, g, b):
    """A colour picked in sRGB, stored linear."""
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in (r, g, b))


def shade(c, k):
    return tuple(min(1.0, v * k) for v in c)


SKIN = rgb(0.57, 0.43, 0.30)
NAIL = rgb(0.64, 0.50, 0.39)
KNIT = rgb(0.64, 0.55, 0.40)
JACKET = rgb(0.17, 0.27, 0.28)
LINING = rgb(0.09, 0.13, 0.16)
SHIRT = rgb(0.55, 0.27, 0.15)
JEANS = rgb(0.20, 0.27, 0.40)
BOOT = rgb(0.32, 0.19, 0.10)
SOLE = rgb(0.09, 0.07, 0.06)
LACE = rgb(0.72, 0.58, 0.34)
# The parts of the clothes, as PersonClothes.cs counts them.
SLEEVE_PART, CUFF_PART, TROUSERS_PART, SHOES_PART, SKIN_PART = 1, 2, 3, 4, 5


class Part:
    """Loose lists of points and faces, each face with a colour, each point with bone weights."""

    def __init__(self):
        self.v, self.w, self.f, self.c = [], [], [], []
        self.m = []   # per face: (part of the clothes, the colour its shade is told against); (0, None) stays

    def point(self, co, weights):
        self.v.append(Vector(co))
        self.w.append(weights)
        return len(self.v) - 1

    def face(self, ids, colour):
        self.f.append(list(ids))
        self.c.append(colour)
        self.m.append((0, None))

    def add(self, other):
        base = len(self.v)
        self.v += other.v
        self.w += other.w
        self.f += [[i + base for i in f] for f in other.f]
        self.c += other.c
        self.m += other.m

    def loft(self, rings, colour, closed=True):
        """Joins rings of point numbers; colour(ring, sector) gives each face its own."""
        for r in range(len(rings) - 1):
            a, b = rings[r], rings[r + 1]
            for i in range(len(a) if closed else len(a) - 1):
                j = (i + 1) % len(a)
                self.face((a[i], a[j], b[j], b[i]), colour(r, i))

    def cap(self, ring, colour, lift=Vector()):
        centre = sum((self.v[i] for i in ring), Vector()) / len(ring) + lift
        c = self.point(centre, self.w[ring[0]])
        for i in range(len(ring)):
            self.face((ring[i], ring[(i + 1) % len(ring)], c), colour)

    def to_object(self, name, material):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.v, [], self.f)
        mesh.materials.append(material)
        # Which part of the clothes a face is (PersonClothes.cs dyes by it): UV.x the number, UV.y its shade.
        uv = mesh.uv_layers.new(name="UVMap")
        for poly, (kind, of) in zip(mesh.polygons, self.m):
            light = (sum(self.c[poly.index]) / sum(of)) if kind else 0.0
            for li in poly.loop_indices:
                uv.data[li].uv = (float(kind), light)
        col = mesh.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
        for poly, c in zip(mesh.polygons, self.c):
            poly.use_smooth = False
            for li in poly.loop_indices:
                col.data[li].color = (*(round(v, 2) if v > 0.1 else round(v, 3) for v in c), 0.0)
        ob = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(ob)
        groups = {}
        for i, weights in enumerate(self.w):
            top = sorted(weights.items(), key=lambda kv: -kv[1])[:4]
            total = sum(w for _, w in top) or 1.0
            for bone, w in top:
                if w > 0:
                    if bone not in groups:
                        groups[bone] = ob.vertex_groups.new(name=bone)
                    groups[bone].add([i], w / total, "REPLACE")
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
        return ob


def normals(verts, faces):
    out = [Vector() for _ in verts]
    for f in faces:
        n = (verts[f[2]] - verts[f[0]]).cross(verts[f[-1]] - verts[f[1]])
        for i in f:
            out[i] += n
    return [n.normalized() for n in out]


def cut_out(rig, keep, move=None):
    """A part made of the base faces that keep() accepts, with points moved by move()."""
    nor = normals(rig.verts, rig.faces)
    part, new = Part(), {}
    for f in rig.faces:
        if keep(f):
            for i in f:
                if i not in new:
                    co = rig.verts[i]
                    new[i] = part.point(move(i, co, nor[i]) if move else co, dict(rig.weights[i]))
            part.face([new[i] for i in f], (1, 1, 1))
    return part


def decimate(part, ratio, material):
    """Collapses a part to fewer faces, keeping its weights; colours are given afterwards."""
    ob = part.to_object("tmp", material)
    bpy.context.view_layer.objects.active = ob
    mod = ob.modifiers.new("d", "DECIMATE")
    mod.ratio = ratio
    bpy.ops.object.modifier_apply(modifier=mod.name)
    names = [g.name for g in ob.vertex_groups]
    out = Part()
    for v in ob.data.vertices:
        out.point(v.co, {names[g.group]: g.weight for g in v.groups})
    for p in ob.data.polygons:
        out.face(list(p.vertices), (1, 1, 1))
    bpy.data.meshes.remove(ob.data)
    return out


def mark(part, kind, of):
    part.m = [(kind, of)] * len(part.f)
    return part


def paint(part, colour):
    """colour(centre, normal, face number) for every face."""
    for k, f in enumerate(part.f):
        centre = sum((part.v[i] for i in f), Vector()) / len(f)
        n = (part.v[f[1]] - part.v[f[0]]).cross(part.v[f[2]] - part.v[f[0]]).normalized()
        part.c[k] = colour(centre, n, k)


# ---------------------------------------------------------------- arms

class Limb:
    """The line shoulder - elbow - wrist, and how thick the base arm is along it."""

    def __init__(self, rig, s):
        self.s = s
        self.p = [rig.head(f"upperarm_{s}"), rig.head(f"lowerarm_{s}"), rig.head(f"hand_{s}")]
        self.upper = (self.p[1] - self.p[0]).length
        self.fore = (self.p[2] - self.p[1]).length
        bones = [f"upperarm_{s}", f"lowerarm_{s}", f"lowerarm_twist_{s}", f"hand_{s}"]
        self.ids = [i for i, w in enumerate(rig.weights) if sum(w.get(b, 0) for b in bones) > 0.5]
        self.tree = KDTree(len(self.ids))
        for i in self.ids:
            self.tree.insert(rig.verts[i], i)
        self.tree.balance()
        self.rig = rig
        self.samples = [(self.along(rig.verts[i]), rig.verts[i]) for i in self.ids]

    def along(self, co):
        """Distance from the shoulder, measured along the arm."""
        a = (self.p[1] - self.p[0]).normalized()
        b = (self.p[2] - self.p[1]).normalized()
        plane = (a + b).normalized()
        if (co - self.p[1]).dot(plane) < 0:
            return (co - self.p[0]).dot(a)
        return self.upper + (co - self.p[1]).dot(b)

    def frame(self, d):
        a = (self.p[1] - self.p[0]).normalized()
        b = (self.p[2] - self.p[1]).normalized()
        k = smooth((d - self.upper + 0.06) / 0.12)
        axis = a.lerp(b, k).normalized()
        centre = self.p[0] + a * d if d < self.upper else self.p[1] + b * (d - self.upper)
        u = axis.cross(Vector((0, 1, 0))).normalized()
        return centre, axis, u, axis.cross(u)

    def radius(self, d, direction):
        centre, axis, _, _ = self.frame(d)
        best = 0.0
        for at, co in self.samples:
            if abs(at - d) < 0.022:
                q = co - centre
                q -= axis * q.dot(axis)
                if q.length > 1e-4 and q.normalized().dot(direction) > 0.86:
                    best = max(best, q.dot(direction))
        return best or 0.035

    def weights(self, co):
        found = self.tree.find_n(co, 6)
        out, total = {}, 0.0
        for _, i, dist in found:
            k = 1.0 / (dist + 0.004) ** 2
            total += k
            for bone, w in self.rig.weights[i].items():
                out[bone] = out.get(bone, 0) + w * k
        return {b: w / total for b, w in out.items()}

    def ring(self, part, d, offset, sectors, wob=lambda t: 0.0, tilt=0.0, like=None):
        centre, axis, u, v = self.frame(d)
        ids = []
        for i in range(sectors):
            t = 2 * math.pi * i / sectors
            direction = u * math.cos(t) + v * math.sin(t)
            r = self.radius(d if like is None else like, direction) + offset + wob(t)
            co = centre + direction * r + axis * (tilt * math.sin(t + 1.3))
            ids.append(part.point(co, self.weights(centre + direction * self.radius(d, direction))))
        return ids


def sleeves(limb):
    part = Part()
    up, fore = limb.upper, limb.fore
    phase = 0.0 if limb.s == "r" else 2.4
    n = 28

    def folds(d, strength):
        def wob(t):
            bunch = math.sin(d * 95 + 2.2 * math.sin(t * 2 + phase)) * math.exp(-((d - up) / 0.085) ** 2)
            drape = math.sin(t * 3 + d * 21 + phase) * 0.6 + noise.noise(Vector((t * 1.7, d * 14, phase))) * 1.2
            return strength * (bunch * 0.0075 + drape * 0.0035)
        return wob

    end = up + fore * 0.84
    stations = [0.0, 0.04, 0.10, 0.17, up - 0.08, up - 0.045, up - 0.018, up + 0.008, up + 0.035, up + 0.07,
                up + fore * 0.45, up + fore * 0.64, end - 0.012, end]
    rings = [limb.ring(part, d, 0.011 - 0.007 * smooth(d / end), n, folds(d, 0.62)) for d in stations]
    part.loft(rings, lambda r, i: shade(JACKET, 1.0 + 0.14 * noise.noise(Vector((r * 1.9, i * 0.9, phase)))))
    part.cap(rings[0], JACKET)
    band = [limb.ring(part, end - 0.004, 0.007, n), limb.ring(part, end + 0.008, 0.0075, n),
            limb.ring(part, end + 0.009, 0.003, n)]
    part.loft([rings[-1], band[0]], lambda r, i: LINING)
    part.loft(band, lambda r, i: (shade(JACKET, 1.35), LINING)[r])
    # the knitted cuff of the jumper, ribbed, snug round the wrist
    ribs = 32
    cuff = []
    for k, (d, off) in enumerate(((0.004, 0.002), (0.012, 0.0045), (0.028, 0.0038), (0.038, 0.0028),
                                  (0.041, -0.001))):
        cuff.append(limb.ring(part, end + d, off, ribs, lambda t, k=k: (
            0.0009 if int(t / (2 * math.pi) * ribs + 0.5) % 2 == 0 else -0.0003) * (k < 4)))
    part.loft(cuff, lambda r, i: shade(KNIT, 1.0 if i % 2 else 0.78))
    return part, end + 0.036


def knuckles(rig, s, part):
    """Raises the joints on the back of the hand and pinches the finger between them a little."""
    f, t, b = rig.hand[s]
    for i, co in enumerate(part.v):
        push = Vector()
        for name in FINGERS[:4]:
            for joint, height, size in (("01", 0.0028, 0.0085), ("02", 0.0016, 0.0070), ("03", 0.0008, 0.0055)):
                at = rig.head(f"{name}_{joint}_{s}")
                q = co - at
                d = q.length
                if d < 0.03 and q.dot(b) > 0:
                    push += b * height * math.exp(-(d / size / 1.5) ** 2)
        part.v[i] = co + push


def nails(rig, s, skin):
    tree = BVHTree.FromPolygons(skin.v, skin.f)
    f, t, b = rig.hand[s]
    part = Part()
    for name in FINGERS:
        head, tip = rig.head(f"{name}_03_{s}"), rig.tail(f"{name}_03_{s}")
        d = (tip - head).normalized()
        up = (t * 0.85 + b * 0.55) if name == "thumb" else b.copy()
        up = (up - d * up.dot(d)).normalized()
        side = d.cross(up).normalized()
        half = {"thumb": 0.0082, "pinky": 0.0052}.get(name, 0.0064)
        length = (tip - head).length
        weights = {f"{name}_03_{s}": 1.0}
        grid = []
        for k, (along, width) in enumerate(((0.28, 0.55), (0.42, 0.92), (0.62, 1.0), (0.80, 0.90), (0.91, 0.52))):
            row = []
            for j, x in enumerate((-1.0, -0.5, 0.0, 0.5, 1.0)):
                origin = head + d * (length * along) + side * (half * width * x)
                hit = tree.ray_cast(origin + up * 0.02, -up, 0.04)[0]
                if hit is None:
                    hit = tree.find_nearest(origin + up * 0.008)[0]
                edge = k in (0, 4) or j in (0, 4)
                row.append(part.point(hit + up * (0.0004 if edge else 0.0013), weights))
            grid.append(row)
        part.loft(grid, lambda r, i: shade(NAIL, 1.18 if r == 3 else 1.0), closed=False)
    return part


def build_arms(rig):
    material = bpy.data.materials["Solid"]
    whole = Part()
    for s in SIDES:
        limb = Limb(rig, s)
        cloth, skin_from = sleeves(limb)
        arm_bones = [f"lowerarm_{s}", f"lowerarm_twist_{s}", f"hand_{s}"] + [
            f"{n}_0{j}_{s}" for n in FINGERS for j in (1, 2, 3)]
        keep = {i for i, w in enumerate(rig.weights)
                if sum(w.get(b, 0) for b in arm_bones) > 0.5
                and (limb.along(rig.verts[i]) > skin_from - 0.03)}
        skin = cut_out(rig, lambda face: all(i in keep for i in face))
        knuckles(rig, s, skin)
        skin = decimate(skin, 0.97, material)
        f, t, b = rig.hand[s]
        joints = [rig.head(f"{n}_0{j}_{s}") for n in FINGERS[:4] for j in (1, 2)]
        tips = [rig.tail(f"{n}_03_{s}") for n in FINGERS]

        def skin_colour(c, n, k):
            tone = 1.0 + 0.055 * noise.noise(c * 55)
            warm = max([math.exp(-((c - j).length / 0.012) ** 2) for j in joints]) if n.dot(b) > 0.2 else 0.0
            warm = max(warm, max(math.exp(-((c - p).length / 0.016) ** 2) for p in tips) * 0.7)
            col = tuple(v * tone for v in SKIN)
            if n.dot(-b) > 0.5 and (c - rig.head(f"hand_{s}")).dot(f) > 0:
                col = shade(col, 1.10)
            return (col[0] * (1 - 0.03 * warm), col[1] * (1 - 0.08 * warm), col[2] * (1 - 0.07 * warm))

        paint(skin, skin_colour)
        nail = nails(rig, s, skin)
        whole.add(mark(skin, SKIN_PART, SKIN))
        whole.add(mark(nail, SKIN_PART, SKIN))
        for k, c in enumerate(cloth.c):  # the knitted cuff of the jumper, else the sleeve
            of_knit = max(c[i] / KNIT[i] for i in range(3)) - min(c[i] / KNIT[i] for i in range(3)) < 0.02
            cloth.m[k] = (CUFF_PART, KNIT) if of_knit else (SLEEVE_PART, JACKET)
        whole.add(cloth)
    return whole


# ---------------------------------------------------------------- body

def holes(part):
    """Open edge loops of a part, as ordered lists of point numbers."""
    edges = {}
    for f in part.f:
        for a, b in zip(f, f[1:] + f[:1]):
            edges[(a, b)] = True
    nxt = {a: b for (a, b) in edges if (b, a) not in edges}
    loops = []
    while nxt:
        start = next(iter(nxt))
        loop = [start]
        cur = nxt.pop(start)
        while cur != start and cur in nxt:
            loop.append(cur)
            cur = nxt.pop(cur)
        loops.append(loop)
    return loops


def turn_in(part, loop, depth, colour, centre_of):
    """Folds an open edge inward, so a hem has thickness and nobody sees through it."""
    inner = []
    for i in loop:
        towards = centre_of(part.v[i]) - part.v[i]
        inner.append(part.point(part.v[i] + towards.normalized() * depth, part.w[i]))
    part.loft([loop, inner], lambda r, i: colour)


def build_body(rig):
    material = bpy.data.materials["Solid"]
    z = {n: rig.head(n).z for n in ("pelvis", "spine_01", "thigh_r", "calf_r", "foot_r", "neck_01", "upperarm_r")}
    hem, waist, ankle = z["pelvis"] - 0.035, z["pelvis"] + 0.075, z["foot_r"] + 0.075
    top = z["neck_01"] - 0.015
    arm = [f"{n}_{s}" for s in SIDES for n in ("upperarm", "lowerarm", "lowerarm_twist", "hand")]

    def armness(i):
        w = rig.weights[i]
        return sum(w.get(b, 0) for b in arm) + sum(v for b, v in w.items() if b.split("_")[0] in FINGERS)

    def centre(face):
        return sum((rig.verts[i] for i in face), Vector()) / len(face)

    def spine_axis(co):
        return Vector((co.x * 0.35, 0.0, co.z))

    def snap(co, zmin, zmax):
        return Vector((co.x, co.y, min(zmax, max(zmin, co.z))))

    # jeans
    def jeans_move(i, co, n):
        knee = math.exp(-((co.z - z["calf_r"]) / 0.09) ** 2)
        cuff = math.exp(-((co.z - ankle - 0.05) / 0.08) ** 2)
        hip = math.exp(-((co.z - z["thigh_r"] + 0.03) / 0.07) ** 2)
        off = 0.014 + 0.007 * smooth((z["calf_r"] + 0.1 - co.z) / 0.3) + 0.004 * cuff
        fold = (math.sin(co.z * 105 + co.x * 55 + co.y * 40) * (0.0065 * cuff + 0.0045 * knee)
                + math.sin(co.z * 70 - abs(co.x) * 130) * 0.004 * hip
                + noise.noise(co * 17) * 0.005)
        return snap(co + n * (off + fold), ankle - 0.02, waist)

    jeans = cut_out(rig, lambda f: ankle - 0.01 < centre(f).z < waist and max(armness(i) for i in f) < 0.3,
                    jeans_move)
    jeans = decimate(jeans, 0.97, material)
    paint(jeans, lambda c, n, k: shade(JEANS, (1.0 + 0.16 * noise.noise(c * 9))
                                       * (1.25 if n.y < -0.6 and abs(c.z - z["calf_r"]) < 0.16 else 1.0)))

    def opening(height):
        return 0.028 + 0.050 * smooth((height - z["spine_01"]) / (top - z["spine_01"]))

    def torso(f):
        c = centre(f)
        return hem - 0.01 < c.z < top and max(armness(i) for i in f) < 0.55 and abs(c.x) < 0.24

    belly = [v for v, n in zip(rig.verts, normals(rig.verts, rig.faces))
             if abs(v.z - z["spine_01"]) < 0.05 and abs(v.x) < 0.08 and n.y < -0.5]
    front = sum(v.y for v in belly) / len(belly) - 0.004

    def straight(co, n):
        """The base chest and waist evened out, so the clothes are for anybody."""
        out = co.copy()
        if hem - 0.02 < co.z < top and out.y < front:
            out.y = front
        waistness = math.exp(-((co.z - z["spine_01"]) / 0.12) ** 2)
        if n.y > 0.4 and abs(co.z - z["spine_01"]) < 0.2:
            out.y += 0.024 * waistness  # no hollow in the small of the back
        if abs(n.x) > 0.6 and 0.09 < abs(out.x) < 0.145:
            out.x += math.copysign((0.145 - abs(out.x)) * 1.0 * waistness, out.x)
        return out

    # jacket, open at the front
    def jacket_move(i, co, n):
        off = 0.022 - 0.008 * smooth((co.z - z["spine_01"]) / 0.4)
        fold = (math.sin(co.z * 62 + abs(co.x) * 75) * 0.0055 * math.exp(-((co.z - z["spine_01"]) / 0.11) ** 2)
                + noise.noise(co * 13 + Vector((3, 0, 0))) * 0.008)
        out = straight(co, n) + n * (off + fold)
        if n.y < -0.2 and abs(co.x) < opening(co.z) + 0.022:
            side = 1 if co.x >= 0 else -1
            if abs(co.x) < opening(co.z):
                out.x = side * opening(co.z)
        return snap(out, hem, top)

    nor = normals(rig.verts, rig.faces)

    def behind_opening(f):
        c = centre(f)
        front = sum(nor[i].y for i in f) / len(f) < -0.25
        return front and abs(c.x) < opening(c.z) * 0.85

    jacket = cut_out(rig, lambda f: torso(f) and not behind_opening(f), jacket_move)
    jacket = decimate(jacket, 0.95, material)
    paint(jacket, lambda c, n, k: shade(JACKET, 1.0 + 0.15 * noise.noise(c * 11)))
    for loop in holes(jacket):
        lo = sum(jacket.v[i].z for i in loop) / len(loop)
        if abs(sum(jacket.v[i].x for i in loop) / len(loop)) > 0.1 and lo > z["spine_01"] + 0.15:
            jacket.cap(loop, LINING)  # where the arms leave the body
        else:
            turn_in(jacket, loop, 0.016, shade(JACKET, 1.35), spine_axis)

    shirt = cut_out(rig, lambda f: torso(f) and centre(f).y < 0.0 and abs(centre(f).x) < opening(centre(f).z) + 0.035,
                    lambda i, co, n: snap(straight(co, n) + n * (0.007 + noise.noise(co * 25) * 0.003), hem, top))
    shirt = decimate(shirt, 0.9, material)
    paint(shirt, lambda c, n, k: shade(SHIRT, 1.0 + 0.14 * noise.noise(c * 14)))

    out = Part()
    for p in (mark(jeans, TROUSERS_PART, JEANS), mark(jacket, SLEEVE_PART, JACKET), mark(shirt, CUFF_PART, SHIRT)):
        out.add(p)
    out.add(mark(collar(rig, top, hem), SLEEVE_PART, JACKET))
    out.add(belt(jeans, waist, rig))
    for s in SIDES:
        out.add(mark(boot(rig, s, ankle), SHOES_PART, BOOT))
    return out


def collar(rig, top, hem):
    """A low standing collar, and a dark lid so the neck opening is closed."""
    part = Part()
    neck = rig.head("neck_01")
    w = {"spine_03": 1.0}
    n = 18
    rings = []
    for height, rx, ry, gap in ((top - 0.015, 0.080, 0.072, 0.55), (top + 0.022, 0.072, 0.066, 0.65),
                                (top + 0.030, 0.064, 0.058, 0.65), (top - 0.01, 0.056, 0.050, 0.55)):
        ring = []
        for i in range(n):
            t = -math.pi / 2 + gap + (2 * math.pi - 2 * gap) * i / (n - 1)
            ring.append(part.point((rx * math.cos(t), neck.y - 0.008 + ry * math.sin(t),
                                    height + 0.006 * math.sin(t)), w))
        rings.append(ring)
    part.loft(rings, lambda r, i: (JACKET, shade(JACKET, 1.4), LINING)[r], closed=False)
    lid = [part.point((0.058 * math.cos(2 * math.pi * i / 12), neck.y - 0.008 + 0.052 * math.sin(2 * math.pi * i / 12),
                       top - 0.012), w) for i in range(12)]
    part.cap(lid, LINING)
    return part


def belt(jeans, waist, rig):
    part = Part()
    near = [v for v in jeans.v if v.z > waist - 0.045]
    cy = sum(v.y for v in near) / len(near)
    n = 24
    rings = []
    for height, grow in ((waist - 0.028, 0.001), (waist - 0.022, 0.006), (waist + 0.004, 0.006), (waist + 0.006, -0.004)):
        ring = []
        for i in range(n):
            t = 2 * math.pi * i / n
            d = Vector((math.cos(t), math.sin(t), 0))
            r = max((Vector((v.x, v.y - cy, 0)).dot(d) for v in near
                     if Vector((v.x, v.y - cy, 0)).normalized().dot(d) > 0.94), default=0.13)
            ring.append(part.point((d.x * (r + grow), cy + d.y * (r + grow), height), {"pelvis": 1.0}))
        rings.append(ring)
    part.loft(rings, lambda r, i: LACE if (i == 18 and r == 1) else shade(BOOT, 0.75))
    return part


def boot(rig, s, ankle):
    part = Part()
    bones = (f"foot_{s}", f"ball_{s}")
    pts = [v for v, w in zip(rig.verts, rig.weights) if w.get(bones[0], 0) + w.get(bones[1], 0) > 0.4 and v.z < 0.13]
    cx = sum(v.x for v in pts) / len(pts)
    heel, toe = max(v.y for v in pts), min(v.y for v in pts)
    ball_y = rig.head(f"ball_{s}").y
    foot_y = rig.head(f"foot_{s}").y

    def weights(co):
        if co.z > 0.11:
            k = smooth((co.z - 0.11) / 0.09)
            return {f"calf_{s}": k, f"foot_{s}": 1 - k}
        k = smooth((ball_y + 0.035 - co.y) / 0.07)
        return {f"ball_{s}": k, f"foot_{s}": 1 - k}

    def put(x, y, zz):
        return part.point((x, y, zz), weights(Vector((x, y, zz))))

    n = 18

    def upper(y, half, height, lean=0.0):
        ring = []
        for i in range(n):
            t = math.pi * (i / (n - 1))  # over the top from one side of the sole to the other
            c, sn = math.cos(t), math.sin(t)
            x = math.copysign(abs(c) ** 0.7, c) * half
            zz = 0.030 + (abs(sn) ** 0.65) * height
            wob = noise.noise(Vector((x * 40, y * 40, 1.0 if s == "r" else 5.0))) * 0.0035
            ring.append(put(cx + x, y + lean * sn, zz + wob))
        return ring

    length = heel - toe
    stations = [(heel + 0.004, 0.038, 0.070), (heel - 0.025, 0.052, 0.098), (heel - 0.07, 0.055, 0.095),
                (heel - length * 0.45, 0.056, 0.082), (heel - length * 0.62, 0.061, 0.058),
                (heel - length * 0.80, 0.062, 0.048), (heel - length * 0.93, 0.052, 0.042),
                (toe - 0.012, 0.030, 0.028)]
    rings = [upper(*q) for q in stations]
    part.loft(rings, lambda r, i: shade(BOOT, (1.22 if r >= 5 else 1.0) * (1 + 0.08 * ((r + i) % 3 - 1))), closed=False)
    part.cap(rings[0], BOOT)
    part.cap(rings[-1], shade(BOOT, 1.2))
    # sole: follows the outline of the upper, thick and a little proud of it
    outline = [(cx - h * 1.12, y) for y, h, _ in stations] + [(cx + h * 1.12, y) for y, h, _ in reversed(stations)]
    low = [put(x * 0.995 + cx * 0.005, y, 0.002 + (0.008 if y < toe + 0.03 else 0)) for x, y in outline]
    mid = [put(x, y, 0.020 + (0.006 if y < toe + 0.03 else 0)) for x, y in outline]
    high = [put((x - cx) * 0.93 + cx, y, 0.034) for x, y in outline]
    part.loft([low, mid, high], lambda r, i: SOLE if r == 0 else shade(SOLE, 2.2))
    part.face(low, SOLE)
    part.face(high, SOLE)
    # shaft over the ankle
    leg_y = foot_y - 0.008
    shaft = []
    for height, rx, ry in ((0.085, 0.056, 0.068), (0.125, 0.054, 0.060), (0.165, 0.058, 0.063),
                           (ankle + 0.028, 0.064, 0.070), (ankle + 0.036, 0.058, 0.064), (ankle - 0.01, 0.048, 0.052)):
        ring = []
        for i in range(n):
            t = 2 * math.pi * i / n
            ring.append(put(cx + rx * math.cos(t), leg_y + ry * math.sin(t),
                            height + 0.008 * math.sin(t) * (height > 0.18)))
        shaft.append(ring)
    part.loft(shaft, lambda r, i: (BOOT, shade(BOOT, 0.92), BOOT, shade(BOOT, 1.6), SOLE)[r])

    # laces: flat crossing strips over the instep and up the shaft, then a bow
    def front(k):
        """A point and outward direction on the boot's front: k 0 near the toes, 1 at the top."""
        path = [(heel - length * 0.66, 0.030 + 0.056), (heel - length * 0.55, 0.030 + 0.070),
                (heel - length * 0.45, 0.030 + 0.083), (leg_y - 0.062, 0.135), (leg_y - 0.064, 0.170),
                (leg_y - 0.070, ankle + 0.020)]
        u = k * (len(path) - 1)
        i = min(int(u), len(path) - 2)
        a, b = path[i], path[i + 1]
        return a[0] + (b[0] - a[0]) * (u - i), a[1] + (b[1] - a[1]) * (u - i)

    def strip(a, b, width, colour):
        side = (b - a).cross(Vector((0, -0.7, 0.7))).normalized() * width
        mid = a.lerp(b, 0.5) + Vector((0, -0.004, 0.004))
        rows = [[put(*(p - side)), put(*(p + side))] for p in (a, mid, b)]
        part.loft(rows, lambda r, i: colour, closed=False)

    for i in range(5):
        y0, z0 = front(i / 5)
        y1, z1 = front((i + 1) / 5)
        for side in (-1, 1):
            strip(Vector((cx + side * 0.027, y0 - 0.004, z0 + 0.004)),
                  Vector((cx - side * 0.027, y1 - 0.004, z1 + 0.004)), 0.0040, shade(LACE, 1.0 if side > 0 else 0.82))
    y, zz = front(1.0)
    knot = Vector((cx, y - 0.010, zz + 0.006))
    for side in (-1, 1):
        a = knot + Vector((side * 0.030, -0.006, 0.010))
        b = knot + Vector((side * 0.026, -0.008, -0.014))
        strip(knot, a, 0.0035, LACE)
        strip(a, b, 0.0035, LACE)
        strip(b, knot, 0.0035, shade(LACE, 0.85))
        strip(knot, knot + Vector((side * 0.018, -0.016, -0.045)), 0.0030, shade(LACE, 0.9))
    return part
