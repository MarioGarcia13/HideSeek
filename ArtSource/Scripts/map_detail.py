"""Tiling surface detail for the maps (high detail pass, model 7).

Bakes one tileable normal map and one mask per surface family into Assets/HideSeek/Art/Textures:
T_Map<Family>_Normal.png and T_Map<Family>_Mask.png (R occlusion, G curvature with 0.5 flat, B roughness,
A height with 1 the face and 0 the deepest joint, read by the shader's displacement), the first three the same
channels as the props' baked maps. Each texture is 1024 px and covers 4 m, so every map surface has the
same density: 256 px per metre. The toon shader lays them on in world space (_DETAIL_WORLD), u along the wall and
v up (on floors u along x), so bricks run level and courses line up across separate wall pieces.

Pure numpy, no Blender:  python ArtSource/Scripts/map_detail.py [family ...]
It also writes ArtSource/Previews/ENV_MapSurfaces_HD.png, every family lit from the top left.

Heights are in metres, so the normal map is the true slope. Patterns are 2 cm or larger, as in the Style Bible:
joints, grain and pores live here, never in the meshes.
"""
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "HideSeek", "Art", "Textures")
PREVIEW = os.path.join(ROOT, "ArtSource", "Previews", "ENV_MapSurfaces_HD.png")
N = 1024          # pixels per side
TILE = 4.0        # metres per side
PX = TILE / N     # metres per pixel
U, V = np.meshgrid((np.arange(N) + 0.5) * PX, (np.arange(N) + 0.5) * PX)   # row = v (up), column = u
FREQ = np.fft.fftfreq(N, d=PX)                                               # cycles per metre
FU, FV = np.meshgrid(FREQ, FREQ)
FR = np.hypot(FU, FV)


def rng(seed):
    return np.random.default_rng(seed)


def blur(h, sigma_m):
    """Periodic gaussian blur, sigma in metres."""
    return np.real(np.fft.ifft2(np.fft.fft2(h) * np.exp(-2 * (np.pi * sigma_m * FR) ** 2)))


def noise(scale_m, seed, stretch=(1.0, 1.0)):
    """Tileable band-limited noise with features about scale_m across, unit standard deviation.
    stretch=(su, sv) makes features su times longer along u and sv times along v (wood grain)."""
    white = rng(seed).standard_normal((N, N))
    f = np.hypot(FU * stretch[0], FV * stretch[1])
    band = np.exp(-((f * scale_m - 1.0) ** 2) / 0.5) + np.exp(-(f * scale_m) ** 2 / 0.25) * 0.6
    n = np.real(np.fft.ifft2(np.fft.fft2(white) * band))
    return (n - n.mean()) / (n.std() + 1e-9)


def bond(w, h, joint, offset=0.5, seed=0):
    """Running-bond blocks w x h metres (joint included): distance inside the block to its nearest joint edge
    (metres, 0 at the joint centre line) and a random value per block in [0, 1)."""
    row = np.floor(V / h).astype(int)
    rows = int(round(TILE / h))
    if offset == "random":
        shift = rng(seed).random(rows)[row % rows] * w
    else:
        shift = (row % 2) * offset * w
    uu = U + shift
    col = np.floor(uu / w).astype(int)
    cols = int(round(TILE / w))
    du = np.minimum(uu - col * w, (col + 1) * w - uu)
    dv = np.minimum(V - row * h, (row + 1) * h - V)
    ids = rng(seed + 1).random((rows, cols))
    return np.minimum(du, dv) - joint / 2.0, ids[row % rows, col % cols], du - joint / 2.0, dv - joint / 2.0


def blocks(d, depth, round_m):
    """Height of blocks with recessed joints: -depth in the joint, rising over round_m to the face."""
    return -depth * (1.0 - np.clip(d / round_m, 0.0, 1.0) ** 0.6) * (d > -1)


def worley(cell_m, seed):
    """Tileable distance to the nearest random point (cells cell_m across), in metres, and the point's id."""
    cells = int(round(TILE / cell_m))
    pts = rng(seed).random((cells, cells, 2))
    cx = np.floor(U / cell_m).astype(int)
    cy = np.floor(V / cell_m).astype(int)
    best = np.full((N, N), 1e9)
    ident = np.zeros((N, N))
    for oy in (-1, 0, 1):
        for ox in (-1, 0, 1):
            gx, gy = (cx + ox) % cells, (cy + oy) % cells
            px = (cx + ox + pts[gy, gx, 0]) * cell_m
            py = (cy + oy + pts[gy, gx, 1]) * cell_m
            d = np.hypot(U - px, V - py)
            closer = d < best
            best = np.where(closer, d, best)
            ident = np.where(closer, (gy * cells + gx) / (cells * cells), ident)
    return best, ident


