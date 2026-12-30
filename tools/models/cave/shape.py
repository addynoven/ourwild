"""The caves as one shape function: what is air and what is rock. The mesh (build.py) and the grid of floor and
ceiling heights (plan.py) both come from here, so that walking and seeing agree. Only numpy, no bpy.
Unity axes: x right, y up, z out of the cave; the threshold is z = 0 and the cave runs to -z and down."""
import json
import os

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
FRONT = 0.5      # the inside ends here, open to the outside
HOLE = dict(x0=-2.0, x1=2.0, z0=-7.5, z1=0.0)


def rand(i, j, k, seed):
    """A fixed random number in 0..1 for whole numbers i, j, k."""
    h = (np.asarray(i, np.int64) * 374761393 + np.asarray(j, np.int64) * 668265263 + np.asarray(k, np.int64) * 2147483647
         + seed * 1274126177) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    h = ((h ^ (h >> 16)) * 668265263) & 0xFFFFFFFF
    return (h ^ (h >> 15)) / 4294967296.0


def broken(x, y, z, cell, seed, flat=0.7):
    """Noise of broken planes, about -1..1: each nearest-point cell is one tilted face of rock."""
    shape = np.shape(x)
    x, y, z = (np.asarray(v, np.float32).ravel() for v in np.broadcast_arrays(x, y, z))
    if x.size == 0:
        return np.zeros(shape)
    p = np.stack([x / cell, y / (cell * flat), z / cell])
    low = np.floor(p).astype(np.int32)
    base = low.min(axis=1) - 1
    size = low.max(axis=1) + 2 - base
    if np.prod(size.astype(float)) > 4e7:
        raise ValueError("too far apart")
    i, j, k = np.meshgrid(*(np.arange(b, b + n) for b, n in zip(base, size)), indexing="ij")
    table = np.stack([rand(i, j, k, seed + n) for n in range(7)], axis=-1).reshape(-1, 7).astype(np.float32)
    at = low - base[:, None]
    stride = np.array([size[1] * size[2], size[2], 1])
    index, f = (at * stride[:, None]).sum(axis=0), p - low
    best, out = np.full(x.shape, 1e9, np.float32), np.zeros(x.shape, np.float32)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            for c in (-1, 0, 1):
                v = table[index + a * stride[0] + b * stride[1] + c]
                dx, dy, dz = f[0] - a - v[:, 0], f[1] - b - v[:, 1], f[2] - c - v[:, 2]
                d = dx * dx + dy * dy + dz * dz
                near = d < best
                best = np.where(near, d, best)
                out = np.where(near, (v[:, 3] - .5) * 1.3 + ((v[:, 4] - .5) * dx + (v[:, 5] - .5) * dy + (v[:, 6] - .5) * dz) * 1.4, out)
    return out.reshape(shape).astype(float)


def layers(y, seed, thick=0.62):
    """Beds of rock: each bed stands out or back by its own amount, -1..1, with a short slope between them."""
    t = y / thick + 0.35 * np.sin(y * 1.7 + seed)
    i = np.floor(t).astype(np.int64)
    f = np.clip((t - i - .72) / .28, 0, 1)
    a, b = rand(i, 0, 0, seed) * 2 - 1, rand(i + 1, 0, 0, seed) * 2 - 1
    return a + (b - a) * f


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


class Way:
    """A tunnel: points (x, z, floor, half width, height)."""
    def __init__(self, points, rough=1.0, part=1, arch=4.0):
        self.p, self.rough, self.part, self.arch = np.array(points, float), rough, part, arch

    def at(self, x, z):
        best = np.full(np.shape(x), 1e9)
        out = [np.zeros(np.shape(x)) for _ in range(3)]
        for a, b in zip(self.p, self.p[1:]):
            d = b[:2] - a[:2]
            t = np.clip(((x - a[0]) * d[0] + (z - a[1]) * d[1]) / (d @ d), 0, 1)
            w = a[3] + (b[3] - a[3]) * t
            s = np.hypot(x - a[0] - d[0] * t, z - a[1] - d[1] * t) - w
            near = s < best
            best = np.where(near, s, best)
            for o, v in zip(out, (a[2] + (b[2] - a[2]) * t, w, a[4] + (b[4] - a[4]) * t)):
                o[...] = np.where(near, v, o)
        return best, out[0], out[1], out[2]


