"""What all ruins are made of: stone walls, arches, rocks, moss, ivy, ferns, trees."""
import math

from geo import Model, rng, ru, add, sub, mul, norm, cross, lerp, length, shade

STONE = (0.072, 0.074, 0.088)
STONE_W = (0.105, 0.090, 0.078)
STONE_D = (0.040, 0.043, 0.056)
MOSS = (0.050, 0.105, 0.022)
IVY = (0.030, 0.100, 0.030)
FERN = (0.070, 0.150, 0.035)
LEAF = (0.075, 0.130, 0.028)
GRASS = (0.095, 0.130, 0.040)
BARK = (0.050, 0.032, 0.024)
TIMBER = (0.045, 0.028, 0.020)
WOOD = (0.170, 0.105, 0.060)
GREY_WOOD = (0.130, 0.105, 0.088)
RUST = (0.230, 0.065, 0.018)
IRON = (0.030, 0.028, 0.032)
EARTH = (0.030, 0.022, 0.018)
CANVAS = (0.230, 0.180, 0.085)
GLOW = (1.0, 0.56, 0.18)
RED = (1.0, 0.10, 0.03)
ASH = (0.16, 0.15, 0.15)
BLACK = (0.006, 0.005, 0.006)
ROPE = (0.22, 0.16, 0.08)

# leaf picture cells: (u0, v0)
C_IVY, C_FERN, C_LEAF, C_GRASS = (0.0, 0.5), (0.5, 0.5), (0.0, 0.0), (0.5, 0.0)


def uvq(cell, u0=0.0, v0=0.0, u1=1.0, v1=1.0):
    return [(cell[0] + 0.5 * u, cell[1] + 0.5 * v) for u, v in ((u0, v0), (u1, v0), (u1, v1), (u0, v1))]


def stone_col():
    r = rng.random()
    return shade(STONE_W if r < 0.18 else STONE_D if r < 0.36 else STONE)