def grid(size, joint):
    """Square grid (tiles, slabs): distance to the nearest joint edge."""
    du = np.abs(((U + size / 2) % size) - size / 2)
    dv = np.abs(((V + size / 2) % size) - size / 2)
    return np.minimum(du, dv) - joint / 2.0


# Each family: height (metres) and roughness, both N x N.
def fam_brick():
    d, ids, _, _ = bond(0.25, 0.08, 0.012, seed=11)
    h = blocks(d, 0.005, 0.006) + (ids - 0.5) * 0.0012 + noise(0.02, 12) * 0.00025 + noise(0.006, 13) * 0.00012
    return h, np.where(d < 0, 0.95, 0.82 + ids * 0.06)


def fam_plaster():
    h = noise(0.35, 21) * 0.0006 + noise(0.025, 22) * 0.00022
    return h, 0.68 + noise(0.5, 23) * 0.03


def fam_tile():
    d = grid(0.5, 0.008)
    ids = rng(31).random((8, 8))[(np.floor(V / 0.5).astype(int)) % 8, (np.floor(U / 0.5).astype(int)) % 8]
    h = blocks(d, 0.0025, 0.004) + (ids - 0.5) * 0.0004 + noise(0.08, 32) * 0.00008
    return h, np.where(d < 0, 0.9, 0.3 + noise(0.2, 33) * 0.04)


def fam_wood():
    d, ids, du, dv = bond(4.0 / 3.0, 0.16, 0.006, offset="random", seed=41)
    grain = noise(0.02, 42, stretch=(0.04, 1.0)) * 0.00035 + noise(0.006, 43, stretch=(0.05, 1.0)) * 0.00012
    h = blocks(d, 0.0025, 0.005) + grain + (ids - 0.5) * 0.0006
    return h, np.where(d < 0, 0.92, 0.72 + ids * 0.08)


def fam_carpet():
    h = noise(0.015, 51) * 0.0005 + noise(0.12, 52) * 0.0004
    return h, np.full((N, N), 0.95)


def fam_concrete():
    d = grid(1.0, 0.006)
    pores, _ = worley(0.03, 61)
    h = blocks(d, 0.003, 0.003) + noise(0.4, 62) * 0.0005 - np.clip(0.004 - pores, 0, None) * 0.25
    return h, 0.85 + noise(0.3, 63) * 0.03


def fam_paving():
    d, ids, _, _ = bond(0.4, 0.2, 0.01, seed=71)
    h = blocks(d, 0.004, 0.006) + (ids - 0.5) * 0.0015 + noise(0.03, 72) * 0.0002
    return h, np.where(d < 0, 0.95, 0.84 + ids * 0.05)


def fam_asphalt():
    # Small stones pressed into a binder: low domes 1.5 cm apart, flattened on top by the roller.
    stones, ids = worley(0.015, 81)
    h = np.minimum(np.sqrt(np.clip(0.008 ** 2 - stones ** 2, 0, None)), 0.005) * 0.5 + noise(0.25, 82) * 0.0006
    return h - h.mean(), np.where(stones < 0.006, 0.8, 0.95) - ids * 0.04


def fam_grass():
    h = noise(0.06, 91) * 0.0025 + noise(0.02, 92, stretch=(1.0, 0.6)) * 0.0012
    return h, np.full((N, N), 0.95)


def fam_gravel():
    stones, ids = worley(0.03, 101)
    h = np.sqrt(np.clip(0.015 ** 2 - stones ** 2, 0, None)) * 0.4 + ids * 0.001
    return h, 0.88 + ids * 0.06


def fam_sand():
    # Wind ripples about 8 cm apart, wandering, with fine grain on top.
    ripple = np.sin(2 * np.pi * (V / 0.08 + noise(0.5, 151) * 0.35))
    h = ripple * 0.0015 + noise(0.3, 152) * 0.002 + noise(0.02, 153) * 0.0003
    return h, np.full((N, N), 0.93)


def fam_stone():
    d, ids, _, _ = bond(0.5, 0.25, 0.015, seed=111)
    h = blocks(d, 0.006, 0.02) + noise(0.06, 112) * 0.0012 + noise(0.02, 113) * 0.0004 + (ids - 0.5) * 0.002
    return h, np.where(d < 0, 0.95, 0.88 + ids * 0.04)


