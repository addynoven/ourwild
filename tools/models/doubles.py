"""Faces of different colours lying in one plane, closer than 2 mm: the ones that flicker or show through.

    python3 tools/models/doubles.py                     every FBX in Assets/Wildbrush/Features/Scenery/Models/Resources/Models
    python3 tools/models/doubles.py Duck.fbx Owl.fbx    only these (names or paths)
    python3 tools/models/doubles.py --gap 2 --colour 0.03 --all-lods

Reads the FBX files directly (no Blender needed). Every mesh's faces are cut into triangles. A pair
is listed when two triangles of different colour (the corner colours, linear, averaged per triangle)
- do not share a vertex,
- look the same way (normals within 5 degrees of each other),
- have planes within --gap mm of each other on both sides,
- and their outlines overlap when laid over each other.
Two faces that look at each other (butted ends, a box standing on a board) are not listed: each hides
the other, so they never flicker.
Prints each pair with the file, mesh, both colours (sRGB hex), the place, the gap in mm and the angle.
Exit code 0 if no pair, 1 if there are pairs. Only the mesh's own vertices are read: the models
have their transforms applied (docs/adventure-models.md), so the numbers are in the model's metres.
"""
import argparse
import pathlib
import struct
import sys
import zlib

import numpy as np

MODELS = pathlib.Path(__file__).resolve().parents[2] / 'Assets/Wildbrush/Features/Scenery/Models/Resources/Models'
DEFAULT_GAP_MM = 2.0
DEFAULT_COLOUR = 0.03
COS_PARALLEL = np.cos(np.radians(5.0))


def read_nodes(b, at, end, wide):
    """The FBX node tree: [(name, props, kids)]. Arrays come as numpy arrays, strings as bytes."""
    out = []
    while at < end:
        if wide:
            e, n, length = struct.unpack_from('<QQQ', b, at); after = at + 24
        else:
            e, n, length = struct.unpack_from('<III', b, at); after = at + 12
        if e == 0:
            break
        ln = b[after]; name = b[after + 1:after + 1 + ln].decode(); p = after + 1 + ln
        props, q = [], p
        for _ in range(n):
            t = chr(b[q]); q += 1
            if t in 'YCIFDL':
                f = {'Y': '<h', 'C': '<b', 'I': '<i', 'F': '<f', 'D': '<d', 'L': '<q'}[t]
                props.append(struct.unpack_from(f, b, q)[0]); q += struct.calcsize(f)
            elif t in 'SR':
                k = struct.unpack_from('<I', b, q)[0]; props.append(b[q + 4:q + 4 + k]); q += 4 + k
            else:
                k, enc, c = struct.unpack_from('<III', b, q); d = b[q + 12:q + 12 + c]; q += 12 + c
                if enc:
                    d = zlib.decompress(d)
                props.append(np.frombuffer(d, {'d': '<f8', 'f': '<f4', 'i': '<i4', 'l': '<i8', 'b': 'i1'}[t]))
        kids = read_nodes(b, p + length, e, wide) if p + length < e else []
        out.append((name, props, kids))
        at = e
    return out


def meshes_of(path):
    """(mesh name, vertices (V,3), triangles (T,3), triangle colours (T,3) linear) for every geometry in the file."""
    b = open(path, 'rb').read()
    version = struct.unpack_from('<I', b, 23)[0]
    top = read_nodes(b, 27, len(b), version >= 7500)
    objects = [n for n in top if n[0] == 'Objects'][0][2]
    for geo in [n for n in objects if n[0] == 'Geometry']:
        name = geo[1][1].split(b'\0')[0].decode()
        kids = geo[2]
        child = {k[0]: k for k in kids}
        if 'Vertices' not in child or 'PolygonVertexIndex' not in child:
            continue
        verts = child['Vertices'][1][0].reshape(-1, 3)
        pvi = child['PolygonVertexIndex'][1][0].astype(np.int64)
        ends = np.where(pvi < 0)[0]
        starts = np.concatenate([[0], ends[:-1] + 1])
        corner_vertex = np.where(pvi < 0, -pvi - 1, pvi)
        tris, corners = [], []
        for s, e in zip(starts, ends):
            # fan triangulation of each polygon; the corner numbers are the positions in PolygonVertexIndex
            for k in range(1, e - s):
                tris.append((corner_vertex[s], corner_vertex[s + k], corner_vertex[s + k + 1]))
                corners.append((s, s + k, s + k + 1))
        if not tris:
            continue
        tris, corners = np.array(tris), np.array(corners)
        colours = colours_per_corner(child, corner_vertex)
        if colours is None:
            continue
        tri_col = np.mean([colours[c] for c in (corners[:, 0], corners[:, 1], corners[:, 2])], axis=0)
        yield name, verts, tris, tri_col


