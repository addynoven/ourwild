"""The old, slow 4x4 of our own design: OldCar.fbx and its pictures.    tools/models/mac.sh car
Written in Unity space (x right, y up, z forward, metres, ground at y 0). Driver on the left."""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, *up, "common") for up in (("..",), ("..", ".."))]
import unstack

OUT = sys.argv[sys.argv.index("--") + 1]
rng = random.Random(41)

# linear colours: faded sage below, faded cream above, rust, dark inside
SAGE, CREAM = (0.085, 0.175, 0.155), (0.52, 0.45, 0.30)
RUST, RUST2 = (0.23, 0.062, 0.018), (0.12, 0.034, 0.014)
DARK, IRON, TYRE = (0.018, 0.020, 0.028), (0.075, 0.080, 0.095), (0.012, 0.012, 0.016)
RIM, CHROME, LAMP, RED = (0.40, 0.36, 0.26), (0.30, 0.32, 0.34), (0.85, 0.72, 0.38), (0.30, 0.018, 0.012)
LEATHER, LEATHER2, WOOD = (0.14, 0.062, 0.028), (0.19, 0.090, 0.040), (0.17, 0.095, 0.040)
TARP, GLASS = (0.16, 0.125, 0.055), (0.30, 0.45, 0.55)

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


class Part:
    """One object of the model: closed solids, each with one colour, a little unevenly lit from face to face."""

    def __init__(self, name, pivot=(0, 0, 0), tilt=0.0):
        self.name, self.pivot, self.tilt, self.solids = name, Vector(pivot), tilt, []

    def solid(self, points, faces, colour, mat="Solid", vary=0.07):
        self.solids.append(([Vector(p) for p in points], faces, colour, mat, vary))

    def loft(self, a, b, colour, **kw):
        """Two outlines of the same count, joined."""
        n = len(a)
        faces = [list(range(n)), list(range(n, 2 * n))]
        faces += [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
        self.solid(list(a) + list(b), faces, colour, **kw)

    def box(self, x0, x1, y0, y1, z0, z1, colour, **kw):
        self.loft([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)],
                  [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], colour, **kw)

    def side(self, x0, x1, outline, colour, **kw):
        """An outline of (z, y) seen from the side, as thick as x0..x1."""
        self.loft([(x0, y, z) for z, y in outline], [(x1, y, z) for z, y in outline], colour, **kw)

    def front(self, z0, z1, outline, colour, **kw):
        """An outline of (x, y) seen from the front, as deep as z0..z1."""
        self.loft([(x, y, z0) for x, y in outline], [(x, y, z1) for x, y in outline], colour, **kw)

    def rod(self, a, b, radius, colour, sides=6, **kw):
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        u = d.orthogonal().normalized()
        v = d.cross(u)
        ring = [(u * math.cos(t) + v * math.sin(t)) * radius for t in (math.tau * (i + 0.5) / sides for i in range(sides))]
        self.loft([a + r for r in ring], [b + r for r in ring], colour, **kw)

    def lathe(self, centre, axis, profile, sides, colour, **kw):
        """A closed profile of (along, radius) turned round an axis."""
        centre, axis = Vector(centre), Vector(axis).normalized()
        u = axis.orthogonal().normalized()
        v = axis.cross(u)
        n = len(profile)
        points = [centre + axis * along + (u * math.cos(t) + v * math.sin(t)) * r
                  for t in (math.tau * i / sides for i in range(sides)) for along, r in profile]
        faces = [[i * n + k, i * n + (k + 1) % n, (i + 1) % sides * n + (k + 1) % n, (i + 1) % sides * n + k]
                 for i in range(sides) for k in range(n)]
        self.solid(points, faces, colour, **kw)

    def patch(self, x, z, y, rz, ry, colour=RUST):
        """A jagged spot of rust standing 6 mm proud of a side wall at x (its sign says which side is out)."""
        out = math.copysign(0.006, x)
        outline = []
        for i in range(9):
            t, k = math.tau * i / 9, rng.uniform(0.45, 1.0)
            outline.append((z + math.cos(t) * rz * k, y + math.sin(t) * ry * k))
        self.side(x - out * 0.5, x + out, outline, colour, vary=0.12)

    def to_object(self, materials):
        turn = Matrix.Rotation(self.tilt, 3, "X")   # in Blender axes, the object's own rotation

        def bl(p):
            return Vector((-p.x, -p.z, p.y))

        me = bpy.data.meshes.new(self.name)
        bm = bmesh.new()
        colour_layer = bm.loops.layers.float_color.new("Col")
        order = [m for m in ("Solid", "Glass") if any(s[3] == m for s in self.solids)]
        for points, faces, colour, mat, vary in self.solids:
            vs = [bm.verts.new(turn.inverted() @ (bl(p) - bl(self.pivot))) for p in points]
            made = []
            for f in faces:
                face = bm.faces.new([vs[i] for i in f])
                face.material_index = order.index(mat)
                k = 1.0 + rng.uniform(-vary, vary)
                for loop in face.loops:
                    loop[colour_layer] = (colour[0] * k, colour[1] * k, colour[2] * k, 0.0)
                made.append(face)
            bmesh.ops.recalc_face_normals(bm, faces=made)
        bm.to_mesh(me)
        bm.free()
        for m in order:
            me.materials.append(materials[m])
        unstack.mesh(me)
        ob = bpy.data.objects.new(self.name, me)
        ob.location = bl(self.pivot)
        ob.rotation_euler = (self.tilt, 0, 0)
        bpy.context.collection.objects.link(ob)
        return ob


