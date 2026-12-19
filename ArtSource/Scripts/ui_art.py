"""Draws the main menu's cartoon UI pieces (buttons, panels, shadow, jagged divider, stripes, floor shadow).
Run: python ui_art.py "<project>/Assets/HideSeek/UI/Art". Needs numpy and pillow. Drawn 4x larger, then shrunk
for smooth edges. White parts are tinted in Unity; the dark outline stays dark."""
import numpy as np, os, sys
from PIL import Image, ImageFilter
OUT = sys.argv[1]; S = 4
INK = (22, 22, 38)

def rounded_mask(w, h, r, inset=0):
    y, x = np.mgrid[0:h, 0:w] + 0.5
    x0, y0, x1, y1 = inset, inset, w - inset, h - inset
    cx = np.clip(x, x0 + r, x1 - r); cy = np.clip(y, y0 + r, y1 - r)
    return ((x - cx) ** 2 + (y - cy) ** 2 <= r * r) & (x >= x0) & (x <= x1) & (y >= y0) & (y <= y1)

def save(name, rgba):
    img = Image.fromarray(rgba, "RGBA")
    img = img.resize((img.width // S, img.height // S), Image.LANCZOS)
    img.save(os.path.join(OUT, name)); print(name, img.size)

def chunky(name, size, radius, outline, lip):
    w = h = size * S; r = radius * S; o = outline * S
    outer = rounded_mask(w, h, r); inner = rounded_mask(w, h, r - o, o)
    img = np.zeros((h, w, 4), np.uint8)
    img[outer] = (*INK, 255)
    face = np.full((h, w), 255, np.uint8)
    if lip:
        y = np.mgrid[0:h, 0:w][0]
        face = np.where(y > h - o - lip * S, 175, 255).astype(np.uint8)            # darker bottom lip
        face = np.where((y < o + 10 * S) & (y > o + 4 * S), 255, face)
    for c in range(3): img[..., c] = np.where(inner, face, img[..., c])
    img[inner, 3] = 255
    save(name, img)

def shadow(name, size, radius, blur):
    w = h = size * S
    m = rounded_mask(w, h, radius * S, blur * S).astype(np.uint8) * 150
    a = np.array(Image.fromarray(m).filter(ImageFilter.GaussianBlur(blur * S / 2)))
    img = np.zeros((h, w, 4), np.uint8); img[..., 3] = a
    save(name, img)

def divider(name, w, h, band, outline, step):
    W, H = w * S, h * S
    pts = []
    for i, y in enumerate(range(0, H + step * S, step * S)):
        pts.append((W / 2 + (1 if i % 2 else -1) * (W / 2 - band * S / 2 - outline * S - 2 * S), y))
    from PIL import ImageDraw
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    d.line(pts, fill=INK + (255,), width=(band + 2 * outline) * S, joint="curve")
    d.line(pts, fill=(255, 255, 255, 255), width=band * S, joint="curve")
    save(name, np.array(img))

def stripes(name, size, period, width, alpha):
    y, x = np.mgrid[0:size * S, 0:size * S]
    on = ((x + y) % (period * S)) < width * S
    img = np.zeros((size * S, size * S, 4), np.uint8); img[..., :3] = 255; img[..., 3] = np.where(on, int(255 * alpha), 0)
    save(name, img)

def blob(name, w, h):
    y, x = np.mgrid[0:h * S, 0:w * S] + 0.5
    d = ((x - w * S / 2) / (w * S / 2)) ** 2 + ((y - h * S / 2) / (h * S / 2)) ** 2
    a = np.clip(1 - d, 0, 1) ** 0.8 * 200
    img = np.zeros((h * S, w * S, 4), np.uint8); img[..., 3] = a.astype(np.uint8)
    save(name, img)

chunky("UI_Button.png", 160, 44, 8, 16)
chunky("UI_Panel.png", 192, 56, 10, 0)
shadow("UI_Shadow.png", 192, 52, 14)
divider("UI_Divider.png", 128, 1024, 30, 8, 128)
stripes("UI_Stripes.png", 64, 32, 12, 0.08)
blob("UI_Blob.png", 128, 48)
