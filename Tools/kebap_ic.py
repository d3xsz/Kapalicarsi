"""
Gel Gör Kebap iç odası dokuları: beyaz duvar karosu, kırmızı-beyaz kareli örtü, fiyatsız yemek listesi panosu.
Çıktı: Art/Textures/Shops/T_KebapKaro.png, T_KebapOrtu.png, T_KebapMenu.png
Çalıştırma: python -X utf8 Tools/kebap_ic.py   (pillow + numpy)
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Textures", "Shops")
FONT = os.path.join(ROOT, "Assets", "_Project", "Resources", "Fonts", "Montserrat-Bold.ttf")


def tile():
    # 4 x 8 karo (15 x 7,5 cm), ince gri derz, karolarda hafif ton farkı
    W, H = 512, 512
    rng = np.random.default_rng(3)
    img = np.zeros((H, W, 3), np.float32) + 205
    tw, th = W // 4, H // 8
    for r in range(8):
        off = (tw // 2) * (r % 2)
        for c in range(-1, 5):
            x0, y0 = c * tw + off, r * th
            tone = 236 + rng.normal(0, 4)
            xs, xe = max(0, x0 + 3), min(W, x0 + tw - 3)
            if xe <= xs:
                continue
            img[y0 + 3:y0 + th - 3, xs:xe] = tone
            img[y0 + 3:y0 + 8, xs:xe] += 8   # üst kenarda parlaklık
    img = np.asarray(Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)))
    Image.fromarray(img).save(os.path.join(OUT, "T_KebapKaro.png"))


def cloth():
    W = 256
    n = 8
    a = (np.arange(W) // (W // n)) % 2
    red = np.array((196, 32, 30), np.float32)
    white = np.array((238, 232, 222), np.float32)
    mx = a[None, :].astype(np.float32)
    my = a[:, None].astype(np.float32)
    k = (mx + my)[..., None] / 2   # 0 beyaz, 0,5 açık kırmızı, 1 kırmızı
    img = white * (1 - k) + red * k
    Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).save(os.path.join(OUT, "T_KebapOrtu.png"))


def menu():
    W, H = 1024, 400
    img = Image.new("RGB", (W, H), (28, 24, 22))
    d = ImageDraw.Draw(img)
    d.rectangle((0, 0, W - 1, H - 1), outline=(150, 105, 50), width=14)
    head = ImageFont.truetype(FONT, 62)
    item = ImageFont.truetype(FONT, 44)
    t = "GEL GÖR KEBAP"
    d.text(((W - head.getlength(t)) / 2, 30), t, font=head, fill=(255, 140, 40))
    d.line((80, 115, W - 80, 115), fill=(150, 105, 50), width=4)
    left = ["ADANA", "URFA", "ŞİŞ KEBAP", "DÖNER"]
    right = ["LAHMACUN", "PİDE", "ÇOBAN SALATA", "AYRAN"]
    for i, (a, b) in enumerate(zip(left, right)):
        y = 140 + i * 60
        d.text((90, y), a, font=item, fill=(240, 226, 200))
        d.text((W / 2 + 40, y), b, font=item, fill=(240, 226, 200))
    img.save(os.path.join(OUT, "T_KebapMenu.png"))


if __name__ == "__main__":
    tile()
    cloth()
    menu()
    print("ok")
