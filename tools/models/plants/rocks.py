"""Rocks: one mass that broke and weathered.

A mass is a big cube cut by tilted planes. Cracks split it into pieces that lean apart, the edges are
worn round and lighter, the foot sinks into the ground, and moss lies on what faces the sky.
`m` is the model being filled (build.M): m.face(points, colour, towards). The same seed gives the same
rock at every LOD. Blender space, z up, metres.
"""
import math
import random

import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree

UP = Vector((0, 0, 1))
FOOT, STONE, TOPS = (0.030, 0.036, 0.052), (0.155, 0.172, 0.205), (0.305, 0.310, 0.325)
MOSS_D, MOSS_M, MOSS_L = (0.028, 0.062, 0.012), (0.062, 0.125, 0.020), (0.125, 0.200, 0.032)
PLAIN, CRACK, EDGE = 0, 1, 2


def _mix(a, b, t):
    t = max(0.0, min(1.0, t))
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def _rgba(c, f=1.0):
    return (c[0] * f, c[1] * f, c[2] * f, 0.0)


# ---------------------------------------------------------------- convex cutting
def cube(r):
    p = [Vector((x, y, z)) for x in (-r, r) for y in (-r, r) for z in (-r, r)]
    quads = ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3))
    return [([p[i] for i in q], PLAIN) for q in quads]


def clip(poly, n, d, kind=PLAIN):
    """What of the convex solid lies behind the plane n.p = d; the new face is of `kind`."""
    out, cut = [], []
    for pts, tag in poly:
        keep = []
        for i, a in enumerate(pts):
            b = pts[(i + 1) % len(pts)]
            da, db = n.dot(a) - d, n.dot(b) - d
            if da <= 1e-7:
                keep.append(a)
                if da >= -1e-7:
                    cut.append(a)
            if (da < -1e-7 and db > 1e-7) or (da > 1e-7 and db < -1e-7):
                x = a.lerp(b, da / (da - db))
                keep.append(x)
                cut.append(x)
        if len(keep) > 2:
            out.append((keep, tag))
    uniq = list({(round(p.x, 4), round(p.y, 4), round(p.z, 4)): p for p in cut}.values())
    if len(uniq) > 2 and len(out) > 0:
        c = sum(uniq, Vector()) / len(uniq)
        u = n.orthogonal().normalized()
        v = n.cross(u)
        uniq.sort(key=lambda p: math.atan2((p - c).dot(v), (p - c).dot(u)))
        out.append((uniq, kind))
    return out


def planes(seed, a, b, c, centre, sides=7, shoulders=4, crowns=3, chips=4):
    """The large tilted planes of a mass with half sizes a, b, c."""
    r = random.Random(seed)
    out = []

    def add(az, nz, f):
        h = math.sqrt(max(0.0, 1 - nz * nz))
        n = Vector((math.cos(az) * h, math.sin(az) * h, nz)).normalized()
        d = math.sqrt((a * n.x) ** 2 + (b * n.y) ** 2 + (c * n.z) ** 2) * f
        out.append((n, d + n.dot(centre)))

    ph = r.uniform(0, math.tau)
    for i in range(sides):
        add(ph + math.tau * (i + r.uniform(-0.25, 0.25)) / sides, r.uniform(-0.22, 0.20), r.uniform(0.82, 1.0))
    for i in range(shoulders):
        add(ph + 1.0 + math.tau * (i + r.uniform(-0.25, 0.25)) / shoulders, r.uniform(0.45, 0.68), r.uniform(0.83, 0.98))
    for i in range(crowns):
        add(ph + math.tau * (i + r.uniform(-0.3, 0.3)) / crowns, r.uniform(0.84, 0.95), r.uniform(0.80, 1.0))
    for i in range(chips):
        add(r.uniform(0, math.tau), r.uniform(-0.1, 0.75), r.uniform(0.80, 0.90))
    return out


def solid(cuts, size):
    poly = cube(size * 4)
    for n, d in cuts:
        poly = clip(poly, n, d)
    return poly


