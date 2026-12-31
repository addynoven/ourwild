"""Bird colours. They follow the form: colour belongs to a vertex and fades softly; the only hard
steps are feather edges, and those are edges of the mesh.

A place on a body is (t, a): t counts the profile rows from the tail to the face, a is the angle
round the body (0 = back, pi = breast or belly).
"""
import math

from mathutils import Vector

import kit
from kit import lin

SCALLOP = (0.0, 0.75, 1.0, 0.75)  # one rounded feather edge, four sides wide


def ss(x, a, b):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return tuple(p + (q - p) * t for p, q in zip(a, b))


def body(b, rows, sides, count, weight, colour, scallop=0.0):
    """The one closed body. colour(t, a, ring, side, lower) -> rgb; lower is None where no feather edge is.

    count: rings spread evenly, or a list of places t where a ring is wanted.
    With scallop, every ring is cut into rounded feather edges pointing to the tail, in staggered rows.
    Returns verts and faces.
    """
    cols = list(zip(*rows))
    n = len(rows)
    ts = count if isinstance(count, list) else [(n - 1) * i / (count - 1) for i in range(count)]
    count = len(ts)
    path = []
    for t in ts:
        f, z, w, h = (kit.catmull(c, t) for c in cols)
        path.append((kit.P(f, z), max(w, 0.0015), max(h, 0.0015)))
    angles = [2 * math.pi * s / sides for s in range(sides)]
    rings = []
    for r, (c, w, h) in enumerate(path):
        before, after = path[max(r - 1, 0)][0], path[min(r + 1, count - 1)][0]
        d = (after - before).normalized()
        up = d.cross(Vector((1, 0, 0))).normalized()
        ring = []
        for s, a in enumerate(angles):
            p = c + Vector((1, 0, 0)) * math.sin(a) * w + up * math.cos(a) * h
            if scallop and 0 < r < count - 1:
                deep = (c - before).length * scallop * ss(math.cos(a), -0.45, 0.15)
                p -= d * deep * SCALLOP[(s + 2 * (r % 2)) % 4]
            ring.append(p)
        rings.append(ring)
    first, last = path[0], path[-1]
    start = first[0] - (path[1][0] - first[0]).normalized() * min(first[1:]) * 0.6
    end = last[0] + (last[0] - path[-2][0]).normalized() * min(last[1:]) * 0.6
    verts, faces, tags = kit.bridge(rings, start, end)

    def corner(i, v):
        if v >= count * sides:
            at_end = v == len(verts) - 1
            return colour(ts[-1] if at_end else 0.0, 0.0 if not at_end else math.pi / 2, count - 1 if at_end else 0, 0, None)
        ring, side = divmod(v, sides)
        strip = tags[i][0]
        lower = ring == strip if scallop and 0 <= strip < count - 1 else None
        return colour(ts[ring], angles[side], ring, side, lower)

    b.add(verts, faces, None, weight, corner=corner)
    return verts, faces


def duck(t, a, ring, side, lower):
    up = math.cos(a)
    col = mix(lin("d6d2c8"), lin("aeaaa0"), ss(up, -0.7, 0.0))
    col = mix(col, lin("54473d"), ss(up, 0.3, 0.8))
    col = mix(lin("121216"), col, ss(t, 1.1, 1.9))                      # black rump
    col = mix(col, lin("5e2a16"), ss(t, 3.6, 4.4))                      # chestnut breast
    col = mix(col, lin("f2eee2"), ss(t, 5.35, 5.65))                    # collar
    green = mix(lin("0f7040"), lin("09492c"), ss(up, 0.2, 1.0))
    return mix(col, green, ss(t, 6.05, 6.3))


def robin(t, a, ring, side, lower):
    up = math.cos(a)
    edge = 0.1 + 0.42 * ss(t, 4.4, 5.6)                                 # the orange climbs higher on the face
    col = mix(lin("846a46"), lin("685032"), ss(up, 0.4, 1.0))
    col = mix(col, lin("8e969c"), (1 - ss(up, edge + 0.1, edge + 0.5)) * ss(t, 1.8, 3.0))
    col = mix(col, lin("e8641a"), (1 - ss(up, edge - 0.15, edge + 0.12)) * ss(t, 2.5, 3.3))
    return mix(col, lin("e9e3d4"), (1 - ss(up, -0.55, -0.05)) * (1 - ss(t, 2.4, 3.5)))


def owl(fine):
    def colour(t, a, ring, side, lower):
        up = math.cos(a)
        # back and crown: every feather row goes from shadow under the row above to a pale edge
        if lower is None:
            back = lin("70461f")
        else:
            back = lin("9a6c3c") if lower else lin("4a2a12")
        breast = mix(lin("d8b886"), lin("c49660"), ss(t, 2.0, 5.0))
        if fine and side % 3 == 0 and (ring + side // 3) % 3:
            breast = mix(breast, lin("5e3616"), 0.9 if (ring + side // 3) % 3 == 1 else 0.6)
        elif not fine:
            breast = mix(breast, lin("8a5a2c"), 0.2)
        front = (1 - ss(up, -0.55, 0.15)) * (1 - ss(t, 4.6, 5.6))
        return mix(back, breast, front)

    return colour


# shoulder panel colours: under the row above, the free edge of a row, the edge of the last row
COVERT = {"Owl": ("4e2c13", "a07240", "b48a54"), "Duck": ("6a584b", "8b7668", "8b7668"),
          "Songbird": ("54402a", "83663f", "d9b57c")}


def covert(b, root, tip, width, thick, normal, conform, weight, tones):
    """The shoulder panel: rows of rounded feather edges, one over the other, close to the body."""
    under, edge, last = (lin(c) for c in tones)
    d = tip - root
    n = (normal - d.normalized() * normal.dot(d.normalized())).normalized()
    side = n.cross(d.normalized())
    across = (0.5, 0.27, 0.0, -0.27, -0.5)
    deep = (0.0, 0.7, 1.0, 0.7, 0.0)
    lift = (0, 1, 1, 1, 2)
    rings = []
    for r, (t, w) in enumerate(((0.0, 0.6), (0.19, 0.95), (0.38, 1.0), (0.57, 0.92), (0.76, 0.72))):
        ring = []
        for u, dp, i in zip(across, deep, lift):
            p = root + d * (t + 0.13 * dp * (r > 0)) + side * width * w * u + n * thick * (1 - abs(u))
            ring.append(conform(p, i))
        ring.append(conform(root + d * t - n * thick * 0.6, 3))
        rings.append(ring)
    verts, faces, tags = kit.bridge(rings, conform(root - d * 0.06, 1), conform(root + d * 0.95, 1))
    size = len(rings[0])

    def corner(i, v):
        strip = tags[i][0]
        if strip < 0:
            return mix(under, edge, 0.3)
        if v >= len(rings) * size or v // size == len(rings) - 1:
            return last
        return under if v // size == strip else edge

    b.add(verts, faces, None, weight, corner=corner)
