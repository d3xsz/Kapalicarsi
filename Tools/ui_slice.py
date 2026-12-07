"""
Kullanıcının verdiği UI tasarım görselinden (Tools/ui_referans.webp, saydam zeminli) oyunda kullanılacak
parçaları keser -> Assets/_Project/Resources/UI/Ref/
Değişen yazılar (süre, puan, ad, mermi, bildirim metni) OpenCV inpaint ile silinir; panel dokusu korunur.
Oyun bu yazıları kodla üstüne yazar (MatchHud).
Çalıştırma: uv run --with pillow --with numpy --with opencv-python-headless Tools/ui_slice.py
"""
import os

import cv2
import numpy as np
from PIL import Image

ROOT = os.path.dirname(__file__)
SRC = os.path.join(ROOT, "ui_referans.webp")
OUT = os.path.join(ROOT, "..", "Assets", "_Project", "Resources", "UI", "Ref")

# (ad, kesme kutusu x0,y0,x1,y1, silinecek yazı alanları [x0,y0,x1,y1] kesme içinde)
PARTS = [
    ("Skor", (425, 75, 1250, 223), [(326, 22, 502, 88), (152, 62, 212, 126), (614, 62, 674, 126), (356, 98, 470, 130)]),
    ("Satir", (46, 83, 373, 152), [(98, 12, 258, 58)]),
    ("Bildirim", (32, 424, 594, 530), [(130, 26, 522, 82)]),
    ("Ipucu", (646, 413, 1066, 480), [(138, 8, 350, 52)]),
    ("Odul", (1188, 425, 1644, 574), [(196, 24, 362, 116)]),
    ("Mermi", (436, 773, 764, 881), [(180, 36, 284, 90)]),
    ("Harita", (1287, 19, 1648, 378), []),
    ("BolgeIc", (979, 622, 1107, 758), []),
    ("BolgeOrta", (1119, 622, 1249, 758), []),
    ("BolgeDis", (1261, 622, 1390, 758), []),
    ("Uyari", (802, 772, 1109, 893), []),
]


def text_mask(rgb, rect):
    """Dikdörtgen içinde, çevresine göre parlak (krem/altın yazı) pikseller, biraz genişletilmiş."""
    x0, y0, x1, y1 = rect
    h, w = rgb.shape[:2]
    x0, y0, x1, y1 = max(0, x0), max(0, y0), min(w, x1), min(h, y1)
    m = np.zeros((h, w), np.uint8)
    sub = rgb[y0:y1, x0:x1].astype(np.float32)
    lum = sub.mean(axis=2)
    base = np.median(lum)
    sat = sub.max(axis=2) - sub.min(axis=2)
    hit = (lum > base + 28) | ((sat > 60) & (lum > base + 10))
    m[y0:y1, x0:x1] = hit.astype(np.uint8) * 255
    m = cv2.dilate(m, np.ones((5, 5), np.uint8), iterations=1)
    return m


