"""
Sade arayüz (ince çizgi, yarı saydam) parçaları -> Assets/_Project/Resources/UI/Sade/
Hepsi beyaz (Unity'de renklendirilir) ya da siyah gölge; kenarlar 4x örneklemeyle yumuşak.
- Golge.png       : yumuşak oval koyu leke (yazının arkasına; kutu değil)
- Serit.png       : soldan sağa sönen koyu şerit (bildirim, takım listesi)
- Cizgi.png       : ortadan iki uca sönen ince çizgi
- CizgiSol.png    : soldan sağa sönen ince çizgi
- Baklava.png     : dolu baklava
- BaklavaCerceve.png : baklava çerçevesi
- BaklavaInce.png  : büyük boyda kullanılan ince baklava çerçevesi
- Halka.png       : mini harita halkası (dış ince halka + soluk iç halka + dört yön çentiği)
- Vinyet.png      : harita dairesinin kenarına doğru koyulaşma (siyah, alfa)
- Daire.png       : dolu daire (maske)
- HalkaInce.png   : ince halka (HUD portre çerçevesi)
- Siluet.png      : tek tip oyuncu silüeti (HUD portresi)
Çalıştırma: python -X utf8 Tools/ui_sade.py
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Project", "Resources", "UI", "Sade")
K = 4


def save(alpha, name, rgb=(255, 255, 255)):
    a = np.clip(alpha, 0, 1)
    h, w = a.shape
    img = np.zeros((h, w, 4), np.uint8)
    img[..., 0], img[..., 1], img[..., 2] = rgb
    img[..., 3] = (a * 255).astype(np.uint8)
    Image.fromarray(img, "RGBA").save(os.path.join(OUT, name))
    print("->", name, w, "x", h)


def drawn(w, h, fn):
    """4x büyük çizip küçültür (kenar yumuşatma); alfa 0..1 döner."""
    big = Image.new("L", (w * K, h * K), 0)
    fn(ImageDraw.Draw(big), K)
    return np.asarray(big.resize((w, h), Image.LANCZOS), np.float32) / 255


def main():
    os.makedirs(OUT, exist_ok=True)

    # yumuşak oval gölge
    w, h = 256, 128
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    dx, dy = (x + 0.5 - w / 2) / (w / 2), (y + 0.5 - h / 2) / (h / 2)
    d = np.sqrt(dx ** 2 + dy ** 2)
    save(np.clip(1 - d, 0, 1) ** 1.6 * 1.0, "Golge.png", (0, 0, 0))

    # soldan sağa sönen şerit (dikeyde yumuşak kenar)
    w, h = 512, 64
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    horiz = 1 - ((x + 0.5) / w) ** 2.2
    vert = np.clip(1 - np.abs((y + 0.5 - h / 2) / (h / 2)) ** 4, 0, 1)
    save(horiz * vert, "Serit.png", (0, 0, 0))

    # ince çizgiler
    w, h = 512, 8
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    vert = np.clip(1 - np.abs(y + 0.5 - h / 2) / 2.0, 0, 1)
    save((1 - np.abs((x + 0.5) / w * 2 - 1)) ** 1.4 * vert, "Cizgi.png")
    save((1 - (x + 0.5) / w) ** 1.4 * vert, "CizgiSol.png")

    # baklavalar
    S = 64

    def dia(d, k, outline):
        c = S * k / 2
        r = c - 2 * k
        pts = [(c, c - r), (c + r, c), (c, c + r), (c - r, c)]
        if outline:
            d.polygon(pts, fill=255)
            r2 = r - 6 * k
            d.polygon([(c, c - r2), (c + r2, c), (c, c + r2), (c - r2, c)], fill=0)
        else:
            d.polygon(pts, fill=255)
    save(drawn(S, S, lambda d, k: dia(d, k, False)), "Baklava.png")
    save(drawn(S, S, lambda d, k: dia(d, k, True)), "BaklavaCerceve.png")

    # ince baklava çerçevesi (büyük boyda kullanılır: bölge seçimi) — 256 px'de ~3 px çizgi
    S2 = 256

    def dia_thin(d, k):
        c = S2 * k / 2
        r = c - 3 * k
        pts = [(c, c - r), (c + r, c), (c, c + r), (c - r, c)]
        d.polygon(pts, fill=255)
        r2 = r - 4.2 * k
        d.polygon([(c, c - r2), (c + r2, c), (c, c + r2), (c - r2, c)], fill=0)
    save(drawn(S2, S2, dia_thin), "BaklavaInce.png")

    # ince halka (portre çerçevesi) — 128 px'de ~3 px
    S3 = 128
    save(drawn(S3, S3, lambda d, k: d.ellipse([2 * k, 2 * k, S3 * k - 2 * k, S3 * k - 2 * k], outline=255, width=int(3.2 * k))), "HalkaInce.png")

    # tek tip oyuncu silüeti (HUD portresi; herkeste aynı — kimin hangi karakter olduğu belli olmasın)
    S4 = 128

    def silhouette(d, k):
        c = S4 * k / 2
        # baş
        d.ellipse([c - 21 * k, 26 * k, c + 21 * k, 70 * k], fill=255)
        # omuzlar (alt kenara taşar, daire maskesi keser)
        d.ellipse([c - 46 * k, 78 * k, c + 46 * k, 160 * k], fill=255)
        # boyun ile omuz arası ince boşluk (silüet okunur olsun)
        d.ellipse([c - 25 * k, 66 * k, c + 25 * k, 86 * k], fill=0)
        d.ellipse([c - 21 * k, 26 * k, c + 21 * k, 70 * k], fill=255)
    save(drawn(S4, S4, silhouette), "Siluet.png")

    # daire
    S = 256
    save(drawn(S, S, lambda d, k: d.ellipse([k, k, S * k - k, S * k - k], fill=255)), "Daire.png")

    # mini harita halkası
    S = 512

    def ring(d, k):
        c = S * k / 2
        r = c - 10 * k
        d.ellipse([c - r, c - r, c + r, c + r], outline=255, width=4 * k)
        for i in range(4):
            a = i * math.pi / 2
            d.line([(c + math.cos(a) * (r - 6 * k), c + math.sin(a) * (r - 6 * k)),
                    (c + math.cos(a) * (r + 9 * k), c + math.sin(a) * (r + 9 * k))], fill=255, width=4 * k)
    outer = drawn(S, S, ring)

    def ring2(d, k):
        c = S * k / 2
        r = c - 26 * k
        d.ellipse([c - r, c - r, c + r, c + r], outline=255, width=2 * k)
    inner = drawn(S, S, ring2) * 0.35
    save(np.maximum(outer, inner), "Halka.png")

    # harita vinyeti
    S = 256
    y, x = np.mgrid[0:S, 0:S].astype(np.float32)
    d = np.hypot(x + 0.5 - S / 2, y + 0.5 - S / 2) / (S / 2)
    save(np.clip((d - 0.6) / 0.4, 0, 1) ** 1.3 * 0.7 * (d < 1.0), "Vinyet.png", (0, 0, 0))


if __name__ == "__main__":
    main()