# ---------------------------------------------------------------- one piece: worn, cracked, painted, mossed
def piece(m, lod, poly, size, ground, seed, moss=0.5, crack=None, tall=1.0, tone=1.0):
    """`crack` = (normal, point, width of the band) makes the broken face zigzag."""
    bm = bmesh.new()
    seen = {}
    for pts, kind in poly:
        vs = []
        for p in pts:
            key = (round(p.x, 3), round(p.y, 3), round(p.z, 3))
            if key not in seen:
                seen[key] = bm.verts.new(p)
            if seen[key] not in vs:
                vs.append(seen[key])
        if len(vs) > 2 and bm.faces.get(vs) is None:
            bm.faces.new(vs).material_index = kind
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=size * 0.045)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))

    # worn edges
    if lod == 0 and bm.faces:
        edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(23)]
        res = bmesh.ops.bevel(bm, geom=edges, offset=size * 0.06, offset_type="OFFSET",
                              segments=1, profile=0.55, affect="EDGES", clamp_overlap=True)
        for f in res["faces"]:
            f.material_index = EDGE

    if crack and lod == 0:
        n, at, band = crack
        side = n.cross(UP).normalized()

        def near(p):
            return abs(n.dot(p - at))

        long = [e for e in bm.edges if near(e.verts[0].co) < band and near(e.verts[1].co) < band and e.calc_length() > size * 0.22]
        if long:
            bmesh.ops.subdivide_edges(bm, edges=long, cuts=2)

        def saw(t):
            return abs((t % 1.0) * 2 - 1) * 2 - 1

        for v in bm.verts:
            w = 1.0 - near(v.co) / band
            if w > 0 and v.co.z > ground + size * 0.1:
                zig = saw(v.co.z / (size * 0.75) + 0.3) * 0.7 + saw(v.co.dot(side) / (size * 0.55) + 0.1) * 0.3
                v.co += n * zig * size * 0.15 * min(1.0, w * 2)

    # a little unevenness, so a plane has two or three shades
    bm.normal_update()
    if lod == 0 and size > 1.2:
        r = random.Random(seed)
        big = [f for f in bm.faces if f.material_index == PLAIN and f.calc_area() > (size * 0.55) ** 2 and f.normal.z > -0.5]
        for f in big:
            normal = f.normal.copy()
            res = bmesh.ops.poke(bm, faces=[f])
            for v in res["verts"]:
                v.co += normal * r.uniform(-0.03, 0.07) * size
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bm.normal_update()

    faces = []
    for f in bm.faces:
        pts = [v.co.copy() for v in f.verts]
        normal = f.normal.copy()
        if max(p.z for p in pts) < ground + 0.02 or (normal.z < -0.85 and sum(p.z for p in pts) / len(pts) < ground + size * 0.1):
            continue  # under the ground
        faces.append((pts, normal, f.material_index))
    bm.free()

    m.group()
    for pts, normal, kind in faces:
        centre = sum(pts, Vector()) / len(pts)
        z = (m.mat @ centre).z
        t = max(0.0, min(1.0, z / tall))
        base = _mix(STONE, TOPS, (normal.z - 0.15) * 1.25)
        shade = 1.0 + 0.09 * math.sin(normal.x * 9.1 + normal.y * 6.3 + normal.z * 4.7 + seed)
        f = tone * shade * (1.28 if kind == EDGE else 0.45 if kind == CRACK else 1.0)
        col = _mix(FOOT, base, 0.2 + 0.8 * t ** 0.6)
        m.face(pts, _rgba(col, f), normal)

    if moss > 0:
        lay_moss(m, lod, faces, size, ground, seed, moss, crack)


