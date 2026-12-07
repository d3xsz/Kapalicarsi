"""
Üçüncü UI tasarım sayfasından (Tools/ui_referans3.webp, saydam zeminli) parçalar -> Assets/_Project/Resources/UI/Ref3/
Kayıpsız: kırpma ve yazı silme dışında yeniden boyutlandırma yok (PNG).
- Satir      : takım arkadaşı satırı (avatar, yeşil nokta, hoparlör kalır; ad silinir)
- Sure       : skor panelinin sadece orta kutusu (süre + faz; ikisi de silinir) — puan kanatları alınmaz
- Harita     : kare harita çerçevesi (N, +/-, konum düğmeleri kalır; içteki örnek harita koyu doldurulur)
- Bildirim   : dükkân ikonlu, oklu bildirim kutusu (yazı silinir)
- Odul       : kese ikonlu ödül kutusu (yazılar silinir)
- Yanlis     : kırmızı "!" uyarı kutusu (yazı silinir)
- Ipucu      : "[E] ..." şeridi (yazı silinir), Cubuk: ilerleme rayı (altın dolgu silinir), CubukDolgu: altın dolgu parçası
- Mermi      : tabanca + "6 / 6" paneli (sayı silinir)
- BolgeIc/BolgeOrta/BolgeDis : bölge rozetleri
Çalıştırma: uv run --with pillow --with numpy --with opencv-python-headless Tools/ui_slice3.py
"""
import os

import cv2
import numpy as np
from PIL import Image

ROOT = os.path.dirname(__file__)
SRC = os.path.join(ROOT, "ui_referans3.webp")
OUT = os.path.join(ROOT, "..", "Assets", "_Project", "Resources", "UI", "Ref3")

SKOR_X = 435 + 268
PARTS = [
    ("Satir", (42, 97, 377, 164), [(94, 14, 218, 54)]),
    ("Sure", (SKOR_X, 84, 435 + 534, 226), [(334 - 268, 26, 478 - 268, 84), (362 - 268, 98, 452 - 268, 126)]),
    ("Harita", (1306, 35, 1640, 404), []),
    ("Bildirim", (26, 360, 553, 459), [(138, 22, 470, 74)]),
    ("Odul", (28, 479, 424, 598), [(162, 22, 322, 104)]),
    ("Yanlis", (43, 609, 431, 711), [(146, 26, 276, 70)]),
    ("Ipucu", (642, 487, 1063, 561), [(138, 12, 352, 60)]),
    ("Mermi", (591, 758, 948, 864), [(202, 26, 298, 88)]),
    ("BolgeIc", (1169, 441, 1300, 612), []),
    ("BolgeOrta", (1320, 441, 1452, 612), []),
    ("BolgeDis", (1472, 441, 1604, 612), []),
]


def text_mask(rgb, rect):
    x0, y0, x1, y1 = rect
    h, w = rgb.shape[:2]
    x0, y0, x1, y1 = max(0, x0), max(0, y0), min(w, x1), min(h, y1)
    m = np.zeros((h, w), np.uint8)
    sub = rgb[y0:y1, x0:x1].astype(np.float32)
    lum = sub.mean(axis=2)
    base = np.median(lum)
    sat = sub.max(axis=2) - sub.min(axis=2)
    hit = (lum > base + 25) | ((sat > 55) & (lum > base + 8))
    m[y0:y1, x0:x1] = hit.astype(np.uint8) * 255
    return cv2.dilate(m, np.ones((5, 5), np.uint8), iterations=1)


def dark_texture(part, sample_mask, seed):
    h, w = part.shape[:2]
    sample = part[..., :3][sample_mask].astype(np.float32)
    mean = sample.mean(axis=0) if len(sample) > 20 else np.array([38, 34, 31], np.float32)
    rng = np.random.default_rng(seed)
    noise = cv2.resize(rng.normal(0, 1, (h // 4 + 1, w // 4 + 1)).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC)
    return np.clip(mean[None, None, :] * (1 + 0.07 * noise[..., None]) + rng.normal(0, 3, (h, w, 1)), 0, 255)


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
        f = part[..., :3].astype(np.float32)
        r_, g_, b_ = f[..., 0], f[..., 1], f[..., 2]
        if name == "Sure":
            # yandaki mavi/kırmızı puan kanatlarından kalan parçaları saydam yap
            # orta kutunun kendi şekli: üst kat yukarı doğru genişler, alt kat yanlara açılır
            h, w = part.shape[:2]
            poly = np.array([(1, 1), (w - 2, 1), (w - 30, 88), (w - 3, h - 3), (3, h - 3), (30, 88)], np.int32)
            shape = np.zeros((h, w), np.uint8)
            cv2.fillPoly(shape, [poly], 255)
            shape = cv2.GaussianBlur(shape, (3, 3), 0)
            part[..., 3] = (part[..., 3].astype(np.float32) * shape / 255).astype(np.uint8)
        if name == "Harita":
            h, w = part.shape[:2]
            inner = np.zeros((h, w), bool)
            inner[40:h - 16, 22:w - 18] = True
            inner[0:56, 148:212] = False                 # N rozeti
            inner[208:h - 18, 274:w - 14] = False        # + / - / konum düğmeleri
            frame_like = (r_ - b_ > 80) & (f.mean(axis=2) > 80)
            inner &= ~frame_like
            lum = f.mean(axis=2)
            tex = dark_texture(part, inner & (lum < 55), 3)
            part[..., :3][inner] = tex[inner].astype(np.uint8)
            part[..., 3][inner] = 255
        Image.fromarray(part).save(os.path.join(OUT, name + ".png"))
        print(name, part.shape[1], "x", part.shape[0])

    # ilerleme çubuğu (Ipucu altındaki ray)
    bx0, by0, bx1, by1 = 642, 559, 1063, 601
    bar = im[by0:by1, bx0:bx1].copy()
    gy0, gy1, gx0, gx1 = 13, 28, 32, 166   # altın dolgunun yeri (görselde ölçüldü)
    Image.fromarray(bar[gy0:gy1, gx0 + 8:gx1 - 8].copy()).save(os.path.join(OUT, "CubukDolgu.png"))
    # rayın boş kısmından şerit alıp altın dolgunun üstüne kopyala
    empty = bar[:, gx1 + 30:gx1 + 70].copy()
    for x in range(gx0 - 2, gx1 + 4, 40):
        ww = min(40, gx1 + 4 - x)
        bar[:, x:x + ww] = empty[:, :ww]
    Image.fromarray(bar).save(os.path.join(OUT, "Cubuk.png"))
    print("Cubuk", bar.shape[1], "x", bar.shape[0], "dolgu alanı x", gx0, gx1, "y", gy0, gy1)


if __name__ == "__main__":
    main()
