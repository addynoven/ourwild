"""BedroomShell and Bedroom1..3. The room upstairs, x -3..3, z -7..-3.03, floor y 2.9, under the main roof."""
import math
from geo import Model, rng, shade, add, sub, mul, norm
from kit import *

F = 2.90
BACK = -7.0          # outer face of the gable
FRONT = -3.03        # where the main house begins
Z_ROOF = -7.35
Z_JOIN = -3.45       # the main roof's own overhang starts here
SIDE = 3.0
SKY = (1.10, 2.00, -5.60, -4.50)   # skylight: |x| from/to, z from/to
TRI = (1.70, 3.15, 4.78)           # gable window: half width, sill, apex
AZ = -6.83           # inner face of the gable
TUCK = -2.95         # side walls and ceiling run on into the main house's wall, so no slit is left


def ceil_y(x):
    return 4.95 - 0.30 * abs(x)


def tri_top(x):
    hw, y0, y1 = TRI
    return y1 - (y1 - y0) * abs(x) / hw if abs(x) < hw else y0


def strip(m, u0, u1, va0, va1, vb0, vb1, w0, w1, col, bev):
    """A piece of the gable from u0 to u1, its foot and head slanted."""
    if max(vb0 - va0, vb1 - va1) < 0.03:
        return
    c = {}
    for i, (u, lo, hi) in enumerate(((u0, va0, vb0), (u1, va1, vb1))):
        for j, v in enumerate((lo, max(hi, lo + 0.004))):
            for k, w in enumerate((w0, w1)):
                c[(i, j, k)] = (u, v, BACK + w)
    m.hexa(c, col, bev)


def gable(m, fine, bev):
    hw, sill, apex = TRI
    step = 0.21 if fine else 9
    pts = {-SIDE, SIDE, -hw, 0.0, hw}
    x = -SIDE + step
    while x < SIDE - step * 0.4:
        if all(abs(x - p) > step * 0.3 for p in pts):
            pts.add(round(x, 4))
        x += step
    pts = sorted(pts)
    for skin, (w0, w1, col) in enumerate(((0.0, 0.085, TIMBER), (0.085, 0.17, LIGHT))):
        if not fine:
            pts = [-SIDE, -hw, 0.0, hw, SIDE]
        for n, (a, b) in enumerate(zip(pts, pts[1:])):
            out = (0.0 if n % 2 else 0.022) if fine and skin == 0 else 0.0
            c = shade(col, (0.22 if skin == 0 else 0.10) if fine else 0)
            head = (ceil_y(a) + 0.03, ceil_y(b) + 0.03)
            if a >= -hw - 1e-3 and b <= hw + 1e-3:
                strip(m, a, b, F - 0.05, F - 0.05, sill, sill, w0 + out, w1, c, 0.0)
                strip(m, a, b, tri_top(a), tri_top(b), head[0], head[1], w0 + out, w1, c, 0.0)
            else:
                strip(m, a, b, F - 0.05, F - 0.05, head[0], head[1], w0 + out, w1, c, 0.0)
    zf = BACK + 0.09
    for w, zz in ((0.12, BACK - 0.02), (0.07, BACK + 0.19)):
        m.beam((-hw - 0.08, sill, zz + 0.02), (hw + 0.08, sill, zz + 0.02), 0.10, w, FRAME, bev)
        for s in (-1, 1):
            m.beam((s * (hw + 0.02), sill - 0.01, zz + 0.02), (0.0, apex + 0.02, zz + 0.02), 0.09, w, FRAME, bev)
    m.beam((0.0, sill, zf), (0.0, apex, zf), 0.06, 0.07, FRAME, bev)
    bar = 3.85
    reach = hw * (apex - bar) / (apex - sill)
    m.beam((-reach, bar, zf), (reach, bar, zf), 0.07, 0.05, FRAME, bev)
    if fine:
        for s in (-1, 1):
            m.beam((s * 0.78, sill, zf), (s * 0.42, bar + 0.01, zf), 0.05, 0.035, FRAME, bev)
    m.face([(-hw, sill, zf), (hw, sill, zf), (0.0, apex, zf)], GLASS, "Glass", (0, 4, -5))
    m.box(-hw - 0.14, hw + 0.14, sill - 0.09, sill - 0.04, BACK + 0.14, BACK + 0.34, WOOD, bev)  # inside sill


