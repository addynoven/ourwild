#!/usr/bin/env python3
"""The menu's own look, drawn by us. Every piece is a vector source written here; rsvg-convert turns each
into a small texture the game loads (white on nothing, tinted when drawn; the Sky pictures have colours).

    python3 tools/ui/make.py              textures into Features/Studio/Resources/Ui, SVGs into tools/ui/svg
    python3 tools/ui/make.py --sheet OUT DARK BRIGHT   also one sheet of every piece on the two pictures
"""
import math
import os
import random
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
SVG = os.path.join(HERE, "svg")
OUT = os.path.join(ROOT, "Assets/Wildbrush/Features/Studio/Resources/Ui")
FONTS = os.path.join(ROOT, "Assets/Wildbrush/Features/Studio/Resources/Fonts")

NIGHT, GOLD, CREAM = "#0b1029", "#f7cf8b", "#fff6e4"

# ---- icons: a 24 by 24 page, one line width, round ends and corners ------------------------------------
LINE = 1.4


def path(d):
    return f'<path d="{d}"/>'


def ring(x, y, r):
    return f'<circle cx="{x}" cy="{y}" r="{r}"/>'


def dot(x, y, r=1.0):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="#fff" stroke="none"/>'


def waves(*ys):
    return "".join(path(f"M3 {y}c3-2.500 5 2.500 8.500 0s6 2.500 9.500 0") for y in ys)


PINE = "m12 3-4 6h2l-4 5h2.500L5 18h14l-3.500-4H18l-4-5h2zM12 18v3.500"
HOUSE = "M3.500 12 12 4.500l8.500 7.500M6 10v9.500h12V10M10.500 19.500V15h3v4.500"
GROUND = "M3 20h18"
ROCK = "M3 19c0-5 2.500-9 7-9 4 0 5 3 6 4.500 2.500 0 5 1.500 5 4.500z"