def lay_moss(m, lod, faces, size, ground, seed, amount, crack):
    """A skin of moss on the upward faces, ragged, creeping down beside the crack, with hanging tips."""
    r = random.Random(seed * 31 + 5)
    ph = [r.uniform(0, 6.3) for _ in range(4)]
    s = max(size, 0.25)
    # coarse inside the patch, fine along its hem, so the edge is ragged and costs little
    coarse = max(min(s * 0.7, 1.25), 0.24) if lod == 0 else s * 1.3 if lod == 1 else 1e9
    fine = max(min(s * 0.28, 0.50), 0.12) if lod == 0 else coarse
    skin = max(0.006, s * 0.005)
    ns = min(s, 1.0)  # the hem's waves are as long on a big rock as on a middling one

    def key(p):
        return (round(p.x, 3), round(p.y, 3), round(p.z, 3))

    soft = {}
    verts, polys = [], []
    for pts, normal, _ in faces:
        polys.append(tuple(range(len(verts), len(verts) + len(pts))))
        verts.extend(pts)
        for p in pts:
            soft[key(p)] = soft.get(key(p), Vector()) + normal
    surface = BVHTree.FromPolygons(verts, polys)

    def noise(p):
        return (math.sin(p.x * 2.6 / ns + ph[0]) * math.sin(p.y * 3.1 / ns + ph[1]) + 0.55 * math.sin((p.x - p.y) * 6.0 / ns + ph[2])
                + 0.35 * math.sin((p.y + p.z) * 9.5 / ns + ph[3]))

    def value(p, up, near):
        hem = 0.3 * math.sin(p.x * 11.0 / ns + ph[1]) * math.sin((p.y + p.z) * 9.0 / ns + ph[2]) if lod == 0 else 0.0
        return noise(p) * 0.45 + hem + (up - 0.79) * 3.2 + (amount - 0.55) * 1.7 + (0.7 if near else 0.0)

    def near_crack(p, width=1.3):
        return crack is not None and abs(crack[0].dot(p - crack[1])) < crack[2] * width

    def split(tri, out):
        """Corners are (point, lift direction)."""
        lengths = [(tri[(i + 1) % 3][0] - tri[i][0]).length for i in range(3)]
        i = max(range(3), key=lambda j: lengths[j])
        centre = (tri[0][0] + tri[1][0] + tri[2][0]) / 3
        up = (tri[0][1] + tri[1][1] + tri[2][1]).normalized()
        corners = [(q, d.z) for q, d in tri] + [(centre, up.z)]
        signs = {value(q, z, near_crack(q)) > 0 for q, z in corners}
        if lengths[i] <= (fine if len(signs) > 1 else coarse):
            out.append(tri)
            return
        a, b, c = tri[i], tri[(i + 1) % 3], tri[(i + 2) % 3]
        mid = ((a[0] + b[0]) / 2, (a[1] + b[1]).normalized())
        split((a, mid, c), out)
        split((mid, b, c), out)

    kept = []
    for pts, normal, kind in faces:
        if normal.z < 0.3 or kind == CRACK:
            continue
        tris = []
        split(tuple((p, soft[key(p)].normalized()) for p in pts), tris)
        for tri in tris:
            c = (tri[0][0] + tri[1][0] + tri[2][0]) / 3
            if c.z < ground + s * 0.25:
                continue
            by_crack = near_crack(c)
            v = value(c, (tri[0][1] + tri[1][1] + tri[2][1]).normalized().z, by_crack)
            if v > 0.0 and (normal.z > 0.48 or by_crack):
                kept.append((tri, normal, v))

    # down in the cracks: the worn lips and the upper part of the broken faces grow green
    if lod == 0 and crack is not None and amount > 0:
        m.group()
        for pts, normal, kind in faces:
            c = sum(pts, Vector()) / len(pts)
            if kind == PLAIN or not near_crack(c, 1.0) or c.z < ground + s * 0.45 or normal.z < -0.25:
                continue
            if noise(c * 1.7) <= (0.05 if kind == EDGE else 0.35):
                continue
            tris = []
            split(tuple((p, soft[key(p)].normalized()) for p in pts[:3]), tris)
            for tri in tris:
                q = [p + d * skin * 1.5 for p, d in tri]
                mid = (q[0] + q[1] + q[2]) / 3
                wave = math.sin(mid.z * 9.0 / ns + ph[3]) + 0.6 * math.sin((mid.x + mid.y) * 13.0 / ns + ph[0])
                if wave > 0.1:
                    q = [mid.lerp(p, 0.85 + 0.5 * max(0.0, math.sin(p.z * 23.0 / ns + p.x * 17.0 / ns))) for p in q]
                    m.face(q, _rgba(MOSS_M if wave > 0.8 else MOSS_D), normal)

    edges = {}
    for tri, normal, _ in kept:
        for i in range(3):
            a, b = tri[i], tri[(i + 1) % 3]
            edges.setdefault(tuple(sorted((key(a[0]), key(b[0])))), []).append((a, b, normal, (tri[0][0] + tri[1][0] + tri[2][0]) / 3))

    alone = set()
    for i, (tri, _, _) in enumerate(kept):
        if all(len(edges[tuple(sorted((key(tri[j][0]), key(tri[(j + 1) % 3][0]))))]) == 1 for j in range(3)):
            alone.add(i)
    kept = [k for i, k in enumerate(kept) if i not in alone]
    edges = {k: v for k, v in edges.items() if len(v) > 0}

    m.group()
    for tri, normal, value in kept:
        col = MOSS_L if value > 0.85 else MOSS_M if value > 0.3 else MOSS_D
        m.face([p + d * skin for p, d in tri], _rgba(col), normal)
    if lod:
        return
    for used in edges.values():
        if len(used) != 1:
            continue
        (a, da), (b, db), normal, centre = used[0]
        mid = (a + b) / 2
        down = -UP + normal * normal.z
        if down.length < 0.15:
            continue
        down.normalize()
        if down.dot(mid - centre) <= 0:
            continue
        drop = s * r.choice((0.04, 0.07, 0.11, 0.16, 0.24))
        hit, hit_normal, _, _ = surface.find_nearest(a.lerp(b, r.uniform(0.2, 0.8)) + down * drop)
        if hit is None or hit.z > mid.z:
            continue
        m.face([a + da * skin, b + db * skin, hit + hit_normal * skin * 1.4], [_rgba(MOSS_M), _rgba(MOSS_M), _rgba(MOSS_D)], normal)