def side_walls(m, fine, bev):
    win = (-4.30, -3.60, 3.25, 3.80)
    for s in (-1, 1):
        def piece(z0, z1, v0, v1, w0, w1, col, b=bev):
            m.box(*sorted((s * (SIDE - w0), s * (SIDE - w1))), v0, v1, z0, z1, col, b if col in (FRAME, BEAM) else 0.0)
        step = 0.22 if fine else 9
        pts = sorted({BACK, TUCK, win[0], win[1], *[round(BACK + i * step, 3) for i in range(1, int((FRONT - BACK) / step))]})
        for n, (a, b) in enumerate(zip(pts, pts[1:])):
            out = 0.02 if fine and n % 2 else 0.0
            c = shade(TIMBER, 0.22 if fine else 0)
            hole = a >= win[0] - 1e-3 and b <= win[1] + 1e-3
            for v0, v1 in ((F - 0.05, win[2]), (win[3], 4.12)) if hole else ((F - 0.05, 4.12),):
                piece(a, b, v0, v1, out, 0.085, c)
        v = F
        while v < 4.12:
            vb = min(v + (0.22 if fine else 9), 4.14)
            c = shade(LIGHT, 0.12 if fine else 0)
            spans = [(BACK + 0.12, TUCK, v, vb)]
            if vb > win[2] - 0.03 and v < win[3] + 0.03:  # beside the window, and up to under its frame
                spans = [(BACK + 0.12, win[0], v, vb), (win[1], TUCK, v, vb)]
                if fine:
                    spans += [(win[0], win[1], v, win[2] - 0.03), (win[0], win[1], win[3] + 0.03, vb)]
            for a, b, lo, hi in spans:
                if hi - lo > 0.01:
                    piece(a, b, lo, hi, 0.085, 0.17, c)
            v = vb
        for z0, z1, v0, v1 in ((win[0] - 0.06, win[0], win[2], win[3]), (win[1], win[1] + 0.06, win[2], win[3]),
                               (win[0] - 0.1, win[1] + 0.1, win[3], win[3] + 0.07), (win[0] - 0.12, win[1] + 0.12, win[2] - 0.07, win[2]),
                               ((win[0] + win[1]) / 2 - 0.02, (win[0] + win[1]) / 2 + 0.02, win[2], win[3])):
            if fine or z1 - z0 > 0.7:
                piece(z0, z1, v0, v1, -0.03, 0.20, FRAME, bev)
        x = s * (SIDE - 0.09)
        m.face([(x, win[2], win[0]), (x, win[2], win[1]), (x, win[3], win[1]), (x, win[3], win[0])], GLASS, "Glass", (0, 3.5, -4))
        m.box(*sorted((s * 2.845, s * 3.04)), F - 0.05, 4.09, BACK - 0.02, BACK + 0.19, FRAME, bev)  # corner post
        for z in (-6.55, -5.0, -3.45) if fine else ():  # struts that carry the overhang
            m.beam((s * 3.0, F + 0.02, z), (s * 4.05, ceil_y(4.05) - 0.05, z), 0.09, 0.11, BEAM, bev)
            m.beam((s * 2.98, ceil_y(3.0) - 0.06, z), (s * 4.5, ceil_y(4.5) - 0.06, z), 0.09, 0.11, BEAM, bev)


def roof(m, fine, bev):
    sx0, sx1, sz0, sz1 = SKY
    for s in (-1, 1):
        def slab(x0, x1, z0, z1, lo, hi, col, b, skip=()):
            c = {(i, j, k): (s * x, ceil_y(x) + (lo, hi)[j], z) for i, x in enumerate((x0, x1)) for j in (0, 1) for k, z in enumerate((z0, z1))}
            m.hexa(c, col, b, skip=skip)
        # inside boards, with the hole for the skylight
        zs = [AZ - 0.06, sz0, sz1, TUCK]
        step = 0.29 if fine else 9
        rows = [round(AZ + i * step, 3) for i in range(1, int((FRONT - AZ) / step) + 1)]
        zs = sorted(set(zs) | {r for r in rows if all(abs(r - q) > 0.09 for q in zs)})
        for a, b in zip(zs, zs[1:]):
            col = shade(LIGHT, 0.11 if fine else 0)
            hole = a >= sz0 - 1e-3 and b <= sz1 + 1e-3
            for x0, x1 in ((0.0, sx0), (sx1, 2.90)) if hole else ((0.0, 2.90),):
                slab(x0, x1, a, b, 0.0, 0.06, col, 0.0)
        # covering
        for x0, x1, z0, z1 in ((0.0, sx0, Z_ROOF, Z_JOIN), (sx0, sx1, Z_ROOF, sz0), (sx0, sx1, sz1, Z_JOIN), (sx1, 4.65, Z_ROOF, Z_JOIN)):
            slab(x0, x1, z0, z1, 0.06, 0.23, ROOF, bev)
        # the skylight's shaft is lined with light planks, or one looks at the black inside of the roof
        for x0, x1, z0, z1 in ((sx0 - 0.01, sx0 + 0.02, sz0, sz1), (sx1 - 0.02, sx1 + 0.01, sz0, sz1),
                               (sx0, sx1, sz0 - 0.01, sz0 + 0.02), (sx0, sx1, sz1 - 0.02, sz1 + 0.01)) if fine else ():
            slab(x0, x1, z0, z1, 0.004, 0.235, shade(LIGHT, 0.1 if fine else 0), 0.0)
        # skylight: raised frame, pane, a bar
        for a, b in (((sx0, sz0), (sx1, sz0)), ((sx0, sz1), (sx1, sz1)), ((sx0, sz0), (sx0, sz1)), ((sx1, sz0), (sx1, sz1))):
            pa, pb = (s * a[0], ceil_y(a[0]), a[1]), (s * b[0], ceil_y(b[0]), b[1])
            if fine:
                m.beam(add(pa, (0, 0.02, 0)), add(pb, (0, 0.02, 0)), 0.07, 0.08, WOOD, bev * 0.5)
            m.beam(add(pa, (0, 0.27, 0)), add(pb, (0, 0.27, 0)), 0.09, 0.10, METAL, bev * 0.5)
        mid = (sx0 + sx1) / 2
        if fine:
            m.beam((s * mid, ceil_y(mid) + 0.25, sz0), (s * mid, ceil_y(mid) + 0.25, sz1), 0.035, 0.04, METAL, 0.0)
        m.face([(s * x, ceil_y(x) + 0.24, z) for x, z in ((sx0, sz0), (sx1, sz0), (sx1, sz1), (sx0, sz1))], GLASS, "Glass", (s * 1.5, 0, -5))
        if fine:  # standing seams, as on the main roof
            z = Z_ROOF + 0.22
            while z < Z_JOIN - 0.1:
                if sz0 - 0.08 < z < sz1 + 0.08:
                    for x0, x1 in ((0.02, sx0 - 0.08), (sx1 + 0.08, 4.63)):
                        m.beam((s * x0, ceil_y(x0) + 0.25, z), (s * x1, ceil_y(x1) + 0.25, z), 0.045, 0.05, METAL, 0.0)
                else:
                    m.beam((s * 0.02, ceil_y(0) + 0.25, z), (s * 4.63, ceil_y(4.63) + 0.25, z), 0.045, 0.05, METAL, 0.0)
                z += 0.52 + rng.uniform(-0.01, 0.01)
        m.beam((0.0, ceil_y(0) + 0.13, Z_ROOF - 0.02), (s * 4.67, ceil_y(4.67) + 0.13, Z_ROOF - 0.02), 0.06, 0.25, METAL, bev)
        tip = (-s * 0.34, ceil_y(0) + 0.50, Z_ROOF - 0.05 - 0.012 * s)
        m.beam((s * 0.02, ceil_y(0) + 0.20, tip[2]), tip, 0.05, 0.13, METAL, bev)
        m.face([(tip[0] + s * 0.05, tip[1] + 0.04, tip[2]), (tip[0] - s * 0.04, tip[1] - 0.06, tip[2]), (tip[0] - s * 0.15, tip[1] + 0.13, tip[2])],
               METAL, "Solid", (0, 4, 0))
        for x in (0.12, 2.3, 3.86):  # purlins carrying the gable overhang
            m.beam((s * x, ceil_y(x) - 0.03, Z_ROOF + 0.06), (s * x, ceil_y(x) - 0.03, BACK + 0.02), 0.10, 0.16, BEAM, bev)
        if fine:  # a flat lath over the edge of the main roof's barge board, which peeps through the ceiling
            m.beam((0.0, ceil_y(0) - 0.01, -3.47), (s * 2.86, ceil_y(2.86) - 0.01, -3.47), 0.09, 0.025, LIGHT, 0.0)
        for x in (0.75, 2.3) if fine else ():  # beams one sees inside
            m.beam((s * x, ceil_y(x) - 0.045, AZ), (s * x, ceil_y(x) - 0.045, FRONT - 0.01), 0.10, 0.11, BEAM, bev)
        for z in (-6.40, -3.85) if fine else ():  # rafters
            m.beam((s * 0.02, ceil_y(0.02) - 0.02, z), (s * 2.83, ceil_y(2.83) - 0.02, z), 0.11, 0.06, BEAM, bev)
        gx, gy = 4.72, ceil_y(4.65) + 0.05
        for dx, dy, w, h in ((-0.055, 0.03, 0.02, 0.09), (0.0, -0.02, 0.12, 0.02), (0.055, 0.03, 0.02, 0.09)):
            x = s * gx + s * dx
            if fine or w > 0.1:
                m.box(x - w / 2, x + w / 2, gy + dy - h / 2, gy + dy + h / 2, Z_ROOF, Z_JOIN, METAL, 0.0)
    m.box(-0.11, 0.11, ceil_y(0) - 0.19, ceil_y(0) - 0.01, AZ, FRONT, BEAM, bev)
    m.box(-0.16, 0.16, ceil_y(0) + 0.20, ceil_y(0) + 0.29, Z_ROOF - 0.04, Z_JOIN, METAL, bev)
    for z in (-6.40, -3.85) if fine else ():  # collar ties, above the heads
        m.beam((-0.95, 4.64, z), (0.95, 4.64, z), 0.10, 0.09, BEAM, bev)


