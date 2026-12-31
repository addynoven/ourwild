"""Duck, owl and songbird. One closed body, feathers on their own bones that fold and fan out."""
import math

from mathutils import Matrix, Quaternion, Vector

import kit
import plumage
from kit import P, lin

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


BIRDS = {
    "Duck": dict(
        rows=[(-.235, .192, .022, .008), (-.19, .172, .062, .038), (-.10, .148, .100, .082), (0, .142, .115, .092),
              (.08, .155, .096, .090), (.13, .195, .056, .062), (.142, .245, .030, .034), (.148, .285, .036, .037),
              (.168, .318, .042, .043), (.198, .318, .034, .035), (.218, .308, .022, .023)],
        sides=18, steps=3, neck=(.14, .25), neck_axis=(0, 1), neck_soft=.05,
        eye=(.182, .328, .0085, "7a4a12"), beak="duck",
        shoulder=(.065, .205), arm=.19, chord=.11, flight=dict(sec=.14, prim=.23, wsec=.062, wprim=.048),
        folded=dict(arm=((.09, .208), (-.075, .185), .115), sec=((.04, .19), (-.14, .17), .06),
                    prim=((-.03, .19), (-.25, .205), .048)),
        # the secondaries are the folded wing's own brown: a blue one stood out over the back between body and wings
        wing_colours=("75655a", "5f4e40", "463b33", "f2eee4"),
        tail=dict(root=(-.195, .185), tip=(-.30, .215), width=.05, colour="e9e5da", spread=30),
        leg=dict(hip=(-.01, .075), foot=(.005, .008), x=.052, r=.0095, toe=.06, colour="ee7d18", web=True),
        pitch=6, flap=46, fly_frames=12, rise=.10, move="Swim"),
    "Owl": dict(
        rows=[(-.070, .078, .022, .014), (-.050, .112, .062, .052), (-.016, .155, .092, .082), (0, .210, .100, .090),
              (0, .258, .084, .076), (0, .300, .090, .076), (0, .342, .096, .078), (0, .385, .076, .066),
              (-.004, .408, .040, .032)],
        sides=18, steps=3, neck=(0, .26), neck_axis=(1, 0), neck_soft=.05,
        eye=None, beak="owl",
        shoulder=(-.01, .238), arm=.19, chord=.13, flight=dict(sec=.165, prim=.25, wsec=.075, wprim=.058),
        folded=dict(arm=((.01, .255), (-.040, .135), .095), sec=((-.02, .225), (-.078, .095), .062),
                    prim=((-.035, .18), (-.115, .045), .045)),
        wing_colours=("6a3e1c", "8a5a2c", "4a2c14", "d3ab78"),
        tail=dict(root=(-.048, .11), tip=(-.135, .045), width=.055, colour="6a401e", spread=26),
        leg=dict(hip=(.0, .095), foot=(.012, .009), x=.042, r=.017, toe=.038, colour="cdaa76", web=False),
        pitch=58, flap=42, fly_frames=20, rise=.14, move="Hop"),
    "Songbird": dict(
        rows=[(-.036, .064, .010, .008), (-.022, .061, .022, .021), (0, .062, .032, .033), (.015, .070, .031, .031),
              (.024, .082, .026, .026), (.032, .092, .0245, .0245), (.041, .098, .018, .018), (.050, .101, .008, .008)],
        sides=20, steps=4, neck=(.024, .083), neck_axis=(.5, .87), neck_soft=.016,
        eye=(.039, .104, .0048, "2a1408"), beak="songbird",
        shoulder=(.012, .080), arm=.045, chord=.033, flight=dict(sec=.042, prim=.068, wsec=.018, wprim=.014),
        folded=dict(arm=((.019, .083), (-.022, .072), .030), sec=((.005, .078), (-.042, .066), .018),
                    prim=((-.010, .076), (-.064, .069), .013)),
        wing_colours=("665032", "58432a", "3e3022", "d9b57c"),
        tail=dict(root=(-.028, .064), tip=(-.082, .079), width=.016, colour="5c4128", spread=24),
        leg=dict(hip=(.0, .036), foot=(.006, .003), x=.013, r=.0022, toe=.014, colour="7a4a30", web=False),
        pitch=18, flap=55, fly_frames=8, rise=.045, move="Hop"),
}


