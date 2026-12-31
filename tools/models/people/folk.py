"""The four friends: what build.py needs to know about each. Where their models come from: docs/credits/people.md.

Every model is built with its eyes at EYE (the hiker's), so that one set of movements fits all; the game scales each
back to its own height (FriendsPersonSums.Sizes = eyes' height in the source / EYE). Heights below are in that
building size. Palette entries: (what the source's picture shows there, the game's colour), both as seen on screen."""

EYE = 1.678

EYE_TO_MOUTH = -0.089  # the fisherman's


def ear(at, face_y):
    return abs(at.x) > 0.062 and face_y + 0.070 < at.y < face_y + 0.130 and EYE - 0.055 < at.z < EYE + 0.022


def neck(at, face_y):
    return abs(at.x) < 0.055 and at.y < face_y + 0.095 and at.z > EYE - 0.19


def hiker(at, bone, part, face_y):
    head = [((165, 80, 25), "#b4602a"), ((110, 55, 25), "#8a4824"), ((205, 140, 115), "#dea07c"),
            ((170, 100, 80), "#c47f62"), ((40, 30, 32), "#3a3038")]
    pack = [((35, 30, 32), "#2e3040"), ((75, 70, 75), "#454a5c")]
    rest = [((150, 22, 15), "#b23a2c"), ((95, 15, 12), "#932e28"), ((28, 24, 28), "#2c2a36"), ((88, 84, 88), "#626876"),
            ((55, 52, 56), "#444a58"), ((55, 36, 24), "#5c3c28"), ((145, 105, 65), "#bc8c54")]
    if part == "face":
        return head
    if part == "head":
        if at.z < EYE - 0.16 and not neck(at, face_y):
            return rest[:3]
        if ear(at, face_y) or at.y < face_y + 0.075:
            return head
        return head[:2]
    if part.endswith("hand"):
        return [((205, 145, 120), "#d99a76")]
    if part == "pack":
        return pack
    return rest[5:] if at.z < 0.2 else rest


def fisherman(at, bone, part, face_y):
    """One colour to a part: its light and dark come from the facets' step and the light."""
    skin = [((185, 118, 95), "#d0906f")]
    white = [((200, 196, 190), "#d8d4cc")]
    hat = [((100, 90, 76), "#6b6358")]
    yellow = [((210, 158, 8), "#e2b01e")]
    knit = [((130, 125, 115), "#8c8880")]
    waders = [((64, 72, 24), "#5a6131")]
    if part.endswith("hand"):
        return skin
    if part in ("face", "head"):
        # The cap sits lower behind than in front.
        if at.z > EYE + 0.042 - 0.30 * max(0.0, at.y - face_y - 0.055):
            return hat
        if at.z < EYE - 0.145:
            return knit
        jaw = at.z < EYE + EYE_TO_MOUTH - 0.008 or at.z < EYE - 0.05 and abs(at.x) > 0.045
        if jaw and at.y < face_y + 0.095:
            return white
        if part == "face":
            return skin + [((150, 80, 65), "#c07a60")] + white
        if ear(at, face_y):
            return skin
        if at.y < face_y + 0.07:
            return skin
        return white if at.z > EYE - 0.07 else yellow + knit
    if ("Leg" in bone or "Foot" in bone or "Toes" in bone or bone == "Hips") and at.z < 0.9:
        if at.z < 0.33:
            return [((52, 58, 24), "#3f4a22")]
        return waders + (yellow if at.z > 0.82 else [])
    if "Hand" in bone:
        return skin
    if at.z > 1.24 and abs(at.x) < 0.13 and at.y < face_y + 0.12 and "Arm" not in bone:
        return yellow + knit
    return yellow


def explorer(at, bone, part, face_y):
    skin = [((200, 135, 105), "#dc9c7c")]
    red = [((140, 56, 16), "#b4501e")]
    hat = [((140, 112, 70), "#b08e58"), ((72, 36, 24), "#5e3326")]
    shirt = [((160, 130, 90), "#bea172")]
    olive = [((78, 82, 44), "#6b7042")]
    leather = [((84, 50, 28), "#6e4428")]
    if part.endswith("hand"):
        return skin
    if part in ("face", "head"):
        round_ = at.x ** 2 + (at.y - face_y - 0.10) ** 2
        if at.z > EYE - 0.02 and round_ > 0.122 ** 2 and abs(at.x) > 0.098:
            return hat[:1]  # the brim's sides, over and under; they hang as low as the eyes
        if at.z > EYE + 0.028 and at.y < face_y - 0.045 and at.z < EYE + 0.062:
            return hat[:1]  # the brim in front
        if at.z > EYE + 0.050:
            return hat
        if part == "face":
            return skin + [((172, 105, 82), "#c8866a")] + red + (hat[:1] if at.z > EYE + 0.040 else [])
        if at.z < EYE - 0.16 and not neck(at, face_y):
            return shirt + red
        if ear(at, face_y):
            return skin
        return skin + red if at.y < face_y + 0.070 else red
    if part == "pack":  # the braid and what is behind it
        return red + shirt
    if ("Leg" in bone or "Foot" in bone or "Toes" in bone) and at.z < 0.90:
        if at.z < 0.41:
            return leather
        return olive
    if "Hand" in bone:
        return skin
    if "Arm" in bone:
        return shirt
    if at.z > 1.09:
        return shirt
    if at.z > 1.02:
        return leather
    return olive + (leather if at.z > 0.90 else [])