class Hall:
    """A chamber: an uneven oval. `floor` is a height or a function of (x, z, s), s being minus the way to the wall."""
    def __init__(self, x, z, rx, rz, floor, height, turn=0.0, rough=1.0, part=2, wob=0.10, seed=1, arch=2.6):
        self.c, self.r, self.floor, self.height = (x, z), (rx, rz), floor, height
        self.turn, self.rough, self.part, self.wob, self.seed, self.arch = np.radians(turn), rough, part, wob, seed, arch

    def at(self, x, z):
        dx, dz = x - self.c[0], z - self.c[1]
        u = (dx * np.cos(self.turn) + dz * np.sin(self.turn)) / self.r[0]
        v = (-dx * np.sin(self.turn) + dz * np.cos(self.turn)) / self.r[1]
        a, r = np.arctan2(v, u), np.hypot(u, v)
        w = 1 + self.wob * (np.sin(3 * a + self.seed) + .6 * np.sin(5 * a + 2.1 * self.seed) + .4 * np.sin(8 * a + self.seed * 3.7))
        m = min(self.r)
        s = (r / w - 1) * m
        f = self.floor(x, z, s) if callable(self.floor) else np.full(np.shape(x), float(self.floor))
        return s, f, np.full(np.shape(x), float(m)), np.full(np.shape(x), float(self.height))