# ---------------------------------------------------------------- the car

WHEEL_R, WHEEL_X, FRONT_Z, BACK_Z = 0.40, 0.75, 1.16, -1.22


def wheel(name, x, z):
    p = Part(name, (x, WHEEL_R, z))
    c, s = (x, WHEEL_R, z), math.copysign(1, x)
    out = X * s
    p.lathe(c, out, [(-0.12, 0.25), (-0.13, 0.34), (-0.085, 0.385), (0.085, 0.385), (0.13, 0.34), (0.12, 0.25)], 16, TYRE)
    for i in range(16):   # knobs, so that one sees it turn
        t = math.tau * (i + 0.5) / 16
        d = Vector((0, math.cos(t), math.sin(t)))
        side = Vector((0, -math.sin(t), math.cos(t)))
        base, lean = Vector(c) + d * 0.372, 0.03 if i % 2 else -0.03
        ring = [base + X * (lean + a) + side * b for a, b in ((-0.075, -0.035), (0.075, -0.035), (0.075, 0.035), (-0.075, 0.035))]
        p.loft(ring, [q + d * 0.03 for q in ring], TYRE)
    p.lathe(c, out, [(-0.07, 0.05), (-0.07, 0.262), (0.095, 0.262), (0.095, 0.215), (0.055, 0.19), (0.055, 0.05)], 14, RIM)
    p.lathe(c, out, [(0.03, 0.02), (0.03, 0.095), (0.11, 0.095), (0.14, 0.05), (0.14, 0.02)], 8, RUST2)
    for i in range(5):
        t = math.tau * i / 5 + 0.3
        at = Vector(c) + Vector((0, math.cos(t), math.sin(t))) * 0.145
        p.rod(at + out * 0.045, at + out * 0.08, 0.022, IRON, sides=5)
    return p


def arch(p, z, s, colour):
    """A flat-topped mudguard over a wheel, on side s."""
    outer = [(z - 0.56, 0.62), (z - 0.38, 0.92), (z + 0.38, 0.92), (z + 0.56, 0.62)]
    inner = [(z - 0.49, 0.62), (z - 0.345, 0.855), (z + 0.345, 0.855), (z + 0.49, 0.62)]
    for i in range(3):
        p.side(s * 0.58, s * 0.915, [outer[i], outer[i + 1], inner[i + 1], inner[i]], colour)