def build_shell(lod=0):
    reset(31)
    m = Model("BedroomShell")
    fine = lod == 0
    bev = 0.012 if fine else 0.0
    gable(m, fine, bev)
    side_walls(m, fine, bev)
    roof(m, fine, bev)
    xs = [-2.83 + i * (5.66 / 26) for i in range(27)] if fine else [-2.83, 2.83]
    for a, b in zip(xs, xs[1:]):
        m.box(a, b, F - 0.05, F, AZ, FRONT, shade(FLOOR, 0.16 if fine else 0), 0.0, skip=((1, 0),))
    m.box(-0.45, 0.45, F - 0.05, F - 0.002, FRONT, -2.80, FLOOR, 0.0)  # through the main gable
    # door frame in the main house's gable
    for s in (-1, 1):
        m.box(*sorted((s * 0.45, s * 0.54)), F, 4.75, -3.09, -3.02, FRAME, bev)
    m.box(-0.62, 0.62, 4.73, 4.80, -3.10, -3.02, FRAME, bev)
    return m


# ---------------------------------------------------------------- things to stand in it

def rug(m, cx, cz, rx, rz, cols, fine, y=F, fringe=True, sides=11):
    """A woven rug with a frayed, not quite round edge."""
    a0 = rng.uniform(0, 1)
    wob = [rng.uniform(0.9, 1.08) for _ in range(sides)]
    for li, col in enumerate(cols):
        k = 1.0 - li * 0.2
        ring = [(cx + rx * k * wob[i] * math.copysign(abs(math.cos(a0 + i * 6.283 / sides)) ** 0.6, math.cos(a0 + i * 6.283 / sides)),
                 cz + rz * k * wob[i] * math.copysign(abs(math.sin(a0 + i * 6.283 / sides)) ** 0.6, math.sin(a0 + i * 6.283 / sides)))
                for i in range(sides)]
        prism(m, ring, y, y + 0.012 + li * 0.003, col, bottom=False)
        if li == 0 and fine and fringe:
            for i, p in enumerate(ring):
                q = ring[(i + 1) % sides]
                for t in (0.2, 0.45, 0.7, 0.95):
                    x, z = p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t
                    d = norm((x - cx, 0, z - cz))
                    s = (-d[2] * 0.025, 0, d[0] * 0.025)
                    out = rng.uniform(0.05, 0.11)
                    m.face([(x - s[0], y + 0.008, z - s[2]), (x + d[0] * out, y + 0.003, z + d[2] * out), (x + s[0], y + 0.008, z + s[2])],
                           CREAM, "Solid", (x, y - 1, z))


