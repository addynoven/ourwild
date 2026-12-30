"""The six fish. Lengths along the body are parts of the whole length; the origin is just behind the gill."""
import math

from mathutils import Matrix, Vector

import kit
from kit import P, lin

# profile rows: (f, top, bottom, half_width), from the snout to the root of the tail
FISH = {
    "FishPerch": dict(
        length=0.28, jut=0.012,
        profile=[(.25, .012, -.030, .020), (.21, .048, -.052, .036), (.13, .105, -.092, .058), (0, .162, -.122, .070),
                 (-.14, .175, -.128, .068), (-.30, .125, -.098, .050), (-.45, .060, -.055, .028), (-.60, .045, -.044, .010)],
        eye=(.155, .038, .032, "e8a817"),
        back="3d4a1c", side="8a8a2c", belly="d9cfa0", fin="c4361a", dorsal="56602a",
        dorsal1=(.03, -.20, .135, 6), dorsal2=(-.22, -.40, .085, 4), anal=(-.27, -.42, .080, 4),
        tail=(.155, .140, .40), pelvic=.09, pectoral=.10),
    "FishPike": dict(
        length=0.80, jut=0.030,
        profile=[(.29, -.008, -.030, .040), (.23, .006, -.040, .048), (.15, .032, -.050, .040), (.07, .066, -.064, .050),
                 (-.06, .082, -.080, .056), (-.24, .088, -.082, .056), (-.42, .072, -.064, .044), (-.53, .034, -.034, .020),
                 (-.61, .032, -.032, .008)],
        eye=(.135, .012, .019, "e0b428"),
        back="26391f", side="4d6a2c", belly="d3d6a8", fin="8a5a22", dorsal="80541f",
        dorsal1=(-.36, -.50, .090, 5), dorsal2=None, anal=(-.39, -.51, .080, 4),
        tail=(.105, .130, .45), pelvic=.065, pectoral=.075),
    "FishTrout": dict(
        length=0.45, jut=0.006,
        profile=[(.24, .014, -.026, .020), (.19, .054, -.048, .043), (.10, .092, -.080, .060), (-.08, .115, -.102, .066),
                 (-.27, .095, -.086, .052), (-.46, .052, -.046, .026), (-.60, .048, -.042, .010)],
        eye=(.150, .024, .024, "d9a032"),
        back="3c4420", side="9a8c4c", belly="ecdca4", fin="a5702c", dorsal="6e5c2a",
        dorsal1=(-.04, -.19, .105, 5), dorsal2=(-.38, -.43, .040, 2), anal=(-.32, -.43, .075, 4),
        tail=(.120, .140, .72), pelvic=.075, pectoral=.095),
    "FishChar": dict(
        length=0.50, jut=0.016,
        profile=[(.25, .012, -.040, .022), (.20, .050, -.062, .044), (.10, .088, -.105, .060), (-.08, .108, -.132, .064),
                 (-.27, .090, -.098, .050), (-.46, .048, -.046, .025), (-.60, .044, -.040, .010)],
        eye=(.155, .022, .025, "d87a1c"),
        back="0f1d2c", side="223a48", belly="d8321a", fin="c0381c", dorsal="1b2c38",
        dorsal1=(-.04, -.19, .100, 5), dorsal2=(-.38, -.43, .038, 2), anal=(-.30, -.43, .085, 4),
        tail=(.125, .145, .52), pelvic=.090, pectoral=.110),
    "FishMinnow": dict(
        length=0.09, jut=0.004,
        profile=[(.25, .014, -.022, .020), (.19, .050, -.045, .040), (.08, .082, -.072, .054), (-.10, .092, -.082, .056),
                 (-.30, .068, -.060, .040), (-.46, .038, -.035, .020), (-.59, .036, -.034, .009)],
        eye=(.150, .020, .036, "d8dccc"),
        back="3c5a5e", side="b9c8cc", belly="eef1ea", fin="97a6a0", dorsal="6c807e",
        dorsal1=(-.08, -.22, .095, 4), dorsal2=None, anal=(-.30, -.43, .070, 3),
        tail=(.125, .145, .55), pelvic=.065, pectoral=.080),
    "FishEel": dict(
        length=0.70, jut=0.008,
        profile=[(.095, 0.011, -0.024, 0.018), (.065, 0.034, -0.036, 0.031), (.02, 0.045, -0.046, 0.038), (-.20, 0.056, -0.053, 0.033),
                 (-.45, 0.053, -0.049, 0.027), (-.66, 0.042, -0.039, 0.019), (-.82, 0.025, -0.025, 0.010), (-.90, 0.008, -0.008, 0.004)],
        eye=(.055, .008, .012, "d8a020"),
        back="2a2a14", side="6e5c22", belly="e0c45c", fin="55481c", dorsal="55481c",
        dorsal1=None, dorsal2=None, anal=None, tail=None, pelvic=None, pectoral=.055),
}