def pilot(at, bone, part, face_y):
    skin = [((205, 152, 122), "#dda386")]
    blond = [((190, 172, 145), "#d0ad5c")]
    teal = [((40, 36, 40), "#1f7a78")]
    fleece = [((215, 188, 138), "#e0cc9c")]
    olive = [((98, 96, 56), "#6e6e40")]
    khaki = [((142, 114, 68), "#a8905c")]
    boots = [((68, 40, 22), "#5e3822")]
    if part.endswith("hand"):
        return skin
    if part in ("face", "head"):
        if at.z > EYE + 0.062:
            return blond
        if part == "face":
            return skin + [((175, 118, 92), "#c68c70")] + blond
        if at.z < EYE - 0.10 and abs(at.x) > 0.058 and part == "head":
            return fleece + blond
        if at.z < EYE - 0.125:  # the collar stands this high
            if neck(at, face_y):
                return skin + fleece
            return teal + fleece if at.y > face_y + 0.12 else fleece
        if ear(at, face_y):
            return skin
        return skin + blond if at.y < face_y + 0.070 else blond
    if ("Leg" in bone or "Foot" in bone or "Toes" in bone) and at.z < 1.03:
        return boots if at.z < 0.17 else khaki
    if "Hand" in bone:
        return skin
    if "Arm" in bone:
        return teal
    if at.z < 1.03:
        return khaki
    collar = fleece if at.z > 1.28 else []
    shirt = olive if at.z > 1.20 and abs(at.x) < 0.07 and at.y < face_y + 0.11 else []
    return teal + collar + shirt


# name: the file; size: the source's eyes over EYE; x: half the eyes' distance; mouth, brow: metres from the eyes.
# cuff: (bone the cut lies at, metres past its joint, skin, band, sleeve), None for no cut.
PEOPLE = [
    dict(name="Hiker", source_eye=1.678, x=0.032, brow=0.017, mouth=-0.078, colours=hiker, woman=False,
         iris="#34465e", brows="#7c3c1a", brow_weight=1.0, lash="#5a2f1c", moustache="#8a4420", beard="#a4562a",
         lips=("#6e2b25", "#c4766a"), skin="#dea07c", hair=("#b4602a", "#8a4824"),
         cuff=("Hand", 0.004, "#d99a76", "#932e28", "#b23a2c"),
         dyed={1: ("#b23a2c", "#932e28")}, hems=()),
    dict(name="Fisherman", source_eye=1.5975, x=0.036, brow=0.016, mouth=-0.089, colours=fisherman, woman=False,
         iris="#3c4a56", brows="#cfc9c0", brow_weight=1.2, lash="#6a4436", moustache="#c4beb4", beard="#d8d4cc",
         lips=("#8a4038", "#c07464"), skin="#d0906f", hair=("#d8d4cc", "#b3aea6"),
         cuff=("Hand", -0.012, "#d0906f", "#8c8880", "#e2b01e"),
         dyed={1: ("#e2b01e", "#b78a18")}, hems=((0.825, "#e2b01e", "#5a6131"),)),
    dict(name="Explorer", source_eye=1.533, x=0.038, brow=0.017, mouth=-0.073, colours=explorer, woman=True,
         iris="#4a6a3c", brows="#8a3a18", brow_weight=0.75, lash="#3a1e14", moustache=None, beard=None,
         lips=("#a84a42", "#d0706a"), skin="#dc9c7c", hair=("#b4501e", "#8a3a18"),
         cuff=("LowerArm", 0.045, "#dc9c7c", "#9c8058", "#bea172"),
         dyed={1: ("#bea172", "#9c8058")}, hems=((0.41, "#6b7042", "#6e4428"), (1.09, "#bea172", "#6e4428"), (1.02, "#6e4428", "#6b7042", 0.11))),
    dict(name="Pilot", source_eye=1.584, x=0.035, brow=0.018, mouth=-0.073, colours=pilot, woman=True,
         iris="#4a7088", brows="#6e5638", brow_weight=0.8, lash="#3a2a1e", moustache=None, beard=None,
         lips=("#a4504a", "#cc7670"), skin="#dda386", hair=("#d0ad5c", "#a98a44"),
         cuff=("Hand", -0.015, "#dda386", "#e0cc9c", "#1f7a78"),
         dyed={1: ("#1f7a78", "#1a6462", "#175553")}, hems=((0.165, "#a8905c", "#5e3822"), (1.03, "#1f7a78", "#a8905c")), bob=("#d0ad5c", "#a98a44")),
]