# ---------------------------------------------------------------- whole rocks
def chunk(m, lod, seed, x, y, a, b, c, size, ground=-0.05, moss=0.0, tall=1.0, tone=1.0, lift=0.3):
    """A small broken-off piece with few planes."""
    centre = Vector((x, y, c * lift))
    cuts = planes(seed, a, b, c, centre, 5, 2, 2, 1) + [(-UP, -ground)]
    piece(m, lod, solid(cuts, max(a, b, c) + centre.length), size, ground, seed, moss, None, tall, tone)


def mass(m, lod, seed, a, b, c, zc, sink, cracks=(), moss=0.55, tall=2.4, sides=7, tone=1.0):
    """One boulder. cracks: (heading of the crack face, offset from the middle, how far it gapes, how far it slid)."""
    size = (a * b * c) ** (1 / 3)
    centre = Vector((0, 0, zc))
    ground = -sink
    body = solid(planes(seed, a, b, c, centre, sides, 4, 3, 5 if size > 0.8 else 2) + [(-UP, -ground)], max(a, b, c + zc))
    pieces = [(body, None, Vector())]
    for heading, offset, gape, slid in cracks:
        flat = Vector((math.cos(heading), math.sin(heading), 0))
        at = Vector((flat.x * offset, flat.y * offset, ground))
        poly, old, shift = pieces.pop(0)
        stay = clip(poly, (flat + UP * gape).normalized(), (flat + UP * gape).normalized().dot(at - flat * size * 0.008), CRACK)
        other = (-flat + UP * gape).normalized()
        gone = clip(poly, other, other.dot(at + flat * size * 0.008), CRACK)
        move = flat * slid * size - UP * slid * size * 0.35
        gone = [([p + move for p in pts], kind) for pts, kind in gone]
        line = (flat, at + UP * zc, size * 0.30)
        pieces.append((stay, line, shift))
        pieces.append((gone, (flat, at + move + UP * zc, size * 0.30), shift + move))
    for i, (poly, line, _) in enumerate(pieces):
        if len(poly) > 3:
            piece(m, lod, poly, size, ground, seed + i, moss, line, tall, tone * (1.0, 0.94, 1.05)[i % 3])