def body():
    p = Part("Body")
    # frame, axles, floor
    for s in (-1, 1):
        p.box(s * 0.36, s * 0.48, 0.45, 0.60, -1.90, 1.74, DARK)
    for z in (FRONT_Z, BACK_Z):
        p.rod((-0.66, WHEEL_R, z), (0.66, WHEEL_R, z), 0.045, IRON)
        p.lathe((0, WHEEL_R, z), X, [(-0.13, 0.03), (-0.08, 0.13), (0.08, 0.13), (0.13, 0.03)], 8, IRON)
    p.box(-0.775, 0.775, 0.585, 0.65, -0.745, 0.80, DARK)
    p.box(-0.58, 0.58, 0.586, 0.649, -0.94, -0.74, DARK)
    # engine bay: walls, grille face, the engine under the hood
    for s in (-1, 1):
        p.side(s * 0.555, s * 0.615, [(0.80, 0.60), (1.73, 0.60), (1.73, 1.10), (0.80, 1.17)], SAGE)
        arch(p, FRONT_Z, s, SAGE)
        arch(p, BACK_Z, s, SAGE)
        p.box(s * 0.60, s * 0.90, 0.47, 0.53, -0.62, 0.62, IRON)   # running board
        for z in (-0.4, 0.4):
            p.box(s * 0.47, s * 0.62, 0.487, 0.517, z - 0.025, z + 0.025, DARK)
    p.box(-0.30, 0.30, 0.62, 0.95, 0.95, 1.52, IRON)
    p.box(-0.18, 0.18, 0.94, 1.02, 1.02, 1.45, RUST2)
    p.lathe((0.32, 0.93, 1.35), Y, [(-0.08, 0.02), (-0.08, 0.11), (0.08, 0.11), (0.08, 0.02)], 10, DARK)
    p.front(1.70, 1.775, [(-0.62, 0.60), (0.62, 0.60), (0.62, 1.08), (0.55, 1.125), (-0.55, 1.125), (-0.62, 1.08)], SAGE)
    p.box(-0.285, 0.285, 0.72, 1.06, 1.765, 1.79, DARK)
    for y in (0.775, 0.86, 0.945):   # three flat bars, the middle one gone rusty
        p.box(-0.26, 0.26, y, y + 0.04, 1.78, 1.805, RUST if y == 0.86 else CREAM)
    for s in (-1, 1):
        c = (s * 0.44, 0.93, 1.79)
        p.lathe(c, Z, [(-0.04, 0.02), (-0.04, 0.13), (0.03, 0.13), (0.045, 0.105), (0.01, 0.095), (0.01, 0.02)], 14, CHROME)
        p.lathe(c, Z, [(0.0, 0.001), (0.0, 0.098), (0.025, 0.092), (0.045, 0.05), (0.05, 0.001)], 14, LAMP, vary=0.03)
    # bumpers
    p.box(-0.86, 0.86, 0.47, 0.62, 1.78, 1.91, IRON)
    p.box(-0.82, 0.82, 0.47, 0.60, -2.06, -1.93, IRON)
    for s in (-1, 1):
        p.rod((s * 0.3, 0.55, 1.89), (s * 0.3, 0.55, 1.97), 0.035, RUST)
    # cowl, dashboard and the windscreen's frame
    p.box(-0.80, 0.80, 0.652, 1.20, 0.70, 0.80, SAGE)
    p.side(-0.775, 0.775, [(0.52, 1.14), (0.55, 1.215), (0.74, 1.245), (0.74, 0.98), (0.60, 0.98)], DARK)
    p.box(-0.75, 0.75, 1.085, 1.12, 0.516, 0.56, WOOD)
    for x, r in ((-0.44, 0.052), (-0.30, 0.052), (-0.19, 0.030)):   # dials, facing the driver
        face = Vector((x, 1.243, 0.60))
        normal = Vector((0, 0.75, -0.66)).normalized()
        p.lathe(face, normal, [(-0.05, 0.01), (-0.05, r + 0.012), (0.014, r + 0.012), (0.014, 0.01)], 12, CHROME)
        p.lathe(face, normal, [(0.0, 0.004), (0.0, r), (0.020, r), (0.020, 0.004)], 12, CREAM, vary=0.02)
        up = Vector((0, 0.66, 0.75))
        p.rod(face + normal * 0.027, face + normal * 0.027 + (up * 0.8 + X * rng.uniform(-0.6, 0.6)) * r, 0.005, RED, sides=4)
    for x in (0.02, 0.10, 0.18):
        p.rod((x, 1.04, 0.56), (x, 1.04, 0.50), 0.022, CHROME)
    p.box(0.30, 0.68, 1.00, 1.075, 0.525, 0.60, SAGE)   # glove box
    p.rod((0.45, 1.05, 0.52), (0.53, 1.05, 0.52), 0.012, CHROME, sides=5)
    p.rod((-0.36, 1.19, 0.40), (-0.36, 1.00, 0.73), 0.028, IRON)   # steering column
    for s in (-1, 1):
        p.loft(slant(s * 0.74, s * 0.815, 1.19, 0.70, 0.80), slant(s * 0.74, s * 0.815, 1.885, 0.60, 0.69), CREAM)
    p.box(-0.745, 0.745, 1.19, 1.265, 0.72, 0.79, CREAM)
    p.box(-0.745, 0.745, 1.815, 1.885, 0.60, 0.685, CREAM)
    p.loft(slant(-0.745, 0.745, 1.262, 0.750, 0.758), slant(-0.745, 0.745, 1.818, 0.652, 0.660), GLASS, mat="Glass", vary=0)
    for s in (-1, 1):   # wipers at rest
        p.rod((s * 0.45, 1.285, 0.775), (s * 0.08, 1.305, 0.772), 0.009, DARK, sides=4)
    p.rod((0, 1.815, 0.62), (0, 1.74, 0.60), 0.008, DARK, sides=4)
    p.box(-0.10, 0.10, 1.69, 1.75, 0.585, 0.615, DARK)   # mirror
    # cab behind the doors: low walls, pillar, side window, back wall
    for s in (-1, 1):
        p.side(s * 0.74, s * 0.80, [(-0.94, 0.86), (-0.76, 0.86), (-0.66, 0.66), (-0.225, 0.66), (-0.225, 1.25), (-0.94, 1.25)], SAGE)
        p.box(s * 0.742, s * 0.815, 1.251, 1.31, -0.945, -0.22, CREAM)
        p.box(s * 0.743, s * 0.798, 1.30, 1.88, -0.32, -0.222, CREAM)
        p.box(s * 0.743, s * 0.798, 1.30, 1.88, -0.945, -0.84, CREAM)
        p.box(s * 0.743, s * 0.798, 1.79, 1.885, -0.84, -0.32, CREAM)
        p.box(s * 0.764, s * 0.772, 1.30, 1.80, -0.85, -0.31, GLASS, mat="Glass", vary=0)
    p.box(-0.738, 0.738, 0.88, 1.33, -0.945, -0.885, SAGE)
    p.box(-0.738, -0.56, 1.32, 1.80, -0.937, -0.884, CREAM)
    p.box(0.56, 0.738, 1.32, 1.80, -0.937, -0.884, CREAM)
    p.box(-0.738, 0.738, 1.79, 1.874, -0.94, -0.882, CREAM)
    p.box(-0.57, 0.57, 1.32, 1.80, -0.918, -0.91, GLASS, mat="Glass", vary=0)
    # roof
    p.side(-0.835, 0.835, [(-0.99, 1.875), (0.70, 1.875), (0.66, 1.925), (0.50, 1.965), (-0.92, 1.965)], CREAM)
    # rack
    for s in (-1, 1):
        for z in (-0.86, -0.15, 0.46):
            p.box(s * 0.70 - 0.02, s * 0.70 + 0.02, 1.95, 2.07, z - 0.02, z + 0.02, DARK)
        p.rod((s * 0.70, 2.085, -0.95), (s * 0.70, 2.085, 0.55), 0.025, DARK)
    for z in (-0.92, -0.45, 0.04, 0.52):
        p.rod((-0.72, 2.068, z), (0.72, 2.068, z), 0.020, DARK)
    p.lathe((0.02, 2.19, -0.45), X, [(-0.56, 0.02), (-0.55, 0.095), (-0.2, 0.115), (0.25, 0.10), (0.55, 0.11), (0.56, 0.02)], 8, TARP, vary=0.12)
    for x in (-0.32, 0.34):
        p.lathe((x, 2.19, -0.45), X, [(-0.025, 0.09), (-0.025, 0.124), (0.025, 0.124), (0.025, 0.09)], 8, LEATHER)
    p.box(0.12, 0.54, 2.09, 2.22, 0.02, 0.40, RUST2)   # an old box
    p.box(0.11, 0.55, 2.215, 2.245, 0.01, 0.41, WOOD)
    # seats
    for x in (-0.36, 0.36):
        for z, back in ((0.0, -0.20), (-0.62, -0.79)):
            p.box(x - 0.24, x + 0.24, 0.648, 0.80, z - 0.16, z + 0.18, DARK)
            p.side(x - 0.26, x + 0.26, [(z - 0.19, 0.795), (z + 0.22, 0.81), (z + 0.21, 0.885), (z - 0.19, 0.90)], LEATHER)
            top = 1.42 if z == 0.0 else 1.34
            p.side(x - 0.245, x + 0.245, [(back, 0.86), (back + 0.10, 0.87), (back + 0.035, top), (back - 0.06, top - 0.01)], LEATHER2)
    p.rod((0.02, 0.64, 0.30), (0.05, 1.00, 0.24), 0.018, IRON)   # gear stick
    p.lathe((0.052, 1.02, 0.237), Y, [(-0.035, 0.01), (-0.02, 0.038), (0.02, 0.038), (0.035, 0.01)], 8, DARK)
    # open bed for logs
    p.box(-0.80, 0.80, 0.93, 0.99, -1.94, -0.95, IRON)
    for x in (-0.52, -0.26, 0.0, 0.26, 0.52):
        p.box(x - 0.045, x + 0.045, 0.984, 1.012, -1.87, -1.0, WOOD, vary=0.15)
    for s in (-1, 1):
        p.box(s * 0.74, s * 0.80, 0.95, 1.30, -1.935, -0.946, SAGE)
        p.box(s * 0.725, s * 0.82, 1.295, 1.345, -1.945, -0.95, IRON)
        for z in (-1.0, -1.89):
            p.box(s * 0.72, s * 0.79, 1.34, 1.56, z - 0.03, z + 0.03, IRON)   # stakes that hold logs
    p.box(-0.735, 0.735, 0.952, 1.27, -1.93, -1.87, SAGE)
    p.box(-0.737, 0.737, 1.265, 1.31, -1.942, -1.862, IRON)
    for s in (-1, 1):
        p.lathe((s * 0.66, 1.10, -1.945), -Z, [(-0.02, 0.01), (-0.02, 0.062), (0.015, 0.062), (0.03, 0.04), (0.035, 0.01)], 10, RED)
    p.box(-0.20, 0.20, 1.06, 1.17, -1.945, -1.925, CREAM)
    # exhaust
    p.rod((0.27, 0.46, -1.0), (0.56, 0.44, -1.55), 0.04, RUST2)
    p.rod((0.56, 0.44, -1.55), (0.60, 0.44, -2.12), 0.048, RUST)
    p.rod((0.60, 0.44, -2.12), (0.601, 0.44, -2.14), 0.032, DARK)
    # rust where water stands
    for s in (-1, 1):
        x = s * 0.80
        p.patch(x, -0.36, 0.73, 0.14, 0.085)
        p.patch(x, -0.50, 0.70, 0.08, 0.05, RUST2)
        p.patch(x, -0.86, 1.17, 0.07, 0.09)
        p.patch(x, -1.80, 1.05, 0.15, 0.09)
        p.patch(x, -1.05, 1.22, 0.09, 0.055, RUST2)
        p.patch(s * 0.915, FRONT_Z + 0.02, 0.885, 0.17, 0.026)
        p.patch(s * 0.615, 1.62, 1.0, 0.09, 0.07, RUST2)
    p.patch(-0.80, -1.35, 1.14, 0.12, 0.08)
    return p


