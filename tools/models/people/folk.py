"""The four friends: what build.py needs to know about each. Where their models come from: docs/credits/people.md.

Every model is built with its eyes at EYE (the hiker's), so that one set of movements fits all; the game scales each
back to its own height (FriendsPersonSums.Sizes = eyes' height in the source / EYE). Heights below are in that
building size. Palette entries: (what the source's picture shows there, the game's colour), both as seen on screen."""

EYE = 1.678

EYE_TO_MOUTH = -0.089  # the fisherman's


def hiker(at, bone, part, face_y):
    head = [((165, 80, 25), "#b4602a"), ((110, 55, 25), "#8a4824"), ((205, 140, 115), "#dea07c"),
            ((170, 100, 80), "#c47f62"), ((40, 30, 32), "#3a3038")]
    pack = [((35, 30, 32), "#2e3040"), ((75, 70, 75), "#454a5c")]
    rest = [((150, 22, 15), "#b23a2c"), ((95, 15, 12), "#932e28"), ((28, 24, 28), "#2c2a36"), ((88, 84, 88), "#626876"),
            ((55, 52, 56), "#444a58"), ((55, 36, 24), "#5c3c28"), ((145, 105, 65), "#bc8c54")]
    if part in ("face", "head"):
        return head
    if part.endswith("hand"):
        return [((205, 145, 120), "#d99a76")]
    if part == "pack":
        return pack
    return rest[5:] if at.z < 0.2 else rest + [((205, 145, 120), "#d99a76")]


def fisherman(at, bone, part, face_y):
    skin = [((185, 118, 95), "#d0906f"), ((150, 80, 65), "#c07a60")]
    white = [((200, 196, 190), "#d8d4cc"), ((150, 145, 138), "#b3aea6")]
    hat = [((110, 100, 86), "#6b6358"), ((68, 60, 50), "#514a40")]
    yellow = [((222, 168, 8), "#e2b01e"), ((160, 118, 8), "#b78a18")]
    knit = [((140, 135, 125), "#8c8880"), ((95, 90, 82), "#6e6a62")]
    waders = [((70, 78, 26), "#5a6131"), ((46, 52, 16), "#464d26")]
    if part.endswith("hand"):
        return skin[:1]
    if part in ("face", "head"):
        if at.z > EYE + 0.042:
            return hat
        if at.z < EYE - 0.145:
            return knit + white[:1]
        jaw = at.z < EYE + EYE_TO_MOUTH - 0.008 or at.z < EYE - 0.05 and abs(at.x) > 0.045
        return white if jaw and at.y < face_y + 0.06 else skin + white
    if "Leg" in bone or "Foot" in bone or "Toes" in bone or bone == "Hips" and at.z < 0.9:
        if at.z < 0.33:
            return [((62, 68, 30), "#3f4a22"), ((40, 44, 18), "#333b1c")]
        return waders + (yellow if at.z > 0.82 else [])
    if "Hand" in bone:
        return skin[:1]
    return yellow + knit + [((55, 50, 40), "#4a453c")]


def explorer(at, bone, part, face_y):
    skin = [((200, 135, 105), "#dc9c7c"), ((172, 105, 82), "#c8866a")]
    red = [((160, 68, 18), "#b4501e"), ((105, 40, 12), "#8a3a18")]
    hat = [((158, 128, 82), "#b08e58"), ((112, 88, 55), "#8a6c44"), ((72, 36, 24), "#5e3326")]
    shirt = [((175, 145, 105), "#bea172"), ((128, 102, 70), "#9c8058")]
    olive = [((88, 92, 50), "#6b7042"), ((62, 66, 36), "#565a36")]
    leather = [((98, 60, 34), "#6e4428"), ((62, 36, 22), "#5a3524")]
    if part.endswith("hand"):
        return skin[:1]
    if part in ("face", "head"):
        if at.z > EYE + 0.040:
            return hat + red + (skin if at.y < face_y else [])
        return skin + red + (shirt[:1] if at.z < EYE - 0.19 else [])
    if part == "pack":  # the braid and what is behind it
        return red + shirt
    if "Leg" in bone or "Foot" in bone or "Toes" in bone:
        if at.z < 0.44:
            return leather
        return olive + (leather if at.z > 0.98 else [])
    if "LowerArm" in bone or "Hand" in bone:
        return shirt + skin[:1]
    if at.z < 1.09:
        return olive + leather + [((200, 180, 140), "#d8c8a0")]
    return shirt + leather[1:] + (red if at.z > 1.2 and at.y > face_y + 0.11 else [])


def pilot(at, bone, part, face_y):
    skin = [((205, 152, 122), "#dda386"), ((175, 118, 92), "#c68c70")]
    blond = [((208, 194, 170), "#d9cbaa"), ((150, 132, 108), "#b8a57f"), ((105, 88, 66), "#8e7a5a")]
    teal = [((36, 32, 36), "#1f7a78"), ((72, 56, 44), "#1a6462"), ((16, 14, 18), "#175553")]
    fleece = [((215, 188, 138), "#e0cc9c")]
    olive = [((98, 96, 56), "#6e6e40")]
    khaki = [((158, 130, 78), "#a8905c"), ((116, 94, 54), "#8c7648")]
    boots = [((82, 46, 26), "#5e3822"), ((48, 28, 18), "#44281a")]
    if part.endswith("hand"):
        return skin[:1]
    if part in ("face", "head"):
        if at.z < EYE - 0.19:
            return skin + fleece + teal[:1] + olive
        return skin + blond
    if "Leg" in bone or "Foot" in bone or "Toes" in bone:
        if at.z < 0.17:
            return boots
        return khaki
    if "Hand" in bone:
        return skin[:1] + fleece
    if "Arm" in bone:
        return teal + fleece
    if at.z < 0.99 and bone == "Hips":
        return khaki + teal + fleece
    return teal + fleece + olive + [((95, 58, 32), "#7a4c2a")]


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
         dyed={1: ("#bea172", "#9c8058")}, hems=((0.32, "#6b7042", "#6e4428"),)),
    dict(name="Pilot", source_eye=1.584, x=0.035, brow=0.018, mouth=-0.073, colours=pilot, woman=True,
         iris="#4a7088", brows="#6e5638", brow_weight=0.8, lash="#3a2a1e", moustache=None, beard=None,
         lips=("#a4504a", "#cc7670"), skin="#dda386", hair=("#d9cbaa", "#b8a57f"),
         cuff=("Hand", -0.015, "#dda386", "#e0cc9c", "#1f7a78"),
         dyed={1: ("#1f7a78", "#1a6462", "#175553")}, hems=((0.165, "#a8905c", "#5e3822"),)),
]
