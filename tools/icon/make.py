# The app icon's three choices: each a background, a foreground and a one-colour layer (Android's adaptive
# icon, 108 units square, the middle 66 always seen).  python3 -I tools/icon/make.py
import os
import subprocess

HERE = os.path.dirname(os.path.realpath(__file__))


def svg(body, side=432):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{side}" height="{side}" viewBox="0 0 108 108">{body}</svg>'


def sky(top, bottom):
    return (f'<defs><linearGradient id="s" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{top}"/>'
            f'<stop offset="1" stop-color="{bottom}"/></linearGradient></defs><rect width="108" height="108" fill="url(#s)"/>')


def pine(x, y, w, h, colour):
    pts = [(0, 0), (.34, .34), (.17, .32), (.43, .63), (.24, .61), (.5, .9), (.07, .9), (.07, 1),
           (-.07, 1), (-.07, .9), (-.5, .9), (-.24, .61), (-.43, .63), (-.17, .32), (-.34, .34)]
    return f'<path fill="{colour}" d="M' + 'L'.join(f'{x + a * w:.1f} {y + b * h:.1f}' for a, b in pts) + 'Z"/>'


def stroke(colour):
    return (f'<path fill="{colour}" d="M22 80c14-7 30-9 46-6 8 1.5 14 1 20-3-1 6-7 10-15 10.500-15 .5-33-1-51 4'
            '-3 .8-3-4 0-5.500z"/>')


def lighthouse(stripe, wall, lamp):
    return (f'<path fill="{wall}" d="M46 80L49.500 40h9L62 80z"/>'
            f'<path fill="{stripe}" d="M48.400 52.500h11.200l.8 9h-12.800zM47 68h14l.6 7H46.400z"/>'
            f'<path fill="{lamp}" d="M49.500 32h9v8h-9z"/><path fill="{stripe}" d="M46.500 32L54 24l7.500 8zM46 39h16v2.500H46z"/>')


CHOICES = {
    # A: a pine on a brush stroke, at dusk.
    'pine': (sky('#7b6aa8', '#f2b79a'), pine(54, 24, 42, 52, '#2b1a26') + stroke('#fff3e6'),
             pine(54, 24, 42, 52, '#fff') + stroke('#fff')),
    # B: the lighthouse over the sea.
    'lighthouse': (sky('#5d6fae', '#f7cf8b'),
                   '<path fill="#f7e3b0" opacity=".75" d="M58 34l34-8v18l-34-6z"/>' + lighthouse('#c0473c', '#fff3e6', '#ffd97a')
                   + '<path fill="#2f4f66" d="M14 80q10-6 20 0t20 0 20 0 20 0v14H14z"/>',
                   lighthouse('#fff', '#fff', '#fff') + '<path fill="none" stroke="#fff" stroke-width="3.500" d="M24 84q7.500-6 15 0t15 0 15 0 15 0"/>'),
    # C: a cabin with its window lit, among pines.
    'cabin': (sky('#1f2a4d', '#8a5f86'),
              pine(34, 30, 24, 48, '#16233a') + pine(77, 36, 20, 42, '#16233a')
              + '<path fill="#8a4f3a" d="M41 58h28v22H41z"/><path fill="#2b1a26" d="M36 60l19-18 19 18-3 3-16-15-16 15z"/>'
              + '<path fill="#f7cf8b" d="M47 64h9v9h-9z"/><path fill="#fff3e6" opacity=".9" d="M24 82c20-4 40-4 60 0v3c-20-2-40-2-60 0z"/>',
              pine(34, 30, 24, 48, '#fff') + '<path fill="#fff" fill-rule="evenodd" d="M36 61l19-19 19 19h-5v19H41V61zM50 66v8h9v-8z"/>'),
}

for name, (back, fore, mono) in CHOICES.items():
    folder = os.path.join(HERE, name)
    os.makedirs(folder, exist_ok=True)
    for layer, body in (('back', back), ('fore', fore), ('mono', mono)):
        subprocess.run(['rsvg-convert', '-o', os.path.join(folder, layer + '.png')], input=svg(body).encode(), check=True)

# The sheet to choose from: each as a round and a rounded icon, and in one colour.
cells = []
for row, (name, (back, fore, mono)) in enumerate(CHOICES.items()):
    for col, (shape, content) in enumerate((('circle', back + fore), ('square', back + fore), ('circle', '<rect width="108" height="108" fill="#23403a"/>' + mono))):
        clip = '<circle cx="54" cy="54" r="36"/>' if shape == 'circle' else '<rect x="18" y="18" width="72" height="72" rx="18"/>'
        cells.append(f'<svg x="{40 + col * 220}" y="{20 + row * 220}" width="200" height="200" viewBox="18 18 72 72">'
                     f'<clipPath id="c{row}{col}">{clip}</clipPath><g clip-path="url(#c{row}{col})">{content.replace(chr(34) + "s" + chr(34), chr(34) + f"s{row}{col}" + chr(34)).replace("url(#s)", f"url(#s{row}{col})")}</g></svg>')
    cells.append(f'<text x="710" y="{128 + row * 220}" font-family="sans-serif" font-size="30" fill="#222">{"ABC"[row]}  {name}</text>')
sheet = f'<svg xmlns="http://www.w3.org/2000/svg" width="900" height="680"><rect width="900" height="680" fill="#f4efe6"/>{"".join(cells)}</svg>'
subprocess.run(['rsvg-convert', '-o', os.path.join(HERE, 'choices.png')], input=sheet.encode(), check=True)

# The store's icon: the chosen drawing, square and full (Play rounds it), as much of it as a phone shows.
back, fore, _ = CHOICES['pine']
store = f'<svg xmlns="http://www.w3.org/2000/svg" width="512" height="512" viewBox="18 18 72 72">{back}{fore}</svg>'
subprocess.run(['rsvg-convert', '-o', os.path.join(HERE, 'store-512.png')], input=store.encode(), check=True)
