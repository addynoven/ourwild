"""Turn the raw pictures of DumpSeasonPictures into a script tools/look/seasons.html can load.

    tools/check.sh --only DumpSeasonPictures && python3 -I tools/look/seasons.py
"""
import base64
import glob
import os
import struct
import zlib

FOLDER = "/storage/tmp-wildbrush/wm-seasons/look"


def png(raw, w, h):
    def chunk(name, data):
        return struct.pack(">I", len(data)) + name + data + struct.pack(">I", zlib.crc32(name + data))
    # The first row stays first: the page uploads it as v = 0, the card's foot.
    rows = b"".join(b"\0" + raw[y * w * 4:(y + 1) * w * 4] for y in range(h))
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) \
        + chunk(b"IDAT", zlib.compress(rows, 6)) + chunk(b"IEND", b"")


out = []
for path in sorted(glob.glob(FOLDER + "/*.rgba")):
    name, size = os.path.basename(path)[:-5].rsplit("-", 1)
    w, h = map(int, size.split("x"))
    with open(path, "rb") as file:
        data = base64.b64encode(png(file.read(), w, h)).decode()
    out.append(f'PICTURES["{name}"] = "data:image/png;base64,{data}";')
with open(FOLDER + "/pictures.js", "w") as file:
    file.write("window.PICTURES = {};\n" + "\n".join(out) + "\n")
print(len(out), "pictures")
