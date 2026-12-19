"""Makes the window-breaking sound from scratch: SFX_GlassBreak_01 and _02.
Run: python glass_sounds.py "<project>/Assets/HideSeek/Audio". Needs numpy. Fixed seeds, so the same files come
out every time. Replace them with recordings of the same name to swap them."""
import numpy as np, wave, os, sys
SR = 48000
OUT = sys.argv[1]

def band(x, lo, hi):
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR)
    m = np.ones_like(f)
    if lo: m *= f**4 / (f**4 + lo**4)
    if hi: m *= hi**4 / (f**4 + hi**4)
    return np.fft.irfft(X * m, len(x))

def save(name, x, db):
    x = x - x.mean()
    rms = max(np.sqrt((x[j:j + 480]**2).mean()) for j in range(0, max(1, len(x) - 480), 240))
    x = x * (10**(db / 20) / rms)
    x = np.tanh(x * 1.2) / np.tanh(1.2)
    x[-480:] *= np.linspace(1, 0, 480)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    print(name, round(len(x) / SR, 2), "s")

def shatter(seed, total=1.3):
    rng = np.random.default_rng(seed)
    n = int(total * SR); tt = np.arange(n) / SR; y = np.zeros(n)
    # The crack: a hard, bright burst with a little body under it.
    crack = band(rng.standard_normal(n), 1800, 14000) * np.exp(-tt / 0.035)
    body = band(rng.standard_normal(n), 120, 900) * np.exp(-tt / 0.06) * 0.6
    y += crack * 1.4 + body
    # Shards: many tiny ringing pieces, thick at first, then fewer as they settle.
    for _ in range(140):
        at = rng.exponential(0.16) + 0.01
        if at > total - 0.1: continue
        f = rng.uniform(2800, 9500); d = rng.uniform(0.008, 0.05); a = rng.uniform(0.1, 0.5) * np.exp(-at * 2.2)
        k = int(at * SR); m = min(n - k, int(d * 8 * SR)); s = np.arange(m) / SR
        ping = np.sin(2 * np.pi * f * s + rng.uniform(0, 6.3)) + 0.4 * np.sin(2 * np.pi * f * 1.73 * s)
        y[k:k + m] += a * ping * np.exp(-s / d)
    # A few pieces hitting the floor a moment later.
    for _ in range(6):
        at = rng.uniform(0.25, 0.7); k = int(at * SR); m = int(0.06 * SR)
        y[k:k + m] += 0.35 * band(rng.standard_normal(m), 1500, 8000) * np.exp(-np.arange(m) / SR / 0.012)
    return y

save("SFX_GlassBreak_01", shatter(11), -11)
save("SFX_GlassBreak_02", shatter(23), -11)
