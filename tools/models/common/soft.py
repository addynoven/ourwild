"""Smooth shading for the PC's finer models (tools/models/fine*)."""
import math

import bpy


def smooth(ob, angle=55.0):
    """Every face smooth; edges folded more than `angle` degrees stay crisp."""
    me = ob.data
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.set_sharp_from_angle(angle=math.radians(angle))
    me.update()
    return ob


def rounded(ob):
    """After a bevel: normals weighted by face size, so big planes stay flat and readable and the edges round."""
    smooth(ob, 80.0)
    mod = ob.modifiers.new("planes", "WEIGHTED_NORMAL")
    mod.mode = "FACE_AREA"
    mod.weight = 80
    mod.keep_sharp = True
    return ob


def count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def torn(tri, value, edge, emit, depth=7, inner=3.0):
    """Cuts a patch out of a triangle along value = 0, so its rim is a torn line and not a row of teeth.

    A corner is a tuple of Vectors (the first its position), all split and cut alike. `edge` is the longest a side
    may stay where the rim runs through. emit(corners, values) gets each kept polygon; values fall to 0 at the rim,
    so the caller can let the skin lie down onto what is under it. Away from the rim sides stay under edge * inner.
    """
    def mid(a, b, t):
        return tuple(x.lerp(y, t) for x, y in zip(a, b))

    values = [value(c) for c in tri]
    sides = [(tri[(i + 1) % 3][0] - tri[i][0]).length for i in range(3)]
    i = max(range(3), key=lambda j: sides[j])
    probe = values + [value(mid(tri[j], tri[(j + 1) % 3], 0.5)) for j in range(3)] + [value(mid(mid(tri[0], tri[1], 0.5), tri[2], 0.333))]
    mixed = min(probe) <= 0 < max(probe)
    if depth and (sides[i] > edge and mixed or sides[i] > edge * inner and max(probe) > 0):
        a, b, c = tri[i], tri[(i + 1) % 3], tri[(i + 2) % 3]
        m = mid(a, b, 0.5)
        torn((a, m, c), value, edge, emit, depth - 1, inner)
        torn((m, b, c), value, edge, emit, depth - 1, inner)
        return
    poly, kept = [], []
    for j in range(3):
        k = (j + 1) % 3
        if values[j] > 0:
            poly.append(tri[j])
            kept.append(values[j])
        if (values[j] > 0) != (values[k] > 0):
            poly.append(mid(tri[j], tri[k], values[j] / (values[j] - values[k])))
            kept.append(0.0)
    if len(poly) > 2:
        emit(poly, kept)
