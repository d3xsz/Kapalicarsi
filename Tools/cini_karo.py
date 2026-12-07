"""
Stilize İznik çini karosu: Assets/_Project/Art/Textures/T_IznikKaro.png (512 x 512, yatay/dikey döşenir)
Beyaz sır zemin, kobalt çerçeve, ortada dört yapraklı (lale) motif, köşelerde çeyrek rozetler (yan yana gelince tam rozet).
Düz renkli, kalın çizgili (oyunun sade stiline uygun). Dükkân odalarının duvar eteğinde kullanılır.
Çalıştırma: python -X utf8 Tools/cini_karo.py
"""
import math
import os

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Textures", "T_IznikKaro.png")
S = 2048          # 4x çizilip küçültülür
WHITE, COBALT, TURQ, RED, GREEN = (238, 234, 222), (32, 62, 150), (40, 150, 160), (186, 46, 40), (52, 120, 70)


def petal(d, cx, cy, ang, length, width, fill):
    ca, sa = math.cos(ang), math.sin(ang)
    pts = []
    for i in range(25):
        t = i / 24
        r = width * math.sin(math.pi * t) * (1 - 0.35 * t)
        x, y = length * t, r
        pts.append((cx + x * ca - y * sa, cy + x * sa + y * ca))
    for i in range(24, -1, -1):
        t = i / 24
        r = width * math.sin(math.pi * t) * (1 - 0.35 * t)
        x, y = length * t, -r
        pts.append((cx + x * ca - y * sa, cy + x * sa + y * ca))
    d.polygon(pts, fill=fill)


def rosette(d, cx, cy, r):
    for i in range(8):
        a = i * math.pi / 4
        petal(d, cx, cy, a, r, r * 0.32, COBALT if i % 2 == 0 else TURQ)
    d.ellipse([cx - r * 0.28, cy - r * 0.28, cx + r * 0.28, cy + r * 0.28], fill=RED)
    d.ellipse([cx - r * 0.12, cy - r * 0.12, cx + r * 0.12, cy + r * 0.12], fill=WHITE)


def main():
    img = Image.new("RGB", (S, S), WHITE)
    d = ImageDraw.Draw(img)
    b = S * 0.035
    d.rectangle([0, 0, S, b], fill=COBALT)
    d.rectangle([0, S - b, S, S], fill=COBALT)
    d.rectangle([0, 0, b, S], fill=COBALT)
    d.rectangle([S - b, 0, S, S], fill=COBALT)
    c = S / 2
    # ortada dört yönlü lale + yapraklar
    for i in range(4):
        a = i * math.pi / 2 - math.pi / 4
        petal(d, c, c, a, S * 0.36, S * 0.075, GREEN)
    for i in range(4):
        a = i * math.pi / 2
        petal(d, c, c, a, S * 0.34, S * 0.11, COBALT)
        tx, ty = c + math.cos(a) * S * 0.3, c + math.sin(a) * S * 0.3
        petal(d, tx, ty, a, S * 0.1, S * 0.06, RED)
    rosette(d, c, c, S * 0.14)
    # köşelerde çeyrek rozet (döşeyince birleşir)
    for cx in (0, S):
        for cy in (0, S):
            rosette(d, cx, cy, S * 0.16)
    img = img.filter(ImageFilter.GaussianBlur(1.2)).resize((512, 512), Image.LANCZOS)
    img.save(OUT)
    print("->", OUT, img.size)


if __name__ == "__main__":
    main()