class Cave:
    def __init__(self, name, volumes, pillars=(), blocks=(), water=None, glows=(), spots=(), crack=None, fire=None, seed=1, shelves=()):
        self.stones = STONES[name]
        self.name, self.volumes, self.pillars, self.blocks = name, volumes, pillars, blocks
        self.water, self.glows, self.spots, self.crack, self.fire, self.seed, self.shelves = water, glows, spots, crack, fire, seed, shelves

    def ground(self, x, z):
        """Floor height, plan distance to the wall (negative inside), roughness and nearest part at (x, z)."""
        x, z = np.asarray(x, float), np.asarray(z, float)
        total, floor, rough = np.zeros(x.shape), np.zeros(x.shape), np.zeros(x.shape)
        s = np.full(x.shape, 1e9)
        part = np.zeros(x.shape, int)
        for v in self.volumes:
            si, fi, _, _ = v.at(x, z)
            w = np.exp(np.clip(-2.2 * si, -60, 30)) + 1e-30
            total, floor, rough = total + w, floor + w * fi, rough + w * v.rough
            near = si < s
            part, s = np.where(near, v.part, part), np.where(near, si, s)
        floor, rough = floor / total, rough / total
        zero = np.zeros(x.shape)
        floor = floor + 0.045 * broken(x, zero, z, 1.1, self.seed + 40)          # slabs one feels under the feet
        floor = floor + 0.20 * smooth(-0.8, 0.15, s) * np.minimum(1, rough)       # scree at the foot of the wall
        for px, pz, r, h in self.shelves:                                        # raised flat places
            floor = floor + h * smooth(r + .45, r - .45, np.hypot(x - px, z - pz))
        floor = np.where(z > -0.2, np.minimum(floor, 0.0) - 0.05 * smooth(-0.2, 0.4, z), floor)
        return floor, s, rough, part

    def rock(self, x, y, z):
        """Below 0 is air, above 0 is rock; roughly the distance to the wall in metres."""
        floor, _, rough, _ = self.ground(x, z)
        bed = layers(y + 0.10 * x + 0.06 * z, self.seed)
        n1 = broken(x, y, z, 1.9, self.seed + 1)
        n2 = broken(x, y, z, 0.8, self.seed + 11)
        push = rough * (0.32 * bed + 0.56 * n1 + 0.15 * n2)
        out = np.full(np.shape(x), 1e9)
        for v in self.volumes:
            s, _, w, h = v.at(x, z)
            s = s + push - 0.05
            edge = np.clip(1 + s / w, 0, 1.4)
            top = floor + h * (1 - edge ** v.arch) + 0.60 * push
            d = np.maximum(s, (y - top) * 0.75)
            k = np.clip(.5 + .5 * (out - d) / .5, 0, 1)
            out = out + (d - out) * k - .5 * k * (1 - k)
        for px, pz, r in self.pillars:
            t = np.clip((y - floor) / 4.0, 0, 1)
            out = np.maximum(out, r * (1 + .9 * (2 * t - 1) ** 2) + .5 * push - np.hypot(x - px, z - pz))
        out = np.maximum(out, np.where(z < -7.8, y + 1.62, -9))      # stays under the hill
        if self.crack:
            cx, cz, length, wide, turn, top = self.crack
            u = (x - cx) * np.cos(turn) + (z - cz) * np.sin(turn)
            v = -(x - cx) * np.sin(turn) + (z - cz) * np.cos(turn) + .25 * np.sin(u * 2.3) + .12 * np.sin(u * 5.1)
            gap = np.maximum(np.abs(u) - length, np.abs(v) - wide * (1 - .5 * np.abs(u) / length))
            out = np.minimum(out, np.maximum(gap, np.maximum(y - top, top - 3.5 - y)))
        return np.maximum(out, floor - y)

    def box(self):
        lo, hi = [1e9, 1e9, 1e9], [-1e9, 1e9, FRONT]
        for v in self.volumes:
            if isinstance(v, Way):
                xs, zs, r, ys = v.p[:, 0], v.p[:, 1], v.p[:, 3].max(), v.p[:, 2]
                a = (xs.min() - r, ys.min(), zs.min() - r, xs.max() + r)
            else:
                f = v.floor if not callable(v.floor) else v.low
                r = max(v.r) * 1.2
                a = (v.c[0] - r, f, v.c[1] - r, v.c[0] + r)
            lo = [min(lo[0], a[0] - 1), min(lo[1], a[1] - .8), min(lo[2], a[2] - 1)]
            hi[0] = max(hi[0], a[3] + 1)
        hi[1] = 3.4
        return lo, hi

    def mesh(self, step=0.25):
        """Surface nets over the whole cave: points (Unity axes) and four-sided faces that look into the air."""
        lo, hi = self.box()
        zs = np.arange(FRONT, lo[2], -step)[::-1]
        xs, ys = np.arange(lo[0], hi[0], step), np.arange(lo[1], hi[1], step)
        value = np.stack([self.rock(*np.meshgrid(xs, ys, [z], indexing="ij"))[:, :, 0] for z in zs], axis=2)
        value[value == 0] = 1e-6
        return nets(value, (xs[0], ys[0], zs[0]), step)

    def ceiling(self, x, z, floor):
        """First rock above the floor, or nan where one cannot even crouch."""
        x, z, floor = (np.asarray(a, float) for a in (x, z, floor))
        shape = x.shape
        x, z, floor = x.ravel(), z.ravel(), floor.ravel()
        top = np.full(x.shape, np.nan)
        near = np.nonzero(self.ground(x, z)[1] < 1.2)[0]            # the rest is rock for sure
        alive = near[self.rock(x[near], floor[near] + 0.25, z[near]) < 0]
        a = 0.25
        while len(alive) and a < 14:
            a += 0.12
            hit = self.rock(x[alive], floor[alive] + a, z[alive]) >= 0
            top[alive[hit]] = floor[alive[hit]] + a - 0.06
            alive = alive[~hit]
        return np.where(top - floor > 0.5, top, np.nan).reshape(shape)

    def blocked(self, x, z, more=0.0):
        """True where a fallen block or a standing stone is."""
        out = np.zeros(np.shape(x), bool)
        for bx, bz, r, *_ in self.blocks:
            out |= np.hypot(x - bx, z - bz) < r * 1.04 + more
        for sx, sz, h in self.stones:
            out |= np.hypot(x - sx, z - sz) < h * .2 + .1 + more
        if self.fire:
            out |= np.hypot(x - self.fire[0], z - self.fire[1]) < .5 + more
        return out

    def slope(self, p, e=0.15):
        """The direction out of the rock into the air at the points p (n, 3)."""
        p = np.asarray(p, float)
        g = np.stack([self.rock(*(p + e * np.eye(3)[i]).T) - self.rock(*(p - e * np.eye(3)[i]).T) for i in range(3)], axis=1)
        return -g / np.maximum(1e-6, np.linalg.norm(g, axis=1))[:, None]

    def lamp(self, glow):
        """Where the wall is that a glow hangs on: from the middle of its hall towards it. Gives (point, normal)."""
        x, y, z = glow[:3]
        c = min(((v.c if hasattr(v, "c") else tuple(min(v.p, key=lambda q: abs(q[1] - z))[:2])) for v in self.volumes),
                key=lambda c: np.hypot(c[0] - x, c[1] - z))
        t = np.linspace(0, 2.2, 160)
        line = np.stack([c[0] + (x - c[0]) * t, np.full(160, y), c[1] + (z - c[1]) * t], axis=1)
        inside = self.rock(*line.T) < 0
        first = int(np.argmax(inside))
        out = np.nonzero(~inside[first:])[0]
        p = line[first + out[0]] if len(out) else line[-1]
        return p, self.slope(p[None])[0]

    def lights(self):
        """The glows, moved to just in front of their wall: (x, y, z, colour, radius)."""
        out = []
        for g in self.glows:
            if g[3] in (DAY, AMBER):
                out.append((*g[:4], g[4] * 1.3))
            else:
                p, n = self.lamp(g)
                q = p + n * .45
                out.append((round(float(q[0]), 2), round(float(q[1]), 2), round(float(q[2]), 2), g[3], round(g[4] * 1.35, 1)))
        return out


