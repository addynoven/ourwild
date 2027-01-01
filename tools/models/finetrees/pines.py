"""Finer shapes laid over tools/models/trees/shapes.py: round furrowed trunks that widen into roots, boughs as
few large drooping ragged fans. Seeds, heights, reach and trunk radius stay, so a tree stands where it stood."""
import math
import random

from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree

import leaves
import soft

# the larch: tiers this far apart, fans to a tier, half width of a fan per metre of length, droop, raised tip
SHAPES = {
    "Larch": dict(step=0.92, per=3, wide=0.46, droop=0.80, lift=1.20, sag=0.40),
}
# a pine is a stack of closed skirts. low: where the lowest tips hang (share of the height: bare below). step: the
# least metres between tiers; higher up that, they follow each skirt's own length. wide: share of today's reach.
# tongues: round the hem of the broadest tier (about half are seen from any side)
PINES = {
    "PineTallA": dict(low=0.33, step=0.55, wide=0.78, tongues=12),   # slim and tall
    "PineTallB": dict(low=0.34, step=0.52, wide=0.80, tongues=11),
    "PineTallC": dict(low=0.33, step=0.62, wide=0.94, tongues=13),   # old and broad
    "PineThin": dict(low=0.40, step=0.45, wide=0.82, tongues=10),
    "PineYoungA": dict(low=0.07, step=0.22, wide=0.90, tongues=10),  # small and young
    "PineYoungB": dict(low=0.07, step=0.16, wide=0.95, tongues=9),
}
# between the crown's first shape and the slim one after it
SLIM = 0.92
# a spot of the leaf picture that is all needle, in a cell's own measure: the skirts are drawn with it
OPAQUE = (0.2, 0.54)


