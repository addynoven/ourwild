"""Paints TreesLeaves.png: four jagged clumps in flat shades (2x2 cells).

RGB is only light and shade; the hue comes from the vertex colour. Cells, in UV space:
  0 top left: pine bough, 1 top right: second pine bough, 2 bottom left: birch, 3 bottom right: larch.
A bough runs from u=0 (at the trunk) to u=1 (tip), its spine at v=0.5.
"""
import math
import random

import numpy as np

CELL = 512
DARK, MID, LIGHT = 0.50, 0.74, 1.0


def fill(img, pts, shade):
    """Even-odd fill of a polygon given in cell units (0..1, y up)."""
    p = np.array(pts) * CELL
    x0, y0 = np.maximum(np.floor(p.min(0)).astype(int), 4)
    x1, y1 = np.minimum(np.ceil(p.max(0)).astype(int) + 1, CELL - 4)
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


def blade(rng, start, angle, length, width, teeth=5, bend=0.0):
    """A torn, saw-edged lance: the outline every sprig is made of."""
    left, right = [], []
    for i in range(teeth + 1):
        t = i / (teeth + 1)
        a = angle + bend * t
        cx = start[0] + math.cos(a) * length * t
        cy = start[1] + math.sin(a) * length * t
        w = width * (1 - t) ** 0.6 * (0.45 + 0.55 * min(1.0, t * 3))
        nx, ny = -math.sin(a), math.cos(a)
        for side, out in ((1, left), (-1, right)):
            j = rng.uniform(0.75, 1.3)
            # notch, then a tooth that points forward
            out.append((cx + nx * w * 0.35 * side, cy + ny * w * 0.35 * side))
            fwd = length / (teeth + 1) * rng.uniform(0.7, 1.4)
            out.append((cx + nx * w * j * side + math.cos(a) * fwd,
                        cy + ny * w * j * side + math.sin(a) * fwd))
    a = angle + bend
    tip = (start[0] + math.cos(a) * length, start[1] + math.sin(a) * length)
    return left + [tip] + right[::-1]


def bough(seed):
    rng = random.Random(seed)
    img = np.zeros((CELL, CELL, 4), np.float32)
    sprigs = []
    n = 8
    for i in range(n):
        t = 0.02 + 0.80 * i / n
        for side in (1, -1):
            u = t + rng.uniform(-0.04, 0.05)
            reach = 0.46 * math.sin(math.pi * min(0.92, u * 0.8 + 0.18)) * rng.uniform(0.7, 1.08)
            ang = side * rng.uniform(0.75, 1.1)
            sprigs.append(((u, 0.5), ang, reach, reach * 0.27, -side * rng.uniform(0.15, 0.45)))
    sprigs.append(((0.55, 0.5), 0.0, 0.44, 0.13, 0.0))
    fill(img, blade(rng, (0.0, 0.5), 0.0, 0.92, 0.17, 9), DARK)
    for s, a, ln, w, b in sprigs:
        fill(img, blade(rng, s, a, ln, w * 1.25, 5, b), DARK)
    for s, a, ln, w, b in sprigs:
        start = (s[0] + math.cos(a) * ln * 0.25, s[1] + math.sin(a) * ln * 0.25)
        fill(img, blade(rng, start, a + b * 0.3, ln * 0.70, w * 0.75, 4, b * 0.8), MID)
    for s, a, ln, w, b in sprigs:
        if rng.random() < 0.75:
            start = (s[0] + math.cos(a + b * 0.5) * ln * 0.66, s[1] + math.sin(a + b * 0.5) * ln * 0.66)
            fill(img, blade(rng, start, a + b, ln * 0.34, w * 0.45, 3), LIGHT)
    fill(img, [(0, 0.482), (0.72, 0.497), (0.72, 0.503), (0, 0.518)], 0.38)
    return img


def leaf(rng, c, a, r):
    pts = []
    for k, m in enumerate((1.25, 0.55, 0.8, 0.5, 0.7, 0.5, 0.8, 0.55)):
        t = a + k * math.pi / 4
        pts.append((c[0] + math.cos(t) * r * m * rng.uniform(0.85, 1.2),
                    c[1] + math.sin(t) * r * m * rng.uniform(0.85, 1.2)))
    return pts


def birch(seed):
    rng = random.Random(seed)
    img = np.zeros((CELL, CELL, 4), np.float32)
    for shade, count, spread, size in ((DARK, 90, 1.0, 0.075), (MID, 70, 0.95, 0.062), (LIGHT, 38, 1.0, 0.048)):
        for _ in range(count):
            u = rng.uniform(0.08, 0.90)
            half = 0.40 * math.sin(math.pi * min(0.95, u * 0.85 + 0.1)) * spread
            v = 0.5 + rng.uniform(-half, half)
            if shade == LIGHT:  # light sits on the tips and the outer edge
                u = min(0.91, u + 0.12)
                v = 0.5 + math.copysign(rng.uniform(half * 0.45, half), v - 0.5)
            fill(img, leaf(rng, (u, v), rng.uniform(0, 6.3), size), shade)
    fill(img, [(0, 0.485), (0.7, 0.498), (0.7, 0.502), (0, 0.515)], 0.38)
    return img


def larch(seed):
    rng = random.Random(seed)
    img = np.zeros((CELL, CELL, 4), np.float32)
    fill(img, blade(rng, (0.0, 0.5), 0.0, 0.95, 0.09, 10), DARK)
    for i in range(13):
        u = 0.04 + 0.85 * i / 13
        for side in (1, -1):
            reach = 0.44 * math.sin(math.pi * min(0.92, u * 0.8 + 0.2)) * rng.uniform(0.55, 1.05)
            a = side * rng.uniform(0.8, 1.35)
            fill(img, blade(rng, (u, 0.5), a, reach, reach * 0.17, 6, -side * 0.35), DARK if i % 2 else MID)
            start = (u + math.cos(a) * reach * 0.45, 0.5 + math.sin(a) * reach * 0.45)
            fill(img, blade(rng, start, a - side * 0.3, reach * 0.52, reach * 0.11, 4), LIGHT if rng.random() < 0.45 else MID)
    return img


def atlas():
    """RGBA rows bottom-up, as Blender wants them."""
    out = np.zeros((CELL * 2, CELL * 2, 4), np.float32)
    out[CELL:, :CELL] = bough(11)
    out[CELL:, CELL:] = bough(27)
    out[:CELL, :CELL] = birch(5)
    out[:CELL, CELL:] = larch(8)
    out[out[..., 3] == 0, :3] = MID  # no dark fringe when the picture is scaled down
    return out


# (u0, v0, size) of each cell
CELLS = ((0.0, 0.5, 0.5), (0.5, 0.5, 0.5), (0.0, 0.0, 0.5), (0.5, 0.0, 0.5))