def nets(value, origin, step):
    nx, ny, nz = value.shape
    solid = value > 0
    total, count = np.zeros((nx - 1, ny - 1, nz - 1, 3)), np.zeros((nx - 1, ny - 1, nz - 1))
    corner = [(a, b, c) for a in (0, 1) for b in (0, 1) for c in (0, 1)]
    cut = lambda arr, c: arr[c[0]:nx - 1 + c[0], c[1]:ny - 1 + c[1], c[2]:nz - 1 + c[2]]
    for p in corner:
        for axis in range(3):
            if p[axis]:
                continue
            q = tuple(1 if i == axis else p[i] for i in range(3))
            va, vb = cut(value, p), cut(value, q)
            cross = cut(solid, p) != cut(solid, q)
            t = np.where(cross, va / np.where(cross, va - vb, 1), 0)
            for i in range(3):
                total[..., i] += np.where(cross, p[i] + (t if i == axis else 0), 0)
            count += cross
    used = count > 0
    index = np.full(used.shape, -1, np.int64)
    index[used] = np.arange(used.sum())
    base = np.stack(np.nonzero(used), axis=1)
    points = (base + total[used] / count[used][:, None]) * step + np.array(origin)
    faces = []
    for axis in range(3):
        u, v = (axis + 1) % 3, (axis + 2) % 3
        a = [slice(None)] * 3
        b = [slice(None)] * 3
        a[axis], b[axis] = slice(0, -1), slice(1, None)
        change = solid[tuple(a)] != solid[tuple(b)]
        ids = np.stack(np.nonzero(change), axis=1)
        ids = ids[(ids[:, u] > 0) & (ids[:, v] > 0) & (ids[:, u] < value.shape[u] - 1) & (ids[:, v] < value.shape[v] - 1)]
        first = solid[tuple(ids.T)]
        quad = []
        for du, dv in ((1, 1), (0, 1), (0, 0), (1, 0)):
            j = ids.copy()
            j[:, u] -= du
            j[:, v] -= dv
            quad.append(index[tuple(j.T)])
        quad = np.stack(quad, axis=1)
        # The first corner is rock: the face looks along +axis, into the air.
        faces.append(np.where(first[:, None], quad, quad[:, ::-1]))
    return points, np.concatenate(faces)


def whole(points, faces):
    """Only what hangs together with the biggest piece: no crumbs in the air."""
    label = np.arange(len(points))
    while True:
        low = label[faces].min(axis=1)
        new = label.copy()
        np.minimum.at(new, faces.ravel(), np.repeat(low, faces.shape[1]))
        new = new[new]
        if (new == label).all():
            break
        label = new
    names, count = np.unique(label[faces[:, 0]], return_counts=True)
    faces = faces[label[faces[:, 0]] == names[np.argmax(count)]]
    used, index = np.unique(faces, return_inverse=True)
    return points[used], index.reshape(faces.shape)


# ---------------------------------------------------------------- the three caves

# standing drip stones: x, z, height
STONES = {"CaveSmall": [(1.4, -20.3, .8), (8.0, -15.9, 1.1), (.7, -15.0, .7), (8.6, -18.8, .6)], "CaveWater": [(-8.9, -29.8, 1.5), (-6.4, -39.0, 1.2), (12.4, -36.2, 1.9), (13.4, -31.8, 1.4), (4.2, -41.6, 1.1), (4.0, -24.2, 1.0)],
          "CaveDeep": [(-7.6, -24.2, 1.6), (-.4, -30.4, 1.2), (-4.5, -20.9, 1.1), (3.6, -24.4, .9), (-15.0, -39.6, 1.3), (-22.6, -32.6, 1.5), (-25.2, -37.0, .9)]}