def boulder_a(m, lod):
    """Broad and round-shouldered, split once from the crown down, a corner broken away."""
    mass(m, lod, 104, 2.75, 2.15, 2.75, 1.45, 0.3, ((0.25, 0.75, 0.035, 0.03), (3.9, 1.55, 0.06, 0.10)), 0.55, 2.6)
    chunk(m, lod, 131, -2.35, -1.55, 0.55, 0.45, 0.4, 0.45, -0.1, 0.5, 2.6)
    chunk(m, lod, 132, 2.35, -1.45, 0.3, 0.33, 0.25, 0.28, -0.08, 0.0, 2.6)


def boulder_b(m, lod):
    """A tall leaning stone, cleft nearly to the foot."""
    with m.at(0, 0, 0, 0, 1.0, 0.10):
        mass(m, lod, 223, 1.9, 1.5, 3.9, 2.1, 0.4, ((0.3, 0.55, 0.022, 0.03),), 0.55, 3.4, 8)
    chunk(m, lod, 231, 1.75, -0.9, 0.75, 0.65, 0.9, 0.65, -0.15, 0.55, 3.4)
    chunk(m, lod, 232, -1.55, -1.05, 0.4, 0.45, 0.35, 0.35, -0.1, 0.3, 3.4)


def boulder_c(m, lod):
    """Long and low like a whale's back, broken twice."""
    mass(m, lod, 309, 3.8, 2.15, 2.3, 0.75, 0.3, ((0.35, 0.7, 0.07, 0.04), (3.0, 2.0, 0.05, 0.07)), 0.62, 2.0, 8)
    chunk(m, lod, 331, -0.4, -2.0, 0.6, 0.45, 0.45, 0.45, -0.1, 0.4, 2.0)


def cliff(m, lod, seed, width, height, depth, cuts_x, tall):
    """A rock face: one great mass split into pillars, each with its own broken crown."""
    r = random.Random(seed)
    size = 1.9
    centre = Vector((0, 0, height * 0.32))
    face = planes(seed, width * 0.56, depth * 0.55, height * 0.75, centre, 9, 5, 3, 5)
    body = solid(face + [(-UP, 0.35), (Vector((0, -1, 0.16)).normalized(), depth * 0.48),
                         (Vector((1, 0, 0.10)).normalized(), width * 0.5), (Vector((-1, 0, 0.12)).normalized(), width * 0.5)], width)
    edges = [-width] + [x * width for x in cuts_x] + [width]
    leans = [0.0] + [r.uniform(-0.16, 0.16) for _ in cuts_x] + [0.0]
    for i in range(len(edges) - 1):
        left = Vector((-1, 0, leans[i])).normalized()
        right = Vector((1, 0, -leans[i + 1])).normalized()
        zm = height * 0.4
        poly = body
        lines = []
        for n, x, inner in ((left, edges[i] + 0.04, i > 0), (right, edges[i + 1] - 0.04, i < len(edges) - 2)):
            if inner:
                poly = clip(poly, n, n.dot(Vector((x, 0, zm))), CRACK)
                lines.append((Vector((1, 0, 0)), Vector((x, 0, zm)), size * 0.3))
        mid = (max(edges[i], -width / 2) + min(edges[i + 1], width / 2)) / 2
        crown = height * r.uniform(0.66, 1.05)
        for az in (r.uniform(-2.4, -0.7), r.uniform(0.3, 2.8)):
            n = Vector((math.cos(az) * 0.42, math.sin(az) * 0.42, 0.9)).normalized()
            poly = clip(poly, n, n.dot(Vector((mid, 0, crown * r.uniform(0.9, 1.0)))))
        front = Vector((r.uniform(-0.35, 0.35), -1, r.uniform(0.02, 0.3))).normalized()
        poly = clip(poly, front, front.dot(Vector((mid, -depth * r.uniform(0.22, 0.5), zm))))
        for k in range(2):
            n = Vector(((-1) ** k * r.uniform(0.5, 0.9), -r.uniform(0.5, 0.9), r.uniform(0.2, 0.6))).normalized()
            x = max(edges[i], -width / 2) if k else min(edges[i + 1], width / 2)
            corner = Vector((x, -depth * 0.36, crown * r.uniform(0.45, 0.95)))
            poly = clip(poly, n, n.dot(corner) - r.uniform(0.15, 0.55))
        back_off = Vector((0, r.uniform(-0.15, 0.2), 0))
        poly = [([p + back_off for p in pts], kind) for pts, kind in poly]
        if len(poly) > 3:
            piece(m, lod, poly, size, -0.35, seed * 10 + i, 0.55, lines[i % len(lines)] if lines else None, tall, r.choice((0.90, 0.97, 1.06)))
    for i, fx in enumerate((-0.33, 0.12, 0.4)):
        s = r.uniform(0.6, 1.15)
        chunk(m, lod, seed * 10 + 60 + i, fx * width + r.uniform(-0.4, 0.4), -depth * 0.52, s * 1.1, s * 0.8, s, s * 0.8, -0.2,
              0.45 if i != 1 else 0.0, tall)