def main():
    os.makedirs(OUT, exist_ok=True)
    im = np.asarray(Image.open(SRC).convert("RGBA"))
    for name, box, rects in PARTS:
        x0, y0, x1, y1 = box
        part = im[y0:y1, x0:x1].copy()
        rgb = np.ascontiguousarray(part[..., :3])
        if rects:
            mask = np.zeros(rgb.shape[:2], np.uint8)
            for r in rects:
                mask |= text_mask(rgb, r)
            bgr = cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR)
            bgr = cv2.inpaint(bgr, mask, 6, cv2.INPAINT_TELEA)
            rgb = cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)
            part[..., :3] = rgb
        if name == "Harita":
            # iç alandaki örnek haritayı sil: çerçevenin kendi koyu dokusuna benzer gürültülü koyu dolgu.
            # Köşe süsleri ve N rozeti korunur; oyun haritası bu iç alanın üstüne çizilir.
            ih, iw = part.shape[:2]
            ref = part[30:56, 24:44, :3].reshape(-1, 3).astype(np.float32)   # sol üst iç kenardaki koyu doku
            mean = ref.mean(axis=0)
            rng = np.random.default_rng(4)
            noise = rng.normal(0, 1, (ih // 4 + 1, iw // 4 + 1)).astype(np.float32)
            noise = cv2.resize(noise, (iw, ih), interpolation=cv2.INTER_CUBIC)
            fine = rng.normal(0, 4, (ih, iw)).astype(np.float32)
            tex = np.clip(mean[None, None, :] * (1 + 0.08 * noise[..., None]) + fine[..., None], 0, 255)
            inner = np.zeros((ih, iw), bool)
            inner[26:ih - 18, 22:iw - 18] = True
            inner[0:58, 150:212] = False
            for (cx, cy) in [(22, 26), (iw - 18, 26), (22, ih - 18), (iw - 18, ih - 18)]:
                inner[max(0, cy - 30):cy + 30, max(0, cx - 30):cx + 30] = False
            # köşe kareleri içinde kalan açık (harita) pikselleri de koyulaştır
            lum = part[..., :3].mean(axis=2)
            corner_map = (~inner) & (lum > 120) & (part[..., 3] > 200)
            corner_map[0:60, 140:222] = False
            for yy in range(ih):
                for xx in range(iw):
                    if corner_map[yy, xx] and 20 < xx < iw - 16 and 24 < yy < ih - 16 and not (abs(xx - 22) < 10 or abs(xx - (iw - 18)) < 10 or abs(yy - 26) < 10 or abs(yy - (ih - 18)) < 10):
                        inner[yy, xx] = True
            # köşe karelerinde: süs kahverengi/altın (doygun), kalıntı grimsi -> grimsi olanları doldur
            rgbf = part[..., :3].astype(np.float32)
            sat = rgbf.max(axis=2) - rgbf.min(axis=2)
            lum2 = rgbf.mean(axis=2)
            for (cx, cy) in [(22, 26), (iw - 18, 26), (22, ih - 18), (iw - 18, ih - 18)]:
                ys, ye = max(0, cy - 30), min(ih, cy + 30)
                xs, xe = max(0, cx - 30), min(iw, cx + 30)
                box = np.zeros((ih, iw), bool)
                box[ys:ye, xs:xe] = True
                # sadece iç alana bakan çeyrek (çerçeve çizgisinin içi)
                box[:26 + 4, :] = False; box[ih - 18 - 4:, :] = False
                box[:, :22 + 4] = False; box[:, iw - 18 - 4:] = False
                inner |= box & (sat < 48) & (lum2 > 40)
            inner[ih - 18:ih - 12, 60:iw - 60] |= (lum2[ih - 18:ih - 12, 60:iw - 60] > 110)   # alt kenarda kalan açık leke
            part[..., :3][inner] = tex[inner].astype(np.uint8)
            part[..., 3][inner] = 255
        Image.fromarray(part).save(os.path.join(OUT, name + ".png"))
        print(name, part.shape[1], "x", part.shape[0])

    # ilerleme çubuğu: boş ray (altın dolgu silinir) + altın dolgu parçası
    bx0, by0, bx1, by1 = 646, 480, 1066, 532
    bar = im[by0:by1, bx0:bx1].copy()
    rgb = np.ascontiguousarray(bar[..., :3])
    fy0, fy1 = 19, 36
    fill = bar[fy0:fy1, 40:180].copy()
    Image.fromarray(fill).save(os.path.join(OUT, "CubukDolgu.png"))
    # rayın boş kısmından (x 210..380) şerit alıp dolgu bölgesinin üstüne kopyala
    empty = bar[:, 220:260].copy()
    for x in range(26, 200, 40):
        w = min(40, 200 - x)
        bar[:, x:x + w] = empty[:, :w]
    Image.fromarray(bar).save(os.path.join(OUT, "Cubuk.png"))
    print("Cubuk", bar.shape[1], "x", bar.shape[0])


if __name__ == "__main__":
    main()