def card(m, centre, normal, size, cell, col, wind=0.2):
    """A leaf picture standing across `normal`, turned at random in its plane."""
    n = norm(normal)
    s = norm(cross((0, 1, 0) if abs(n[1]) < 0.9 else (1, 0, 0), n))
    t = cross(n, s)
    a = ru(-0.7, 0.7)
    s, t = add(mul(s, math.cos(a)), mul(t, math.sin(a))), add(mul(t, math.cos(a)), mul(s, -math.sin(a)))
    h = size / 2
    pts = [add(centre, add(mul(s, x * h), mul(t, y * h))) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    m.face(pts, col, "Leaf", None, wind, uvq(cell))


class Wall:
    """A straight wall from p0 to p1 (x, z). Holes are (u_centre, half_width, sill, spring, apex)."""

    def __init__(self, p0, p1, thick, top, holes=(), y0=0.0):
        self.p0, self.p1, self.t, self.holes, self.y0 = p0, p1, thick, holes, y0
        self.len = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
        self.d = ((p1[0] - p0[0]) / self.len, (p1[1] - p0[1]) / self.len)
        self.n = (-self.d[1], self.d[0])
        self.profile = top if isinstance(top, list) else [(0, top), (self.len, top)]

    def top(self, u):
        pr = self.profile
        if u <= pr[0][0]:
            return pr[0][1]
        for (a, h), (b, k) in zip(pr, pr[1:]):
            if a <= u <= b:
                return h + (k - h) * (u - a) / ((b - a) or 1)
        return pr[-1][1]

    def at(self, u, y, w=0.0):
        return (self.p0[0] + self.d[0] * u + self.n[0] * w, y, self.p0[1] + self.d[1] * u + self.n[1] * w)

    def half(self, hole, y):
        uc, hw, sill, spring, apex = hole
        if y < sill or y >= apex:
            return 0.0
        if y <= spring:
            return hw
        k = (y - spring) / (apex - spring)
        return hw * max(0.0, 1 - k ** 1.6) ** 0.7

    def stone(self, m, u0, u1, y0, y1, col, depth=None, jit=0.028, skip=()):
        c = {}
        front, back = self.t / 2 + ru(-0.035, 0.05), self.t / 2 + ru(-0.035, 0.05)
        if depth:
            front = back = depth
        for i, u in enumerate((u0, u1)):
            for j, y in enumerate((y0, y1)):
                for k, w in enumerate((-back, front)):
                    c[(i, j, k)] = self.at(u + ru(-jit, jit), y + ru(-jit, jit), w + ru(-jit, jit))
        m.hexa(c, col, skip=skip)

    def build(self, m, lod=0, moss=0.55):
        ch, cl = ((0.34, 0.66), (0.66, 1.35), (0.85, 1.75))[lod]
        y = self.y0
        highest = max(h for _, h in self.profile)
        while y < highest - 0.08:
            h = ch * ru(0.82, 1.18)
            mid = y + h / 2
            spans = [(0.0, self.len)]
            for hole in self.holes:
                hw = self.half(hole, mid)
                if hw <= 0.05:
                    continue
                a, b = hole[0] - hw, hole[0] + hw
                spans = [s for lo, hi in spans for s in ((lo, min(hi, a)), (max(lo, b), hi)) if s[1] - s[0] > 0.06]
            for lo, hi in spans:
                u = lo
                while u < hi - 0.01:
                    w = cl * ru(0.62, 1.4)
                    if hi - u - w < cl * 0.45:
                        w = hi - u
                    e = u + w
                    top = self.top(u + w / 2)
                    if mid < top:
                        rough = ru(-0.05, 0.1) if y + h >= top else 0.0
                        over = any(y > hole[2] and u < hole[0] + hole[1] + 0.3 and e > hole[0] - hole[1] - 0.3 for hole in self.holes)
                        self.stone(m, u - 0.008, e + 0.008, y - 0.008, y + h + rough, stone_col(), jit=0.028 + lod * 0.02,
                                   skip=() if over else ((1, 0),))
                        if lod == 0 and moss and y + h * 1.4 >= top and rng.random() < moss:
                            self.moss(m, u, e, y + h + rough)
                    u = e
            y += h

    def moss(self, m, u0, u1, y):
        """A ragged cushion lying over a stone, dripping down both faces."""
        col = shade(MOSS, 0.3)
        t = self.t / 2 + 0.07
        mid = (u0 + u1) / 2
        ridge = [self.at(u0, y + 0.03), self.at(mid + ru(-0.1, 0.1), y + ru(0.09, 0.17)), self.at(u1, y + 0.03)]
        for side in (1, -1):
            low = [self.at(u0 + 0.02, y + 0.02, side * t), self.at(mid + ru(-0.15, 0.15), y - ru(0.06, 0.24), side * t),
                   self.at(u1 - 0.02, y + 0.02, side * t)]
            inside = self.at(mid, y - 0.4)
            for i in range(2):
                m.face([ridge[i], ridge[i + 1], low[i + 1]], col, inside=inside)
                m.face([ridge[i], low[i + 1], low[i]], col, inside=inside)

    def arch_ring(self, m, hole, lod=0, depth=None):
        """The dressed stones round an opening: jambs, a pointed ring and a sill."""
        if lod > 1 and hole[1] < 0.8:
            return
        uc, hw, sill, spring, apex = hole
        depth = depth or self.t / 2 + 0.08
        outline = [(-hw, sill), (-hw, sill + (spring - sill) * 0.5), (-hw, spring)]
        steps = (5, 3, 2)[lod]
        for i in range(1, steps):
            y = spring + (apex - spring) * i / steps
            outline.append((-self.half(hole, y), y))
        outline.append((0.0, apex))
        outline += [(-x, y) for x, y in reversed(outline[:-1])]
        for (x0, y0), (x1, y1) in zip(outline, outline[1:]):
            dx, dy = x1 - x0, y1 - y0
            ln = math.hypot(dx, dy)
            if ln < 0.02:
                continue
            ox, oy = -dy / ln * 0.24, dx / ln * 0.24
            if max(y0, y1) > self.top(uc + (x0 + x1) / 2) + 0.35 or (lod > 1 and max(y0, y1) <= spring):
                continue
            col = shade(STONE_W, 0.2)
            c = {}
            for i, (x, y) in enumerate(((x0, y0), (x1, y1))):
                for j, out in enumerate((0, 1)):
                    for k, w in enumerate((-depth, depth)):
                        c[(i, j, k)] = self.at(uc + x + ox * out + ru(-.012, .012), y + oy * out + ru(-.012, .012), w)
            m.hexa(c, col)
        if sill > self.y0 + 0.2:
            self.stone(m, uc - hw - 0.2, uc + hw + 0.2, sill - 0.16, sill, shade(STONE_W), depth + 0.06, 0.015)

    def boxes(self, name, doors=True):
        """Collision boxes for the plan; openings that reach the ground stay open. Walls along x or z only."""
        cuts = sorted((h[0] - h[1], h[0] + h[1], h) for h in self.holes if h[2] <= self.y0 + 0.2) if doors else []
        spans, u = [], 0.0
        for a, b, hole in cuts:
            spans.append((u, a, self.y0, None))
            spans.append((a, b, hole[4], None))
            u = b
        spans.append((u, self.len, self.y0, None))
        out = []
        for i, (a, b, lo, _) in enumerate(spans):
            if b - a < 0.05:
                continue
            hi = max(self.top(a), self.top(b), self.top((a + b) / 2))
            if hi <= lo + 0.1:
                continue
            p, q = self.at(a, 0, self.t / 2), self.at(b, 0, -self.t / 2)
            out.append({"name": "%s_%d" % (name, i), "x0": round(min(p[0], q[0]), 3), "x1": round(max(p[0], q[0]), 3),
                        "y0": round(lo, 3), "y1": round(hi, 3), "z0": round(min(p[2], q[2]), 3), "z1": round(max(p[2], q[2]), 3)})
        return out

    def ivy(self, m, u, height, side=1, lod=0, spread=0.55):
        """A climbing strand of ivy on one face, thick at the foot."""
        if lod > 1:
            return
        n = (self.n[0] * side, 0.15, self.n[1] * side)
        y, x = self.y0 + 0.15, u
        step = 0.21 if lod == 0 else 0.55
        while y < height:
            k = (y - self.y0) / max(0.1, height - self.y0)
            for _ in range(2 if lod == 0 and k < 0.75 else 1):
                uu = min(self.len, max(0.0, x + ru(-spread, spread) * (1 - 0.6 * k)))
                yy = y + ru(-0.15, 0.15)
                if yy > self.top(uu) + 0.1 or any(abs(uu - h[0]) < self.half(h, yy) for h in self.holes):
                    continue
                card(m, self.at(uu, yy, side * (self.t / 2 + ru(0.08, 0.15))), (n[0] + ru(-.3, .3), n[1] + ru(-.2, .4), n[2] + ru(-.3, .3)),
                     ru(0.42, 0.68) * (1 - 0.3 * k) * (1 if lod == 0 else 1.9), C_IVY, shade(IVY, 0.35), 0.1 + 0.15 * k)
            x += ru(-0.14, 0.14)
            y += step


def rock(m, c, r, col=None, squash=0.7, lod=0):
    """A broken boulder or rubble stone sitting on c."""
    col = col or stone_col()
    n = 6 if lod == 0 else 4
    turn = ru(0, 6)
    rings = []
    for h, k in ((-0.12, 0.85), (0.42 * squash, 1.0), (0.95 * squash, 0.55)):
        rings.append([(c[0] + math.cos(turn + 6.283 * i / n) * r * k * ru(0.72, 1.28), c[1] + h * r * 2 * ru(0.8, 1.15),
                       c[2] + math.sin(turn + 6.283 * i / n) * r * k * ru(0.72, 1.28)) for i in range(n)])
    m.loft(rings, col, caps=(False, True))


def rubble(m, c, spread, count, lod=0, size=0.26):
    for _ in range(count if lod == 0 else count // 3 if lod == 1 else 0):
        x, z = c[0] + ru(-spread, spread), c[2] + ru(-spread, spread) * 0.6
        rock(m, (x, c[1], z), ru(0.5, 1.25) * size, squash=ru(0.4, 0.8), lod=lod)


def fern(m, pos, size=0.8, lod=0, col=FERN):
    """A shuttlecock of arching fronds."""
    if lod > 1:
        return
    n = 7 if lod == 0 else 4
    turn = ru(0, 6)
    base = shade(col, 0.25)
    for i in range(n):
        a = turn + 6.283 * i / n + ru(-0.3, 0.3)
        d = (math.cos(a), 0, math.sin(a))
        s = (-d[2], 0, d[0])
        ln, rise = size * ru(0.75, 1.15), size * ru(0.5, 0.9)
        path = [(0.0, 0.0), (0.34, rise * 0.85), (0.68, rise), (1.0, rise * 0.55)]
        if lod:
            path = [path[0], path[2], path[3]]
        w = ln * 0.24
        for (t0, y0), (t1, y1) in zip(path, path[1:]):
            a0, a1 = add(pos, (d[0] * ln * t0, y0, d[2] * ln * t0)), add(pos, (d[0] * ln * t1, y1, d[2] * ln * t1))
            pts = [add(a0, mul(s, -w)), add(a1, mul(s, -w)), add(a1, mul(s, w)), add(a0, mul(s, w))]
            m.face(pts, base, "Leaf", None, [t0 * 0.5, t1 * 0.5, t1 * 0.5, t0 * 0.5], uvq(C_FERN, t0, 0.0, t1, 1.0))


def tuft(m, pos, size=0.5, lod=0):
    if lod:
        return
    col = shade(GRASS, 0.3)
    a = ru(0, 3)
    for k in range(3):
        aa = a + k * 1.05
        s = (math.cos(aa) * size * 0.6, 0, math.sin(aa) * size * 0.6)
        pts = [sub(pos, s), add(pos, s), add(add(pos, s), (0, size, 0)), add(sub(pos, s), (0, size, 0))]
        m.face(pts, col, "Leaf", None, [0, 0, 0.9, 0.9], uvq(C_GRASS))


def overgrow(m, spots, lod=0):
    """Ferns, grass and small stones in the corners: (x, y, z, size)."""
    for x, y, z, s in spots:
        fern(m, (x, y, z), s, lod)
        tuft(m, (x + ru(-.6, .6), y, z + ru(-.6, .6)), s * 0.55, lod)
        tuft(m, (x + ru(-.7, .7), y, z + ru(-.7, .7)), s * 0.4, lod)


def tree(m, base, height, lod=0, lean=(0.5, 0.3), crown=1.0):
    """A crooked broad-leaved tree."""
    bx, by, bz = base
    trunk = [(bx, by - 0.1, bz), (bx + lean[0] * 0.25, by + height * 0.2, bz - 0.15), (bx + lean[0] * 0.1, by + height * 0.42, bz + lean[1] * 0.5),
             (bx + lean[0] * 0.75, by + height * 0.62, bz + lean[1]), (bx + lean[0], by + height * 0.82, bz + lean[1] * 0.6)]
    rad = [height * k for k in (0.040, 0.028, 0.022, 0.015, 0.006)]
    m.limb(trunk, rad, shade(BARK), 7 if lod == 0 else 4)
    tips = [trunk[-1]]
    for i, (frm, ang, reach, rise) in enumerate(((2, 0.3, 0.30, 0.15), (2, 3.3, 0.27, 0.22), (3, 1.8, 0.24, 0.15), (3, 4.7, 0.25, 0.10),
                                                  (3, 5.8, 0.18, 0.22), (4, 2.6, 0.14, 0.12))):
        a = trunk[frm]
        d = (math.cos(ang) * reach * height, rise * height, math.sin(ang) * reach * height)
        tip = add(a, d)
        elbow = add(lerp(a, tip, 0.5), (ru(-.3, .3), -0.04 * height, ru(-.3, .3)))
        if lod < 2:
            m.limb([a, elbow, tip], [rad[frm] * 0.6, rad[frm] * 0.4, 0.02], shade(BARK), 4)
        tips += [tip, lerp(elbow, tip, 0.45)]
    count, size = ((18, 0.125), (8, 0.18), (3, 0.27), (1, 0.34))[lod]
    for t in tips:
        r = height * 0.11 * crown
        for _ in range(count if lod < 3 else 1):
            p = add(t, (ru(-r, r), ru(-r * 0.55, r * 0.75), ru(-r, r)))
            card(m, p, (ru(-1, 1), ru(-0.3, 1), ru(-1, 1)), height * size * ru(0.8, 1.2) * crown, C_LEAF, shade(LEAF, 0.4), 0.45)


def planks(m, x0, x1, y, z0, z1, along="x", col=GREY_WOOD, width=0.24, lod=0, thick=0.06):
    """Old boards, uneven; `along` is the way the boards run."""
    if lod:
        m.box(x0, x1, y - thick, y, z0, z1, col)
        return
    lo, hi = (z0, z1) if along == "x" else (x0, x1)
    u = lo
    while u < hi - 0.02:
        w = min(width * ru(0.8, 1.25), hi - u)
        dy = ru(-0.012, 0.012)
        if along == "x":
            m.box(x0 + ru(-.03, .03), x1 + ru(-.03, .03), y - thick + dy, y + dy, u + 0.008, u + w - 0.008, shade(col, 0.25), 0.008)
        else:
            m.box(u + 0.008, u + w - 0.008, y - thick + dy, y + dy, z0 + ru(-.03, .03), z1 + ru(-.03, .03), shade(col, 0.25), 0.008)
        u += w