def cliff_a(m, lod):
    cliff(m, lod, 7, 10.0, 7.2, 5.0, (-0.22, 0.04, 0.27), 4.2)


def cliff_b(m, lod):
    cliff(m, lod, 12, 11.9, 7.5, 4.9, (-0.30, -0.12, 0.17, 0.33), 4.0)


def rock_flat(m, lod):
    mass(m, lod, 411, 0.38, 0.27, 0.15, 0.04, 0.03, (), 0.0, 0.18, 6, 1.05)
    chunk(m, lod, 412, 0.34, -0.17, 0.10, 0.09, 0.07, 0.09, -0.02, 0.0, 0.18)


def rock_mossy_a(m, lod):
    mass(m, lod, 421, 0.36, 0.27, 0.36, 0.13, 0.03, ((0.3, 0.09, 0.06, 0.03),), 0.6, 0.36, 6)
    chunk(m, lod, 422, 0.30, -0.19, 0.11, 0.10, 0.09, 0.10, -0.02, 0.4, 0.36)


def rock_mossy_b(m, lod):
    with m.at(0, 0, 0, 0, 1.0, 0.12):
        mass(m, lod, 431, 0.26, 0.19, 0.46, 0.19, 0.05, (), 0.55, 0.45, 6)
    chunk(m, lod, 432, 0.21, -0.11, 0.11, 0.09, 0.14, 0.11, -0.02, 0.5, 0.45)


def rock_mossy_c(m, lod):
    mass(m, lod, 441, 0.42, 0.20, 0.27, 0.07, 0.03, ((0.2, 0.06, 0.09, 0.02),), 0.62, 0.28, 7)


def rock_slab(m, lod):
    mass(m, lod, 451, 0.50, 0.39, 0.27, 0.08, 0.03, ((0.45, 0.14, 0.05, 0.03),), 0.5, 0.30, 7)


def rock_pile(m, lod):
    """A boulder that fell to pieces where it stood."""
    mass(m, lod, 461, 0.55, 0.48, 0.60, 0.22, 0.05, ((0.6, 0.05, 0.16, 0.06),), 0.5, 0.6, 6)
    chunk(m, lod, 462, 0.52, -0.25, 0.26, 0.22, 0.20, 0.22, -0.03, 0.4, 0.6)
    chunk(m, lod, 463, -0.50, -0.30, 0.20, 0.19, 0.15, 0.17, -0.03, 0.0, 0.6)


# the measures the models had before: width, depth, top above the ground
SIZES = {"BoulderA": (5.6, 4.3, 4.05), "BoulderB": (4.4, 3.15, 5.8), "BoulderC": (7.6, 4.2, 2.95),
         "CliffBlockA": (10.1, 5.25, 6.8), "CliffBlockB": (11.95, 4.95, 7.1),
         "RockFlat": (0.77, 0.54, 0.17), "RockMossyA": (0.71, 0.51, 0.43), "RockMossyB": (0.53, 0.35, 0.58),
         "RockMossyC": (0.79, 0.37, 0.32), "RockSlab": (0.97, 0.76, 0.36), "RockPile": (1.4, 1.28, 0.90)}