def fam_metal():
    h = noise(0.02, 121) * 0.00008 + noise(0.6, 122) * 0.0003
    return h, 0.4 + noise(0.4, 123) * 0.03


def fam_roof():
    # Shingle courses 10 cm high: each course's lower edge sits 6 mm proud of the one below it and thins upwards;
    # the slots between tabs are shallow and run only down the exposed part.
    row_h = 0.1
    d, ids, du, dv = bond(0.25, row_h, 0.008, seed=131)
    ramp = (V % row_h) / row_h
    slot = np.where(du < 0, -0.0015 * (1.0 - ramp), 0.0)
    h = (1.0 - ramp) * 0.006 + slot + noise(0.03, 132) * 0.0003 + (ids - 0.5) * 0.0008
    return h, 0.88 + ids * 0.06


def fam_hedge():
    clumps, ids = worley(0.1, 141)
    h = -clumps * 0.12 + noise(0.04, 142) * 0.004 + noise(0.015, 143) * 0.0015
    return h - h.mean(), 0.9 + ids * 0.05


FAMILIES = {
    "Brick": fam_brick, "Plaster": fam_plaster, "Tile": fam_tile, "Wood": fam_wood, "Carpet": fam_carpet,
    "Concrete": fam_concrete, "Paving": fam_paving, "Asphalt": fam_asphalt, "Grass": fam_grass,
    "Gravel": fam_gravel, "Sand": fam_sand, "Stone": fam_stone, "Metal": fam_metal, "Roof": fam_roof, "Hedge": fam_hedge,
}


def bake(name):
    h, rough = FAMILIES[name]()
    # Slopes by central differences, wrapping round the tile edge so it tiles.
    dhdu = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) / (2 * PX)
    dhdv = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) / (2 * PX)
    n = np.stack([-dhdu, -dhdv, np.ones_like(h)], axis=-1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    cavity = blur(h, 0.012) - h
    ao = 1.0 - np.clip(cavity * 160.0, 0.0, 0.55)
    curv = 0.5 + np.clip((h - blur(h, 0.005)) * 250.0, -0.5, 0.5)
    rough = np.clip(rough, 0.0, 1.0)
    # Image row 0 is the top (v = 1): flip so v runs up the picture, as Unity reads it.
    normal = np.flipud(((n * 0.5 + 0.5) * 255.0 + 0.5).astype(np.uint8))
    # Height for the displacement: the 2nd to 98th percentile spread over 0 to 1, softened to about a centimetre so the
    # view ray's steps do not catch on single grains.
    soft = blur(h, 0.004)
    low, high = np.percentile(soft, [2, 98])
    relief = np.clip((soft - low) / max(high - low, 1e-6), 0.0, 1.0)
    mask = np.flipud((np.stack([ao, curv, rough, relief], axis=-1) * 255.0 + 0.5).astype(np.uint8))
    Image.fromarray(normal, "RGB").save(os.path.join(OUT, f"T_Map{name}_Normal.png"))
    Image.fromarray(mask, "RGBA").save(os.path.join(OUT, f"T_Map{name}_Mask.png"))
    # Preview: a 1 m square, lit from the top left, times the occlusion.
    light = np.array([-0.5, 0.5, 0.7]); light /= np.linalg.norm(light)
    shade = np.clip(n @ light, 0, 1) * 0.75 + 0.25
    shade = shade * (0.6 + 0.4 * ao)
    crop = np.flipud(shade)[:256, :256]
    slope = float(np.percentile(np.degrees(np.arccos(n[..., 2])), 99))
    print(f"{name:9s} relief {1000 * (h.max() - h.min()):5.1f} mm  99% slope {slope:4.1f} deg  "
          f"occlusion min {ao.min():.2f}  roughness {rough.mean():.2f}")
    return crop


def main():
    names = [a for a in sys.argv[1:] if a in FAMILIES] or list(FAMILIES)
    tiles = [(name, bake(name)) for name in names]
    if len(tiles) == len(FAMILIES):
        cols = 8
        sheet = np.ones((2 * 280, cols * 266)) * 0.15
        for i, (_, t) in enumerate(tiles):
            r, c = divmod(i, cols)
            sheet[r * 280 + 5: r * 280 + 261, c * 266 + 5: c * 266 + 261] = t
        Image.fromarray((np.clip(sheet, 0, 1) * 255).astype(np.uint8), "L").save(PREVIEW)
        print("preview", PREVIEW, "(1 m of each, rows:", ", ".join(n for n, _ in tiles), ")")


if __name__ == "__main__":
    main()