def quilt(m, x0, x1, z0, z1, top, cols, fine, hang=0.2, wave=0.012):
    """A patchwork cover draped over a mattress: squares of colour, a ragged hem hanging at the sides."""
    nx, nz = (4, 7) if fine else (2, 2)
    us = [x0 - 0.025] + [x0 + (x1 - x0) * i / nx for i in range(nx + 1)] + [x1 + 0.025]
    zs = [z0 + (z1 - z0) * k / nz for k in range(nz + 1)]
    grid = []
    for i, u in enumerate(us):
        edge = i in (0, len(us) - 1)
        row = []
        for k, z in enumerate(zs):
            y = top - hang + rng.uniform(-0.04, 0.04) if edge else top + rng.uniform(-wave, wave) + (0.02 if 0 < i - 1 < nx else 0)
            row.append((u, y, z + (rng.uniform(-0.015, 0.015) if fine else 0)))
        grid.append(row)
    pick = [[shade(cols[(i * 2 + k * 3 + (i * k) % 2) % len(cols)], 0.12) for k in range(nz)] for i in range(len(us) - 1)]
    sheet(m, grid, lambda i, k: pick[i][k], thick=0.008)


def pillow_at(m, x, y, z, w, col, fine, yaw=0.0):
    m.pillow((x, y, z), (w, 0.14, 0.34), col, yaw=yaw, tilt=0.18, n=4 if fine else 2, lump=0.008)


def bed_simple(m, name, cx, z0, z1, col, fine, bev):
    """Second-hand: crooked posts, rough planks, a thin mattress and a rumpled blanket."""
    x0, x1 = cx - 0.45, cx + 0.45
    m.begin()
    for x in (x0 + 0.04, x1 - 0.04):
        for z, h in ((z0 + 0.04, 0.82), (z1 - 0.04, 0.48)):
            log(m, x, z, F, F + h + rng.uniform(-0.03, 0.05), 0.05, BARK, 5, knots=fine)
    for x in (x0 + 0.03, x1 - 0.03):
        m.beam((x, F + 0.22, z0 + 0.05), (x, F + 0.215, z1 - 0.05), 0.05, 0.13, BEAM, bev)
    for z in (z0 + 0.04, z1 - 0.04):
        m.beam((x0, F + 0.23, z), (x1, F + 0.22, z), 0.05, 0.11, BEAM, bev)
    for i, y in enumerate((0.48, 0.66)):
        m.obox((cx, F + y, z0 + 0.045), (0.84, 0.13, 0.035), shade(WOOD, 0.25), rng.uniform(-0.02, 0.02), bev)
    m.box(x0 + 0.05, x1 - 0.05, F + 0.26, F + 0.38, z0 + 0.06, z1 - 0.06, (0.40, 0.35, 0.26), 0.045)
    quilt(m, x0 + 0.05, x1 - 0.05, z0 + 0.62, z1 - 0.07, F + 0.405, (col,), fine, hang=0.15, wave=0.03)
    if fine:  # the folded-back edge
        m.pillow((cx, F + 0.43, z0 + 0.66), (0.86, 0.07, 0.20), (0.40, 0.35, 0.26), yaw=0.07, n=4)
    pillow_at(m, cx + 0.03, F + 0.45, z0 + 0.3, 0.52, CREAM, fine, 0.16)
    block(name, m.end())


def bed_made(m, name, cx, z0, z1, cols, accent, fine, bev):
    """Well made: turned posts with pointed caps, a cut headboard, a patchwork quilt."""
    x0, x1 = cx - 0.41, cx + 0.41
    m.begin()
    for x in (x0 + 0.04, x1 - 0.04):
        for z, h in ((z0 + 0.04, 0.95), (z1 - 0.04, 0.56)):
            m.box(x - 0.04, x + 0.04, F, F + h, z - 0.04, z + 0.04, BEAM, bev)
            tip = (x, F + h + 0.11, z)
            q = [(x - 0.05, F + h, z - 0.05), (x + 0.05, F + h, z - 0.05), (x + 0.05, F + h, z + 0.05), (x - 0.05, F + h, z + 0.05)]
            for i in range(4):
                m.face([q[i], q[(i + 1) % 4], tip], WOOD, "Solid", (x, F + h, z))
            m.face(q, WOOD, "Solid", (x, F + h + 1, z))
    for x in (x0 + 0.03, x1 - 0.03):
        m.box(x - 0.028, x + 0.028, F + 0.14, F + 0.30, z0 + 0.06, z1 - 0.06, WOOD, bev)
    m.box(x0 + 0.06, x1 - 0.06, F + 0.14, F + 0.30, z1 - 0.07, z1 - 0.02, WOOD, bev)
    # headboard: boards cut into a peak like a little roof
    n = 5
    w = (x1 - x0 - 0.14) / n
    for i in range(n):
        a = x0 + 0.07 + i * w
        h = (0.66, 0.77, 0.90, 0.77, 0.66)[i]
        c = shade(WOOD, 0.2)
        front = [(a + 0.004, F + 0.2), (a + w - 0.004, F + 0.2), (a + w - 0.004, F + h - 0.04), (a + w / 2, F + h + 0.03), (a + 0.004, F + h - 0.04)]
        for k, p in enumerate(front):
            q = front[(k + 1) % len(front)]
            m.face([(p[0], p[1], z0 + 0.03), (q[0], q[1], z0 + 0.03), (q[0], q[1], z0 + 0.07), (p[0], p[1], z0 + 0.07)], c, "Solid", (a + w / 2, F + 0.5, z0 + 0.05))
        for zz, out in ((z0 + 0.03, -1), (z0 + 0.07, 1)):
            m.face([(p[0], p[1], zz) for p in front], c, "Solid", (a + w / 2, F + 0.5, zz - out))
    m.box(x0 + 0.05, x1 - 0.05, F + 0.27, F + 0.43, z0 + 0.07, z1 - 0.07, CREAM, 0.05)
    quilt(m, x0 + 0.05, x1 - 0.05, z0 + 0.52, z1 - 0.06, F + 0.455, cols, fine, hang=0.2)
    m.box(x0 + 0.02, x1 - 0.02, F + 0.43, F + 0.485, z0 + 0.46, z0 + 0.58, CREAM, 0.022)
    pillow_at(m, cx, F + 0.50, z0 + 0.26, 0.56, CREAM, fine, rng.uniform(-0.08, 0.08))
    if fine:
        pillow_at(m, cx + 0.05, F + 0.56, z0 + 0.34, 0.30, accent, fine, 0.35)
    block(name, m.end())