def feather_list(s, lod):
    """(name, kind, folded root, folded tip, folded width, layer, spread root out/back, angle, length, width)."""
    fo, fl, arm, chord = s["folded"], s["flight"], s["arm"], s["chord"]
    out = []
    a0, a1, aw = fo["arm"]
    out.append(("Wing", "arm", a0, a1, aw, 4.2, (-0.012 * arm / .19, chord * 0.30), 90, arm * 1.08, chord * 0.85))
    for kind, count in (("sec", 4), ("prim", 5)):
        r, t, w = fo[kind]
        for i in range(count):
            u = i / (count - 1)
            # folded: stacked, each a little lower and shorter than the one above
            drop = (u - 0.5) * w * 0.85
            root = (r[0] + drop * 0.2, r[1] - drop)
            tip = (t[0] + abs(u - (1 if kind == "prim" else 0.5)) * (r[0] - t[0]) * 0.18, t[1] - drop * 0.7)
            if kind == "sec":
                at = (arm * (0.08 + 0.80 * u), chord * 0.42)
                angle, length, width = 3 + 18 * u, fl["sec"], fl["wsec"]
                layer = 1.7 - u * 0.4
            else:
                at = (arm * (0.90 + 0.14 * u), chord * (0.42 - 0.30 * u))
                angle, length = 26 + 62 * u, fl["prim"] * (0.82 + 0.18 * math.sin(math.pi * (0.2 + 0.7 * u)))
                width = fl["wprim"]
                layer = 1.2 - u * 0.8
            out.append((f"{kind}{i}", kind, root, tip, w, layer, at, angle, length, width))
    if lod:  # the same bones as up close: fewer, wider feathers
        out = [(*f[:4], f[4] * 1.8, *f[5:9], f[9] * 1.8) if f[1] != "arm" else f
               for f in out if f[0] in ("Wing", "sec1", "prim1", "prim3")]
    return out


