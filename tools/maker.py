#!/usr/bin/env python3
"""Behind tools/maker.sh: picks scenes by the rules of maker_scenes.json, has the game make their layers, sorts the
bad ones out. Out: made.json (the table of what was made), kept/<id>/ (the layers of the good ones), look/<id>.jpg
(every picture, small), sheet-<time>.jpg (one per run), pending/ (a batch not yet sorted)."""
import json, os, pathlib, random, shutil, subprocess, sys, time

HERE = pathlib.Path(__file__).resolve().parent
BATCH = 6            # scenes in one start of the game
UNFINISHED = 'the run did not finish'


def scenes(path=HERE / 'maker_scenes.json'):
    said = json.loads(pathlib.Path(path).read_text())
    return [{**said['defaults'], 'arg': '', 'moment': 0, **one} for one in said['scenes']]


# ---- the mix ----

def combos(scene):
    for land in scene['lands']:
        for season in scene['seasons']:
            for weather in scene['weathers']:
                if season == 'Winter' and weather == 'after':
                    continue
                for hour in scene['hours']:
                    yield land, season, weather, hour


def key(scene, land, season, weather, hour):
    return f'{scene}|{land}|{season}|{weather}|{hour}'


def pick(rows, table, count, dice):
    """The next jobs: what has been made least. The sort first, then the scene, then season, land, weather and hour."""
    seen = {}

    def tally(k):
        scene, land, season, weather, hour = k.split('|')
        entry = table['made'][k]
        note(scene, land, season, weather, hour, entry['ok'] + entry['failed'])

    def note(scene, land, season, weather, hour, n):
        sort = next((r['sort'] for r in rows if r['id'] == scene), scene)
        for name in (('sort', sort), ('scene', scene), ('season', scene, season), ('land', scene, land),
                     ('weather', scene, weather), ('hour', scene, str(hour)), ('all-season', season), ('all-land', land)):
            seen[name] = seen.get(name, 0) + n

    for k in table['made']:
        tally(k)
    jobs, number = [], table['next']
    for _ in range(count):
        row = min(rows, key=lambda r: (seen.get(('sort', r['sort']), 0), seen.get(('scene', r['id']), 0), dice.random()))
        land, season, weather, hour = min(combos(row), key=lambda c: (
            seen.get(('season', row['id'], c[1]), 0), seen.get(('all-season', c[1]), 0),
            seen.get(('land', row['id'], c[0]), 0), seen.get(('all-land', c[0]), 0),
            seen.get(('weather', row['id'], c[2]), 0), seen.get(('hour', row['id'], str(c[3])), 0), dice.random()))
        # The ad's scenes came out well with one number each (the row's): that first, the next after it.
        seed = row.get('seed', 2) + seen.get(('scene', row['id']), 0) if row['stage'] == 'ad' else dice.randrange(1, 100000)
        note(row['id'], land, season, weather, hour, 1)
        jobs.append(dict(id=f"{number:05d}-{row['id']}", scene=row['id'], stage=row['stage'], arg=row['arg'], land=land,
                         season=season, weather=weather, hour=hour, moment=row['moment'], seed=seed))
        number += 1
    return jobs


def batch(rows, table, left, dice):
    """One start of the game: a scene of the ad has it to itself, the staged ones share it."""
    jobs = []
    for job in pick(rows, table, min(BATCH, left), dice):
        if job['stage'] == 'ad':
            if not jobs:
                jobs.append(job)
            break
        jobs.append(job)
    return jobs


def load(path, empty):
    return json.loads(path.read_text()) if path.exists() else empty


def save(path, what):
    part = path.with_suffix('.part')
    part.write_text(json.dumps(what, indent=1))
    part.replace(path)


def results(pending):
    said = load(pending / 'layers.json', {'places': []})
    return {p['place']: p for p in said['places']}


def missing(jobs, done):
    return [j for j in jobs if j['id'] not in done]


# ---- the game ----

