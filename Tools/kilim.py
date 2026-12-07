"""
Asılı kilim dokuları (stilize, düz renk): Assets/_Project/Art/Textures/Shops/T_Kilim_{0..4}.png (256 x 384, dikey)
Her biri farklı renk takımı ve desen: göbekli baklava, zikzak şeritler, eli belinde motifi, sandık deseni, yıldız ızgarası.
Kenarda bordür, alt ve üstte saçak. Çalıştırma: python -X utf8 Tools/kilim.py
"""
import os

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Textures", "Shops")
W, H, S = 256, 384, 4

PALETTES = [
    [(150, 30, 34), (236, 214, 170), (40, 50, 96), (214, 150, 52)],    # kırmızı zemin
    [(36, 52, 104), (230, 210, 164), (170, 40, 40), (90, 130, 80)],    # lacivert zemin
    [(190, 128, 46), (60, 36, 24), (236, 220, 180), (150, 34, 36)],    # hardal zemin
    [(70, 104, 70), (232, 214, 172), (160, 40, 40), (200, 150, 60)],   # yeşil zemin
    [(232, 214, 176), (130, 30, 34), (40, 52, 96), (196, 140, 50)],    # krem zemin
]


def diamond(d, cx, cy, rx, ry, fill):
    d.polygon([(cx, cy - ry), (cx + rx, cy), (cx, cy + ry), (cx - rx, cy)], fill=fill)


def kilim(k):
    bg, light, dark, acc = PALETTES[k]
    w, h = W * S, H * S
    img = Image.new("RGB", (w, h), bg)
    d = ImageDraw.Draw(img)
    m = 22 * S          # bordür
    fr = 18 * S         # saçak
    # saçak (alt/üst): ince çizgiler
    for y0 in (0, h - fr):
        d.rectangle([0, y0, w, y0 + fr], fill=light)
        for x in range(0, w, 6 * S):
            d.rectangle([x, y0, x + 2 * S, y0 + fr], fill=bg)
    # bordür
    d.rectangle([0, fr, w, fr + m], fill=dark)
    d.rectangle([0, h - fr - m, w, h - fr], fill=dark)
    d.rectangle([0, fr, m, h - fr], fill=dark)
    d.rectangle([w - m, fr, w, h - fr], fill=dark)
    for y in range(fr + m, h - fr - m, 16 * S):   # bordürde küçük baklavalar
        diamond(d, m / 2, y + 8 * S, 6 * S, 7 * S, acc)
        diamond(d, w - m / 2, y + 8 * S, 6 * S, 7 * S, acc)
    x0, y0, x1, y1 = m + 8 * S, fr + m + 8 * S, w - m - 8 * S, h - fr - m - 8 * S
    cx, cy = w / 2, h / 2
    if k == 0:      # göbekli baklava
        diamond(d, cx, cy, (x1 - x0) / 2, (y1 - y0) / 2.4, light)
        diamond(d, cx, cy, (x1 - x0) / 2.6, (y1 - y0) / 3.2, dark)
        diamond(d, cx, cy, (x1 - x0) / 5, (y1 - y0) / 6.5, acc)
        for yy in (y0 + 30 * S, y1 - 30 * S):
            diamond(d, cx, yy, 22 * S, 22 * S, acc)
    elif k == 1:    # zikzak şeritler
        band = 34 * S
        for i, yy in enumerate(range(int(y0), int(y1), band)):
            col = [light, acc, dark][i % 3]
            pts = []
            for j, xx in enumerate(range(int(x0), int(x1) + 1, 20 * S)):
                pts.append((xx, yy + (0 if j % 2 == 0 else band * 0.6)))
            d.line(pts, fill=col, width=9 * S)
    elif k == 2:    # eli belinde (stilize)
        for yy in range(int(y0) + 30 * S, int(y1), 90 * S):
            d.polygon([(cx - 40 * S, yy), (cx - 12 * S, yy - 26 * S), (cx - 12 * S, yy + 26 * S)], fill=dark)
            d.polygon([(cx + 40 * S, yy), (cx + 12 * S, yy - 26 * S), (cx + 12 * S, yy + 26 * S)], fill=dark)
            d.rectangle([cx - 12 * S, yy - 30 * S, cx + 12 * S, yy + 30 * S], fill=acc)
            diamond(d, cx, yy, 8 * S, 12 * S, light)
    elif k == 3:    # sandık (kutu) deseni
        cw, ch = (x1 - x0) / 3, (y1 - y0) / 5
        for i in range(3):
            for j in range(5):
                bx, by = x0 + i * cw, y0 + j * ch
                d.rectangle([bx + 6 * S, by + 6 * S, bx + cw - 6 * S, by + ch - 6 * S], outline=light, width=5 * S)
                diamond(d, bx + cw / 2, by + ch / 2, cw / 4, ch / 4, acc if (i + j) % 2 == 0 else dark)
    else:           # yıldız ızgarası
        for yy in range(int(y0) + 26 * S, int(y1), 52 * S):
            for xx in range(int(x0) + 26 * S, int(x1), 52 * S):
                diamond(d, xx, yy, 18 * S, 18 * S, dark)
                d.rectangle([xx - 6 * S, yy - 18 * S, xx + 6 * S, yy + 18 * S], fill=acc)
                d.rectangle([xx - 18 * S, yy - 6 * S, xx + 18 * S, yy + 6 * S], fill=acc)
    img = img.resize((W, H), Image.LANCZOS)
    path = os.path.join(OUT, f"T_Kilim_{k}.png")
    img.save(path)
    print("->", os.path.basename(path))


if __name__ == "__main__":
    for k in range(len(PALETTES)):
        kilim(k)