def stool(m, x, z, h, fine):
    for i in range(3):
        a = 0.5 + i * 2.094
        m.beam((x + math.cos(a) * 0.19, F, z + math.sin(a) * 0.19), (x + math.cos(a) * 0.09, F + h - 0.03, z + math.sin(a) * 0.09), 0.045, 0.045, BARK, 0.008 if fine else 0)
    ring = [(x + 0.18 * rng.uniform(0.85, 1.12) * math.cos(i * 0.898), z + 0.18 * rng.uniform(0.85, 1.12) * math.sin(i * 0.898)) for i in range(7)]
    prism(m, ring, F + h - 0.045, F + h, WOOD)


def candle(m, x, y, z, fine):
    m.lathe((x, y, z), [(0.075, 0.0), (0.085, 0.018)], METAL, 7 if fine else 5)
    m.lathe((x, y + 0.018, z), [(0.028, 0.0), (0.024, 0.13)], CREAM, 6, wob=0.12)
    m.box(x - 0.004, x + 0.004, y + 0.148, y + 0.165, z - 0.004, z + 0.004, METAL, 0)
    gem(m, x, y + 0.205, z, 0.022, 0.085, (1.0, 0.55, 0.12))
    lamp("candle", (x, y + 0.22, z))


def crate_open(m, x, z, fine, bev):
    m.begin()
    for y in (0.06, 0.19, 0.32):
        for s in (-1, 1):
            m.obox((x, F + y, z + s * 0.19), (0.56, 0.10, 0.025), shade(BEAM, 0.25), 0.04, bev)
            m.obox((x + s * 0.27, F + y, z), (0.025, 0.10, 0.36), shade(BEAM, 0.25), 0.04, bev)
    for dx in (-0.27, 0.27):
        for dz in (-0.19, 0.19):
            m.box(x + dx - 0.02, x + dx + 0.02, F, F + 0.39, z + dz - 0.02, z + dz + 0.02, FRAME, 0.006)
    m.pillow((x, F + 0.36, z), (0.46, 0.14, 0.32), RUST, yaw=0.2, n=3)
    block("crate", m.end())


def step1(m, fine, bev):
    bed_simple(m, "bed_left", -1.90, -6.72, -4.80, BLUE_D, fine, bev)
    bed_simple(m, "bed_right", 1.90, -6.72, -4.80, RUST, fine, bev)
    rug(m, 0.0, -5.1, 0.78, 1.05, (RUST, CREAM, BLUE_D), fine)
    m.begin()
    stool(m, -0.95, -6.45, 0.46, fine)
    candle(m, -0.95, F + 0.46, -6.45, fine)
    block("stool", m.end())
    crate_open(m, 2.35, -3.55, fine, bev)
    # a coat on a nail and a pair of boots
    for dx, col in ((0.0, BARK), (0.2, BARK)):
        m.obox((-1.5 + dx, F + 0.05, -3.35), (0.11, 0.09, 0.24), col, 0.2 + dx, 0.03)
        m.obox((-1.5 + dx, F + 0.17, -3.29), (0.11, 0.17, 0.11), col, 0.2 + dx, 0.025)
    for x in (-2.05, -1.75):
        m.box(x - 0.012, x + 0.012, F + 1.05, F + 1.08, -3.12, -3.03, METAL, 0)
    curtain(m, -2.25, -1.6, -3.14, F + 1.07, F + 0.22, BLUE_D, 6, True, -1, fine)


def wardrobe(m, x0, x1, z0, z1, fine, bev):
    m.begin()
    cx = (x0 + x1) / 2
    for x in (x0 + 0.05, x1 - 0.05):
        for z in (z0 + 0.05, z1 - 0.05):
            m.beam((x, F, z), (x + (0.02 if x < cx else -0.02), F + 0.11, z), 0.05, 0.05, FRAME, 0.008)
    m.box(x0, x1, F + 0.10, F + 1.22, z0 + 0.03, z1, BEAM, bev)
    for a, b in ((x0 + 0.04, cx - 0.008), (cx + 0.008, x1 - 0.04)):
        m.box(a, b, F + 0.38, F + 1.16, z0, z0 + 0.03, shade(WOOD, 0.1), bev)
        m.box(a + 0.07, b - 0.07, F + 0.46, F + 1.08, z0 - 0.012, z0, shade(WOOD, 0.18), bev)
    m.box(x0 + 0.04, x1 - 0.04, F + 0.14, F + 0.34, z0, z0 + 0.03, shade(WOOD, 0.1), bev)
    for x, y in ((cx - 0.05, 0.75), (cx + 0.05, 0.75), (cx, 0.24)):
        gem(m, x, F + y, z0 - 0.03, 0.022, 0.05, STEEL, "Solid")
    # crown: a shallow gable
    for s in (-1, 1):
        m.beam((cx, F + 1.36, (z0 + z1) / 2), (cx + s * (x1 - x0) * 0.58, F + 1.23, (z0 + z1) / 2), z1 - z0 + 0.08, 0.045, FRAME, bev)
    m.face([(x0, F + 1.22, z0 + 0.03), (x1, F + 1.22, z0 + 0.03), (cx, F + 1.34, z0 + 0.03)], WOOD, "Solid", (cx, F + 1, z1))
    block("wardrobe", m.end())


