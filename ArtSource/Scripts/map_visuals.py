"""Textures for the maps' water and particles, all from maths (no pictures, nothing downloaded).

Writes into Assets/HideSeek/Art/Textures:
  T_Water_Ripples_Normal.png   tiling ripples (tangent-space normal)
  T_Flow_<Water>.png           which way the water runs: R = x, G = z, 0.5 still; B = foam. Up the picture = +z.
  T_Particle_Drop/Leaf/Mote    soft shapes on alpha
Each flow map covers the rectangle around its water (see FlowWaters in HideSeekArenaBuilder.Water.cs).

Pure numpy:  python ArtSource/Scripts/map_visuals.py
"""
import os

import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "HideSeek", "Art", "Textures")


def save(name, channels):
    data = np.flipud(np.clip(np.stack(channels, -1), 0, 1) * 255 + 0.5).astype(np.uint8)
    Image.fromarray(data, {3: "RGB", 4: "RGBA"}[data.shape[-1]]).save(os.path.join(OUT, name + ".png"))
    print(name, data.shape)


def periodic(n, scale, seed):
    """Tiling noise with about `scale` features across, unit spread."""
    f = np.fft.fftfreq(n) * n
    fx, fy = np.meshgrid(f, f)
    r = np.hypot(fx, fy)
    white = np.random.default_rng(seed).standard_normal((n, n))
    h = np.real(np.fft.ifft2(np.fft.fft2(white) * np.exp(-((r - scale) / (scale * 0.35)) ** 2)))
    return h / h.std()


def ripples():
    n = 512
    # Sharp crests, round troughs: folded noise at three sizes.
    h = sum(a * (1 - np.abs(periodic(n, s, k)) * 0.6) for a, s, k in ((1.0, 5, 1), (0.5, 11, 2), (0.22, 24, 3)))
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 6
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 6
    nz = 1 / np.sqrt(dx * dx + dy * dy + 1)
    save("T_Water_Ripples_Normal", [-dx * nz * 0.5 + 0.5, -dy * nz * 0.5 + 0.5, nz * 0.5 + 0.5])


def curl(psi, w, d):
    """Flow with no sources from a stream function: it follows psi's contours, so along an edge where psi is 0."""
    n = psi.shape[0]
    dz, dx = np.gradient(psi, d / n, w / n)
    return dz, -dx


def flow(name, vx, vz, foam):
    top = np.percentile(np.hypot(vx, vz), 99)
    vx, vz = vx / top, vz / top
    over = np.maximum(np.hypot(vx, vz), 1)
    save(name, [vx / over * 0.5 + 0.5, vz / over * 0.5 + 0.5, foam])


def main():
    ripples()
    n = 256
    c = (np.arange(n) + 0.5) / n * 2 - 1
    x, z = np.meshgrid(c, c)

    # Pond (13 x 8.4 m ellipse): one slow turn in each half, meeting under the footbridge in the middle.
    r2 = x * x + z * z
    body = np.clip(1 - r2, 0, None)
    psi = body ** 1.2 * (x * 1.0 + 0.35 * np.sin(3 * z + 1) * np.abs(x)) + body ** 1.5 * periodic(n, 3, 5) * 0.05
    vx, vz = curl(psi, 13.0, 8.4)
    flow("T_Flow_Pond", vx, vz, np.clip((np.sqrt(r2) - 0.86) * 4, 0, 1) * 0.6 + np.exp(-(x / 0.1) ** 2) * 0.35 * body)

    # Fountain (11.3 m basin round a column): outwards from the falling water, with a slight turn.
    r = np.sqrt(r2) + 1e-6
    out = np.clip(1.05 - r, 0, 1) * (r > 0.12)
    flow("T_Flow_Fountain", x / r * out - z / r * 0.45 * out, z / r * out + x / r * 0.45 * out,
         np.clip(1 - np.abs(r - 0.42) * 6, 0, 1) * 0.75 + np.clip((r - 0.93) * 9, 0, 1) * 0.5)

    # Pool in the Testing Grounds (11 x 4 m), fed by a spout in the middle of its north side (+z).
    spout = np.exp(-(x / 0.12) ** 2) * np.clip(z * 0.6 + 0.6, 0, 1)
    psi = np.cos(z * np.pi / 2) * np.sin(x * np.pi) * 1.0
    vx, vz = curl(psi, 11.0, 4.0)
    away = np.exp(-((x * 5.5) ** 2 + ((z - 0.8) * 2) ** 2) / 1.2)
    flow("T_Flow_Pool", vx, vz - spout * 0.8 * np.abs(vz).max(), np.clip(away * 1.1, 0, 1))

    n = 64
    c = (np.arange(n) + 0.5) / n * 2 - 1
    x, y = np.meshgrid(c, c)
    one = np.ones_like(x)
    r = np.hypot(x, y)
    save("T_Particle_Drop", [one, one, one, np.clip((0.8 - np.hypot(x * 1.5, y)) * 6, 0, 1)])
    save("T_Particle_Mote", [one, one, one, np.clip(1 - r, 0, 1) ** 2])
    leaf = np.abs(x) < 0.55 * np.clip(1 - y * y, 0, 1) * (1 - 0.35 * y)
    vein = 1 - 0.25 * np.exp(-(x / 0.05) ** 2)
    save("T_Particle_Leaf", [vein, vein, vein, leaf.astype(float)])


if __name__ == "__main__":
    main()