ICONS = {
    # The painting tools.
    "hills": path("M3 19 9 8l4 7 2.500-4L21 19z"),
    "water": waves(8, 13, 18),
    "tree": path(PINE),
    "flower": ring(12, 8.5, 1.8) + path("M12 6.700c-2-4-5 0-1.700 1.300-4.300.7-1.800 4.700.8 2 0 4.300 4 3 2.500-.2 4 1.600 3.500-3.100-.1-2.300 2.500-3.500-1.500-5-1.500-.8zM12 12v9M12 18c2-3 4-3 5.500-2.700"),
    "stones": path(ROCK),
    "cabin": path(HOUSE),
    "erase": path("m4 15 9-9.500 7 6L12.500 20H8zM9 10.500l7 6"),
    "more": dot(5, 12, 1.3) + dot(12, 12, 1.3) + dot(19, 12, 1.3),
    "sea": ring(16.5, 6.5, 2.3) + waves(13, 18),
    "cliff": path("M3 20V6l3-2h7l1 5 2 1.500 1 9.500zM7 9v5M11 12v4") + path("M19 19.500h2"),
    "pier": path("M3 9h18M3 12h18M6 12v8M12 12v8M18 12v8"),
    "boat": path("M3 13h18l-3 6H6zM12 13V3.500l6 6.500h-6"),
    "lighthouse": path("m8.500 21 1.500-11h4l1.500 11zM9.500 10V6.500h5V10M9 6.500 12 3.500l3 3M3.500 5.500l3 1.200M20.500 5.500l-3 1.200"),
    # Shaping the land.
    "raise": path(GROUND + "M7 20c2 0 2.500-4 5-4s3 4 5 4M12 12V3.500M8.500 7 12 3.500 15.500 7"),
    "lower": path("M3 14h4c2 0 2.500 5 5 5s3-5 5-5h4M12 3v11M8.500 10.500 12 14l3.500-3.500"),
    "push": path("M9 7 17 15M17 8.500V15h-6.500M3 20c4-.2 6-2 7-4s3-2 5 0 4 4 6 4"),
    "smooth": path("M3 9c2-4 4 3 6-1s3 3 5 0 4 2 7 1M3 17c5-2 13-2 18 0"),
    "flatten": path("M3 17h18M12 3.500V13M8.500 9.500 12 13l3.500-3.500M7 20.500h10"),
    "roughen": path("M3 17 6 11l2.500 4L11 7l3 9 2.500-6L18 14l3-2M3 21h18"),
    # Painting the ground.
    "sand": path("M3 19c3-6 7-8 11-6s5 4 7 6z") + dot(8, 7, .8) + dot(13, 5, .8) + dot(17, 8.5, .8) + dot(11.5, 9.5, .8),
    "grass": path("M4 20c0-4-.5-6-1.500-8M7 20c0-5 .5-9 3-12M11 20c0-4-1-6-3-8M13 20c0-6 1.500-11 4-15M16 20c0-4 2-7 5-9M3 20h18"),
    "barerock": path("M3 20 5 12l5-4 6 1.500 5 6-1 4.500zM10 8l1 6-4 3M11 14l6 1.500"),
    "natural": path("M5 19C4 10 10 4.500 19.500 5c.5 9-5 15-14.500 14zM5 19c3-5 6-8 10-10"),
    # Single things.
    "rock": path("M5 18c-1-4 2-8 6-8.500s8 3 8 6-2 3-6 3z"),
    "boulder": path("M3 20 4 11l5-6 7 1.500 5 6.500-1 7zM9 5l2 7-7-1M11 12l10 1"),
    "seastack": path("M8 17 9 6l2-2.500 3 1 1.500 6L17 17") + waves(19),
    "onetree": path("M12 3a6 6 0 0 1 4.500 10c-1 1.500-2.500 2-4.500 2s-3.500-.5-4.500-2A6 6 0 0 1 12 3zM12 9v12M12 13l2.500-2.500M9 21h6"),
    "bush": path("M4 19c-2-3 0-6 3-6-1-4 4-7 6-4 3-2 7 0 6 4 3 0 4 4 1 6zM12 19v-5M9.500 16 12 17.500l2.500-2"),
    "plant": path("M12 21V9M12 13C7 13 5 10 5 7c4 0 7 2 7 6zM12 10c0-4 2.500-6.500 7-7 0 4-2.500 7-7 7zM12 18c4 0 6-2 6.500-4-3.500-.5-6 1-6.500 4z"),
    "shell": path("M12 20 4.500 11C5 6.500 8 4 12 4s7 2.500 7.500 7zM12 20 8 6M12 20V4.500M12 20l4-14"),
    "driftwood": path("M3 16c5-1 9-2 17-6M3 19.500c6-1 11-2.500 18-6.500M20 10l1 3M8 15 6 10M13 13.500 14 8l2.500-2M3 16v3.500"),
    # The groups.
    "shape": path("M3 19c3 0 4-7 9-7s6 7 9 7M12 9V3.500M9.500 6 12 3.500 14.500 6"),
    "ground": path("M3 9l9-4 9 4-9 4zM3 14l9 4 9-4"),
    "place": path("M12 3v10M8.500 9.500 12 13l3.500-3.500M5 16c0 2.500 3 4 7 4s7-1.500 7-4"),
    # The map page's tools that the world's do not already cover.
    "woods": path("m8 4-3.500 5.500H6L3 15h10l-3-5.500h1.500zM8 15v5") + path("m16.500 8-3 4.500h1.200L12.500 17H21l-2.500-4.500H20zM16.500 17v3.500"),
    "meadow": ring(7, 8, 2.3) + ring(17, 12, 2.3) + path("M7 10.500V20M17 14.500V20M3 20h18M11 20c0-3-.5-5-2-6M12 20c0-3 .5-5 2-6"),
    "lake": path("M4 13c0-4 4-7 9-6s8 3 7 7-6 5-10 4.500S4 17 4 13z") + path("M8 12c1.500-1 2.500 1 4 0M12 15c1.500-1 2.500 1 4 0"),
    "river": path("M14 3c-6 3-7 5-3 8s2 6-4 10M19 3c-6 3-6 4-2 7.500s1 7-4 10.500"),
    "mountain": path("M2.500 19 10 5l4 7 2-2.500L21.500 19zM7 10.500l2 1.500 1.500-1.500 2.500 1.500"),
    "hand": path("M8 20c-3-4-4.500-6.500-3.300-7.500S7 13 8 14V6c0-1.700 2.400-1.700 2.400 0v5-7c0-1.700 2.400-1.700 2.400 0v7-6c0-1.700 2.400-1.700 2.400 0v6.500-4c0-1.600 2.300-1.600 2.300 0V15c0 3-1 4-2 5z"),
    # Around the screen.
    "menu": path("M4 7h16M4 12h11M4 17h16"),
    "undo": path("M8 5 4 9l4 4M4 9h9a6 5 0 0 1 0 10H9"),
    "redo": path("m16 5 4 4-4 4M20 9h-9a6 5 0 0 0 0 10h4"),
    "sky": ring(12, 13, 3.6) + path("M12 5.500V7M5.800 8.300l1.100 1M18.200 8.300l-1.100 1M3.500 15H5M19 15h1.500M3 19.500h18"),
    "sun": ring(12, 12, 4) + path("M12 2.500V5M12 19v2.500M2.500 12H5M19 12h2.500M5.300 5.300 7 7M17 17l1.700 1.700M18.700 5.300 17 7M7 17l-1.700 1.700"),
    "moon": path("M15 3.500A9 9 0 1 0 20.500 16 7.500 7.500 0 0 1 15 3.500z"),
    "map": path("m4 6 5-2 6 2.500 5-2v13.500l-5 2L9 17.500l-5 2zM9 4v13.500M15 6.500V20"),
    "share": ring(6, 12, 2.5) + ring(17.5, 5.5, 2.5) + ring(17.5, 18.5, 2.5) + path("m8.200 10.800 7.100-4M8.200 13.200l7.100 4"),
    "photo": path("M4 8h4l1.500-2.500h5L16 8h4v11H4z") + ring(12, 13.3, 3.3),
    "soundon": path("M4 9.500h3.500L12 5.500v13l-4.500-4H4zM15 9.500c1.500 1.500 1.500 3.500 0 5M17.500 7c3 3 3 7 0 10"),
    "soundoff": path("M4 9.500h3.500L12 5.500v13l-4.500-4H4zM15.500 9.500l5 5M20.500 9.500l-5 5"),
    "close": path("M6 6l12 12M18 6 6 18"),
    "back": path("M10 5.500 3.500 12l6.500 6.500M3.500 12h17"),
    "jump": path("M12 19V6M6.500 11 12 5.500 17.500 11"),
    "use": ring(12, 12, 8) + dot(12, 12, 2.4),
}