def night_table(m, name, x, z, fine, bev):
    m.begin()
    for dx in (-0.11, 0.11):
        for dz in (-0.13, 0.13):
            m.beam((x + dx * 1.15, F, z + dz * 1.15), (x + dx, F + 0.70, z + dz), 0.035, 0.035, FRAME, 0.006 if fine else 0)
    m.box(x - 0.16, x + 0.16, F + 0.69, F + 0.735, z - 0.17, z + 0.17, WOOD, bev)
    m.box(x - 0.12, x + 0.12, F + 0.2, F + 0.22, z - 0.13, z + 0.13, BEAM, 0.006 if fine else 0)
    books(m, x, F + 0.22, z, 2)
    m.lathe((x, F + 0.735, z), [(0.06, 0.0), (0.03, 0.05), (0.014, 0.17)], BLUE, 7 if fine else 5)
    shade_lamp(m, x, F + 0.89, z, 0.16, CREAM, name, fine)
    block(name, m.end())


def window_curtains(m, fine, col):
    z = AZ + 0.20
    for s in (-1, 1):
        a, b = sorted((s * 1.50, s * 2.12))
        curtain(m, a, b, z, 4.26, F + 0.36, col, 7, s < 0, 1, fine)
        m.beam((s * 1.45, 4.29, z), (s * 2.18, 4.27, z), 0.03, 0.03, METAL, 0.0)


def step2(m, fine, bev):
    quilts = (((BLUE, CREAM, BLUE_D, ORANGE), ORANGE), ((RUST, CREAM, ORANGE, BLUE_D), BLUE),
              ((GREEN, CREAM, BLUE_D, RUST), ORANGE), ((ORANGE, BLUE_D, CREAM, BLUE), RUST))
    for i, x in enumerate((-2.40, -1.22, 1.22, 2.40)):
        cols, accent = quilts[i]
        bed_made(m, "bed_%d" % (i + 1), x, -6.66, -4.72, cols, accent, fine, bev)
    night_table(m, "lamp_left", -1.81, -6.52, fine, bev)
    night_table(m, "lamp_right", 1.81, -6.52, fine, bev)
    rug(m, 0.0, -4.9, 0.68, 1.35, (BLUE_D, ORANGE, CREAM), fine)
    wardrobe(m, -1.85, -0.85, -3.46, -3.05, fine, bev)
    window_curtains(m, fine, ORANGE)
    # a bench with folded blankets and a mirror
    m.begin()
    for x in (0.95, 1.75):
        m.box(x - 0.035, x + 0.035, F, F + 0.34, -3.45, -3.10, FRAME, bev)
    m.box(0.85, 1.85, F + 0.34, F + 0.40, -3.48, -3.08, WOOD, bev)
    for i, col in enumerate((BLUE, CREAM, RUST)):
        m.obox((1.18 + i * 0.015, F + 0.435 + i * 0.065, -3.28), (0.44 - i * 0.03, 0.065, 0.30), col, i * 0.07 - 0.05, 0.028)
    block("bench", m.end())
    leaves_pot(m, 1.66, F + 0.40, -3.28, 0.07, 14, 0.19, 0.24, fine, BLUE)


def box_bed(m, s, fine, bev):
    """A sleeping cabin for two: drawers below, carved front with curtains, its own light."""
    name = "box_left" if s < 0 else "box_right"
    xin, xout = 1.45, 2.80        # distances from the middle
    z0, z1 = -6.74, -4.55

    def bx(a, b):
        return sorted((s * a, s * b))
    m.begin()
    m.box(*bx(xin + 0.03, xout), F, F + 0.36, z0, z1, BEAM, bev)
    mid = (z0 + z1) / 2
    for a, b in ((z0 + 0.09, mid - 0.03), (mid + 0.03, z1 - 0.09)):  # drawers
        m.box(*bx(xin, xin + 0.03), F + 0.07, F + 0.30, a, b, shade(WOOD, 0.12), bev)
        for z in ((a + b) / 2 - 0.12, (a + b) / 2 + 0.12):
            gem(m, s * (xin - 0.02), F + 0.19, z, 0.022, 0.05, STEEL, "Solid")
    m.box(*bx(xin, xout), F + 0.36, F + 0.41, z0, z1, WOOD, bev)
    m.box(*bx(xin + 0.09, xout - 0.03), F + 0.41, F + 0.50, z0 + 0.09, z1 - 0.09, CREAM, 0.04)
    cols = (BLUE, CREAM, BLUE_D, ORANGE, BLUE) if s < 0 else (RUST, CREAM, ORANGE, BLUE_D, RUST)
    a, b = bx(xin + 0.12, xout - 0.05)
    quilt(m, a, b, z0 + 0.62, z1 - 0.10, F + 0.52, cols, fine, hang=0.10, wave=0.025)
    for x in (1.80, 2.45):
        pillow_at(m, s * x, F + 0.57, z0 + 0.34, 0.54, CREAM, fine, rng.uniform(-0.12, 0.12))
    pillow_at(m, s * 2.15, F + 0.62, z0 + 0.22, 0.34, ORANGE if s < 0 else BLUE, fine, 0.3 * s)
    # posts, end walls with a board cut to the roof, back ledge
    top_in, top_out = F + 1.36, F + 1.12
    for z in (z0, z1):
        m.box(*bx(xin - 0.01, xin + 0.09), F, top_in, z - 0.05, z + 0.05, FRAME, bev)
        m.box(*bx(xout - 0.06, xout + 0.02), F, top_out, z - 0.05, z + 0.05, FRAME, bev)
        m.beam((s * xin, top_in, z), (s * (xout + 0.02), top_out, z), 0.11, 0.07, FRAME, bev)
    for z in (z0,):  # head wall of boards
        for i in range(6):
            a = xin + 0.09 + i * 0.208
            h = top_in - (a - xin) * 0.17 - 0.04
            m.box(*bx(a, a + 0.202), F + 0.41, h, z - 0.02, z + 0.025, shade(WOOD, 0.2), bev * 0.5)
    for i in range(4):  # foot wall, low
        a = xin + 0.09 + i * 0.312
        m.box(*bx(a, a + 0.305), F + 0.41, F + 0.78, z1 - 0.025, z1 + 0.02, shade(WOOD, 0.2), bev * 0.5)
    # the front: head beam and a scalloped valance
    m.box(*bx(xin - 0.04, xin + 0.11), top_in - 0.03, top_in + 0.07, z0 - 0.08, z1 + 0.08, BEAM, bev)
    count = 8
    w = (z1 - z0 - 0.1) / count
    for i in range(count):
        a = z0 + 0.05 + i * w
        drop = 0.12 + (0.07 if i in (0, count - 1) else 0.0) + (i % 2) * 0.015
        x = s * (xin + 0.005)
        pts = [(x, top_in - 0.02, a), (x, top_in - 0.02, a + w), (x, top_in - drop * 0.55, a + w * 0.93),
               (x, top_in - drop, a + w * 0.5), (x, top_in - drop * 0.55, a + w * 0.07)]
        c = shade(ORANGE if s < 0 else BLUE, 0.2)
        m.face(pts, c, "Solid", (x + 1, F + 1, a))
        m.face([(p[0] + s * 0.012, p[1], p[2]) for p in pts], c, "Solid", (x - 1, F + 1, a))
    # curtains drawn to both ends (they hang in the z-y plane)
    col = ORANGE if s < 0 else BLUE
    for edge, far in ((z0 + 0.06, z0 + 0.52), (z1 - 0.06, z1 - 0.46)):
        n = 7 if fine else 3
        grid = []
        for r, (y, pinch) in enumerate(((top_in - 0.08, 1.0), (F + 0.86, 0.55), (F + 0.66, 0.42), (F + 0.40, 0.75))):
            grid.append([(s * (xin + 0.05 + (0.04 if k % 2 else -0.01)), y + (rng.uniform(-0.025, 0.025) if r == 3 else 0),
                          edge + (far - edge) * pinch * k / n) for k in range(n + 1)])
        tones = [shade(col, 0.22) for _ in range(n)]
        sheet(m, grid, lambda i, k: windy(tones[k], 0.02 * i))
    # its own little lamp on the head wall
    m.box(*bx(2.55, 2.75), F + 0.82, F + 0.85, z0 + 0.02, z0 + 0.17, BEAM, bev)
    shade_lamp(m, s * 2.65, F + 0.88, z0 + 0.11, 0.075, ORANGE, name + "_lamp", fine)
    books(m, s * 1.85, F + 0.41, z0 + 0.12, 2)
    block(name, m.end())