TEAL, BLUE, VIOLET, AMBER, DAY = (0.10, 0.95, 0.75), (0.15, 0.55, 1.0), (0.62, 0.28, 1.0), (1.0, 0.50, 0.16), (0.55, 0.80, 1.0)


def small():
    way = Way([(0, 4, 0, 1.55, 2.6), (0, 0, 0, 1.55, 2.6), (0, -4, -2.0, 1.4, 2.4), (.5, -8, -4.0, 1.45, 2.5),
               (1.6, -10.6, -4.85, 1.3, 2.5), (3.0, -13, -5.4, 1.6, 2.7)], rough=.55, part=1)
    hall = Hall(4.2, -17, 5.6, 4.6, -5.6, 4.1, turn=12, part=2, seed=2)
    niche = Hall(-.7, -18.4, 2.6, 1.9, -5.6, 2.3, rough=.45, part=2, wob=.05)
    return Cave("CaveSmall", [way, hall, niche], pillars=[(6.6, -15.2, .5)],
                blocks=[(2.3, -19.6, .75, .8), (1.75, -18.75, .4, .4), (8.3, -17.6, .7, 1.0), (7.6, -18.5, .38, .35), (5.6, -13.3, .5, .6)],
                shelves=[(6.2, -19.4, 1.5, .34)],
                glows=[(8.9, -4.5, -19.3, TEAL, 5.0), (0.2, -4.9, -16.0, BLUE, 3.6), (-2.4, -5.2, -19.8, TEAL, 2.6)],
                spots=[("glow", 7.6, -19.9), ("glow", .9, -16.4), ("glow", -1.9, -18.4), ("crystal", 6.3, -20.0), ("iron", 7.7, -16.6),
                       ("find", -1.0, -18.9), ("find", 5.4, -19.2), ("rest", 3.6, -16.4)], seed=3)


WATER_Y = -10.8


def lake_floor(x, z, s):
    """A path along the western and northern wall, a bed that falls away, an island and stones to it."""
    a = np.arctan2(z + 33, x - 3)                                        # 0 = east, pi = west, -pi/2 = the far end
    turn = np.abs(np.arctan2(np.sin(a + 2.55), np.cos(a + 2.55)))        # far from the side with the path
    front = np.abs(np.arctan2(np.sin(a - 2.0), np.cos(a - 2.0)))
    wide = 3.1 * smooth(2.05, 1.45, np.minimum(turn, front * 1.25)) + .35 * np.sin(5 * a) - .2
    shelf = -10.3 - .40 * np.maximum(0, -s - wide)
    island = -10.35 - .48 * np.maximum(0, np.hypot((x - 5.4) / 1.15, z + 33.6) - 1.7 - .25 * np.sin(3 * a * 2))
    t = np.clip((x + 5.0) / 9.0, 0, 1)
    mid = -35.6 + 1.6 * t + .45 * np.sin(x * 1.4)
    stones = -10.62 - .48 * np.maximum(0, np.hypot(np.maximum(0, np.abs(x + .5) - 4.8), z - mid) - .62)
    return np.maximum(np.maximum(shelf, island), np.maximum(stones, -12.4))


def water():
    way = Way([(0, 4, 0, 1.6, 2.7), (0, 0, 0, 1.6, 2.7), (0, -4, -2.0, 1.45, 2.5), (-.8, -8, -4.0, 1.5, 2.45), (-2.7, -11.5, -5.5, 1.5, 2.8),
               (-3.8, -15, -7.1, 1.4, 2.7), (-3.3, -19, -8.75, 1.45, 2.6), (-2.2, -22, -9.9, 1.6, 2.7), (-1.6, -25, -10.3, 2.0, 3.2)], rough=.6, part=1)
    hall = Hall(3, -33, 13, 10, lake_floor, 8.6, part=2, seed=4, wob=.055, arch=2.4)
    hall.low = -12.5
    niche = Hall(-10.2, -35.6, 3.0, 2.3, -10.3, 2.9, rough=.5, part=2, wob=.05)
    return Cave("CaveWater", [way, hall, niche], pillars=[(-5.6, -28.6, .75), (-4.4, -39.2, .6)],
                blocks=[(-8.2, -31.2, .9, 1.2), (-7.4, -32.1, .45, .4), (0.6, -41.3, .8, .9), (6.6, -35.2, .6, .9), (-5.0, -17.2, .45, .5),
                        (2.4, -25.2, .8, 1.0), (12.3, -30.0, 1.5, 2.3), (10.2, -38.0, 1.2, 1.9), (13.6, -34.2, 1.0, 1.6)],
                water=dict(y=WATER_Y, x0=-10.5, x1=17.5, z0=-44, z1=-22),
                crack=(5.0, -33.0, 4.2, .75, .5, -1.75),
                glows=[(-9.6, -9.4, -34.0, TEAL, 6.0), (-11.8, -9.7, -37.2, TEAL, 4.0), (-1.4, -9.5, -42.0, BLUE, 6.0), (-5.3, -6.6, -14.2, BLUE, 3.6),
                       (5.0, -8.0, -33.0, DAY, 8.5), (14.8, -9.8, -30.5, VIOLET, 6.0), (5.8, -9.7, -24.4, TEAL, 4.5)],
                spots=[("glow", -8.7, -33.6), ("glow", -11.6, -36.9), ("glow", -1.6, -41.0), ("glow", 4.6, -25.3), ("crystal", 5.3, -34.4),
                       ("crystal", 2.6, -41.0), ("iron", -11.6, -35.8), ("iron", -6.8, -27.6), ("find", 5.9, -32.9), ("find", -10.6, -37.2),
                       ("rest", -5.2, -33.6)], seed=17)


