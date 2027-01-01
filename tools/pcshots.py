#!/usr/bin/env python3
"""The PC look against the old one, from the same spots, with the numbers of the look for each picture.
  tools/pcshots.py <build folder> <output folder> [--only name,...] [--only-new] [--cost]
Starts go through when-free.sh (WHEN_FREE names it), silent and off the screen (gamescope draws into memory)."""
import argparse, json, os, pathlib, shutil, subprocess, sys

# name, stage, arg, land, season, weather, hour, seed
PLACES = [
    ('woods-day', 'woods', '', 'Valley', 'Summer', 'clear', 11, 4211),
    ('woods-sunward', 'pc-sunward', '', 'Valley', 'Summer', 'clear', 18, 913),
    ('river-evening', 'pc-river', '', 'River', 'Summer', 'clear', 18.5, 77),
    ('cabin-rain', 'pc-cabin', '', 'Valley', 'Autumn', 'rain', 19, 311),
    ('campfire', 'camp', '', 'Valley', 'Summer', 'clear', 22, 1502),
    ('room-night', 'room', 'reading', 'Valley', 'Autumn', 'clear', 22, 58),
]


def measure(path):
    import numpy
    from PIL import Image
    rgb = numpy.asarray(Image.open(path).convert('RGB'), numpy.float32) / 255
    lum = rgb @ numpy.array([.299, .587, .114], numpy.float32)
    most, least = rgb.max(axis=2), rgb.min(axis=2)
    saturation = numpy.where(most > 0, (most - least) / numpy.maximum(most, 1e-6), 0)
    h = rgb.shape[0]

    def band(a, b):
        mean = rgb[int(h * a):int(h * b)].reshape(-1, 3).mean(axis=0)
        return '#' + ''.join(f'{int(round(v * 255)):02x}' for v in mean)

    return (f'dark5 {numpy.percentile(lum, 5):.3f}  median {numpy.median(lum):.3f}  bright5 {numpy.percentile(lum, 95):.3f}  '
            f'saturation {saturation.mean():.2f}  bands {band(0, 1 / 3)} {band(.52, .68)} {band(.8, 1)}')


def main():
    say = argparse.ArgumentParser()
    say.add_argument('build')
    say.add_argument('out')
    say.add_argument('--only', default='')
    say.add_argument('--only-new', action='store_true')
    say.add_argument('--cost', action='store_true')
    a = say.parse_args()
    build = pathlib.Path(a.build).resolve() / 'Ourwild.x86_64'
    out = pathlib.Path(a.out).resolve()
    out.mkdir(parents=True, exist_ok=True)
    wanted = [p for p in PLACES if not a.only or p[0] in a.only.split(',')]
    jobs = [dict(id=n, stage=s, arg=g, land=l, season=se, weather=w, hour=h, moment=0, seed=seed)
            for n, s, g, l, se, w, h, seed in wanted]
    free = os.environ.get('WHEN_FREE', '/home/neon/.orca/bots/hammy/skills/run-workers/when-free.sh')
    quiet = dict(os.environ, PULSE_SERVER='/dev/null', PIPEWIRE_REMOTE='/dev/null', SDL_AUDIODRIVER='dummy')
    for look in ('new',) if a.only_new or a.cost else ('old', 'new'):
        work = out / 'work' / look
        shutil.rmtree(work, ignore_errors=True)
        work.mkdir(parents=True)
        (work / 'jobs.json').write_text(json.dumps({'jobs': jobs}))
        command = [free, 'taskset', '-c', '0-3', 'timeout', str(120 + 240 * len(jobs)),
                   'gamescope', '--backend', 'headless', '-W', '1920', '-H', '1080', '-w', '1920', '-h', '1080', '--',
                   str(build), '-screen-fullscreen', '0', '-screen-width', '1920', '-screen-height', '1080',
                   '-logFile', str(work / 'game.log'), '-layers', str(work), '-jobs', str(work / 'jobs.json')]
        command.append('-oldlook' if look == 'old' else '-dreamy')
        if a.cost:
            command.append('-pccost')
        with open(work / 'gamescope.log', 'wb') as log:
            subprocess.run(command, env=quiet, stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT)
        for name, *_ in wanted:
            full = sorted((work / name).glob('*/full.png'), key=lambda p: p.parent.name != 'wide')
            if not full:
                print(f'{name} {look}: no picture, see {work}/game.log')
                continue
            shutil.copy(full[0], out / f'{name}-{look}.png')
            print(f'{name:14} {look}: {measure(out / f"{name}-{look}.png")}', flush=True)
        if a.cost:
            for line in (work / 'game.log').read_text(errors='replace').splitlines():
                if line.startswith('pc cost'):
                    print(line)


if __name__ == '__main__':
    sys.exit(main())
