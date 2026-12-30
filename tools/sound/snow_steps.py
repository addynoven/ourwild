"""Make our own steps on snow: many tiny dry cracks under a soft thud. Writes snow01..03.ogg; needs ffmpeg.

    python3 -I tools/sound/snow_steps.py
"""
import math
import os
import random
import struct
import subprocess
import wave

RATE = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "Assets", "Wildbrush", "Features", "Sound", "Resources", "Sound")
WORK = "/storage/tmp-wildbrush/wm-seasons"


def step(seed, length=.34):
    r = random.Random(seed)
    n = int(RATE * length)
    data = [0.0] * n
    # The thud of the sole: dull noise, gone quickly.
    low = 0.0
    for i in range(n):
        t = i / RATE
        low += (r.uniform(-1, 1) - low) * .05
        data[i] = low * 1.6 * math.exp(-t * 22) * min(1, t / .006)
    # The crunch: grains, thickest as the weight comes down and again as the toe leaves.
    for _ in range(520):
        at = r.gauss(.07, .035) if r.random() < .65 else r.gauss(.18, .03)
        start, size = int(max(0, at) * RATE), r.randint(20, 130)
        if start + size >= n:
            continue
        loud, soft, previous = r.random() ** 2.5 * .55, r.uniform(.25, .75), 0.0
        for k in range(size):
            previous += (r.uniform(-1, 1) - previous) * soft
            data[start + k] += previous * loud * (1 - k / size) ** 2
    # Take off what is below a footfall, fade the tail, level them alike.
    last, last_in = 0.0, 0.0
    for i in range(n):
        last = .985 * (last + data[i] - last_in)
        last_in = data[i]
        data[i] = last * min(1, (n - i) / (RATE * .08))
    top = max(abs(v) for v in data)
    return [v * .6 / top for v in data]


os.makedirs(WORK, exist_ok=True)
for number in (1, 2, 3):
    path = os.path.join(WORK, f"snow0{number}.wav")
    with wave.open(path, "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(b"".join(struct.pack("<h", int(v * 32767)) for v in step(number * 97)))
    subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-y", "-i", path, "-c:a", "libvorbis", "-q:a", "4",
                    os.path.join(OUT, f"snow0{number}.ogg")], check=True)
    os.remove(path)
    print(f"snow0{number}.ogg")