def run_game(build, pending, todo, waits):
    save(pending / 'jobs.json', {'jobs': todo})
    command = ['taskset', '-c', '0-3', 'nice', '-n', '10', 'timeout', str(120 + 480 * len(todo)),
               'gamescope', '--backend', 'headless', '-W', '1920', '-H', '1080', '-w', '1920', '-h', '1080', '--',
               str(build), '-screen-fullscreen', '0', '-screen-width', '1920', '-screen-height', '1080',
               '-logFile', str(pending / 'game.log'), '-layers', str(pending), '-jobs', str(pending / 'jobs.json')]
    if waits:
        command.insert(0, waits)
    # No sound server to talk to. gamescope draws into memory, no window.
    quiet = dict(os.environ, PULSE_SERVER='/dev/null', PIPEWIRE_REMOTE='/dev/null', SDL_AUDIODRIVER='dummy')
    with open(pending / 'gamescope.log', 'ab') as log:
        subprocess.run(command, env=quiet, stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT)


def make(build, out, jobs, waits):
    pending = out / 'pending'
    for start in range(3):
        todo = missing(jobs, results(pending))
        if not todo:
            break
        before = len(results(pending))
        run_game(build, pending, todo, waits)
        if len(results(pending)) == before:
            sys.exit(f'maker: the game made nothing, see {pending}/game.log and gamescope.log')
    return results(pending)


# ---- the sorting ----

def reason(row, place, looked):
    """One short reason why this picture is not kept, or None. looked: daily_pick's faults of the wide picture."""
    if place is None:
        return 'the game ended before it'
    if not place.get('ok'):
        return place.get('why') or 'not made'
    seen = place.get('seen', -1)
    if 0 <= seen < .6:
        return f'the subject is hidden: {seen:.0%} of it is seen'
    for view in place['views']:
        share = view.get('subject', -1)
        # Upright is narrower and may hold the subject only in part.
        if share >= 0 and share < row['subject']:
            return f"{view['name']}: subject not in view or too small"
        if view.get('near', 0) > row['near']:
            return f"{view['name']}: blocked by something near the eye"
    words = {'only fog': 'too flat', 'nothing to see': 'too flat', 'something stands before the lens': 'blocked before the lens'}
    for fault in looked:
        if fault not in row['allow'] and fault != 'too dark':
            return words.get(fault, fault)
    return None


def looks(full, light):
    import cv2
    import daily_pick
    m = daily_pick.look(cv2.imread(str(full)))
    # The darkness is the scene's own limit.
    return ['too dark'] if m['light'] < light else [f for f in daily_pick.faults(m) if f != 'too dark']


def quiet(place, full):
    """The side of the wide picture left for words: as the game says, else the third with less going on."""
    if place.get('quiet'):
        return place['quiet']
    import cv2, numpy as np
    edge = np.abs(cv2.Laplacian(cv2.resize(cv2.imread(str(full), cv2.IMREAD_GRAYSCALE), (960, 540), interpolation=cv2.INTER_AREA), cv2.CV_32F))
    return 'left' if edge[:, :320].mean() <= edge[:, 640:].mean() else 'right'


def small(folder, target):
    import cv2, numpy as np
    parts = []
    for shape in ('wide', 'upright'):
        image = cv2.imread(str(folder / shape / 'full.png')) if (folder / shape / 'full.png').exists() else None
        if image is not None:
            parts.append(cv2.resize(image, (round(image.shape[1] * 270 / image.shape[0]), 270), interpolation=cv2.INTER_AREA))
    # A job that failed before it had a picture leaves none.
    if not parts:
        return False
    picture = np.hstack(parts)
    cv2.imwrite(str(target), picture, [cv2.IMWRITE_JPEG_QUALITY, 85])
    return True


def sheet(entries, target):
    import cv2, numpy as np
    tiles = []
    for path, words, good in entries:
        image = cv2.resize(cv2.imread(str(path)), (633, 270)) if path else np.zeros((270, 633, 3), np.uint8)
        label = np.zeros((28, 633, 3), np.uint8)
        cv2.putText(label, words[:75], (6, 20), cv2.FONT_HERSHEY_SIMPLEX, .5, (200, 255, 200) if good else (90, 90, 255), 1, cv2.LINE_AA)
        tiles.append(np.vstack([image, label]))
    while len(tiles) % 2:
        tiles.append(np.zeros_like(tiles[0]))
    cv2.imwrite(str(target), np.vstack([np.hstack(tiles[i:i + 2]) for i in range(0, len(tiles), 2)]), [cv2.IMWRITE_JPEG_QUALITY, 85])


