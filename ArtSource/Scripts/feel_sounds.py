"""Makes the game-feel sounds from scratch (no recordings): heartbeat, catch hit, denied, breath, cloth, hurt.
Run from anywhere: python feel_sounds.py "<project>/Assets/HideSeek/Audio". Needs numpy. Fixed seed, so the
same files come out every time. Replace any of them with a recording of the same name to swap it."""
import numpy as np, wave, os, sys
SR = 48000
OUT = sys.argv[1]
rng = np.random.default_rng(7)

def t(sec): return np.arange(int(sec * SR)) / SR
def noise(sec): return rng.standard_normal(int(sec * SR))
def band(x, lo, hi):
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR)
    m = np.ones_like(f)
    if lo: m *= f**4 / (f**4 + lo**4)
    if hi: m *= hi**4 / (f**4 + hi**4)
    return np.fft.irfft(X * m, len(x))
def env(n, attack, decay, sec):
    tt = np.arange(n) / SR
    return np.minimum(1, tt / max(attack, 1e-4)) * np.exp(-np.maximum(0, tt - attack) / decay) * (tt < sec)
def sweep(sec, f0, f1, k=8):
    tt = t(sec); f = f1 + (f0 - f1) * np.exp(-tt * k)
    return np.sin(2 * np.pi * np.cumsum(f) / SR)
def place(total, *parts):
    y = np.zeros(int(total * SR))
    for at, x in parts:
        i = int(at * SR); x = x[:len(y) - i]; y[i:i + len(x)] += x
    return y
def save(name, x, db):
    x = x - x.mean()
    rms = max(np.sqrt((x[j:j + 480]**2).mean()) for j in range(0, max(1, len(x) - 480), 240))
    x = x * (10**(db / 20) / rms)
    x = np.tanh(x * 1.1) / np.tanh(1.1) if abs(x).max() > 0.9 else x
    x[-240:] *= np.linspace(1, 0, 240)
    x = np.clip(x, -1, 1)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype("<i2").tobytes())
    print(name, round(len(x) / SR, 2), "s")

def thump(sec, f0, f1, decay, k=12):
    x = sweep(sec, f0, f1, k) * env(int(sec * SR), 0.004, decay, sec)
    return x + 0.25 * band(noise(sec), 0, 300) * env(int(sec * SR), 0.002, decay * 0.4, sec)

# Heartbeat: lub-dub, felt more than heard.
lub = thump(0.25, 75, 42, 0.07); dub = thump(0.22, 68, 40, 0.06)
save("SFX_Heartbeat_01", band(place(0.55, (0.0, lub), (0.17, dub * 0.7)), 25, 220), -12)

# Catch hit: a sharp snap on top of a body thud.
for i, (snap_hi, body) in enumerate([(5000, 95), (4200, 85)], 1):
    snap = band(noise(0.04), 1800, snap_hi) * env(int(0.04 * SR), 0.0005, 0.008, 0.04)
    punch = band(noise(0.12), 200, 1200) * env(int(0.12 * SR), 0.001, 0.025, 0.12)
    thud = sweep(0.3, body * 1.8, body * 0.5, 14) * env(int(0.3 * SR), 0.002, 0.09, 0.3)
    save(f"SFX_CatchHit_0{i}", place(0.4, (0, snap * 0.9), (0.002, punch * 0.6), (0.004, thud)), -9)

# Denied: a dull, muffled knock.
knock = sweep(0.09, 180, 110, 30) * env(int(0.09 * SR), 0.001, 0.02, 0.09)
save("SFX_Denied_01", band(knock + 0.3 * band(noise(0.09), 0, 900) * env(int(0.09 * SR), 0.0005, 0.008, 0.09), 60, 1500), -16)

# Breath: a long, relieved exhale.
n = int(1.2 * SR); tt = np.arange(n) / SR
shape = np.minimum(1, tt / 0.18) * np.exp(-np.maximum(0, tt - 0.18) / 0.45)
air = band(noise(1.2), 350, 2400) + 0.5 * band(noise(1.2), 900, 1300)
air *= 1 + 0.15 * np.sin(2 * np.pi * 5.5 * tt)
save("SFX_Breath_01", air * shape, -20)

# Cloth: a short rustle of fabric.
for i in (1, 2):
    sec = 0.32; n = int(sec * SR)
    grains = np.zeros(n)
    for _ in range(26):
        at = rng.integers(0, int(n * 0.7)); ln = rng.integers(300, 1600)
        g = rng.standard_normal(ln) * np.hanning(ln) * rng.uniform(0.3, 1)
        grains[at:at + ln] += g[:n - at]
    save(f"SFX_Cloth_0{i}", band(grains, 1200, 7000) * env(n, 0.02, 0.12, sec), -22)

# Hurt: a heavy body thud with a little crunch.
body = sweep(0.45, 120, 38, 9) * env(int(0.45 * SR), 0.002, 0.14, 0.45)
crunch = band(noise(0.15), 400, 2500) * env(int(0.15 * SR), 0.001, 0.03, 0.15)
save("SFX_Hurt_01", place(0.5, (0, body), (0.003, crunch * 0.5)), -11)
