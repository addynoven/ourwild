"""Turn the raw pictures of DumpSeasonPictures into a script tools/look/seasons.html can load at once, with
no picture to decode before it draws.

    tools/check.sh --only DumpSeasonPictures && python3 -I tools/look/seasons.py
"""
import base64
import glob
import os

FOLDER = "/storage/tmp-wildbrush/wm-seasons/look"


out = []
for path in sorted(glob.glob(FOLDER + "/*.rgba")):
    name, size = os.path.basename(path)[:-5].rsplit("-", 1)
    w, h = map(int, size.split("x"))
    with open(path, "rb") as file:
        data = base64.b64encode(file.read()).decode()
    out.append(f'PICTURES["{name}"] = [{w}, {h}, "{data}"];')
with open(FOLDER + "/pictures.js", "w") as file:
    file.write("window.PICTURES = {};\n" + "\n".join(out) + "\n")
print(len(out), "pictures")