def slant(x0, x1, y, z0, z1):
    return [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)]


def hood():
    p = Part("Hood", (0, 1.19, 0.80))   # hinged at the windscreen: turn about x, negative lifts the front
    p.loft([(-0.63, 1.175, 0.80), (0.63, 1.175, 0.80), (0.54, 1.235, 0.80), (-0.54, 1.235, 0.80)],
           [(-0.63, 1.105, 1.77), (0.63, 1.105, 1.77), (0.54, 1.155, 1.77), (-0.54, 1.155, 1.77)], SAGE)
    rise = lambda zz: 1.235 - (zz - 0.80) * 0.08 / 0.97   # the lid's own slope
    for x in (-0.24, 0.24):   # two pressed ribs
        a, b = 0.90, 1.66
        p.loft([(x - 0.045, rise(a) - 0.004, a), (x + 0.045, rise(a) - 0.004, a), (x + 0.025, rise(a) + 0.018, a), (x - 0.025, rise(a) + 0.018, a)],
               [(x - 0.045, rise(b) - 0.004, b), (x + 0.045, rise(b) - 0.004, b), (x + 0.025, rise(b) + 0.018, b), (x - 0.025, rise(b) + 0.018, b)], SAGE)
    for x, z, r in ((0.40, 1.52, 0.10), (-0.40, 1.04, 0.07), (0.05, 1.66, 0.06)):
        outline = [(x + math.cos(t) * r * k, z + math.sin(t) * r * k) for t, k in ((math.tau * i / 8, rng.uniform(0.5, 1)) for i in range(8))]
        p.loft([(a, rise(b) - 0.006, b) for a, b in outline], [(a, rise(b) + 0.006, b) for a, b in outline], RUST, vary=0.12)
    return p