def at_f(profile, f):
    """(top, bottom, half_width) at a place along the body."""
    fs = [r[0] for r in profile]
    if f >= fs[0]:
        return profile[0][1:]
    for i in range(len(fs) - 1):
        if fs[i] >= f >= fs[i + 1]:
            t = i + (fs[i] - f) / (fs[i] - fs[i + 1])
            return tuple(kit.catmull([r[c] for r in profile], t) for c in (1, 2, 3))
    return profile[-1][1:]


def bone_names(name):
    return ["Spine%d" % i for i in range(1, 9 if name == "FishEel" else 5)]


def joints(name):
    end = -0.86 if name == "FishEel" else -0.70
    n = len(bone_names(name))
    return [end * i / n for i in range(n + 1)]


def skeleton(name, L):
    bones = {"Root": (None, P(0, 0), P(0, 0.12 * L))}
    bones["Head"] = ("Root", P(0, 0), P(0.2 * L, 0))
    j = joints(name)
    parent = "Root"
    for i, n in enumerate(bone_names(name)):
        bones[n] = (parent, P(j[i] * L, 0), P(j[i + 1] * L, 0))
        parent = n
    return bones


def weigher(name, L):
    names = ["Head"] + bone_names(name)
    j = joints(name)
    centres = [0.07] + [(a + b) / 2 for a, b in zip(j, j[1:])]

    def weight(co):
        f = -co.y / L
        if f >= centres[0]:
            return {names[0]: 1.0}
        for i in range(len(centres) - 1):
            if centres[i] >= f >= centres[i + 1]:
                t = (centres[i] - f) / (centres[i] - centres[i + 1])
                return {names[i]: 1 - t, names[i + 1]: t}
        return {names[-1]: 1.0}

    return weight