def hanging_chair(m, fine, bev):
    """A woven basket seat on two ropes, open to the room, in front of the gable window."""
    cx, cz, base = 0.0, -6.05, F + 0.42
    m.begin()
    n = 11 if fine else 5
    rings = ((0.20, 0.0), (0.40, 0.08), (0.49, 0.24), (0.50, 0.46), (0.44, 0.70), (0.30, 0.90), (0.10, 1.02))

    def at(i, k):  # angle 0 is the back (towards the window); the front stays open
        r, h = rings[k]
        half = math.pi if k < 2 else math.pi * (0.64, 0.56, 0.50, 0.46, 0.40)[k - 2]
        a = -half + 2 * half * i / n
        return (cx + r * math.sin(a), base + h, cz - r * math.cos(a) * 0.82)
    # weave: flat ribs upright, strips across, with gaps between them
    for i in range(n + 1):
        for k in range(len(rings) - 1):
            m.beam(at(i, k), at(i, k + 1), 0.028, 0.016, WICKER, 0.0)
    for k in range(1, len(rings) - 1):
        for i in range(n):
            a, b = at(i, k), at(i + 1, k)
            mid = lambda p, q, t: add(p, mul(sub(q, p), t))
            for t0, t1 in ((-0.02, 0.22), (0.45, 0.68)) if fine else ((0.0, 0.5),):
                q = [mid(a, at(i, k + 1), max(t0, 0)), mid(b, at(i + 1, k + 1), max(t0, 0)), mid(b, at(i + 1, k + 1), t1), mid(a, at(i, k + 1), t1)]
                c = shade(WICKER, 0.3)
                centre = (cx, base + 0.45, cz)
                m.face(q, c, "Solid", centre)
                m.face([add(p, mul(norm(sub(centre, p)), 0.012)) for p in q], c, "Solid", add(q[0], mul(sub(q[0], centre), 2)))
    for k in (2, 6):
        for s in (0, n):
            pass
    for side in (0, n):  # thick rim around the opening
        for k in range(1, len(rings) - 1):
            m.beam(at(side, k), at(side, k + 1), 0.055, 0.055, BEAM, 0.008 if fine else 0)
    for i in range(n):
        m.beam(at(i, len(rings) - 1), at(i + 1, len(rings) - 1), 0.04, 0.04, BEAM, 0.0)
        m.beam(at(i, 0), at(i + 1, 0), 0.035, 0.035, BEAM, 0.0)
    m.face([at(i, 0) for i in range(n)], BEAM, "Solid", (cx, base + 1, cz))
    ring = (cx, base + 1.02, cz - 0.09)
    hook = (cx, 4.74, cz - 0.09)
    cord(m, ring, hook, 0.0, 0.014, ROPE, 1)
    for s in (-1, 1):
        cord(m, at(0 if s < 0 else n, 4), (cx, 4.45, cz - 0.09), 0.02, 0.009, ROPE, 3)
    m.pillow((cx, base + 0.14, cz), (0.76, 0.18, 0.66), RUST, n=5 if fine else 2)
    m.pillow((cx - 0.05, base + 0.40, cz - 0.28), (0.52, 0.16, 0.36), CREAM, yaw=0.12, tilt=1.25, n=4 if fine else 2)
    block("hanging_chair", m.end())