# Which pieces stand where, for the sheet.
SHEET = [
    ("Painting", "hills water tree flower stones cabin sea cliff pier boat lighthouse erase more"),
    ("Shape and ground", "shape raise lower push smooth flatten roughen ground sand grass barerock natural"),
    ("Single things", "place rock boulder seastack onetree bush plant shell driftwood"),
    ("Map page", "woods meadow lake river hills mountain sea sand barerock erase cabin lighthouse pier boat hand"),
    ("Around the screen", "menu undo redo sky sun moon map share photo soundon soundoff close back jump use"),
]


def icon_svg(body, side=96):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{side}" height="{side}" viewBox="0 0 24 24" fill="none" '
            f'stroke="#fff" stroke-width="{LINE}" stroke-linecap="round" stroke-linejoin="round">{body}</svg>')


# ---- brush strokes, ring, lines, switch ----------------------------------------------------------------

def smooth(points):
    return "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in points)


def stroke_svg(seed, wide=384, high=96):
    """A dry gold stroke: a ragged body with a few hairs running on past both ends."""
    r = random.Random(seed)
    lift = [r.uniform(-4, 4) for _ in range(5)]

    def bend(t):
        i = min(int(t * 4), 3)
        f = t * 4 - i
        return lift[i] * (1 - f) + lift[i + 1] * f

    n = 44
    top, bottom = [], []
    for k in range(n + 1):
        t = k / n
        x = 22 + t * (wide - 46)
        # Full in the middle, thinner where the brush lands and leaves.
        swell = min(1.0, .55 + 2.2 * min(t, 1 - t))
        top.append((x + r.uniform(-4, 4), high / 2 - 30 * swell + bend(t) + r.uniform(-3, 3)))
        bottom.append((x + r.uniform(-4, 4), high / 2 + 30 * swell + bend(t) + r.uniform(-3, 3)))
    body = smooth(top + bottom[::-1]) + "Z"
    hairs = []
    for _ in range(15):
        y = r.uniform(high / 2 - 27, high / 2 + 27)
        left = r.random() < .5
        a = r.uniform(2, 20) if left else r.uniform(wide - 90, wide - 50)
        b = r.uniform(60, 110) if left else r.uniform(wide - 22, wide - 2)
        hairs.append(f'<path d="M{a:.0f} {y + bend(0 if left else 1):.1f}Q{(a + b) / 2:.0f} {y + r.uniform(-4, 4):.1f} {b:.0f} {y + bend(0 if left else 1) + r.uniform(-3, 3):.1f}" '
                     f'stroke="#fff" stroke-width="{r.uniform(1.4, 3.6):.1f}" fill="none" stroke-linecap="round"/>')
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{wide}" height="{high}" viewBox="0 0 {wide} {high}">'
            f'<path d="{body}" fill="#fff"/>{"".join(hairs)}</svg>')


