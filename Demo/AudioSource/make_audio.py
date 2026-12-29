# Synthesizes original sounds for the FMOD User Properties demo (numpy, no third-party samples).
import sys, wave
import numpy as np

SR = 48000
out = sys.argv[1]
rng = np.random.default_rng(7)

def save(name, x):
    x = np.asarray(x, dtype=np.float64)
    x = x / (np.max(np.abs(x)) + 1e-9) * 0.8
    pcm = (x * 32767).astype('<i2')
    with wave.open(f"{out}/{name}.wav", 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    print(name, round(len(x) / SR, 3), 's')

def env(n, a=0.002, d=0.2):
    t = np.arange(n) / SR
    return np.minimum(t / a, 1.0) * np.exp(-t / d)

def lowpass(x, cutoff):
    a = np.exp(-2 * np.pi * cutoff / SR); y = np.empty_like(x); z = 0.0
    for i, v in enumerate(x):
        z = (1 - a) * v + a * z; y[i] = z
    return y

def note(freq, dur, kind='saw', d=0.25):
    n = int(dur * SR); t = np.arange(n) / SR
    if kind == 'saw':
        s = sum(np.sin(2 * np.pi * freq * k * t) / k for k in range(1, 9))
    else:
        s = np.sin(2 * np.pi * freq * t)
    return s * env(n, 0.004, d)

def kick(dur=0.3):
    n = int(dur * SR); t = np.arange(n) / SR
    f = 45 + 110 * np.exp(-t / 0.03)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.12)

def hat(dur=0.05):
    n = int(dur * SR)
    return np.diff(rng.standard_normal(n + 1)) * np.exp(-np.arange(n) / SR / 0.012) * 0.3

def music(name, bpm, beats_per_bar, bars, root, scale):
    beat = 60.0 / bpm
    total = int(round(bars * beats_per_bar * beat * SR))
    x = np.zeros(total + SR)
    def put(sig, at, gain=1.0):
        i = int(round(at * SR)); x[i:i + len(sig)] += sig * gain
    for bar in range(bars):
        deg = [0, 5, 3, 4][bar % 4]
        bass = root * 2 ** (scale[deg % len(scale)] / 12) / 2
        for b in range(beats_per_bar):
            t0 = (bar * beats_per_bar + b) * beat
            put(kick(), t0, 1.0 if b == 0 else 0.7)
            put(hat(), t0 + beat / 2, 1.0)
            put(note(bass, beat * 0.9, 'saw', 0.18), t0, 0.5)
            for s in range(2):
                st = scale[(deg + [0, 2, 4, 2][(b * 2 + s) % 4]) % len(scale)]
                put(note(root * 2 ** (st / 12) * 2, beat * 0.45, 'sin', 0.12), t0 + s * beat / 2, 0.25)
    save(name, x[:total])  # exactly a whole number of bars - a click-free loop

minor = [0, 2, 3, 5, 7, 8, 10]
music('music_night_run', 128, 4, 4, 220.0, minor)      # A minor, 4/4
music('music_slow_dawn', 90, 3, 4, 146.83, minor)      # D minor, 3/4

def impact_wood():
    n = int(0.35 * SR); t = np.arange(n) / SR
    body = sum(np.sin(2 * np.pi * f * t) * np.exp(-t / d) for f, d in [(180, 0.06), (410, 0.035), (760, 0.02)])
    return body + lowpass(rng.standard_normal(n), 1800) * np.exp(-t / 0.012) * 2

def impact_metal():
    n = int(1.4 * SR); t = np.arange(n) / SR
    ring = sum(np.sin(2 * np.pi * f * t) * np.exp(-t / d) * g for f, d, g in
               [(523, 0.5, 1), (1244, 0.4, 0.8), (2093, 0.3, 0.6), (3411, 0.2, 0.5), (5120, 0.12, 0.4)])
    return ring + rng.standard_normal(n) * np.exp(-t / 0.004) * 1.5

def impact_carpet():
    n = int(0.25 * SR); t = np.arange(n) / SR
    return lowpass(rng.standard_normal(n), 350) * np.exp(-t / 0.03) * 3 + np.sin(2 * np.pi * 90 * t) * np.exp(-t / 0.04)

save('impact_wood', impact_wood())
save('impact_metal', impact_metal())
save('impact_carpet', impact_carpet())