def colours_per_corner(child, corner_vertex):
    """The colour of each corner of the triangles (one value per polygon corner), or None for no colour layer."""
    layers = [k for k in child.values() if k[0] == 'LayerElementColor']
    if not layers:
        return None
    layer = layers[0][2]
    kids = {k[0]: k for k in layer}
    mapping = kids['MappingInformationType'][1][0].decode() if 'MappingInformationType' in kids else 'ByPolygonVertex'
    values = kids['Colors'][1][0].reshape(-1, 4)[:, :3]
    index = kids['ColorIndex'][1][0] if 'ColorIndex' in kids else np.arange(len(values))
    if mapping == 'ByPolygonVertex':
        return values[index]
    if mapping in ('ByVertice', 'ByVertex'):
        return values[index][corner_vertex]
    return None


def srgb_hex(c):
    c = np.clip(np.asarray(c, float), 0, 1)
    s = np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
    return ''.join(f'{round(x * 255):02x}' for x in s)


def triangle_geometry(verts, tris):
    a, b, c = verts[tris[:, 0]], verts[tris[:, 1]], verts[tris[:, 2]]
    n = np.cross(b - a, c - a)
    area2 = np.linalg.norm(n, axis=1)
    keep = area2 > 1e-12
    normal = np.zeros_like(n)
    normal[keep] = n[keep] / area2[keep, None]
    return a, b, c, normal, keep


def overlap2d(p, q, n):
    """Do the two triangles p and q (T,3,3 each, nearly in one plane with normal n (T,3)) overlap? Separating axes test."""
    # a basis of each plane: u along the first edge, v across it
    u = p[:, 1] - p[:, 0]
    u /= np.linalg.norm(u, axis=1, keepdims=True) + 1e-12
    v = np.cross(n, u)

    def proj(tri):
        rel = tri - p[:, :1]
        return np.stack([(rel * u[:, None]).sum(-1), (rel * v[:, None]).sum(-1)], -1)   # (T,3,2)

    P, Q = proj(p), proj(q)
    edges = np.concatenate([P[:, [1, 2, 0]] - P, Q[:, [1, 2, 0]] - Q], axis=1)          # (T,6,2)
    axes = np.stack([-edges[..., 1], edges[..., 0]], -1)
    axes /= np.linalg.norm(axes, axis=-1, keepdims=True) + 1e-12
    pp = np.einsum('tkd,tvd->tkv', axes, P)
    qq = np.einsum('tkd,tvd->tkv', axes, Q)
    separated = (pp.max(-1) < qq.min(-1) - 1e-7) | (qq.max(-1) < pp.min(-1) - 1e-7)
    return ~separated.any(-1)


def candidates(lo, hi, cell):
    """Every pair of boxes that reach into a common cell of a grid, each pair once, in blocks of a few
    million. No cells are built: two boxes share one exactly when their ranges of cell numbers meet on
    all three axes, so the boxes are sorted along one axis and swept."""
    first = np.floor(lo / cell).astype(np.int32)
    last = np.floor(hi / cell).astype(np.int32)
    best = None
    for axis in range(3):   # the axis on which the fewest boxes meet
        order = np.argsort(first[:, axis], kind='stable').astype(np.int32)
        after = np.searchsorted(first[order, axis], last[order, axis], side='right') - np.arange(len(order)) - 1
        if best is None or after.sum() < best[2].sum():
            best = (axis, order, after)
    axis, order, after = best
    y, z = [d for d in range(3) if d != axis]
    fy, ly, fz, lz = first[order, y], last[order, y], first[order, z], last[order, z]
    total = np.cumsum(after)
    begin = 0
    while begin < len(order):
        stop = max(begin + 1, int(np.searchsorted(total, total[begin] - after[begin] + 4_000_000, side='right')))
        n = after[begin:stop]
        left = np.repeat(np.arange(begin, stop, dtype=np.int32), n)
        right = left + 1 + (np.arange(len(left), dtype=np.int32) - np.repeat((np.cumsum(n) - n).astype(np.int32), n))
        meet = fy[left] <= ly[right]
        left, right = left[meet], right[meet]
        meet = (fy[right] <= ly[left]) & (fz[left] <= lz[right]) & (fz[right] <= lz[left])
        i, j = order[left[meet]], order[right[meet]]
        yield np.minimum(i, j), np.maximum(i, j)
        begin = stop