def hand(points, side_w, side_h, width):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{side_w}" height="{side_h}" viewBox="0 0 {side_w} {side_h}">'
            f'<path d="{smooth(points)}" fill="none" stroke="#fff" stroke-width="{width}" stroke-linecap="round" stroke-linejoin="round"/></svg>')


def ring_svg(side=128):
    """A circle drawn in one go: it wanders a little and its end runs past its start."""
    r = random.Random(5)
    pts = []
    for k in range(101):
        a = math.radians(-80 + k * 3.85)
        far = side / 2 - 7 + math.sin(k * .11) * 2.2 + r.uniform(-.5, .5) - k * .022
        pts.append((side / 2 + math.cos(a) * far, side / 2 + math.sin(a) * far))
    return hand(pts, side, side, 4.2)


def line_svg(seed, wide=512, high=12, width=2.6):
    r = random.Random(seed)
    pts = [(4 + k * (wide - 8) / 32, high / 2 + r.uniform(-1.1, 1.1)) for k in range(33)]
    return hand(pts, wide, high, width)


def switch_svg(on):
    r = random.Random(9 if on else 8)
    pts = []
    for k in range(73):
        a = math.radians(k * 5.1 - 90)
        x = 64 + math.cos(a) * 24 + (28 if math.cos(a) > 0 else -28)
        y = 32 + math.sin(a) * 24 + r.uniform(-.6, .6)
        pts.append((x, y))
    knob = f'<circle cx="{92 if on else 36}" cy="32" r="15" fill="#fff"/>'
    return hand(pts, 128, 64, 4).replace("</svg>", knob + "</svg>")


def knob_svg(side=64):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{side}" height="{side}">'
            f'<circle cx="{side / 2}" cy="{side / 2}" r="{side / 2 - 3}" fill="#fff"/></svg>')


def fade_svg(wide=8, high=128):
    """The soft dark under icons at the screen's edge: solid at the bottom, nothing at the top."""
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{wide}" height="{high}"><linearGradient id="g" x1="0" y1="1" x2="0" y2="0">'
            '<stop offset="0" stop-color="#fff" stop-opacity="1"/><stop offset=".5" stop-color="#fff" stop-opacity=".45"/>'
            f'<stop offset="1" stop-color="#fff" stop-opacity="0"/></linearGradient><rect width="{wide}" height="{high}" fill="url(#g)"/></svg>')


