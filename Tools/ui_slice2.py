"""
İkinci UI tasarım görselinden (Tools/ui_referans2.webp, saydam zeminli) parçalar -> Assets/_Project/Resources/UI/Ref2/
- Sure.png    : yıldızlı süre kutusu (kum saati ikonu kalır, süre yazısı silinir) — portreler alınmaz
- Pusula.png  : yuvarlak pusula harita çerçevesi (N/E/S/W ve halka kalır, içteki örnek harita silinip koyu doldurulur)
- Ipucu.png   : "[E] | ..." şeridi (ETKİLEŞİM yazısı silinir)
- Mermi.png   : "... | tabanca" paneli (6/6 silinir)
Çalıştırma: uv run --with pillow --with numpy --with opencv-python-headless Tools/ui_slice2.py
"""
import os

import cv2
import numpy as np
from PIL import Image

ROOT = os.path.dirname(__file__)
SRC = os.path.join(ROOT, "ui_referans2.webp")
OUT = os.path.join(ROOT, "..", "Assets", "_Project", "Resources", "UI", "Ref2")

PARTS = [
    ("Sure", (696, 10, 972, 106), [(116, 26, 222, 70)]),
    ("Ipucu", (568, 774, 1102, 882), [(218, 26, 440, 80)]),
    ("Mermi", (1340, 795, 1662, 903), [(46, 28, 134, 84)]),
    ("Pusula", (1348, 26, 1660, 344), []),
]


def text_mask(rgb, rect):
    x0, y0, x1, y1 = rect
    h, w = rgb.shape[:2]
    m = np.zeros((h, w), np.uint8)
    sub = rgb[y0:y1, x0:x1].astype(np.float32)
    lum = sub.mean(axis=2)
    base = np.median(lum)
    hit = lum > base + 25
    m[y0:y1, x0:x1] = hit.astype(np.uint8) * 255
    return cv2.dilate(m, np.ones((5, 5), np.uint8), iterations=1)


def main():
    os.makedirs(OUT, exist_ok=True)
    im = np.asarray(Image.open(SRC).convert("RGBA"))
    for name, (x0, y0, x1, y1), rects in PARTS:
        part = im[y0:y1, x0:x1].copy()
        if rects:
            rgb = np.ascontiguousarray(part[..., :3])
            mask = np.zeros(rgb.shape[:2], np.uint8)
            for r in rects:
                mask |= text_mask(rgb, r)
            bgr = cv2.inpaint(cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR), mask, 6, cv2.INPAINT_TELEA)
            part[..., :3] = cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)
        if name == "Pusula":
            h, w = part.shape[:2]
            cx, cy, rin = 154.0, 162.0, 126.0
            yy, xx = np.mgrid[0:h, 0:w]
            d = np.hypot(xx - cx, yy - cy)
            inner = d < rin
            # harfler korunur
            for (a, b, c, e) in [(126, 26, 176, 64), (24, 142, 68, 184), (252, 142, 290, 184), (134, 252, 174, 292)]:
                inner[b:e, a:c] = False
            # koyu doku: halkanın hemen içindeki boş koyu bölgeden renk
            ring = (d > 108) & (d < 120)
            lum = part[..., :3].mean(axis=2)
            sample = part[..., :3][ring & (lum < 80)].astype(np.float32)
            mean = sample.mean(axis=0) if len(sample) else np.array([40, 38, 36], np.float32)
            rng = np.random.default_rng(2)
            noise = cv2.resize(rng.normal(0, 1, (h // 4 + 1, w // 4 + 1)).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC)
            tex = np.clip(mean[None, None, :] * (1 + 0.07 * noise[..., None]) + rng.normal(0, 3, (h, w, 1)), 0, 255)
            # harf kutularında harf dışındaki koyu pikseller de aynı dokuyla (kare izi kalmasın)
            for (a, b, c, e) in [(126, 26, 176, 64), (24, 142, 68, 184), (252, 142, 290, 184), (134, 252, 174, 292)]:
                box = np.zeros_like(inner)
                box[b:e, a:c] = True
                inner |= box & (d < rin) & (lum < 95)
            inner[40:66, 120:141] = True   # N harfinin solundaki küçük harita kalıntısı
            part[..., :3][inner] = tex[inner].astype(np.uint8)
            part[..., 3][inner] = 255
        Image.fromarray(part).save(os.path.join(OUT, name + ".png"))
        print(name, part.shape[1], "x", part.shape[0])


if __name__ == "__main__":
    main()
