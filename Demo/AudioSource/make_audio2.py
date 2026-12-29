# Synthesizes loops for the occlusion scenario (numpy, no third-party samples).
import sys, wave
import numpy as np
SR = 48000; out = sys.argv[1]; rng = np.random.default_rng(11)

def save(name, x):
    x = np.asarray(x, dtype=np.float64); x = x / (np.max(np.abs(x)) + 1e-9) * 0.8
    with wave.open(f"{out}/{name}.wav", 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype('<i2').tobytes())
    print(name, round(len(x) / SR, 3), 's')

# Generator: an engine-like buzz. A 55 Hz tone with harmonics shaped by a wide bump around 600 Hz,
# so it stays audible on small speakers, pulsing 8 times a second. The length is a multiple
# of every period used - a click-free loop.
n = SR * 4; t = np.arange(n) / SR
phase = rng.uniform(0, 2 * np.pi, 40)
gen = sum(np.sin(2 * np.pi * 55 * k * t + phase[k]) * (0.25 + np.exp(-((55 * k - 600) / 350.0) ** 2)) / k ** 0.5
          for k in range(1, 40))
gen *= 0.65 + 0.35 * np.sin(2 * np.pi * 8 * t) ** 2
noise = rng.standard_normal(n); noise = np.convolve(noise, np.ones(24) / 24, mode='same')
save('amb_generator', gen + noise * 0.8)

# Drips: three drips over 3 seconds, each a short sine with a falling pitch
n = SR * 3; x = np.zeros(n)
for at, f0 in [(0.2, 1900), (1.3, 2300), (2.1, 1700)]:
    m = int(0.09 * SR); tt = np.arange(m) / SR
    f = f0 * (1 + 0.6 * np.exp(-tt / 0.01))
    drop = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-tt / 0.025)
    i = int(at * SR); x[i:i + m] += drop
save('amb_drip', x)