# ---- the eight Sky pictures: one place, a cabin by water, at four hours and in four seasons ------------

SKIES = {
    #          sky top    sky low    far trees  near trees ground     water      light      sun (x, y, colour) / moon
    "dawn":    ("#8f86b8", "#f6cdb4", "#8d7fa6", "#4f4a73", "#565080", "#c9aec2", "#ffd9a0", (52, 62, "#fff0c4")),
    "day":     ("#6fa6da", "#d8eef8", "#7ea6bd", "#355f63", "#5c8a55", "#8fc0d8", "#ffe0a0", (188, 20, "#fff4c0")),
    "evening": ("#5d5488", "#f3a878", "#8a6284", "#3d2f55", "#6a4558", "#d98f80", "#ffd27a", (196, 58, "#ffe6a8")),
    "night":   ("#0e1638", "#31427a", "#223163", "#0d1433", "#1b2754", "#2d3f78", "#ffc766", None),
    "summer":  ("#79a9d4", "#dcecea", "#6f9a9c", "#24504a", "#4f8a4a", "#86b9c4", "#ffe0a0", (188, 22, "#fff4c0")),
    "autumn":  ("#8aa0bd", "#efdcc0", "#a88a74", "#6e4330", "#b3782f", "#a9b4b8", "#ffd58a", (188, 26, "#fff0c0")),
    "winter":  ("#8fa7cf", "#e3ebf7", "#9fb2d2", "#4a5f8a", "#eef2fb", "#b9cbe6", "#ffd58a", (188, 28, "#fbf6e8")),
    "spring":  ("#86b6e0", "#f0eef2", "#88aeb0", "#3f7362", "#7fae5c", "#9cc8d6", "#ffe0a0", (188, 24, "#fff4c0")),
}


def pine(x, base, high, colour, snow=None):
    w = high * .46
    tiers = "".join(
        f"M{x:.1f} {base - high + i * high * .24:.1f}l{w * (.5 + i * .25) / 1.1:.1f} {high * .34:.1f}h{-2 * w * (.5 + i * .25) / 1.1:.1f}z"
        for i in range(3))
    cap = f'<path d="M{x:.1f} {base - high:.1f}l{w * .42:.1f} {high * .3:.1f}h{-w * .84:.1f}z" fill="{snow}"/>' if snow else ""
    return f'<path d="{tiers}" fill="{colour}"/><rect x="{x - 1:.1f}" y="{base - high * .14:.1f}" width="2" height="{high * .16:.1f}" fill="{colour}"/>{cap}'