def body(b, name, s, L, lod, weight):
    sides, count = (16, 21) if lod == 0 else (8, 4)
    prof = s["profile"]
    front, back = prof[0][0], prof[-1][0]
    gill = 0.012 if name != "FishEel" else 0.004
    stations = [front - (front - back) * i / count for i in range(count + 1)]
    stations = [f for f in stations if not (-0.02 < f < gill + 0.02)] + [gill, -0.004]
    stations.sort(reverse=True)

    def ring(f, scale=1.0, jut=0.0, push=0.0):
        top, bot, w = at_f(prof, f)
        mid, half = (top + bot) / 2, (top - bot) / 2
        if f == gill:
            w, half = w * 1.07, half * 1.025
        out = []
        for k in range(sides):
            a = 2 * math.pi * k / sides
            c, sn = math.cos(a), math.sin(a)
            fz = f + push - (0.035 * abs(sn) ** 1.5 if f in (gill, -0.004) else 0) + (jut * min(1.0, -c * 1.6) if c < 0 else 0)
            out.append(P(fz * L, (mid + half * scale * c) * L, w * scale * sn * L))
        return out

    rings = [ring(f, jut=s["jut"] if f == front else 0.0) for f in stations]
    # the open mouth: lips turn in to a dark throat
    mouth = [ring(front, 0.34, push=-0.055), ring(front, 0.78, jut=s["jut"] * 0.8, push=-0.006)]
    rings = mouth + rings
    top, bot, _ = at_f(prof, front)
    throat = P((front - 0.085) * L, (top + bot) / 2 * L)
    verts, faces, tags = kit.bridge(rings, throat, P((back - 0.02) * L, 0))

    colours = []
    for (r, k), face in zip(tags, faces):
        c = sum((verts[i] for i in face), Vector()) / len(face)
        a = 2 * math.pi * (k + 0.5) / sides
        up = math.cos(a)
        f, y = -c.y / L, c.z / L
        if r < 1:
            colours.append(lin("3a0d0c"))
            continue
        if r == 1:
            colours.append(lin("a9705a" if up < 0.3 else s["back"]))
            continue
        i = r - 2  # body strip
        col = s["back"] if up > 0.62 else s["side"] if up > -0.45 else s["belly"]
        if name != "FishMinnow" and up <= 0.62 and up > 0.25 and kit.noise(c / L, 37) > 0.2:
            col = s["back"]
        if name == "FishPerch":
            # dark bars that run down the flank and narrow towards the belly
            phase = ((-0.035 - f) / 0.105) % 1.0
            if -0.50 < f < -0.02 and up > -0.55 and phase < (0.52 if up > 0.1 else 0.34):
                col = "141c0c"
        elif name == "FishChar" and up < -0.1 and f < 0.17:
            col = "e2451c" if up < -0.55 else "c4301c"
        elif name == "FishMinnow":
            if 0.0 < up < 0.45 and f < 0.02:
                col = "253a40"
        elif name == "FishEel":
            col = s["back"] if up > 0.3 else s["side"] if up > -0.3 else s["belly"]
        seam = r - 2 == stations.index(gill) and -0.8 < up < 0.7
        if f > gill and name not in ("FishEel",) and up < -0.2 and name != "FishChar":
            col = s["belly"]
        colours.append(tuple(x * (0.35 if seam else 1.0) for x in lin(col)))

    spots = {"FishPike": ("d6dc8a", 36, 0.64), "FishTrout": ("d4230f", 34, 0.7), "FishChar": ("f0b9a0", 24, 0.55)}
    if lod == 0 and name in spots:
        verts, faces, colours = add_spots(verts, faces, tags, colours, sides, L, *spots[name], name)
    b.add(verts, faces, colours, weight)
    return kit.tree_of(verts, faces)