def door(name, s):
    p = Part(name, (s * 0.80, 0.95, 0.695))   # hinged at the front edge: turn about y
    p.side(s * 0.745, s * 0.805, [(-0.215, 0.665), (0.62, 0.665), (0.695, 0.82), (0.695, 1.25), (-0.215, 1.25)], SAGE)
    p.box(s * 0.747, s * 0.822, 1.251, 1.305, -0.214, 0.694, CREAM)
    p.box(s * 0.752, s * 0.797, 1.30, 1.868, -0.213, -0.155, CREAM)
    p.loft(slant(s * 0.753, s * 0.796, 1.30, 0.635, 0.695), slant(s * 0.753, s * 0.796, 1.866, 0.535, 0.59), CREAM)
    p.box(s * 0.754, s * 0.795, 1.81, 1.865, -0.156, 0.56, CREAM)
    p.loft(slant(s * 0.768, s * 0.776, 1.30, -0.165, 0.645), slant(s * 0.768, s * 0.776, 1.82, -0.165, 0.55), GLASS, mat="Glass", vary=0)
    p.box(s * 0.80, s * 0.835, 1.13, 1.17, -0.15, -0.03, CHROME)   # handle
    p.box(s * 0.72, s * 0.75, 1.02, 1.07, 0.0, 0.30, LEATHER)   # arm rest
    p.rod((s * 0.79, 1.28, 0.64), (s * 0.93, 1.34, 0.62), 0.012, DARK, sides=4)
    p.box(s * 0.89, s * 0.975, 1.31, 1.45, 0.595, 0.645, DARK)   # wing mirror
    p.patch(s * 0.805, 0.14 + s * 0.12, 0.74, 0.19, 0.07)
    p.patch(s * 0.805, 0.56, 0.80, 0.06, 0.05, RUST2)
    return p