def install(S):
    class Trunk(S.Trunk):
        """The same trunk with a longer, smoother sweep into its roots and shallow furrows."""

        def skin(self, z, a):
            flare = max(0.0, 1 - max(z, 0) / (self.r * 4.4)) ** 2.4
            root = max(0.0, math.cos(self.roots * a + self.phase[4])) ** 2
            furrow = 1 + 0.035 * math.sin(a * 11 + z * 0.9) + 0.02 * math.sin(a * 7 - z * 2.3)
            return self.radius(max(z, 0)) * furrow * (1 + flare * (0.25 + (1.1 + 0.4 * math.sin(a * 2 + self.phase[0])) * root))

    plain_trunk_mesh = S.trunk_mesh

    def trunk_mesh(m, tr, top, levels, sides, colour_at):
        first = len(m.faces)
        plain_trunk_mesh(m, tr, top, levels, sides, colour_at)
        for idx, cols, _, _ in m.faces[first:]:
            for c, i in enumerate(idx):
                p = m.verts[i]
                if sum(cols[c]) > 0.6:
                    continue  # pale birch bark stays smooth
                q = p - tr.at(p.z)
                a = math.atan2(q.y, q.x)
                cols[c] = S.shade(cols[c], 1 + 0.28 * math.sin(a * 11 + p.z * 0.9) + 0.12 * math.sin(a * 5 - p.z * 3.1))

    plain_tube = S.tube

    def tube(m, points, radii, sides, colour, wind, cap=True):
        """Limbs and sticks are round, not three-sided."""
        plain_tube(m, points, radii, max(6, sides) if sides >= 3 and max(radii) > 0.02 else sides, colour, wind, cap)

    def fan(m, b, along, across_n, under=True, wide=1.0):
        """One large drooping fan: arched across, its edge and tips ragged."""
        L = b["len"]
        hw = L * b["wide"] * wide
        out = S.radial(b["az"])
        side = Vector((-out.y, out.x, 0))
        roll = b["roll"] * 0.6
        across = (side * math.cos(roll) + S.UP * math.sin(roll)).normalized()
        jag = random.Random(b["seed"])
        us = [i / along for i in range(along + 1)]
        cols_s = [-1 + 2 * j / across_n for j in range(across_n + 1)]
        # every other column stops short: scallops, not a straight hem
        short = [1 - 0.16 * abs(s) - (0.13 if j % 2 else 0.0) - jag.uniform(0, 0.07) for j, s in enumerate(cols_s)]
        if across_n <= 2:
            short = [0.92, 1.0, 0.92][:across_n + 1]
        sag = b["sag"]

        def path(u):
            return b["base"] + out * (L * u) + Vector((0, 0, L * (b["rise"] * u - b["droop"] * u * u + b["lift"] * max(0, u - 0.55) ** 2)))

        grid, low = [], []
        for u in us:
            h = hw * (0.30 + 0.70 * math.sin(math.pi * min(1.0, u * 0.82 + 0.13)))
            row, deep = [], []
            for j, s in enumerate(cols_s):
                p = path(u * short[j]) + across * (s * h)
                p.z += -abs(s) ** 1.6 * h * sag + jag.uniform(-0.05, 0.05) * L * u * (0.3 + abs(s))
                row.append(p)
                q = path(u * short[j] * 0.94) + across * (s * h * 0.62)
                q.z -= h * (0.34 + abs(s) ** 1.3 * sag * 0.8) + jag.uniform(0, 0.08) * L * u
                deep.append(q)
            grid.append(row)
            low.append(deep)
        winds = [b["wind"] + 0.45 * u for u in us]
        tone = [0.68 + 0.50 * u for u in us]
        S.card(m, grid, b["cell"], b["colour"], winds, us, tone=tone)
        if under:
            cell = b["cell"] ^ 1 if b["cell"] < 2 else b["cell"]
            S.card(m, low, cell, S.shade(b["colour"], 0.55), winds, us, tone=tone)

    atlas = leaves.atlas()
    u0, v0, cell = S.CELLS[0]
    UV = (u0 + cell * OPAQUE[0], v0 + cell * OPAQUE[1])
    texel = atlas[int(UV[1] * atlas.shape[0]), int(UV[0] * atlas.shape[1])]
    assert texel[3] > 0.99, texel
    light = 0.72 / float(texel[0])  # as light on the whole as the leaf picture was

    def skirt(m, tr, t, lod):
        """One tier of an old spruce: a closed skirt from inside the trunk, sloping down and out, its lower third
        torn into long uneven tongues with small side teeth. Every part shares its corners: all one piece."""
        rng = random.Random(t["seed"])
        z, R, slope, turn = t["base"].z, t["len"], t["slope"], t["az"]
        inner = tr.radius(z) * 0.5
        n = t["tongues"] if lod == 0 else max(6, round(t["tongues"] * (0.9 if lod == 1 else 0.4)))

        def vert(a, u, wind, out_by=1.0, sink=0.0):
            """u: how far down the skirt, 1 at an ordinary tongue's tip; steeper towards the hem (40 to 60 degrees)."""
            down = min(R * slope * (0.80 * u + 0.45 * u * u) + sink, z - 0.05)
            centre = tr.at(max(0.0, z - down))
            return m.v(Vector((centre.x, centre.y, z - down)) + S.radial(a) * (inner + (R * u - inner * u) * out_by),
                       t["wind"] + wind)

        def face(ids, tones):
            m.face(ids, [S.shade(t["colour"], light * k) for k in tones], S.LEAF, [UV] * len(ids))

        width = [rng.uniform(0.7, 1.3) for _ in range(n)]
        angles, a = [], turn
        for w in width:
            angles.append(a)
            a += math.tau * w / sum(width)
        angles.append(turn + math.tau)
        longer = set(rng.sample(range(n), rng.choice((1, 2))))
        tips = []
        for i in range(n):
            reach = rng.uniform(1.20, 1.30) if i in longer else rng.uniform(0.90, 1.08)
            tips.append((angles[i] + (angles[i + 1] - angles[i]) * rng.uniform(0.3, 0.7), reach))
        if lod == 2:
            # far off: one point at the top, a toothed hem close under it
            apex = m.v(tr.at(min(max(t["apex"], z + R * 0.15), tr.height)), t["wind"])
            low = [vert(angles[i], rng.uniform(0.74, 0.86), 0.25) for i in range(n)]
            for i in range(n):
                tip = vert(tips[i][0], tips[i][1], 0.4)
                face([apex, low[i], tip], (0.65, 0.95, 1.10))
                face([apex, tip, low[(i + 1) % n]], (0.65, 1.10, 0.95))
            return
        top = [vert(angles[i], 0.0, 0.0) for i in range(n)]
        # where two tongues part: the closed skirt reaches this far down
        vu = [rng.uniform(0.60, 0.72) for _ in range(n)]
        low = [vert(angles[i], vu[i], 0.22, 0.95) for i in range(n)]
        if lod == 1:
            for i in range(n):
                j = (i + 1) % n
                face([top[i], low[i], low[j], top[j]], (0.60, 0.92, 0.92, 0.60))
                face([low[i], vert(tips[i][0], tips[i][1], 0.45), low[j]], (0.92, 1.15, 0.92))
            return
        mid = [vert(angles[i], 0.32, 0.10) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            b, reach = tips[i]
            u0, u1 = vu[i], vu[j]
            left, right = angles[i], angles[i + 1]
            # the tongue's own middle, raised a little: light and shade on it
            heart = vert(b, (u0 + u1) / 2 + 0.06, 0.28, 1.04)
            tip = vert(b, reach, 0.45)
            face([top[i], mid[i], mid[j], top[j]], (0.58, 0.76, 0.76, 0.58))
            face([mid[i], low[i], heart], (0.76, 0.92, 1.0))
            face([mid[i], heart, mid[j]], (0.76, 1.0, 0.76))
            face([mid[j], heart, low[j]], (0.76, 1.0, 0.92))
            for end, corner, u, flip in ((low[i], left, u0, 1), (low[j], right, u1, -1)):
                # one or two small teeth on each side of a tongue
                ring = [(end, 0.92)]
                count = rng.choice((1, 2, 2))
                for k in range(count):
                    f = (k + rng.uniform(0.55, 0.75)) / (count + 0.4)
                    at = corner + (b - corner) * f
                    down = u + (reach - u) * f
                    lean = (corner - b) * rng.uniform(0.10, 0.22)
                    ring.append((vert(at + lean, down + (reach - u) * rng.uniform(0.12, 0.2), 0.36), 1.12))
                    ring.append((vert(at + (b - corner) * 0.06, down + (reach - u) * 0.08, 0.33, 0.97), 0.98))
                ring.append((tip, 1.15))
                for (p, k), (q, l) in zip(ring, ring[1:]):
                    face([heart, p, q][::flip], (1.0, k, l)[::flip])

    def pine(name, cut, budget):
        p, q = S.PINES[name], PINES[name]
        rng = random.Random(p["seed"])
        H = p["h"]
        young, thin = "Young" in name, name == "PineThin"
        tr = Trunk(rng, H, p["r"], p["lean"], 0.0 if young else (0.28 if thin else 0.18))
        top = H - H * 0.022
        tr.height = top
        wide = p["reach"] * q["wide"] * SLIM
        # the lowest tier's place on the trunk: its tongues end about at `low`
        z0 = H * q["low"] + wide * 0.75 * 1.5
        z = z0
        tiers = []
        az = rng.uniform(0, math.tau)
        while z < H * 0.975:
            s = max(0.0, min(1.0, (z - z0) / (top - z0)))
            # a narrow cone, widest a little above its foot, going on in small tiers to the very tip
            profile = (1 - s) ** 0.92 * (0.74 + 0.26 * min(1.0, s * 5))
            R = max(wide * 0.09, wide * profile * rng.uniform(0.82, 1.14))
            slope = rng.uniform(0.90, 1.08)
            az += 2.4 + rng.uniform(-0.7, 0.7)
            tiers.append(dict(base=tr.at(min(top - 0.05, z + rng.uniform(-0.08, 0.08) * R)), az=az, len=R, slope=slope,
                              drop=R * slope * 1.25,
                              tongues=max(7, round(q["tongues"] * (0.55 + 0.45 * R / wide))),
                              colour=S.shade(p["col"], rng.uniform(0.86, 1.12)), wind=tr.wind(z) + 0.05,
                              seed=rng.randrange(1 << 30)))
            # the next skirt starts well inside this one: never sky between them
            z += max(q["step"] * (0.5 + 0.5 * (1 - s)), R * rng.uniform(0.34, 0.56))

        def colour_at(z):
            return S.mix(S.mix(S.BARK, S.GROOVE, 0.25), S.BARK_HIGH, max(0.0, min(1.0, (z / H - 0.3) * 1.8)))

        # a few thin dead sticks on the bare trunk
        count = p["twigs"] if young else max(9, int(p["twigs"] * 0.45))
        twigs = []
        for i in range(count):
            lo, hi = 0.07, q["low"] + 0.02
            zz = H * (lo + (hi - lo) * (i + rng.random()) / count)
            a = rng.uniform(0, math.tau)
            twigs.append(dict(base=tr.at(zz) + S.radial(a) * tr.radius(zz) * 0.85, az=a,
                              len=rng.uniform(0.35, 1.0) * p["reach"] * (0.4 if thin else 0.32),
                              r=tr.radius(zz) * rng.uniform(0.08, 0.15), wind=tr.wind(zz), seed=rng.randrange(1 << 30)))

        lods = []
        for lod in range(3):
            m = S.Mesh()
            levels, sides = ((10, 16) if young else (28, 20), (8, 9), (6, 5))[lod]
            trunk_mesh(m, tr, top, levels, sides, colour_at)
            if cut is not None:
                m = S.end_cut(m, tr, cut, levels, sides, S.shade(S.BARK, 1.6), name if lod == 0 else None)
            # the spire
            S.tube(m, [tr.at(H - H * 0.05), tr.at(H) + Vector((0.04, 0.02, 0))], [tr.radius(H - H * 0.05) * (1.5, 1.6, 1.9)[lod], 0],
                   5, S.shade(p["col"], 0.8), [0.35, 0.55], cap=False)
            for i, t in enumerate(twigs):
                if lod == 2 or cut is not None and (t["base"].z < cut or i % 2):
                    continue
                if i % (1, 6)[lod] == 0:
                    S.dead_twig(m, random.Random(t["seed"]), t["base"], t["az"], t["len"], t["r"] * (1, 1.4)[lod],
                                t["wind"], lod == 0)
            live = tiers if cut is None else [t for t in tiers if t["base"].z - t["drop"] >= cut]
            if lod == 2:
                # far off few tiers, each a cone reaching up to where the next one starts: one closed toothed outline
                kept = []
                for t in live:
                    if not kept or t["base"].z >= kept[-1]["base"].z + kept[-1]["len"] * 1.65:
                        kept.append(t)
                live = [dict(t, apex=u["base"].z if u else top, len=t["len"] * 1.08) for t, u in zip(kept, kept[1:] + [None])]
            # a felled tree lies under a budget: the same tiers, drawn simpler
            detail = max(lod, 1) if cut is not None else lod
            for t in live:
                skirt(m, tr, t, detail)
            lods.append(m)
        return lods

    def conifer(name, cut=None, budget=None):
        if name in PINES:
            return pine(name, cut, budget)
        p, q = S.PINES[name], SHAPES[name]
        rng = random.Random(p["seed"])
        H = p["h"]
        young, larch, thin = "Young" in name, name == "Larch", name == "PineThin"
        tr = Trunk(rng, H, p["r"], p["lean"], 0.0 if young else (0.28 if thin else 0.18))
        top = H - min(0.8, H * 0.07)
        z0 = H * p["start"]
        z = z0
        az = rng.uniform(0, math.tau)
        heavy = rng.uniform(0, math.tau)
        branches = []
        while z < top - 0.04:
            s = (z - z0) / (top - z0)
            profile = (1 - s) ** 0.72 * (0.66 + 0.34 * min(1.0, s * 3.5))
            az += math.pi / q["per"] + rng.uniform(-0.3, 0.3)
            for k in range(q["per"]):
                a = az + k * math.tau / q["per"] + rng.uniform(-0.4, 0.4)
                if s < 0.7 and rng.random() < p["gap"] * 0.7:
                    continue
                zz = min(top - 0.03, max(z0 * 0.96, z + rng.uniform(-0.3, 0.3) * q["step"]))
                lop = 1 + p["asym"] * math.cos(a - heavy - s * 2.0)
                length = p["reach"] * profile * lop * rng.uniform(1 - p["rag"] * 0.6, 1.08)
                length = max(length, min(p["reach"] * 0.24, 0.25 + 1.5 * (1 - s)))
                if young:
                    rise = 0.45
                else:
                    rise = 0.30 + 0.30 * s
                branches.append(dict(
                    base=tr.at(zz) + S.radial(a) * tr.radius(zz) * 0.5, az=a, len=length,
                    wide=q["wide"] * rng.uniform(0.85, 1.15) + 0.14 * s * s, rise=rise + rng.uniform(-.08, .1),
                    droop=q["droop"] * (1 - 0.5 * s) + rng.uniform(-.1, .1), lift=q["lift"], sag=q["sag"] * (1 - 0.4 * s),
                    roll=rng.uniform(-.35, .35), roof=0.5, cell=3 if larch else rng.choice((0, 1)),
                    colour=S.shade(p["col"], rng.uniform(0.82, 1.18)), bark=S.BARK, wind=tr.wind(zz) + 0.05,
                    seed=rng.randrange(1 << 30)))
            z += q["step"] * rng.uniform(0.85, 1.15) * (1.0 - 0.52 * s)

        def colour_at(z):
            return S.mix(S.mix(S.BARK, S.GROOVE, 0.25), S.BARK_HIGH, max(0.0, min(1.0, (z / H - 0.3) * 1.8)))

        count = p["twigs"] if young else int(p["twigs"] * 1.4)
        twigs = []
        for i in range(count):
            lo, hi = (0.05, 0.6) if thin else (0.07, p["start"] + 0.08)
            zz = H * (lo + (hi - lo) * (i + rng.random()) / count)
            a = rng.uniform(0, math.tau)
            twigs.append(dict(base=tr.at(zz) + S.radial(a) * tr.radius(zz) * 0.85, az=a,
                              len=rng.uniform(0.3, 1.0) * p["reach"] * (0.5 if thin else 0.34),
                              r=tr.radius(zz) * rng.uniform(0.10, 0.19), wind=tr.wind(zz), seed=rng.randrange(1 << 30)))

        def near(to, b):
            small = b["len"] < p["reach"] * 0.3
            fan(to, b, 3 if small else 7, 4 if small else 8, not small)
            if not small:
                S.tube(to, [b["base"], b["base"] + S.radial(b["az"]) * b["len"] * 0.35 + Vector((0, 0, b["len"] * 0.05)),
                            b["base"] + S.radial(b["az"]) * b["len"] * 0.7 - Vector((0, 0, b["len"] * 0.12))],
                       [b["len"] * 0.022, b["len"] * 0.012, 0], 5, S.BARK, [b["wind"], b["wind"] + 0.1, b["wind"] + 0.3], cap=False)

        lods = []
        for lod in range(3):
            m = S.Mesh()
            levels, sides = ((10, 16) if young else (34, 24), (11, 10), (4, 6))[lod]
            trunk_mesh(m, tr, top, levels, sides, colour_at)
            if cut is not None:
                m = S.end_cut(m, tr, cut, levels, sides, S.shade(S.BARK, 1.6), name if lod == 0 else None)
            S.tube(m, [tr.at(top - 0.05), tr.at(H) + Vector((0.04, 0.02, 0))], [tr.radius(top) * (1, 1.2, 1.6)[lod], 0], 3,
                   S.shade(p["col"], 0.8), [0.35, 0.55], cap=False)
            step = (1, 3, 9)[lod]
            for i, t in enumerate(twigs):
                if cut is not None and (t["base"].z < cut or i % 2):
                    continue
                if i % step == 0:
                    S.dead_twig(m, random.Random(t["seed"]), t["base"], t["az"], t["len"], t["r"] * (1, 1.3, 2.0)[lod],
                                t["wind"], lod == 0)
            live = branches if cut is None else [b for b in branches if b["base"].z >= cut]
            if lod == 0:
                if cut is not None:
                    S.fewer(m, live, budget, near)
                else:
                    for b in live:
                        near(m, b)
            elif lod == 1:
                room = 4800 if cut is None else min(4800, int(lods[0].tris() * 0.6))
                keep = min(len(live), max(8, int((room - m.tris()) / 32)))
                widen = max(1.0, (len(live) / keep) ** 0.6)
                for b in S.thin_out(live, keep):
                    fan(m, b, 4, 4, False, min(widen, 1.5))
            else:
                keep = min(len(live), max(6, int((900 - m.tris()) / 8)))
                widen = max(1.1, (len(live) / keep) ** 0.5)
                for b in S.thin_out(live, keep):
                    fan(m, b, 2, 2, False, min(widen, 1.7))
            lods.append(m)
        return lods

    def no_plates(m, rng, surf, start, end, girth, lanes, length, colour_at, wind_at):
        """The plates of bark were what looked cut from stone: the furrows are the trunk's own now."""

    def moss_patch(m, surf, s0, s1, around, half, rows, cols, seed):
        """Moss cut along a wandering line and laid on the wood's own faces, thinning to nothing at its rim."""
        wood = BVHTree.FromPolygons(m.verts, [f[0] for f in m.faces])
        off = Vector((seed * 2.7, seed * 5.1, seed * 3.3))
        mid, reach = (s0 + s1) / 2, (s1 - s0) / 2
        edge, depth = (0.11, 6) if rows > 6 else (0.24, 4) if rows > 3 else (0.6, 2)
        made = {}

        def value(c):
            p, at = c
            rho = ((at.x - mid) / (reach * 1.05)) ** 2 + ((at.y - around) / (half * 1.15)) ** 2
            q = p + off
            return 0.85 - rho + 0.5 * noise.noise(q * 3.2) + 0.3 * noise.noise(q * 8.0)

        def emit(corners, values):
            ids, cols = [], []
            for (_, at), v in zip(corners, values):
                p = surf(at.x, at.y, 1.0)
                hit, normal, _, _ = wood.find_nearest(p)
                if normal.dot(surf(at.x, at.y, 2.0) - p) < 0:
                    normal = -normal
                spot = hit + normal * (0.005 + 0.03 * min(1.0, v * 2.0))
                key = (round(spot.x, 3), round(spot.y, 3), round(spot.z, 3))
                if key not in made:
                    made[key] = m.v(spot, 0.0)
                ids.append(made[key])
                cols.append(S.shade(S.MOSS, 0.65 + 0.55 * min(1.0, v) + 0.35 * noise.noise(spot * 7.0 + off)))
            for i in range(1, len(ids) - 1):
                if len({ids[0], ids[i], ids[i + 1]}) == 3:
                    m.face([ids[0], ids[i], ids[i + 1]], [cols[0], cols[i], cols[i + 1]])

        n = 5
        grid = [[(s0 - reach * 0.2 + (s1 - s0 + reach * 0.4) * i / n, around + half * 1.5 * (2 * j / n - 1)) for j in range(n + 1)]
                for i in range(n + 1)]
        for i in range(n):
            for j in range(n):
                a, b, c, d = [(surf(x, y, 1.0), Vector((x, y, 0))) for x, y in
                              (grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])]
                for tri in ((a, b, c), (a, c, d)):
                    soft.torn(tri, value, edge, emit, depth)

    def fallen():
        """The lying pine: a round log, and at its foot a lumpy ball of earth with crooked roots."""
        def centre(x):
            t = (x + 6.5) / 13.5
            r = 0.64 * (1 - 0.40 * t)
            return Vector((x, 0.45 * math.sin(t * 4.2) + 0.10 * math.sin(t * 13), r * 0.74 + 0.18 * max(0.0, math.sin(t * 9 - 1)))), r

        def surf(x, a, out=1.0):
            c, r = centre(x)
            bumps = 1 + 0.04 * math.sin(x * 2.3 + a * 3) + 0.035 * math.sin(a * 9 + x * 1.3)
            return c + Vector((0, math.cos(a), math.sin(a))) * r * out * bumps

        def wood_col(x, a):
            return S.shade(S.mix(S.BARK, S.GROOVE, 0.25), 1 + 0.32 * math.sin(a * 9 + x * 1.3) + 0.16 * math.sin(a * 4 - x * 5))

        lods = []
        for lod in range(3):
            m = S.Mesh()
            rng = random.Random(61)
            sides, n = (24, 13, 7)[lod], (40, 12, 5)[lod]
            xs = [-6.5 + 13.5 * i / n for i in range(n + 1)]
            turns = [k * math.tau / sides for k in range(sides)]
            rings = [[m.v(surf(x, a), 0) for a in turns] for x in xs]
            for i in range(n):
                for k in range(sides):
                    j = (k + 1) % sides
                    m.face([rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]],
                           [wood_col(xs[i], turns[k]), wood_col(xs[i], turns[k] + math.tau / sides),
                            wood_col(xs[i + 1], turns[k] + math.tau / sides), wood_col(xs[i + 1], turns[k])])
            c, r = centre(7.0)
            mid = m.v(c + Vector((-0.05, 0, 0)), 0)
            for k in range(sides):
                m.face([rings[n][k], rings[n][(k + 1) % sides], mid], S.shade(S.WOOD, 0.85 if k % 2 else 0.7))
            for k in range((5, 4, 2)[lod]):
                base = surf(6.95, 0.5 + k * 1.25, 0.7)
                tube(m, [base, base + Vector((rng.uniform(.18, .38), 0, 0.02))], [r * 0.24, 0], 3, S.shade(S.WOOD, 0.9), [0, 0], cap=False)
            for i, (s0, s1) in enumerate(((-4.9, -1.4), (0.2, 2.1), (3.4, 5.9))):
                moss_patch(m, surf, s0, s1, math.pi / 2, 0.85, (8, 5, 2)[lod], 0, 80 + i)
            for k in range((8, 5, 2)[lod]):
                r2 = random.Random(700 + k)
                x, a = r2.uniform(-4.5, 5.5), r2.choice((r2.uniform(-0.2, 0.7), r2.uniform(2.4, 3.3)))
                p = surf(x, a, 0.8)
                d = (surf(x, a, 2.0) - p).normalized() + Vector((r2.uniform(.2, .6), 0, 0))
                tube(m, [p, p + d * r2.uniform(.4, .9)], [0.12, 0.05], (7, 4, 3)[lod], S.DEAD, [0] * 2)
            # the torn-up earth: one lumpy mound on end
            hub = Vector((-6.65, 0.05, 0.45))
            lats, lons = ((11, 22), (7, 12), (4, 8))[lod]

            def earth(i, k):
                th, ph = math.pi * i / lats, math.tau * k / lons
                d = Vector((math.cos(th), math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph)))
                lump = 1 + 0.30 * noise.noise(d * 2.1 + Vector((4, 1, 7))) + 0.16 * noise.noise(d * 5.0)
                p = hub + Vector((d.x * 0.42, d.y * 1.12, d.z * 1.0)) * lump
                p.z = max(p.z, -0.4)
                col = S.shade(S.mix(S.SOIL, S.BARK, 0.25), 1.15 + 0.7 * noise.noise(p * 3.3) + 0.35 * noise.noise(p * 9.0))
                return p, col

            balls = [[earth(i, k) for k in range(lons)] for i in range(1, lats)]
            ids = [[m.v(p, 0) for p, _ in row] for row in balls]
            for end, row, flip in ((0, 0, False), (lats, lats - 2, True)):
                p, col = earth(end, 0)
                tip = m.v(p, 0)
                for k in range(lons):
                    j = (k + 1) % lons
                    face = [(ids[row][k], balls[row][k][1]), (ids[row][j], balls[row][j][1]), (tip, col)]
                    face = face[::-1] if flip else face
                    m.face([f[0] for f in face], [f[1] for f in face])
            for i in range(lats - 2):
                for k in range(lons):
                    j = (k + 1) % lons
                    quad = [(i, k), (i + 1, k), (i + 1, j), (i, j)]
                    m.face([ids[a][b] for a, b in quad], [balls[a][b][1] for a, b in quad])
            # roots torn off: thick where they leave the earth, crooked, thinning to a point
            count = (15, 8, 5)[lod]
            for k in range(count):
                r2 = random.Random(900 + k)
                a = k * math.tau / count + r2.uniform(-.25, .25)
                d = Vector((0, math.cos(a), math.sin(a)))
                thick = r2.uniform(0.08, 0.17) if k % 3 else r2.uniform(0.17, 0.22)
                pts, q = [hub + d * 0.5], hub + d * 0.5
                heading = (d + Vector((r2.uniform(-.7, .2), 0, 0))).normalized()
                for step in range((4, 3, 2)[lod]):
                    heading = (heading + Vector((r2.uniform(-.5, .4), r2.uniform(-.45, .45), r2.uniform(-.6, .35)))).normalized()
                    q = q + heading * r2.uniform(0.25, 0.42) * (1, 1.3, 1.9)[lod]
                    q.z = max(q.z, -0.2)
                    pts.append(q)
                radii = [thick * (1 - i / (len(pts) - 1)) for i in range(len(pts))]
                tube(m, pts, radii, (7, 5, 4)[lod], S.mix(S.BARK, S.SOIL, 0.3), [0] * len(pts), cap=False)
                if lod == 0 and k % 2 == 0:
                    side = pts[1] + Vector((r2.uniform(-.3, .1), r2.uniform(-.3, .3), r2.uniform(-.35, .25)))
                    tube(m, [pts[1], side, side + Vector((-0.1, r2.uniform(-.2, .2), -0.2))], [thick * 0.35, thick * 0.2, 0], 5,
                         S.mix(S.BARK, S.SOIL, 0.5), [0] * 3, cap=False)
            lods.append(m)
        return lods

    plain_stump = S.stump

    def stump():
        lods = plain_stump()
        for m in lods:
            for idx, cols, _, _ in m.faces:
                for c, i in enumerate(idx):
                    v = m.verts[i]
                    if sum(cols[c]) < 0.25 and cols[c][1] < cols[c][0] * 1.4:
                        a = math.atan2(v.y, v.x)
                        cols[c] = S.shade(cols[c], 1 + 0.3 * math.sin(a * 9) + 0.15 * math.sin(a * 4 - v.z * 5))
        return lods

    S.stump, S.fallen, S.moss_patch = stump, fallen, moss_patch
    S.bark = no_plates
    S.Trunk, S.trunk_mesh, S.tube, S.conifer = Trunk, trunk_mesh, tube, conifer