def find_pairs(verts, tris, tri_col, gap_m, colour_min):
    a, b, c, normal, keep = triangle_geometry(verts, tris)
    cen = (a + b + c) / 3
    idx = np.where(keep)[0]
    if len(idx) < 2:
        return []
    lo = np.minimum(np.minimum(a, b), c)[idx] - gap_m
    hi = np.maximum(np.maximum(a, b), c)[idx] + gap_m
    tri = np.stack([a, b, c], 1)
    found = []
    for i, j in candidates(lo, hi, 0.05):
        I, J = idx[i], idx[j]
        # the cheapest tests first; most pairs of a cell are not even nearly parallel
        ok = np.einsum('ij,ij->i', normal[I], normal[J]) >= COS_PARALLEL
        I, J = I[ok], J[ok]
        # the distance of each centre from the other's plane, on both sides
        gap_i = np.abs(np.einsum('ij,ij->i', cen[J] - a[I], normal[I]))
        gap_j = np.abs(np.einsum('ij,ij->i', cen[I] - a[J], normal[J]))
        ok = (gap_i < gap_m) & (gap_j < gap_m)
        I, J, gap_i, gap_j = I[ok], J[ok], gap_i[ok], gap_j[ok]
        ok = np.linalg.norm(tri_col[I] - tri_col[J], axis=1) >= colour_min
        # no shared vertex: neighbours of one surface are not doubles
        for x in range(3):
            for y in range(3):
                ok &= tris[I, x] != tris[J, y]
        I, J, gap_i, gap_j = I[ok], J[ok], gap_i[ok], gap_j[ok]
        if len(I) == 0:
            continue
        over = overlap2d(tri[I], tri[J], normal[I])
        I, J = I[over], J[over]
        angle = np.degrees(np.arccos(np.clip(np.einsum('ij,ij->i', normal[I], normal[J]), -1, 1)))
        gap = np.maximum(gap_i[over], gap_j[over])
        found += zip(I.tolist(), J.tolist(), angle.tolist(), gap.tolist())
    return sorted(found)


def main():
    ap = argparse.ArgumentParser(description='Faces of different colours in one plane, closer than --gap mm.')
    ap.add_argument('files', nargs='*', help='FBX files or names; default: every FBX in the models folder')
    ap.add_argument('--gap', type=float, default=DEFAULT_GAP_MM, help='mm (default 2)')
    ap.add_argument('--colour', type=float, default=DEFAULT_COLOUR, help='how far apart two colours must be (linear, default 0.03)')
    args = ap.parse_args()
    files = [pathlib.Path(f) if pathlib.Path(f).exists() else MODELS / f for f in args.files] or sorted(MODELS.glob('*.fbx'))
    total = 0
    for path in files:
        found = []
        for name, verts, tris, tri_col in meshes_of(path):
            for i, j, angle, gap in find_pairs(verts, tris, tri_col, args.gap / 1000, args.colour):
                ci = verts[tris[i]].mean(0); cj = verts[tris[j]].mean(0)
                found.append((name, tri_col[i], tri_col[j], (ci + cj) / 2, gap * 1000, angle))
        total += len(found)
        print(f'{path.name}: {len(found)} pair(s)')
        for name, ca, cb, at, gap, angle in found:
            print(f'   {name}: #{srgb_hex(ca)} / #{srgb_hex(cb)} at x {at[0]:.3f} y {at[1]:.3f} z {at[2]:.3f} m, '
                  f'gap {gap:.2f} mm, angle {angle:.1f} deg')
    print(f'{total} pair(s) in all')
    sys.exit(1 if total else 0)


if __name__ == '__main__':
    main()
