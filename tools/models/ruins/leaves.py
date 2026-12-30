"""Paints RuinsLeaves.png: ivy, fern frond, broad leaves, grass (2x2 cells of 256, flat shades).
RGB is only light and shade; the hue comes from the vertex colour. Cells, in UV space:
top left ivy, top right fern frond (stem from u=0 to u=1 at v=0.5), bottom left tree leaves, bottom right grass."""
import math
import random

import numpy as np

CELL = 256
DARK, MID, LIGHT = 0.52, 0.76, 1.0


def fill(img, pts, shade):
    """Even-odd fill of a polygon given in cell units (0..1, y up)."""
    p = np.array(pts) * CELL
    x0, y0 = np.maximum(np.floor(p.min(0)).astype(int), 2)
    x1, y1 = np.minimum(np.ceil(p.max(0)).astype(int) + 1, CELL - 2)
    if x1 <= x0 or y1 <= y0:
        return
    xs, ys = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
    inside = np.zeros(xs.shape, bool)
    for i in range(len(p)):
        ax, ay = p[i]
        bx, by = p[(i + 1) % len(p)]
        if ay == by:
            continue
        cross = (ay > ys) != (by > ys)
        inside ^= cross & (xs < (bx - ax) * (ys - ay) / (by - ay) + ax)
    img[y0:y1, x0:x1][inside] = (shade, shade, shade, 1.0)


def star(rng, c, a, r, shape):
    pts = []
    for ang, m in shape:
        pts.append((c[0] + math.cos(a + ang) * r * m * rng.uniform(0.88, 1.15), c[1] + math.sin(a + ang) * r * m * rng.uniform(0.88, 1.15)))
    return pts


IVY = [(0, 1.3), (0.6, 0.55), (1.25, 0.95), (2.0, 0.45), (2.7, 0.7), (3.14, 0.25), (3.6, 0.7), (4.3, 0.45), (5.03, 0.95), (5.7, 0.55)]
OVAL = [(0, 1.45), (0.7, 0.75), (1.57, 0.55), (2.5, 0.6), (3.14, 0.75), (3.8, 0.6), (4.71, 0.55), (5.6, 0.75)]


def clump(seed, shape, sizes, counts, reach):
    rng = random.Random(seed)
    img = np.zeros((CELL, CELL, 4), np.float32)
    for shade, size, count in zip((DARK, MID, LIGHT), sizes, counts):
        for _ in range(count):
            a, d = rng.uniform(0, 6.283), rng.uniform(0, 1) ** 0.6 * reach
            c = (0.5 + math.cos(a) * d, 0.5 + math.sin(a) * d + (0.06 if shade == LIGHT else 0))
            fill(img, star(rng, c, a + rng.uniform(-1, 1), size, shape), shade)
    return img


def frond(seed):
    rng = random.Random(seed)
    img = np.zeros((CELL, CELL, 4), np.float32)
    n = 13
    for i in range(n):
        u = 0.04 + 0.86 * i / n
        ln = 0.46 * math.sin(math.pi * min(0.93, u * 0.8 + 0.16))
        for side in (1, -1):
            tip = (u + 0.13 + rng.uniform(-.02, .03), 0.5 + side * ln * rng.uniform(0.8, 1.05))
            fill(img, [(u - 0.02, 0.5), (u + 0.01, 0.5 + side * ln * 0.45), tip, (u + 0.085, 0.5 + side * ln * 0.4), (u + 0.07, 0.5)],
                 MID if (i + (side > 0)) % 3 else LIGHT)
    fill(img, [(0.0, 0.47), (1.0, 0.5), (0.0, 0.53)], DARK)
    return img


def grass(seed):
    rng = random.Random(seed)
    img = np.zeros((CELL, CELL, 4), np.float32)
    for i in range(22):
        x = 0.5 + rng.uniform(-0.3, 0.3)
        tip = (x + (x - 0.5) * rng.uniform(0.3, 1.0) + rng.uniform(-.1, .1), rng.uniform(0.45, 0.97))
        mid = ((x + tip[0]) / 2 - (tip[0] - x) * 0.25, tip[1] * 0.6)
        fill(img, [(x - 0.035, 0.0), (mid[0] - 0.022, mid[1]), tip, (mid[0] + 0.018, mid[1]), (x + 0.035, 0.0)], (DARK, MID, LIGHT)[i % 3])
    return img


def atlas():
    """RGBA rows bottom-up, as Blender wants them."""
    out = np.zeros((CELL * 2, CELL * 2, 4), np.float32)
    out[CELL:, :CELL] = clump(3, IVY, (0.13, 0.11, 0.085), (16, 13, 9), 0.33)
    out[CELL:, CELL:] = frond(4)
    out[:CELL, :CELL] = clump(9, OVAL, (0.095, 0.08, 0.065), (34, 26, 16), 0.37)
    out[:CELL, CELL:] = grass(6)
    out[out[..., 3] == 0, :3] = MID
    return out