def lamp_string(m, fine):
    """Little lights on a sagging cord, along the two beams and across."""
    runs = (((-0.55, 4.72, -6.70), (-0.55, 4.72, -4.60)), ((-0.55, 4.72, -4.60), (-0.55, 4.72, -3.15)),
            ((0.55, 4.72, -6.70), (0.55, 4.72, -4.90)), ((0.55, 4.72, -4.90), (0.55, 4.72, -3.15)))
    for a, b in runs:
        pts = cord(m, a, b, 0.07, 0.005, METAL, 6 if fine else 2)
        for p in pts[1:-1]:
            gem(m, p[0], p[1] - 0.05, p[2], 0.028 if fine else 0.04, 0.085, (1.0, 0.58, 0.18))
    lamp("string_left", (-0.55, 4.55, -5.0))
    lamp("string_right", (0.55, 4.55, -5.0))


def chest(m, x0, x1, z0, z1, fine, bev):
    m.begin()
    m.box(x0, x1, F + 0.04, F + 0.36, z0, z1, BLUE_D, bev)
    n = 5 if fine else 2
    zm, hz = (z0 + z1) / 2, (z1 - z0) / 2
    arc = [(zm - hz * math.cos(math.pi * i / n), F + 0.36 + 0.13 * math.sin(math.pi * i / n)) for i in range(n + 1)]
    for (za, ya), (zb, yb) in zip(arc, arc[1:]):
        m.face([(x0, ya, za), (x1, ya, za), (x1, yb, zb), (x0, yb, zb)], shade(BLUE, 0.15), "Solid", (x0, F, zm))
    for x in (x0, x1):
        m.face([(x, y, z) for z, y in arc], BLUE, "Solid", ((x0 + x1) / 2, F + 0.38, zm))
    for x in (x0 + 0.1, x1 - 0.1):
        for (za, ya), (zb, yb) in zip(arc, arc[1:]):
            m.beam((x, ya + 0.008, za), (x, yb + 0.008, zb), 0.05, 0.016, METAL, 0.0)
        m.box(x - 0.025, x + 0.025, F + 0.04, F + 0.36, z0 - 0.012, z0, METAL, 0)
    m.box((x0 + x1) / 2 - 0.04, (x0 + x1) / 2 + 0.04, F + 0.27, F + 0.38, z0 - 0.025, z0, (0.45, 0.30, 0.08), 0.008)
    for x in (x0 + 0.04, x1 - 0.04):
        m.box(x - 0.04, x + 0.04, F, F + 0.05, z0 + 0.02, z1 - 0.02, FRAME, 0)
    block("chest", m.end())


def step3(m, fine, bev):
    box_bed(m, -1, fine, bev)
    box_bed(m, 1, fine, bev)
    hanging_chair(m, fine, bev)
    lamp_string(m, fine)
    rug(m, 0.0, -5.0, 1.05, 1.15, (BLUE_D, RUST, CREAM, ORANGE), fine, fringe=True, sides=13)
    rug(m, -0.25, -3.75, 0.78, 0.45, (CREAM, RUST), fine, y=F + 0.018, fringe=False, sides=9)
    chest(m, 1.45, 2.35, -3.48, -3.08, fine, bev)
    wardrobe(m, -1.85, -0.85, -3.46, -3.05, fine, bev)
    window_curtains(m, fine, RUST)
    for x, z, r, count, reach, h, col in ((-0.95, -6.45, 0.13, 20, 0.34, 0.66, CLAY), (0.95, -6.50, 0.10, 16, 0.27, 0.42, BLUE),
                                          (-2.45, -3.55, 0.14, 18, 0.34, 0.60, CLAY)):
        leaves_pot(m, x, F, z, r, count, reach, h, fine, col)
        block("plant_%d" % len(blocks), [x - r, x + r, F, F + h, z - r, z + r])
    leaves_pot(m, 2.05, F + 0.49, -3.28, 0.065, 12, 0.17, 0.18, fine, ORANGE)
    # a trailing plant hung by the gable
    for x in (-2.45, 2.45):
        cord(m, (x, ceil_y(x) - 0.02, -4.2), (x, F + 1.32, -4.2), 0.0, 0.006, ROPE, 1)
        m.lathe((x, F + 1.17, -4.2), [(0.05, 0.0), (0.11, 0.10), (0.12, 0.15)], CLAY, 7 if fine else 5, cap_top=BARK)
        for i in range(7 if fine else 3):
            a = i * 0.9
            p = (x + 0.1 * math.cos(a), F + 1.31, -4.2 + 0.1 * math.sin(a))
            length = rng.uniform(0.2, 0.55)
            for k in range(3):
                q = (p[0] + 0.03 * math.cos(a), p[1] - length / 3, p[2] + 0.03 * math.sin(a))
                m.leaf(p, q, 0.09, windy(shade(GREEN, 0.4), 0.15))
                p = q


STEPS = {1: step1, 2: step2, 3: step3}


def build_step(step, lod=0):
    reset(40 + step)
    m = Model("Bedroom%d" % step)
    STEPS[step](m, lod == 0, 0.012 if lod == 0 else 0.0)
    return m


# name, x, z, yaw (0 looks to +z), lying place (x, z, head towards -z)
def sleepers(step):
    if step == 1:
        return [("sleep_%d" % (i + 1), x * 0.6, -4.45, 180, x, -5.7, F + 0.44) for i, x in enumerate((-1.90, 1.90))]
    if step == 2:
        return [("sleep_%d" % (i + 1), sx, sz, 180, x, -5.7, F + 0.50)
                for i, (x, sx, sz) in enumerate(((-2.40, -1.15, -4.40), (-1.22, -0.55, -4.40), (1.22, 0.55, -4.40), (2.40, 1.15, -4.40)))]
    return [("sleep_%d" % (i + 1), sx, sz, yaw, x, -5.68, F + 0.57)
            for i, (x, sx, sz, yaw) in enumerate(((-2.45, -1.08, -5.55, -90), (-1.80, -1.08, -4.95, -90),
                                                  (1.80, 1.08, -4.95, 90), (2.45, 1.08, -5.55, 90)))]
