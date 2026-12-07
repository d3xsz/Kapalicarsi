"""
GEL GÖR KEBAP tabelası (tek dükkân, Dukkan_Ic_061): koyu zemin, turuncu ışıklı, eşit boy harfler.
Çıktı: Art/Textures/Shops/T_GelGorKebap.png (renk) ve T_GelGorKebap_Isik.png (ışıma).
Çalıştırma: python -X utf8 Tools/kebap_tabela.py   (pillow + numpy)
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Textures", "Shops")
FONT = os.path.join(ROOT, "Assets", "_Project", "Resources", "Fonts", "Montserrat-Bold.ttf")
ASPECT = float(sys.argv[1]) if len(sys.argv) > 1 else 5.85   # tabela genişlik / yükseklik
W = 2048
H = int(round(W / ASPECT))
ORANGE = np.array((255, 128, 28), np.float32)
RED = np.array((228, 30, 28), np.float32)


def main():
    rng = np.random.default_rng(7)
    # zemin: koyu, sıcak antrasit; yatay fırça izi ve üstte hafif ışık
    base = np.zeros((H, W, 3), np.float32) + np.array((34, 29, 27), np.float32)
    streak = np.asarray(Image.fromarray(rng.normal(0, 1, (H // 6, W // 60)).astype(np.float32)).resize((W, H), Image.BICUBIC))
    base += streak[..., None] * 3.0
    y = np.linspace(0, 1, H)[:, None, None]
    base *= 1.12 - 0.3 * y
    # alt ve üst kenarda ince koyu bant (tabela kutusu)
    edge = max(4, H // 28)
    base[:edge] *= 0.55
    base[-edge:] *= 0.55

    letters = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(letters)
    font = ImageFont.truetype(FONT, int(H * 0.54))
    words = [("GEL", font), ("GÖR", font), ("KEBAP", font)]
    gap = H * 0.24
    widths = [f.getlength(t) for t, f in words]
    total = sum(widths) + gap * (len(words) - 1)
    x = (W - total) / 2
    base_line = H * 0.75
    for (t, f), w in zip(words, widths):
        asc = f.getbbox("H")[3]
        d.text((x, base_line - asc), t, font=f, fill=255)
        x += w + gap
    bars = Image.new("L", (W, H), 0)   # kırmızı çizgiler kaldırıldı (boş maske)

    m = np.asarray(letters, np.float32)[..., None] / 255
    b = np.asarray(bars, np.float32)[..., None] / 255
    glow_l = np.asarray(letters.filter(ImageFilter.GaussianBlur(H * 0.07)), np.float32)[..., None] / 255
    glow_b = np.asarray(bars.filter(ImageFilter.GaussianBlur(H * 0.06)), np.float32)[..., None] / 255
    # harf yüzü: ortası açık, kenarı doygun turuncu
    inner = np.asarray(letters.filter(ImageFilter.MinFilter(5)).filter(ImageFilter.GaussianBlur(3)), np.float32)[..., None] / 255
    face = ORANGE * (1 - 0.35 * inner) + np.array((255, 214, 150), np.float32) * 0.35 * inner
    col = base + ORANGE * glow_l * 0.55 + RED * glow_b * 0.45
    col = col * (1 - m) + face * m
    col = col * (1 - b) + (RED * 0.95 + 20) * b
    Image.fromarray(np.clip(col, 0, 255).astype(np.uint8)).save(os.path.join(OUT, "T_GelGorKebap.png"))

    emit = ORANGE * np.clip(m + glow_l * 0.35, 0, 1) + RED * np.clip(b + glow_b * 0.3, 0, 1)
    Image.fromarray(np.clip(emit, 0, 255).astype(np.uint8)).save(os.path.join(OUT, "T_GelGorKebap_Isik.png"))
    print("ok", W, H)


if __name__ == "__main__":
    main()