def steering():
    tilt = math.radians(30)
    centre = Vector((-0.36, 1.19, 0.40))
    # its own z is the column: turn it about local z
    p = Part("Steering", centre, tilt)
    axis = Vector((0, -math.sin(tilt), math.cos(tilt)))
    up = Vector((0, math.cos(tilt), math.sin(tilt)))
    p.lathe(centre, axis, [(-0.016, 0.175), (-0.016, 0.205), (0.016, 0.205), (0.016, 0.175)], 18, DARK, vary=0.03)
    for t in (math.radians(a) for a in (90, 270, 180)):   # two arms level, one down
        d = X * math.sin(t) + up * math.cos(t)
        p.rod(centre + d * 0.03, centre + d * 0.182, 0.014, IRON, sides=5)
    p.lathe(centre, axis, [(-0.035, 0.005), (-0.035, 0.040), (0.02, 0.048), (0.02, 0.005)], 10, RUST2)
    return p


EMPTIES = {
    "Seat0": (-0.36, 0.90, 0.02), "Seat1": (0.36, 0.90, 0.02), "Seat2": (-0.36, 0.90, -0.60), "Seat3": (0.36, 0.90, -0.60),
    "LampL": (-0.44, 0.93, 1.85), "LampR": (0.44, 0.93, 1.85), "Exhaust": (0.60, 0.44, -2.15),
}
PARTS = ["Body", "WheelFL", "WheelFR", "WheelRL", "WheelRR", "Steering", "Hood", "DoorL", "DoorR"]