def sky_svg(name, wide=256, high=110):
    top, low, far, near, ground, water, light, sun = SKIES[name]
    r = random.Random(31)  # one place in every picture
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{wide}" height="{high}" viewBox="0 0 256 110">'
           f'<linearGradient id="s" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{top}"/><stop offset=".75" stop-color="{low}"/></linearGradient>'
           f'<rect width="256" height="110" fill="url(#s)"/>']
    if sun:
        x, y, c = sun
        out.append(f'<circle cx="{x}" cy="{y}" r="17" fill="{c}" opacity=".28"/><circle cx="{x}" cy="{y}" r="9" fill="{c}"/>')
    else:
        out.append('<circle cx="198" cy="22" r="10" fill="#eef0d8"/><circle cx="203" cy="19" r="9" fill="#1a2551"/>')
        for _ in range(34):
            out.append(f'<circle cx="{r.uniform(2, 254):.0f}" cy="{r.uniform(2, 44):.0f}" r="{r.uniform(.4, 1.1):.1f}" fill="#fff" opacity=".8"/>')
        r = random.Random(31)
    for x in range(-4, 264, 9):
        out.append(pine(x + r.uniform(-3, 3), 72 + r.uniform(-3, 3), r.uniform(14, 28), far))
    out.append(f'<rect y="70" width="256" height="40" fill="{ground}"/>')
    snow = "#f4f7ff" if name == "winter" else None
    for x in [6, 20, 34, 50, 66, 184, 200, 214, 228, 244]:
        out.append(pine(x + r.uniform(-4, 4), 82 + r.uniform(-4, 4), r.uniform(28, 50), near, snow))
    out.append(f'<path d="M0 98C40 86 92 96 128 92s70-8 128 4v14H0z" fill="{water}"/>')
    # The cabin, its window lit.
    roof = "#f4f7ff" if snow else "#3a2740"
    out.append(f'<path d="M112 86V68h36v18z" fill="#6f4137"/><path d="M106 70 130 52l24 18z" fill="{roof}"/>'
               f'<rect x="139" y="54" width="5" height="10" fill="#4a3038"/><rect x="118" y="73" width="8" height="8" fill="{light}"/>'
               f'<rect x="132" y="73" width="9" height="13" fill="#3a2430"/><circle cx="122" cy="77" r="9" fill="{light}" opacity=".22"/>')
    flecks = {"autumn": ("#d8892f", 40), "spring": ("#f4b8cc", 46), "winter": ("#ffffff", 60), "summer": ("#f2e08a", 24)}
    if name in flecks:
        colour, many = flecks[name]
        for _ in range(many):
            y = r.uniform(4, 96) if name == "winter" else r.uniform(80, 94)
            out.append(f'<circle cx="{r.uniform(2, 254):.0f}" cy="{y:.0f}" r="{r.uniform(.7, 1.5):.1f}" fill="{colour}"/>')
    return "".join(out) + "</svg>"


def pieces():
    all_ = {name: icon_svg(body) for name, body in ICONS.items()}
    for i, seed in enumerate((4, 11, 23)):
        all_[f"stroke{i}"] = stroke_svg(seed)
    all_["ring"] = ring_svg()
    all_["line"] = line_svg(2)
    all_["field"] = line_svg(7, high=8, width=2)
    all_["switchon"] = switch_svg(True)
    all_["switchoff"] = switch_svg(False)
    all_["knob"] = knob_svg()
    all_["fade"] = fade_svg()
    for name in SKIES:
        all_["sky-" + name] = sky_svg(name)
    return all_


def make():
    shutil.rmtree(SVG, ignore_errors=True)
    os.makedirs(SVG)
    os.makedirs(OUT, exist_ok=True)
    for name, text in pieces().items():
        source = os.path.join(SVG, name + ".svg")
        with open(source, "w") as f:
            f.write(text + "\n")
        subprocess.run(["rsvg-convert", source, "-o", os.path.join(OUT, name + ".png")], check=True)


# ---- the sheet -----------------------------------------------------------------------------------------