def sort(out, rows, table, jobs, done):
    pending, entries = out / 'pending', []
    for job in jobs:
        row = next(r for r in rows if r['id'] == job['scene'])
        place, folder = done.get(job['id']), pending / job['id']
        full = folder / 'wide' / 'full.png'
        why = reason(row, place, looks(full, row['light']) if full.exists() else [])
        if not why and not full.exists():
            why = 'no picture'
        thumb = out / 'look' / f"{job['id']}.jpg"
        shown = small(folder, thumb)
        side = '' if why else quiet(place, full)
        words = f"{job['id']} {job['season']} {job['land']} {job['weather']} {job['hour']}h: {why or 'ok, words ' + side}"
        print('maker: ' + words, flush=True)
        entries.append((thumb if shown else None, words, not why))
        entry = table['made'].setdefault(key(job['scene'], job['land'], job['season'], job['weather'], job['hour']), {'ok': 0, 'failed': 0})
        entry['failed' if why else 'ok'] += 1
        if not why:
            shutil.rmtree(out / 'kept' / job['id'], ignore_errors=True)
            folder.rename(out / 'kept' / job['id'])
            save(out / 'kept' / job['id'] / 'scene.json', {**job, 'quiet': side, 'views': place['views']})
        table['next'] = max(table['next'], int(job['id'].split('-')[0]) + 1)
    save(out / 'made.json', table)
    # The log of a batch with a failure stays for reading.
    if any(not good for _, _, good in entries) and (pending / 'game.log').exists():
        shutil.copy(pending / 'game.log', out / 'last-failed.log')
    shutil.rmtree(pending)
    return entries


def main():
    if len(sys.argv) != 4:
        sys.exit('usage: maker.sh <build folder> <output folder> <count | minutes as 30m>')
    build = pathlib.Path(sys.argv[1]).resolve() / 'Ourwild.x86_64'
    if not os.access(build, os.X_OK):
        sys.exit(f'maker: no game at {build}')
    out = pathlib.Path(sys.argv[2]).resolve()
    if str(out) == '/tmp' or str(out).startswith('/tmp/'):
        sys.exit('maker: not in /tmp, that is memory and small')
    amount = sys.argv[3]
    minutes = amount.endswith('m')
    if not amount.rstrip('m').isdigit():
        sys.exit('maker: how much is a count like 8, or minutes like 30m')
    most = int(amount.rstrip('m'))
    for name in ('kept', 'look'):
        (out / name).mkdir(parents=True, exist_ok=True)
    waits = os.environ.get('WHEN_FREE', os.path.expanduser('~/.orca/bots/hammy/skills/run-workers/when-free.sh'))
    if not os.access(waits, os.X_OK):
        waits = None
    rows, table = scenes(), load(out / 'made.json', {'next': 1, 'made': {}})
    began, made, entries = time.time(), 0, []

    # What was on the way when a run was stopped is tried again.
    left_over = out / 'pending' / 'layers.json'
    if left_over.exists():
        said = json.loads(left_over.read_text())
        said['places'] = [p for p in said['places'] if p.get('why') != UNFINISHED]
        save(left_over, said)
    try:
        while (time.time() - began < most * 60) if minutes else made < most:
            pending = out / 'pending'
            jobs = load(pending / 'batch.json', [])
            if not jobs:
                shutil.rmtree(pending, ignore_errors=True)
                pending.mkdir()
                jobs = batch(rows, table, BATCH if minutes else most - made, random.Random(table['next']))
                save(pending / 'batch.json', jobs)
            done = make(build, out, jobs, waits)
            entries += sort(out, rows, table, jobs, done)
            made += len(jobs)
    except KeyboardInterrupt:
        print('maker: stopped; the same command goes on from here', file=sys.stderr)
    finally:
        if entries:
            target = out / time.strftime('sheet-%Y%m%d-%H%M%S.jpg')
            sheet(entries, target)
            print(f'maker: {sum(e[2] for e in entries)} of {len(entries)} kept, contact sheet {target}')


if __name__ == '__main__':
    # With -I the script's own folder is not looked into, and daily_pick lies there.
    sys.path.append(str(HERE))
    main()