# ---------------------------------------------------------------- file

def material(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    col = nt.nodes.new("ShaderNodeAttribute")
    col.attribute_name = "Col"
    b = nt.nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = 0.2 if name == "Glass" else 0.85
    b.inputs["Specular IOR Level"].default_value = 0.15
    nt.links.new(col.outputs["Color"], b.inputs["Base Color"])
    if name == "Glass":
        b.inputs["Alpha"].default_value = 0.22
        m.surface_render_method = "BLENDED"
        m.use_transparency_overlap = False
        m.use_backface_culling = True
    return m


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def build():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    materials = {n: material(n) for n in ("Solid", "Glass")}
    parts = [body()]
    for name, x, z in (("WheelFL", -1, FRONT_Z), ("WheelFR", 1, FRONT_Z), ("WheelRL", -1, BACK_Z), ("WheelRR", 1, BACK_Z)):
        parts.append(wheel(name, x * WHEEL_X, z))
    parts += [steering(), hood(), door("DoorL", -1), door("DoorR", 1)]
    obs = [p.to_object(materials) for p in parts]
    for name, (x, y, z) in EMPTIES.items():
        e = bpy.data.objects.new(name, None)
        e.location = (-x, -z, y)
        e.empty_display_size = 0.08
        bpy.context.collection.objects.link(e)
    return obs


def export():
    obs = build()
    for o in bpy.data.objects:
        o.select_set(True)
    want = {o.name: tris(o) for o in obs}
    total = sum(want.values())
    print("OLDCAR triangles", total, want)
    assert sorted(want) == sorted(PARTS), list(want)
    assert total < 9000, total
    path = os.path.join(OUT, "OldCar.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "EMPTY"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    bpy.ops.import_scene.fbx(filepath=path, colors_type="LINEAR")
    bpy.context.view_layer.update()
    got = {o.name.split(".")[0]: o for o in bpy.data.objects}
    assert sorted(got) == sorted(PARTS + list(EMPTIES)), list(got)
    for name, o in got.items():
        at = o.matrix_world.translation
        unity = [round(v, 3) for v in (-at.x, at.z, -at.y)]
        turned = [round(math.degrees(v), 1) for v in o.matrix_world.to_euler()]
        print("NODE %-9s at %s turned %s" % (name, unity, turned))
        if o.type == "MESH":
            assert tris(o) == want[name] and o.data.color_attributes.get("Col"), name
    pts = [o.matrix_world @ v.co for o in got.values() if o.type == "MESH" for v in o.data.vertices]
    print("SIZE x %.3f y %.3f..%.3f z %.3f..%.3f" % (max(p.x for p in pts) - min(p.x for p in pts),
          min(p.z for p in pts), max(p.z for p in pts), -max(p.y for p in pts), -min(p.y for p in pts)))


# ---------------------------------------------------------------- pictures

def shoot(name, eye, look, lens, w=1280, h=720):
    def bl(p):
        return Vector((-p[0], -p[2], p[1]))

    cam = bpy.data.cameras.new(name)
    cam.lens, cam.clip_start = lens, 0.02
    o = bpy.data.objects.new(name, cam)
    bpy.context.collection.objects.link(o)
    o.location = bl(eye)
    o.rotation_euler = (bl(look) - bl(eye)).to_track_quat("-Z", "Y").to_euler()
    sc = bpy.context.scene
    sc.camera = o
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.filepath = os.path.join(OUT, "preview-%s.png" % name)
    bpy.ops.render.render(write_still=True)


def pictures():
    build()
    sc = bpy.context.scene
    engines = [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("sky")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.36, 0.43, 0.60, 1)
    bg.inputs["Strength"].default_value = 0.95
    sc.world = world
    for towards, energy, colour in (((-0.55, 0.6, 0.6), 3.0, (1.0, 0.78, 0.55)), ((0.7, 0.35, -0.5), 1.3, (0.45, 0.62, 1.0))):
        light = bpy.data.lights.new("sun", "SUN")
        light.energy, light.color = energy, colour
        o = bpy.data.objects.new("sun", light)
        o.rotation_euler = Vector((-towards[0], -towards[2], towards[1])).normalized().to_track_quat("Z", "Y").to_euler()
        bpy.context.collection.objects.link(o)
    ground = bpy.data.meshes.new("ground")
    ground.from_pydata([(-60, -60, -0.01), (60, -60, -0.01), (60, 60, -0.01), (-60, 60, -0.01)], [], [[0, 1, 2, 3]])
    g = bpy.data.materials.new("ground")
    g.use_nodes = True
    g.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.045, 0.06, 0.045, 1)
    ground.materials.append(g)
    bpy.context.collection.objects.link(bpy.data.objects.new("ground", ground))
    mid = (0, 1.05, 0)
    shoot("front", (0, 1.5, 7.5), mid, 60)
    shoot("side", (-9.0, 1.5, 0), mid, 62)
    shoot("back", (0, 1.9, -7.5), mid, 60)
    shoot("threequarter", (-5.0, 2.7, 5.2), mid, 55)
    shoot("rear-threequarter", (4.6, 3.0, -5.2), mid, 55)
    shoot("far", (-20.0, 1.7, 22.0), mid, 30)
    shoot("driver", (-0.36, 1.62, -0.04), (-0.30, 1.32, 1.2), 17)
    shoot("driver-right", (-0.36, 1.62, -0.04), (0.6, 1.25, 0.8), 17)
    # the moving parts turned, to see where they hinge
    ob = bpy.data.objects
    ob["Hood"].rotation_euler.x = math.radians(-45)
    ob["DoorL"].rotation_euler.z = math.radians(-60)
    ob["DoorR"].rotation_euler.z = math.radians(60)
    for n in ("WheelFL", "WheelFR"):
        ob[n].rotation_euler.z = math.radians(25)
    shoot("open", (-4.6, 3.0, 4.8), mid, 52)


export()
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
for m in list(bpy.data.materials):
    bpy.data.materials.remove(m)
pictures()