def sheet(out, dark, bright):
    from PIL import Image, ImageDraw, ImageFont
    wide = 1600
    serif = ImageFont.truetype(os.path.join(FONTS, "Fraunces-Light.ttf"), 30)
    big = ImageFont.truetype(os.path.join(FONTS, "Fraunces-Light.ttf"), 40)
    small = ImageFont.truetype(os.path.join(FONTS, "Figtree-Medium.ttf"), 12)
    head = ImageFont.truetype(os.path.join(FONTS, "Figtree-Medium.ttf"), 15)

    def rgb(c):
        return tuple(int(c[i:i + 2], 16) for i in (1, 3, 5))

    def piece(name, w, h, colour=None):
        im = Image.open(os.path.join(OUT, name + ".png")).convert("RGBA").resize((w, h), Image.LANCZOS)
        if colour is None:
            return im
        flat = Image.new("RGBA", im.size, rgb(colour) + (255,))
        flat.putalpha(im.getchannel("A"))
        return flat

    def spaced(d, x, y, text, font, fill, space=2.0, middle=False):
        widths = [d.textlength(ch, font=font) + space for ch in text]
        if middle:
            x -= (sum(widths) - space) / 2
        for ch, w in zip(text, widths):
            d.text((x, y), ch, font=font, fill=fill)
            x += w

    def panel(back, title):
        high = 1290
        pic = Image.open(back).convert("RGBA")
        s = max(wide / pic.width, high / pic.height)
        pic = pic.resize((int(pic.width * s) + 1, int(pic.height * s) + 1), Image.LANCZOS).crop((0, 0, wide, high))
        # The soft dark the game lays under icons at an edge, here under the whole sheet, thinly.
        pic.alpha_composite(Image.new("RGBA", pic.size, rgb(NIGHT) + (96,)))
        d = ImageDraw.Draw(pic)

        def put(name, x, y, w, h, colour=None):
            im = piece(name, w, h, colour)
            if colour is not None:  # the icons' own soft shadow
                shade = piece(name, w, h, NIGHT)
                pic.alpha_composite(shade, (x + 1, y + 2))
            pic.alpha_composite(im, (x, y))

        d.text((40, 18), title, font=big, fill=rgb(CREAM))
        y = 82
        for name, icons in SHEET:
            spaced(d, 40, y, name.upper(), head, rgb(CREAM))
            y += 30
            for i, icon in enumerate(icons.split()):
                x = 40 + i * 102
                chosen = i == 2 and name == "Painting"
                put(icon, x + 16, y + 6, 46, 46, GOLD if chosen else CREAM)
                if chosen:
                    put("ring", x + 3, y - 7, 72, 72, GOLD)
                spaced(d, x + 39, y + 66, icon.upper(), small, rgb(GOLD if chosen else CREAM), 1.2, True)
            y += 104
        # Strokes under chosen words; a list; the field; the switch; the size line.
        for i, word in enumerate(("Step inside", "Continue", "Evening")):
            x = 40 + i * 260
            put(f"stroke{i}", x, y, 230, 62, GOLD)
            d.text((x + 115, y + 31), word, font=serif, fill=rgb(NIGHT), anchor="mm")
        d.text((860, y + 31), "New world", font=serif, fill=rgb(CREAM), anchor="lm")
        spaced(d, 1060, y + 6, "WORLD NAME", small, rgb(CREAM))
        d.text((1060, y + 22), "Birch Lake", font=serif, fill=rgb(CREAM))
        put("field", 1060, y + 60, 240, 6, CREAM)
        put("switchon", 1340, y + 14, 70, 35, GOLD)
        put("switchoff", 1440, y + 14, 70, 35, CREAM)
        x = 1552
        d.ellipse((x - 5, y - 6, x + 5, y + 4), outline=rgb(CREAM), width=2)
        line = piece("line", 120, 6, CREAM).rotate(90, expand=True)
        pic.alpha_composite(line, (x - 3, y + 12))
        put("knob", x - 9, y + 52, 18, 18, GOLD)
        d.ellipse((x - 14, y + 138, x + 14, y + 166), outline=rgb(CREAM), width=2)
        y += 100
        for i, name in enumerate(SKIES):
            x = 40 + (i % 4) * 368
            yy = y + (i // 4) * 200
            pic.alpha_composite(piece("sky-" + name, 340, 146), (x, yy))
            chosen = name in ("evening", "summer")
            if chosen:
                d.rectangle((x - 5, yy - 5, x + 344, yy + 150), outline=rgb(GOLD), width=2)
                put(f"stroke{i % 3}", x + 105, yy + 150, 130, 38, GOLD)
            d.text((x + 170, yy + 169), name.title(), font=head if False else serif, fill=rgb(NIGHT if chosen else CREAM), anchor="mm")
        return pic

    a, b = panel(dark, "On a dark picture"), panel(bright, "On a bright picture")
    both = Image.new("RGBA", (wide, a.height + b.height + 8), rgb(NIGHT) + (255,))
    both.paste(a, (0, 0))
    both.paste(b, (0, a.height + 8))
    both.convert("RGB").save(out)


if __name__ == "__main__":
    make()
    if len(sys.argv) > 4 and sys.argv[1] == "--sheet":
        sheet(sys.argv[2], sys.argv[3], sys.argv[4])
