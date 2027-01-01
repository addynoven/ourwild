"""The PC's finer friends (People/Fine, FINE=1): the same bones, movements and colours on a rounder, smooth surface."""
import math

import bmesh


def rounder(body, bulge=0.75):
    """Every edge is halved and the new point lifted onto the curve its two ends' normals describe. The old
    points stay, so that hands and fingers do not grow thinner; weights, colours and UVs are interpolated."""
    mesh = bmesh.new()
    mesh.from_mesh(body.data)
    mesh.normal_update()
    print("TRIS plain", sum(len(f.verts) - 2 for f in mesh.faces))
    lift = {}
    for edge in mesh.edges:
        a, b = edge.verts
        middle = (a.co + b.co) / 2
        off = sum(((v.co - middle).dot(v.normal) * v.normal for v in (a, b)), middle * 0) / 2
        longest = 0.18 * edge.calc_length()
        if off.length > longest:
            off *= longest / off.length
        lift[tuple(round(c, 6) for c in middle)] = off * bulge
    old = set(mesh.verts)
    bmesh.ops.subdivide_edges(mesh, edges=mesh.edges[:], cuts=1, use_grid_fill=True)
    for v in mesh.verts:
        if v not in old:
            off = lift.get(tuple(round(c, 6) for c in v.co))
            if off:
                v.co += off
    bmesh.ops.triangulate(mesh, faces=mesh.faces[:])
    mesh.to_mesh(body.data)
    mesh.free()
    body.data.update()


def smooth(body):
    """Soft shading all over; only real creases (a hem, a brim) stay sharp."""
    body.data.shade_smooth()
    body.data.set_sharp_from_angle(angle=math.radians(65))
