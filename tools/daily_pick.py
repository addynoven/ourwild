#!/usr/bin/env python3
"""Sorts the bad pictures and films of a tools/daily.sh day out, by plain numbers.
  uv run --with opencv-python-headless --with numpy python tools/daily_pick.py <day folder> [pictures wanted]
Writes post.json: the pictures and the film that may be posted, and why each other one may not. Exit 1: nothing is good enough."""
import json, pathlib, subprocess, sys
import cv2, numpy as np

def look(img):
    img = cv2.resize(img, (960, 540), interpolation=cv2.INTER_AREA)
    grey = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY); lab = cv2.cvtColor(img, cv2.COLOR_BGR2LAB).astype(np.float32)
    edge = np.abs(cv2.Laplacian(grey, cv2.CV_32F))
    # The lower two thirds in tiles of 60 x 60: how many are one flat thing (a wall, a trunk or a rock before the lens).
    tiles = [edge[y:y + 60, x:x + 60].mean() for y in range(180, 540, 60) for x in range(0, 960, 60)]
    small = cv2.dct(cv2.resize(grey, (32, 32)).astype(np.float32))[:8, :8].flatten()[1:]
    # Flat near-white or near-yellow (a fire's light too strong). There are no distances here, so a pale sky counts too: the limit is high.
    wide = img.astype(np.int16)
    hot = (wide[..., 2] >= 245) & (wide[..., 1] >= 222)
    for move in ((0, 3), (0, -3), (3, 0), (-3, 0)): hot &= np.abs(np.roll(wide, move, (0, 1)) - wide).max(2) <= 6
    return dict(burnt=float(hot.mean()), light=float(grey.mean()), black=float((grey < 12).mean()), white=float((grey > 250).mean()), contrast=float(grey.std()),
                sharp=float(edge.mean()), colour=float(np.hypot(lab[..., 1].std(), lab[..., 2].std())), flat=float(np.mean(np.array(tiles) < 1.2)),
                same=small > np.median(small))

def faults(m, told=0):
    bad = []
    if m['light'] < 38: bad.append('too dark')
    if m['light'] > 205 or m['white'] > .25: bad.append('too bright')
    if m['burnt'] > .14: bad.append('burnt out')
    if m['black'] > .35: bad.append('large black part')
    if m['contrast'] < 22: bad.append('only fog')
    if m['sharp'] < 2.2: bad.append('nothing to see')
    if m['flat'] > .55: bad.append('something stands before the lens')
    if told > 2: bad.append(f'the game itself counts {told} faults')
    return bad

# What people stop at: somebody or something in the picture, not only trees.
WORTH = {'animal': 1.2, 'lighthouse': 1., 'cabin': .9, 'camp': .6, 'cabin from above': .3, 'the land from above': .3}

def score(m, sees=''): return WORTH.get(sees.split(':')[0], 0) + min(m['contrast'], 60) / 60 + min(m['colour'], 24) / 24 + min(m['sharp'], 9) / 9 - m['flat'] * .8 - m['black']

def film(path):
    if not path.exists(): return ['no film']
    said = json.loads(subprocess.run(['ffprobe', '-v', 'error', '-show_format', '-show_streams', '-of', 'json', str(path)], capture_output=True, text=True).stdout)
    long = float(said['format']['duration']); bad = []
    if not 20 <= long <= 60: bad.append(f'{long:.0f} seconds long')
    log = subprocess.run(['ffmpeg', '-hide_banner', '-i', str(path), '-vf', 'freezedetect=n=0.0008:d=2.5,blackdetect=d=1', '-an', '-f', 'null', '-'], capture_output=True, text=True).stderr
    if 'freeze_start' in log: bad.append('the picture stands still')
    if 'black_start' in log: bad.append('black part')
    cap = cv2.VideoCapture(str(path)); dull = total = 0
    for second in range(1, int(long), 2):
        cap.set(cv2.CAP_PROP_POS_MSEC, second * 1000); ok, frame = cap.read()
        if not ok: continue
        m = look(frame); total += 1
        dull += bool([f for f in faults(m) if f != 'only fog'])
    if total and dull / total > .25: bad.append(f'{dull} of {total} looks into it are bad')
    return bad

def main():
    folder = pathlib.Path(sys.argv[1]); wanted = int(sys.argv[2]) if len(sys.argv) > 2 else 4
    day = json.loads((folder / 'day.json').read_text()); good, out = [], {}
    for p in day['pictures']:
        m = look(cv2.imread(str(folder / p['file']))); bad = faults(m, p['faults'])
        if bad: out[p['file']] = bad
        else: good.append((score(m, p['sees']), p, m))
    good.sort(key=lambda g: -g[0]); taken = []
    for s, p, m in good:
        if any((m['same'] != t[2]['same']).sum() < 12 for t in taken): out[p['file']] = ['too like another one']
        elif sum(t[1]['sees'] == p['sees'] for t in taken) >= 1: out[p['file']] = ['enough of that already']
        elif len(taken) < wanted: taken.append((s, p, m))
    bad = film(folder / day.get('video', 'video.mp4'))
    result = dict(pictures=[dict(file=p['file'], sees=p['sees'], score=round(s, 2)) for s, p, _ in taken], video=None if bad else day['video'], videoFaults=bad, left=out)
    (folder / 'post.json').write_text(json.dumps(result, indent=1)); print(json.dumps(result, indent=1))
    sys.exit(0 if taken or not bad else 1)

if __name__ == '__main__': main()