def deep():
    way = Way([(0, 4, 0, 1.35, 2.5), (0, 0, 0, 1.35, 2.5), (0, -4, -2.0, 1.2, 2.35), (.5, -8, -4.0, 1.15, 2.4), (2.8, -11.5, -5.6, 1.15, 2.7),
               (3.4, -16, -7.3, 1.1, 2.5), (1.6, -19.6, -8.7, 1.25, 2.6), (0, -22, -9.3, 1.5, 3.0)], rough=.45, part=1)
    one = Hall(-2.2, -25.4, 6.6, 5.2, -9.5, 6.0, turn=-15, part=2, seed=6)
    pocket = Hall(4.6, -28.0, 2.2, 1.9, -9.5, 2.5, rough=.5, part=2, wob=.05)
    join = Way([(2.0, -26.5, -9.5, 1.2, 2.4), (4.4, -28.0, -9.5, 1.2, 2.4)], rough=.4, part=2)
    squeeze = Way([(-6.4, -28.2, -9.6, 1.1, 2.5), (-9.0, -29.8, -10.3, .85, 2.25), (-11.5, -30.4, -11.0, .8, 2.2), (-13.6, -32.0, -11.7, .95, 2.4),
                   (-15.6, -33.6, -12.1, 1.4, 2.8)], rough=.2, part=3)
    two = Hall(-19.6, -36.2, 6.4, 5.2, -12.2, 5.0, turn=20, part=4, seed=8)
    return Cave("CaveDeep", [way, one, pocket, join, squeeze, two], pillars=[(-3.6, -26.8, .7), (-21.8, -34.0, .6)],
                blocks=[(-6.0, -22.8, .9, 1.1), (-5.1, -22.2, .4, .4), (0.9, -29.3, .8, .9), (-17.0, -39.2, .9, 1.1), (-18.1, -39.9, .45, .45), (-24.6, -35.6, .8, .9)],
                shelves=[(-21.6, -38.4, 1.7, .36)],
                glows=[(-7.4, -8.3, -25.4, VIOLET, 6.0), (0.6, -8.6, -29.6, BLUE, 5.0), (5.6, -8.8, -28.8, TEAL, 3.5), (4.3, -6.4, -13.6, TEAL, 3.0),
                       (-3.0, -5.6, -21.8, VIOLET, 4.5), (-10.4, -9.4, -30.9, BLUE, 2.8), (-19.4, -11.2, -36.4, AMBER, 7.0), (-24.8, -11.2, -38.0, VIOLET, 4.0)],
                spots=[("crystal", -6.4, -25.6), ("crystal", -5.4, -27.2), ("crystal", -.6, -28.9), ("crystal", -23.6, -37.6), ("iron", 5.3, -28.2),
                       ("iron", 2.2, -23.6), ("glow", 4.9, -27.2), ("glow", -10.3, -30.1), ("glow", -16.4, -36.5), ("find", -21.9, -38.6),
                       ("find", 4.0, -28.9), ("rest", -18.2, -36.0)], fire=(-19.4, -36.4), seed=29)


CAVES = {"CaveSmall": small, "CaveWater": water, "CaveDeep": deep}
