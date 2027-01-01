"""Finer shapes laid over tools/models/trees/shapes.py: round furrowed trunks that widen into roots, boughs as
few large drooping ragged fans. Seeds, heights, reach and trunk radius stay, so a tree stands where it stood."""
import math
import random

from mathutils import Vector

# per shape: tiers this far apart, fans to a tier, half width of a fan per metre of length, droop, raised tip
SHAPES = {
    "PineTallA": dict(step=1.15, per=3, wide=0.50, droop=1.05, lift=0.95, sag=0.55),
    "PineTallB": dict(step=0.98, per=3, wide=0.40, droop=0.85, lift=1.65, sag=0.35),
    "PineTallC": dict(step=1.35, per=3, wide=0.58, droop=1.35, lift=0.80, sag=0.75),
    "PineThin": dict(step=1.50, per=2, wide=0.50, droop=1.10, lift=1.20, sag=0.60),
    "PineYoungA": dict(step=0.30, per=4, wide=0.46, droop=0.55, lift=0.80, sag=0.40),
    "PineYoungB": dict(step=0.20, per=4, wide=0.48, droop=0.55, lift=0.80, sag=0.40),
    "Larch": dict(step=0.92, per=3, wide=0.46, droop=0.80, lift=1.20, sag=0.40),
}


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

    def conifer(name, cut=None, budget=None):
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

    def furrowed(make, standing):
        """Soft lengthwise stripes of shade on a lying log and a stump."""
        def made():
            lods = make()
            for m in lods:
                for idx, cols, _, _ in m.faces:
                    for c, i in enumerate(idx):
                        v = m.verts[i]
                        if sum(cols[c]) < 0.25:
                            a = math.atan2(v.y, v.x) if standing else math.atan2(v.z - 0.5, v.y)
                            cols[c] = S.shade(cols[c], 1 + 0.3 * math.sin(a * 9 + v.x * 1.3) + 0.15 * math.sin(a * 4 - v.z * 5))
            return lods
        return made

    S.stump, S.fallen = furrowed(S.stump, True), furrowed(S.fallen, False)
    S.bark = no_plates
    S.Trunk, S.trunk_mesh, S.tube, S.conifer = Trunk, trunk_mesh, tube, conifer