def blade(b, root, tip, width, thick, normal, colour, tipcolour, weight, lod, conform=None, fine=False,
          rounded=False):
    """A closed feather: root to jagged or rounded tip. Blender points; normal is the outer face."""
    d = tip - root
    n = (normal - d.normalized() * normal.dot(d.normalized())).normalized()
    side = n.cross(d.normalized())
    plan = [(0, .30, .30), (.30, .52, .48), (.66, .46, .36), (.76, .50, .46)] if lod == 0 else [(0, .35, .35), (.7, .5, .45)]
    if fine and lod == 0:  # wide coverts bend round the body in more steps
        plan = [plan[0], (.15, .42, .40), plan[1], (.48, .50, .43), plan[2], plan[3]]
    if rounded and lod == 0:
        plan = [(0, .30, .30), (.34, .50, .48), (.72, .50, .48), (.91, .34, .33)]
    rings = []
    for t, up, down in plan:
        c = root + d * t
        ring = [c + side * width * up, c + n * thick, c - side * width * down, c - n * thick * 0.6]
        rings.append([conform(p, i) if conform else p for i, p in enumerate(ring)])
    end = conform(tip, 1) if conform else tip
    start = conform(root - d * 0.06, 1) if conform else root - d * 0.06
    verts, faces, tags = kit.bridge(rings, start, end)

    def corner(i, v):
        t = plan[v // 4][0] if v < len(plan) * 4 else float(v == len(verts) - 1)
        base = lin(colour)
        col = plumage.mix(tuple(x * 0.7 for x in base), base, plumage.ss(t, 0.0, 0.4))
        if tipcolour:
            col = plumage.mix(col, lin(tipcolour), plumage.ss(t, 0.68, 0.9))
        if rounded:  # the pale edge that shows each feather
            col = plumage.mix(col, lin("b48a54"), plumage.ss(t, 0.66, 0.92))
        return col

    b.add(verts, faces, None, weight, corner=corner)


def body_weights(s):
    nf, nz = s["neck"]
    af, az = s["neck_axis"]
    soft = s["neck_soft"]

    def weight(co):
        f, z = -co.y, co.z
        if s["neck_axis"] == (1, 0):
            d = z - nz
        else:
            d = (f - nf) * af + (z - nz) * az
            if f < nf - soft:
                d = -1
        h = smooth(d / soft + 0.5)
        if h <= 0.001:
            return {"Body": 1.0}
        return {"Head": h, "Body": 1 - h} if h < 0.999 else {"Head": 1.0}

    return weight


def beak(b, kind, lod):
    sides = 8 if lod == 0 else 4

    def mandible(stations, colours):
        rings = []
        for f, z, w, h in stations:
            rings.append([P(f, z + math.cos(a) * h, math.sin(a) * w)
                          for a in (2 * math.pi * k / sides for k in range(sides))])
        first, last = stations[0], stations[-1]
        v, fs, tags = kit.bridge(rings, P(first[0] - 0.004, first[1]), P(last[0] + last[3] * 0.7, last[1] - last[3] * 0.3))
        b.add(v, fs, [lin(colours[1] if r >= len(stations) - 2 else colours[0]) for r, _ in tags], "Head")

    if kind == "duck":
        mandible([(.212, .314, .021, .014), (.238, .305, .018, .009), (.262, .297, .020, .0062), (.280, .295, .017, .0045)],
                 ("edbc1e", "c8961a"))
        mandible([(.212, .298, .017, .006), (.242, .291, .016, .0045), (.270, .288, .012, .003)], ("c98a14", "6a3c10"))
    elif kind == "owl":
        mandible([(.089, .328, .013, .013), (.105, .318, .009, .010), (.111, .303, .0035, .005), (.108, .292, .001, .002)],
                 ("d9b446", "5a4418"))
    else:
        mandible([(.049, .1005, .0055, .0040), (.060, .0990, .0030, .0023), (.067, .0975, .0008, .0008)], ("33261a", "17100a"))
        mandible([(.049, .0945, .0042, .0022), (.059, .0945, .0020, .0012), (.064, .0950, .0006, .0005)], ("c99038", "8a5a20"))


def owl_face(b, lod):
    sides = 18 if lod == 0 else 8
    # (radius across, radius up, forward) of the dish, from its hidden back to the middle of the face
    plan = [(.087, .080, .010), (.077, .071, .068), (.068, .063, .086), (.058, .054, .081), (.030, .028, .085)]
    if lod:
        plan = [plan[0], plan[2], plan[3]]
    rings = []
    for rx, rz, f in plan:
        ring = []
        for k in range(sides):
            a = 2 * math.pi * k / sides
            notch = 1 - 0.22 * max(0.0, math.cos(a)) ** 8
            ring.append(P(f - 0.012 * math.sin(a) ** 2, .332 + rz * math.cos(a) * notch, rx * math.sin(a)))
        rings.append(ring)
    v, fs, tags = kit.bridge(rings, P(.02, .332), P(.087, .332))

    # one colour for each ring: a pale disc that fades out to a darker rim and into the head
    tones = ["6a421e", "341c0a", "442610", "e0c496", "eed9b4"] if lod == 0 else ["6a421e", "3a200e", "e0c496"]

    def corner(i, n):
        if n >= len(plan) * sides:
            return lin("6a421e" if n == len(v) - 2 else "c49a68")
        return lin(tones[n // sides])

    b.add(v, fs, None, "Head", corner=corner)
    for sign in (1, -1):
        kit.eye(b, P(.089, .342, sign * .030), Vector((sign * 0.16, -1, 0)), .0170, lin("52240c"), "Head",
                sides=8 if lod == 0 else 5)
        # ear tufts
        pts = [P(.012, .390, sign * .050), P(.012, .425, sign * .070), P(.004, .455, sign * .090)]
        tv, tf = kit.tube(pts, [.024, .013, .003], 4 if lod == 0 else 3)
        b.add(tv, tf, None, "Head",
              corner=lambda i, n: plumage.mix(lin("70461f"), lin("32190a"), plumage.ss(tv[n].z, .40, .445)))
        # a pale brow running into the tuft
        brow = [P(.086, .354, sign * .005), P(.087, .377, sign * .028), P(.073, .386, sign * .051)]
        if lod == 0:
            tv, tf = kit.tube(brow, [.003, .0055, .0025], 4)
            b.add(tv, tf, lin("edd8b2"), "Head")


def legs(b, s, lod):
    l = s["leg"]
    for side, sign in (("L", 1), ("R", -1)):
        bone = "Leg." + side
        x, r = l["x"] * sign, l["r"]
        hf, hz = l["hip"]
        ff, fz = l["foot"]
        pts = [P(hf, hz, x * 0.85), P((hf + ff) / 2 - r, (hz + fz) / 2, x), P(ff, fz + r * 0.3, x)]
        v, f = kit.tube(pts, [r * 1.5, r * 0.85, r * 0.8], 5 if lod == 0 else 3)
        b.add(v, f, lin(l["colour"]), bone)
        ankle = P(ff, fz, x)
        toe = l["toe"]
        if l["web"]:
            rings = []
            for dist, half, th in ((0.0, .18, .006), (.55, .42, .004), (1.0, .55, .0022)):
                c = P(ff + toe * dist, fz - fz * 0.7 * dist, x)
                rings.append([c + X * toe * half, c + Z * th, c - X * toe * half, c - Z * th * 0.6])
            # three claws with the web cut in between
            v, fs, _ = kit.bridge(rings, P(ff - .008, fz, x), P(ff + toe * 0.82, .002, x))
            b.add(v, fs, lin("e06a10"), bone)
        for a in (-0.55, 0.0, 0.55) if lod == 0 else (() if l["web"] else (0.0,)):
            long = toe * (1.0 if a == 0 else 0.85) * (1.12 if l["web"] else 1)
            end = P(ff + long * math.cos(a), r * 0.2 if not l["web"] else .002, x + long * math.sin(a))
            mid = ankle.lerp(end, 0.55) + Z * r * 0.5
            v, f = kit.tube([ankle, mid, end], [r * 0.62, r * 0.45, r * 0.18],
                            4 if lod == 0 and s["beak"] != "owl" else 3)
            b.add(v, f, lambda c, i, e=end: lin("2a1c10" if (c - e).length < toe * 0.2 else l["colour"]), bone)
        if lod == 0 and not l["web"]:
            end = P(ff - toe * 0.7, r * 0.2, x)
            v, f = kit.tube([ankle, ankle.lerp(end, 0.5) + Z * r * 0.4, end], [r * 0.55, r * 0.4, r * 0.15], 4)
            b.add(v, f, lin(l["colour"]), bone)


def build_mesh(name, lod):
    s = BIRDS[name]
    b = kit.Builder(shade=0.0)
    n = len(s["rows"])
    sides, count = (s["sides"], (n - 1) * s["steps"] + 1) if lod == 0 else (8, n)
    scallop = 0.0
    if name == "Owl":
        colour = plumage.owl(fine=lod == 0)
        if lod == 0:
            sides, count, scallop = 24, 20, 0.62
    else:
        colour = plumage.duck if name == "Duck" else plumage.robin
        if name == "Duck" and lod:  # a ring on the collar and one above it, or the white runs up the neck
            count = [0, 1, 2, 3, 4, 5, 5.65, 6.3, 7, 8, 9, 10]
    v, faces = plumage.body(b, s["rows"], sides, count, body_weights(s), colour, scallop)
    tree = kit.tree_of(v, faces)
    if s["eye"]:
        ef, ez, r, iris = s["eye"]
        for sign in (1, -1):
            hit, normal = kit.side_point(tree, ef, ez, sign)
            if normal.x * sign < 0:
                normal = -normal
            kit.eye(b, hit, normal, r, lin(iris), "Head", sides=10 if lod == 0 else 5)
    beak(b, s["beak"], lod)
    if name == "Owl":
        owl_face(b, lod)
    legs(b, s, lod)

    # wings, folded against the body
    arm_c, sec_c, prim_c, mark = s["wing_colours"]
    size = s["chord"] / 0.11

    def surface_x(p):
        hit, _ = kit.side_point(tree, -p.y, p.z, 1)
        if hit is not None:
            return abs(hit.x)
        near = tree.find_nearest(Vector((0, p.y, p.z)))[0]
        return max(abs(near.x), 0.004 * size)

    for sign, side in ((1, "L"), (-1, "R")):
        for fname, kind, root, tip, width, layer, *_ in feather_list(s, lod):
            bone = f"{fname}.{side}"
            lift = (0.0012 + layer * 0.0048) * size

            def conform(p, i, lift=lift, sign=sign):
                extra = (0.0024, 0.0042, 0.0024, 0.0004)[i] * size
                return Vector((sign * (surface_x(p) + lift + extra), p.y, p.z))

            colour = arm_c if kind == "arm" else sec_c if kind == "sec" else prim_c
            tipc = mark if (kind == "sec" or (kind == "arm" and name != "Duck")) else None
            if kind == "arm" and lod == 0:
                plumage.covert(b, P(*root), P(*tip), width, 0.0026 * size, X * sign, conform, bone,
                               plumage.COVERT[name])
                continue
            blade(b, P(*root), P(*tip), width, 0.0026 * size, X * sign, colour, tipc, bone, lod, conform,
                  kind == "arm", rounded=name == "Owl")

    t = s["tail"]
    for i, bone in ((0, "Tail"), (1, "Tail.L"), (-1, "Tail.R")):
        root, tip = P(*t["root"], i * t["width"] * 0.22), P(*t["tip"], i * t["width"] * 0.48)
        tip = root.lerp(tip, 1.0 - 0.06 * abs(i))
        root.z -= abs(i) * t["width"] * 0.06
        tip.z -= abs(i) * t["width"] * 0.10
        if lod and i:
            continue
        blade(b, root, tip, t["width"] * (1.5 if lod else 0.72), t["width"] * 0.12, Z, t["colour"],
              None if name == "Duck" else "3c2a18", bone, lod, rounded=name == "Owl")
    if name == "Duck" and lod == 0:
        for dx in (-.008, .008):
            v, f = kit.tube([P(-.19, .205, dx), P(-.228, .232, dx * 1.3), P(-.222, .252, dx * 1.7), P(-.207, .247, dx * 1.9)],
                            [.008, .006, .004, .0015], 5)
            b.add(v, f, lin("101014"), "Tail")
    return b


def shoulder(s, sign):
    f, z = s["shoulder"]
    width = max(r[2] for r in s["rows"])
    return P(f, z, sign * width * 0.72)


def skeleton(s):
    nf, nz = s["neck"]
    mid = body_centre(s)
    bones = {"Root": (None, P(0, 0), P(0, mid.z * 0.4)),
             "Body": ("Root", mid, mid + Vector((0, -mid.z * 0.5, 0))),
             "Head": ("Body", P(nf, nz), P(nf, nz + mid.z * 0.4))}
    tf, tz = s["tail"]["root"]
    for n in ("Tail", "Tail.L", "Tail.R"):
        bones[n] = ("Body", P(tf, tz), P(*s["tail"]["tip"]))
    l = s["leg"]
    for side, sign in (("L", 1), ("R", -1)):
        bones["Leg." + side] = ("Body", P(*l["hip"], sign * l["x"]), P(*l["foot"], sign * l["x"]))
        for fname, kind, root, tip, *_ in feather_list(s, 0):
            bones[f"{fname}.{side}"] = ("Body", P(*root, sign * 0.3 * s["chord"]), P(*tip, sign * 0.3 * s["chord"]))
    return bones


def body_centre(s):
    z = s["shoulder"][1]
    return P(0, z * 0.78 if s["neck_axis"] != (1, 0) else 0.2)


def frame(d, n):
    d = d.normalized()
    n = (n - d * n.dot(d)).normalized()
    return Matrix((d, n.cross(d), n)).transposed()


def wing_pose(s, rig_bones, lod_list, u, flap, tip_flap, pitch):
    """Where every feather goes when the wing is u open (0 folded, 1 spread)."""
    out = {}
    mid = body_centre(s)
    for sign, side in ((1, "L"), (-1, "R")):
        sh = shoulder(s, sign)
        # the shoulder rides on the pitched body; the spread wing itself stays level
        ride = Matrix.Translation((kit.rot_about(mid, X, pitch) @ sh - sh) * u)
        for fname, kind, root, tip, width, layer, at, angle, length, wide in lod_list:
            bone = f"{fname}.{side}"
            of = rig_bones[bone][1].copy()
            of.x = sign * (abs(sh.x) * 1.12)
            rf = frame(P(*tip) - P(*root), X * sign)
            a = math.radians(angle)
            ds = Vector((sign * math.sin(a), math.cos(a), 0))
            os_ = sh + Vector((sign * at[0], at[1], 0.001 * layer))
            rs = frame(ds, Z)
            if u <= 0.001:
                out[bone] = Matrix.Identity(4)
                continue
            q = rf.to_quaternion().slerp(rs.to_quaternion(), u)
            origin = of.lerp(os_, u) + Vector((sign * math.sin(math.pi * u) * s["arm"] * 0.35, 0, 0))
            flen = (P(*tip) - P(*root)).length
            scale = Matrix.Diagonal((1 + (length / flen - 1) * u, 1 + (wide / width - 1) * u, 1, 1))
            m = Matrix.Translation(origin) @ q.to_matrix().to_4x4() @ scale @ rf.to_4x4().inverted() @ Matrix.Translation(-of)
            if kind == "prim":
                wrist = sh + Vector((sign * s["arm"] * 0.92, 0, 0))
                m = kit.rot_about(wrist, Y, -sign * tip_flap * u) @ m
            m = kit.rot_about(sh, Y, -sign * flap * u) @ m
            out[bone] = kit.rot_about(mid, X, -pitch * u) @ ride @ m
    return out


def motions(name, s, bones):
    feathers = feather_list(s, 0)
    mid = body_centre(s)
    neck = bones["Head"][1]
    hips = {side: bones["Leg." + side][1] for side in "LR"}
    size = s["chord"] / 0.11
    rise, A = s["rise"], s["flap"]

    def pose(u=0.0, flap=0.0, tip=0.0, lift=0.0, pitch=0.0, head=(0.0, 0.0, 0.0), legs=(0.0, 0.0), tail=0.0,
             fan=None, roll=0.0, forward=0.0):
        out = wing_pose(s, bones, feathers, u, flap, tip, pitch) if u > 0.001 else {}
        body = Matrix.Translation(Vector((0, -forward, lift))) @ kit.rot_about(mid, X, pitch) @ kit.rot_about(mid, Y, roll)
        out["Body"] = body
        yaw, nod, tilt = head
        out["Head"] = kit.rot_about(neck, Z, yaw) @ kit.rot_about(neck, X, nod) @ kit.rot_about(neck, Y, tilt)
        for side, angle in zip("LR", legs):
            out["Leg." + side] = kit.rot_about(hips[side], X, angle)
        root = bones["Tail"][1]
        out["Tail"] = kit.rot_about(root, X, tail)
        spread = s["tail"]["spread"] * (u if fan is None else fan)
        out["Tail.L"] = kit.rot_about(root, X, tail) @ kit.rot_about(root, Z, -spread)
        out["Tail.R"] = kit.rot_about(root, X, tail) @ kit.rot_about(root, Z, spread)
        return out

    def pulse(t, at, width):
        return smooth(1 - abs(t - at) / width)

    owl = name == "Owl"

    def idle(t):
        look = (70 if owl else 35) * (pulse(t, .28, .18) - pulse(t, .68, .18))
        peck = 30 * pulse(t, .9, .08) if name == "Songbird" else 0
        return pose(head=(look, 3 * math.sin(2 * math.pi * t * 2) + peck, 12 * pulse(t, .5, .1) if owl else 0),
                    pitch=peck * 0.4, legs=(-peck * 0.4, -peck * 0.4),
                    tail=14 * (pulse(t, .12, .06) + pulse(t, .55, .06)), fan=0.25 * pulse(t, .55, .08))

    def hop(t):
        air = max(0.0, math.sin(math.pi * (t - 0.2) / 0.6)) if 0.2 < t < 0.8 else 0.0
        crouch = pulse(t, .12, .12) + pulse(t, .88, .12)
        return pose(lift=rise * 0.55 * air - rise * 0.10 * crouch, pitch=10 * crouch, u=0.0,
                    legs=(-25 * air - 10 * crouch, -25 * air - 10 * crouch), head=(0, -8 * air, 0), tail=12 * air - 8 * crouch)

    def swim(t):
        w = math.sin(2 * math.pi * t)
        return pose(lift=0.006 * math.sin(4 * math.pi * t), roll=3 * w, legs=(35 * w, -35 * w),
                    head=(4 * w, 5 * math.sin(4 * math.pi * t + 1), 0), tail=5 * math.sin(4 * math.pi * t))

    def air(t, u, beat, amount, lift):
        return pose(u=u, flap=A * math.sin(beat) * amount, tip=A * 0.55 * math.sin(beat - 1.1) * amount, lift=lift,
                    pitch=s["pitch"] * u, head=(0, -s["pitch"] * u * 0.85, 0), legs=(68 * u, 68 * u), tail=-6 * u)

    def fly(t):
        beat = 2 * math.pi * t
        return air(t, 1.0, beat, 1.0, rise - rise * 0.12 * math.sin(beat))

    def take_off(t):
        u = smooth((t - 0.1) / 0.35)
        crouch = pulse(t, .12, .14)
        p = air(t, u, 4 * math.pi * t, smooth((t - 0.2) / 0.3), rise * smooth((t - 0.2) / 0.8) - rise * 0.2 * crouch)
        return p

    def land(t):
        u = 1 - smooth((t - 0.6) / 0.35)
        p = air(t, u, 4 * math.pi * t, 1 - 0.4 * smooth(t / 0.6), rise * (1 - smooth(t / 0.7)) - rise * 0.18 * pulse(t, .78, .14))
        if t < 0.6:
            brake = math.sin(math.pi * t / 0.6)
            for side in "LR":
                p["Leg." + side] = kit.rot_about(hips[side], X, 68 - 100 * smooth(t / 0.6))
        return p

    move = ("Swim", 30, swim) if s["move"] == "Swim" else ("Hop", 18 if name == "Songbird" else 24, hop)
    return (("Idle", 120, idle), move, ("TakeOff", 26, take_off), ("Fly", s["fly_frames"], fly), ("Land", 30, land))


def build_all(out, start):
    import bpy

    shots = {k: [] for k in ("round", "close", "fly", "lod1")}
    for name, s in BIRDS.items():
        start()
        bones = skeleton(s)
        rig = kit.armature(name, bones)
        meshes = [build_mesh(name, lod).object(f"{name}_LOD{lod}", rig) for lod in (0, 1)]
        acts = {n: kit.action(rig, bones, n, frames, m) for n, frames, m in motions(name, s, bones)}
        kit.export(out, name, rig, meshes)

        studio = kit.Studio()
        lod0 = meshes[0]
        length = {"Duck": 0.62, "Owl": 0.82, "Songbird": 0.17}[name]
        mid = P(0, {"Duck": 0.19, "Owl": 0.23, "Songbird": 0.072}[name])
        near = mid + Vector((0.75, -0.62, 0.28)).normalized() * 2.0 * length
        lens = {"Duck": 80, "Owl": 90, "Songbird": 220}[name]
        for metres in (2.0, 6.0):
            for way in ((0.12, -1, 0.2), (1, 0, 0.2), (0.12, 1, 0.3)):
                shots["round"].append(studio.shot(lod0, mid + Vector(way).normalized() * metres, mid,
                                                  size=(480, 360), lens=lens))
        shots["close"] += [studio.shot(lod0, mid + Vector(way).normalized() * 2.0 * length, mid, lens=75)
                           for way in ((0.3, -1, 0.15), (1, -0.1, 0.15), (0.45, 1, 0.45))]
        shots["lod1"] += [studio.shot(meshes[1], near, mid, lens=62)]
        wide = length * 3.0
        kit.use(rig, acts["Fly"])
        frames = s["fly_frames"]
        for frame, direction in ((0, (0.35, -0.5, 0.9)), (frames // 4, (0.0, -1, 0.15)),
                                 (frames * 3 // 4, (0.8, -0.6, 0.2))):
            bpy.context.scene.frame_set(frame)
            at = P(0, mid.z + s["rise"])
            shots["fly"].append(studio.shot(lod0, at + Vector(direction).normalized() * wide, at, lens=62, mode="page"))
        kit.use(rig, acts["TakeOff"])
        bpy.context.scene.frame_set(8)
        shots["fly"].append(studio.shot(lod0, near * 1.5 - mid * 0.5, mid, lens=62, mode="page"))
        kit.check(out, name)
    kit.sheet(f"{out}/preview-birds.png", shots["round"], 6)
    kit.sheet(f"{out}/preview-birds-close.png", shots["close"], 3)
    kit.sheet(f"{out}/preview-birds-fly.png", shots["fly"], 4)
    kit.sheet(f"{out}/preview-birds-lod1.png", shots["lod1"], 3)