def add_spots(verts, faces, tags, colours, sides, L, colour, wanted, size, name):
    """Insets chosen flank faces, so that spots are part of the skin."""
    pick = []
    for i, ((r, k), face) in enumerate(zip(tags, faces)):
        if len(face) != 4 or r < 3:
            continue
        c = sum((verts[j] for j in face), Vector()) / 4
        up = math.cos(2 * math.pi * (k + 0.5) / sides)
        if -c.y / L < -0.02 and -c.y / L > -0.54 and -0.4 < up < (0.95 if name != "FishTrout" else 0.75):
            h = math.sin(r * 12.9898 + min(k, sides - 1 - k) * 78.233) * 43758.5453
            pick.append((h - math.floor(h), i))
    verts, faces, colours = list(verts), list(faces), list(colours)
    for _, i in sorted(pick)[:wanted]:
        face = faces[i]
        pts = [verts[j] for j in face]
        c = sum(pts, Vector()) / 4
        base = len(verts)
        k = size * (1.25 if name == "FishPike" else 0.8)
        for n, p in enumerate(pts):
            d = (p + pts[(n + 1) % 4]) / 2 - c
            d *= 1.5
            # pike spots are long, the others round
            # a diamond tip must stay inside its face (d is 1.5 edges long), or the ring folds over
            verts.append(c + Vector((d.x * k, d.y * min(k if name == "FishPike" else k * 0.8, 0.6),
                                     d.z * min(k * 0.8, 0.55))))
        for n in range(4):
            faces.append((face[n], face[(n + 1) % 4], base + (n + 1) % 4, base + n))
            colours.append(colours[i])
        faces[i] = (base, base + 1, base + 2, base + 3)
        colours[i] = lin(colour)
        if name == "FishTrout":
            colours[i] = lin(colour if (base // 4) % 3 else "1c140c")
    return verts, faces, colours


def fin(b, base, tips, thick, colour, weight, edge=None, notch=0.72, lod=0):
    """A closed thin blade between a base line and a jagged outer edge. Points are (f, z, x) Blender vectors."""
    def along(line, t):
        x = t * (len(line) - 1)
        i = min(int(x), len(line) - 2)
        return line[i].lerp(line[i + 1], x - i)

    outer = []
    for i, tip in enumerate(tips):
        outer.append(tip)
        if i < len(tips) - 1 and lod == 0:
            mid = (tip + tips[i + 1]) / 2
            root = along(base, (i + 0.5) / (len(tips) - 1))
            outer.append(root.lerp(mid, notch))
    n = len(outer)
    roots = [along(base, i / (n - 1)) for i in range(n)]
    normal = (roots[-1] - roots[0]).cross(outer[n // 2] - roots[0]).normalized() * thick
    rows = [[r + normal for r in roots], [r - normal for r in roots]]
    if edge:
        mids = [r.lerp(o, 0.66) for r, o in zip(roots, outer)]
        rows = [rows[0], [m + normal * 0.6 for m in mids], outer, [m - normal * 0.6 for m in mids], rows[1]]
    else:
        rows = [rows[0], outer, rows[1]]
    verts = [v for row in rows for v in row]
    faces, cols = [], []
    for r in range(len(rows)):
        nxt = (r + 1) % len(rows)
        is_edge = bool(edge) and r in (1, 2)
        for i in range(n - 1):
            a, c = r * n + i, nxt * n + i
            faces.append((a, a + 1, c + 1, c))
            # rays show as steps of shade
            shade = 1.0 if (i // 2) % 2 == 0 else 0.72
            cols.append(lin(edge) if is_edge else tuple(x * shade for x in lin(colour)))
    for i in (0, n - 1):
        faces.append(tuple(r * n + i for r in range(len(rows))))
        cols.append(lin(colour))
    b.add(verts, faces, cols, weight)


def fins(b, name, s, L, lod, weight):
    prof = s["profile"]
    white = "f4efe2" if name == "FishChar" else None
    edge = white if lod == 0 else None
    thick = 0.0035 * L

    def top(f):
        return at_f(prof, f)[0]

    def bottom(f):
        return at_f(prof, f)[1]

    def pt(f, y, x=0.0):
        return P(f * L, y * L, x * L)

    def upright(spec, sign, colour, sweep, spiky):
        f0, f1, height, rays = spec
        if lod:
            rays = 3
        line = top if sign > 0 else bottom
        base = [pt(f0 + (f1 - f0) * i / 3, line(f0 + (f1 - f0) * i / 3) - sign * 0.012) for i in range(4)]
        tips = []
        for i in range(rays):
            t = i / (rays - 1)
            f = f0 + (f1 - f0) * t
            h = height * (0.62 + 0.38 * math.sin(math.pi * min(1, t * 1.5 + 0.12))) if spiky else height * (1 - 0.65 * t)
            tips.append(pt(f - sweep * (0.4 + t * 0.6), line(f) + sign * h))
        fin(b, base, tips, thick, colour, weight, edge if sign < 0 else None, 0.66 if spiky else 0.85, lod)

    if s["dorsal1"]:
        upright(s["dorsal1"], 1, s["dorsal"], 0.055, True)
    if s["dorsal2"]:
        upright(s["dorsal2"], 1, s["dorsal"], 0.05, False)
    if s["anal"]:
        upright(s["anal"], -1, s["fin"], 0.06, False)
    if s["tail"]:
        length, spread, fork = s["tail"]
        f0 = prof[-1][0] + 0.02
        base = [pt(f0, 0.036), pt(f0 - 0.012, 0), pt(f0, -0.034)]
        rays = 7 if lod == 0 else 5
        tips = []
        for i in range(rays):
            t = 1 - 2 * i / (rays - 1)
            reach = fork + (1 - fork) * abs(t) ** 1.2
            if name == "FishPike":
                reach *= 1.0 - 0.18 * max(0, abs(t) - 0.66) / 0.34
            tips.append(pt(f0 - length * reach, spread * t * (0.55 + 0.45 * reach)))
        fin(b, base, tips, thick, s["fin"] if name != "FishChar" else "8e2c1a", weight, None, 0.88, lod)
    for sign in (1, -1):
        if s["pelvic"]:
            size = s["pelvic"]
            f = -0.06 if name not in ("FishPike",) else -0.20
            y, w = bottom(f), at_f(prof, f)[2]
            base = [pt(f + 0.02, y + 0.022, sign * w * 0.45), pt(f - 0.045, y + 0.02, sign * w * 0.4)]
            tips = [pt(f - size * 0.35, y - size * 0.75, sign * w * 1.0), pt(f - size * 0.9, y - size * 0.55, sign * w * 0.9),
                    pt(f - size * 1.05, y - size * 0.15, sign * w * 0.7)]
            fin(b, base, tips, thick * 0.8, s["fin"], weight, edge, 0.85, lod)
        if s["pectoral"]:
            size = s["pectoral"]
            f = -0.015 if name != "FishEel" else -0.02
            t, bo, w = at_f(prof, f)
            y = bo * 0.38
            base = [pt(f, y + 0.02, sign * w * 0.86), pt(f - 0.012, y - 0.025, sign * w * 0.8)]
            tips = [pt(f - size * 0.95, y + size * 0.18, sign * (w + size * 0.34)),
                    pt(f - size * 1.0, y - size * 0.25, sign * (w + size * 0.34)),
                    pt(f - size * 0.62, y - size * 0.55, sign * (w + size * 0.22))]
            fin(b, base, tips, thick * 0.7, s["fin"], weight, None, 0.86, lod)
    if name == "FishEel":
        # one ribbon from the back round the tail to the belly
        n = 12 if lod == 0 else 4
        for sign, start in ((1, -0.14), (-1, -0.36)):
            fs = [start + (-0.90 - start) * i / n for i in range(n + 1)]
            line = top if sign > 0 else bottom
            base = [pt(f, line(f) - sign * 0.008) for f in fs]
            tips = []
            for i, f in enumerate(fs):
                h = 0.030 * min(1.0, 0.15 + i / 2.5) * (1 + 0.18 * math.sin(i * 2.4))
                tips.append(pt(f - 0.028 - (0.035 if i == n else 0), line(f) * (1 if i < n else 0) + sign * h))
            fin(b, base, tips, thick * 0.7, s["fin"], weight, None, 0.8, lod)


def build_mesh(name, lod):
    s = FISH[name]
    L = s["length"]
    b = kit.Builder()
    weight = weigher(name, L)
    tree = body(b, name, s, L, lod, weight)
    fins(b, name, s, L, lod, weight)
    f, y, r, iris = s["eye"]
    for sign in (1, -1):
        hit, normal = kit.side_point(tree, f * L, y * L, sign)
        if hit is None:
            raise RuntimeError(f"{name}: eye misses the head")
        if normal.x * sign < 0:
            normal = -normal
        kit.eye(b, hit, (normal + Vector((sign * 1.2, 0, 0))).normalized(), r * L, lin(iris), weight,
                sides=10 if lod == 0 else 5)
    if name == "FishEel":
        for v in b.verts:
            f = -v.y / L
            v.z += 0.034 * L * math.sin((f + 0.05) * 9.0) * min(1.0, max(0.0, (0.02 - f) / 0.3))
    return b


def motions(name, L):
    names = bone_names(name)
    j = joints(name)
    n = len(names)
    eel = name == "FishEel"
    up = Vector((0, 0, 1))
    fore = Vector((0, -1, 0))

    def wave(t, cycles, angle, lag, head, roll=0.0, envelope=1.0):
        out = {}
        for i, bone in enumerate(names):
            grow = (0.45 + 0.55 * i / (n - 1)) * angle * envelope
            out[bone] = kit.rot_about(P(j[i] * L, 0), up, grow * math.sin(2 * math.pi * cycles * t - i * lag))
        out["Head"] = kit.rot_about(P(0, 0), up, -head * envelope * math.sin(2 * math.pi * cycles * t + lag))
        if roll:
            out["Root"] = kit.rot_about(P(0, 0), fore, roll * math.sin(2 * math.pi * t))
        return out

    lag = 1.05 if eel else 0.95
    swim = lambda t: wave(t, 1, 15 if eel else 13, lag, 5)
    fight = lambda t: wave(t, 2, 34 if eel else 30, 1.15 if eel else 0.7, 14, roll=28)

    def held(t):
        # hangs, then thrashes for a moment
        burst = math.exp(-((t - 0.5) / 0.13) ** 2)
        return wave(t, 3, 4 + 18 * burst, 0.8, 3 * burst + 1)

    return (("Swim", 30, swim), ("Fight", 30, fight), ("Held", 75, held))
