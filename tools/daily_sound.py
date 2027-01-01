#!/usr/bin/env python3
"""The sound of a daily film: one calm piece of music from first to last picture, the film's own sounds softly under it.
use: daily_sound.py <folder of a day> <music file> <start in the music, s> [seconds cut from the front]   ->  post.mp4 in the folder
The film's own sound is cut hard between scenes: every scene
fades in and out, and little above 2.3 kHz is kept (birds beep at 3.1, 4.7 and 7.7 kHz)."""
import json, subprocess, sys
import numpy as np
from scipy import signal as sg
from scipy.io import wavfile
SR = 48000
day, music, start = sys.argv[1].rstrip('/'), sys.argv[2], float(sys.argv[3])
db = lambda d: 10 ** (d / 20)
rms = lambda x: np.sqrt((x ** 2).mean()) + 1e-9
def load(f, ss=0, t=None):
    c = ['ffmpeg', '-v', 'error', '-ss', str(ss)] + (['-t', str(t)] if t else []) + ['-i', f, '-vn', '-ac', '2', '-ar', str(SR), '-f', 'f32le', '-']
    return np.frombuffer(subprocess.run(c, capture_output=True, check=True).stdout, np.float32).reshape(-1, 2).astype(float)
info = json.load(open(day + '/day.json')); film = day + '/video.mp4'
if len(sys.argv) > 4:  # the walk at the front is long for people who scroll by
    cut = float(sys.argv[4]); film = day + '/short.mp4'
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-ss', str(cut), '-i', day + '/video.mp4', '-c:v', 'libx264', '-crf', '17', '-preset', 'medium', '-pix_fmt', 'yuv420p', '-threads', '6', '-c:a', 'aac', '-b:a', '256k', film], check=True)
    for s in info['scenes']: s['at'] -= cut
secs = float(subprocess.run(['ffprobe', '-v', 'error', '-select_streams', 'v', '-show_entries', 'stream=duration', '-of', 'csv=p=0', film], capture_output=True, text=True).stdout)
L = int(secs * SR); t = np.arange(L) / SR
m = load(music, start, secs + 1)
if len(m) < L: sys.exit(f'the music is too short: {len(m) / SR:.1f} s from {start} s, the film has {secs:.1f} s')
def calm(x):  # as in ad/mix.py: a high note may not stand out over the rest
    f, _, Z = sg.stft(x, SR, nperseg=4096, noverlap=3072); mag = 20 * np.log10(np.abs(Z) + 1e-9)
    line = np.interp(f, [0, 300, 440, 660, 1000, 2000, 5000, 24000], [0, 0, -26, -36, -41, -49, -58, -72])
    over = np.maximum(0, mag - line[:, None]) * .8; over[f < 330] = 0
    over = sg.lfilter([.22], [1, -.78], over[:, ::-1], axis=1)[:, ::-1]; over = sg.lfilter([.35], [1, -.65], over, axis=1)
    k = np.hanning(7) / np.hanning(7).sum(); over = np.apply_along_axis(lambda c: np.convolve(c, k, 'same'), 0, over)
    tilt = np.interp(f, [0, 60, 200, 900, 2500, 8000, 24000], [-6, 2, 2.5, 0, -3.5, -7, -14])
    return sg.istft(Z * db(tilt[:, None] - over), SR, nperseg=4096, noverlap=3072)[1][:len(x)]
m = np.stack([calm(m[:, 0]), calm(m[:, 1])], 1)[:L]; m *= db(-19) / rms(m)
own = load(film)[:L]; own = np.pad(own, ((0, L - len(own)), (0, 0)))
own = sg.sosfiltfilt(sg.butter(6, [90, 2300], 'band', fs=SR, output='sos'), own, axis=0)
gate = np.ones(L)
for s in info['scenes']:
    if s['at'] > .5: gate *= np.clip(np.abs(t - s['at']) / .45, 0, 1) ** 1.5
own *= gate[:, None]; own *= db(-33) / rms(own)
peak = np.abs(own).max(1); level = sg.sosfiltfilt(sg.butter(1, 6, 'low', fs=SR, output='sos'), peak)
own *= np.minimum(1, .09 / np.maximum(level, 1e-6))[:, None]  # a knock or a wave never jumps out
out = m * np.interp(t, [0, 1, secs - 3, secs], [0, 1, 1, 0])[:, None] + own * np.interp(t, [0, .4, secs - 1.2, secs], [0, 1, 1, 0])[:, None]
wavfile.write(day + '/mix.wav', SR, (out * .7).astype(np.float32))
subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', film, '-i', day + '/mix.wav', '-map', '0:v', '-map', '1:a', '-c:v', 'copy', '-af', 'loudnorm=I=-16:TP=-1.5:LRA=11', '-ar', '48000', '-c:a', 'aac', '-b:a', '192k', '-shortest', '-movflags', '+faststart', day + '/post.mp4'], check=True)
