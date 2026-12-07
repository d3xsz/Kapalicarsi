"""
Sade (ince çizgili, yarı saydam) HUD için örnek ekran: Tools/screens/hud_sade_ornek.png
Oyun görüntüsünün (Tools/screens/ic_son_1.png) üstüne çizilir; sadece yön belirlemek için (oyuna girmez).
Çalıştırma: python -X utf8 Tools/mirage_mock.py
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONTS = os.path.join(ROOT, "Assets", "_Project", "Resources", "Fonts")
W, H = 1920, 1080
S = 2   # süper örnekleme
CREAM = (244, 232, 208)
GOLD = (214, 172, 84)
DIM = (244, 232, 208, 140)
GREEN = (110, 210, 120)
RED = (226, 96, 84)


def F(name, size):
    return ImageFont.truetype(os.path.join(FONTS, name), int(size * S))


def icon(code):
    return chr(code)


class Canvas:
    def __init__(self):
        self.fx = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))   # gölge katmanı
        self.ui = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.ui)
        self.sd = ImageDraw.Draw(self.fx)

    # --- yardımcılar (koordinatlar 1920x1080 ölçeğinde)
    def text(self, xy, txt, font, fill=CREAM, anchor="la", shadow=True, spacing=0):
        x, y = xy[0] * S, xy[1] * S
        if spacing:
            # harf aralıklı yazı
            total = sum(font.getlength(c) for c in txt) + spacing * S * (len(txt) - 1)
            if anchor[0] == "m":
                x -= total / 2
            elif anchor[0] == "r":
                x -= total
            for c in txt:
                self.text((x / S, y / S), c, font, fill, "l" + anchor[1], shadow)
                x += font.getlength(c) + spacing * S
            return
        if shadow:
            self.sd.text((x, y + 2 * S), txt, font=font, fill=(0, 0, 0, 200), anchor=anchor)
        self.d.text((x, y), txt, font=font, fill=fill, anchor=anchor)

    def line(self, pts, fill=CREAM, width=1.5):
        self.d.line([(x * S, y * S) for x, y in pts], fill=fill, width=int(width * S))
        self.sd.line([(x * S, y * S + 2 * S) for x, y in pts], fill=(0, 0, 0, 120), width=int(width * S) + 2)

    def fade_line(self, cx, y, half, fill=CREAM, width=1.5, gap=0):
        """Ortadan iki yana sönen ince çizgi."""
        for side in (-1, 1):
            n = 60
            for i in range(n):
                t0, t1 = i / n, (i + 1) / n
                a = int(fill[3] if len(fill) == 4 else 255) * (1 - t0) ** 1.4
                x0 = cx + side * (gap + (half - gap) * t0)
                x1 = cx + side * (gap + (half - gap) * t1)
                self.d.line([(x0 * S, y * S), (x1 * S, y * S)], fill=fill[:3] + (int(a),), width=int(width * S))

    def diamond(self, cx, cy, r, fill=None, outline=CREAM, width=1.5):
        pts = [(cx * S, (cy - r) * S), ((cx + r) * S, cy * S), (cx * S, (cy + r) * S), ((cx - r) * S, cy * S)]
        self.sd.polygon([(x, y + 2 * S) for x, y in pts], fill=(0, 0, 0, 150))
        self.d.polygon(pts, fill=fill, outline=outline, width=int(width * S) if outline else 0)

    def star8(self, cx, cy, r, fill=GOLD):
        pts = []
        for i in range(16):
            a = math.pi * i / 8 - math.pi / 2
            rr = r if i % 2 == 0 else r * 0.55
            pts.append(((cx + rr * math.cos(a)) * S, (cy + rr * math.sin(a)) * S))
        self.d.polygon(pts, fill=fill)

    def backdrop(self, box, alpha=150, blur=30, direction=None):
        """Yazının arkasında yumuşak koyu leke (kutu değil)."""
        x0, y0, x1, y1 = (v * S for v in box)
        layer = Image.new("L", (W * S, H * S), 0)
        ld = ImageDraw.Draw(layer)
        if direction == "right":   # soldan sağa sönen şerit
            for i in range(int(x1 - x0)):
                a = int(alpha * (1 - (i / (x1 - x0)) ** 2.2))
                ld.line([(x0 + i, y0), (x0 + i, y1)], fill=a)
        else:
            ld.rounded_rectangle([x0, y0, x1, y1], radius=(y1 - y0) / 2, fill=alpha)
        layer = layer.filter(ImageFilter.GaussianBlur(blur * S))
        black = Image.new("RGBA", (W * S, H * S), (8, 6, 4, 255))
        black.putalpha(layer)
        self.fx = Image.alpha_composite(black, self.fx)
        self.sd = ImageDraw.Draw(self.fx)


def main():
    bg = Image.open(os.path.join(ROOT, "Tools", "screens", "ic_son_1.png")).convert("RGBA").resize((W * S, H * S), Image.LANCZOS)
    c = Canvas()
    lucide = lambda s: F("Lucide.ttf", s)

    # ---------- üst orta: saat (pusula çizgisi gibi)
    c.backdrop((800, 20, 1120, 106), alpha=190, blur=16)
    c.text((960, 30), "12:47", F("Montserrat-Medium.ttf", 40), anchor="mt")
    c.fade_line(960, 84, 230, CREAM + (230,), 1.4, gap=14)
    c.diamond(960, 84, 6, fill=GOLD, outline=None)
    for dx in (-120, -60, 60, 120):   # küçük çentikler
        c.line([(960 + dx, 80), (960 + dx, 88)], CREAM + (150,), 1.2)
    c.text((960, 94), "ARAMA", F("Montserrat-SemiBold.ttf", 13), fill=GOLD, anchor="mt", spacing=4)

    # ---------- sol üst: takım
    c.backdrop((10, 22, 300, 140), alpha=200, blur=10, direction="right")
    names = [("DenizArhn", True, True), ("PlayerTwo", True, False), ("GameDevTR", False, False)]
    for i, (n, online, me) in enumerate(names):
        y = 44 + i * 34
        c.diamond(36, y, 5, fill=(GREEN if online else (120, 110, 100)), outline=None)
        c.text((52, y), n, F("Montserrat-Medium.ttf", 19), fill=(GOLD if me else CREAM), anchor="lm")
    c.line([(26, 150), (190, 150)], CREAM + (90,), 1)

    # ---------- sol orta: bildirimler (kutusuz, sönen şerit + ince altın çizgi)
    notes = [
        (0xe296, GOLD, "Orta bölge 30 sn sonra kapanacak!", None),
        (0xe242, GOLD, "+ Eşya bulundu!", "Rakibin sakladığı eşyayı buldun."),
        (0xe193, RED, "Yanlış atış!", None),
    ]
    y = 430
    for code, col, title, sub in notes:
        h = 56 if sub else 40
        c.backdrop((14, y - 2, 470, y + h + 2), alpha=235, blur=5, direction="right")
        c.line([(24, y + 4), (24, y + h - 4)], col + (255,), 2)
        c.text((38, y + (14 if sub else h / 2)), icon(code), lucide(18), fill=col, anchor="lm")
        c.text((64, y + (14 if sub else h / 2)), title, F("Montserrat-SemiBold.ttf", 18), fill=(col if col != GOLD or sub else CREAM), anchor="lm")
        if sub:
            c.text((64, y + 38), sub, F("Montserrat-Regular.ttf", 14), fill=CREAM + (200,), anchor="lm")
        y += h + 14

    # ---------- orta: ıska (sadece yazı)
    c.backdrop((900, 684, 1020, 716), alpha=170, blur=10)
    c.text((960, 700), "Iska", F("Montserrat-SemiBold.ttf", 26), anchor="mm")

    # ---------- alt orta: etkileşim (baklava tuş + yazı + ince ilerleme çizgisi)
    c.backdrop((800, 900, 1120, 990), alpha=190, blur=16)
    c.text((960, 896), "Dükkân aranıyor...", F("Montserrat-Medium.ttf", 15), fill=CREAM + (210,), anchor="mm")
    c.diamond(866, 940, 22, fill=(20, 16, 12, 170), outline=CREAM, width=1.6)
    c.text((866, 941), "E", F("Montserrat-SemiBold.ttf", 18), anchor="mm")
    c.text((900, 940), "Dükkânı Ara", F("Montserrat-SemiBold.ttf", 22), anchor="lm")
    # ilerleme
    x0, x1, yy, prog = 840, 1080, 978, 0.45
    c.line([(x0, yy), (x1, yy)], CREAM + (80,), 2)
    c.line([(x0, yy), (x0 + (x1 - x0) * prog, yy)], GOLD + (255,), 2.4)
    c.diamond(x0 + (x1 - x0) * prog, yy, 5, fill=GOLD, outline=None)

    # ---------- sağ alt: mermi (altı baklava)
    c.backdrop((1640, 966, 1900, 1056), alpha=190, blur=14)
    c.text((1886, 978), "TABANCA", F("Montserrat-SemiBold.ttf", 12), fill=GOLD, anchor="rm", spacing=4)
    c.fade_line(1800, 996, 110, CREAM + (160,), 1.2)
    for i in range(6):
        loaded = i < 4
        cx = 1716 + i * 30
        c.diamond(cx, 1030, 9, fill=(CREAM if loaded else None), outline=CREAM, width=1.4)
    c.text((1712 - 26, 1030), "4", F("Montserrat-Medium.ttf", 30), anchor="rm")

    # ---------- sağ üst: yuvarlak harita (ince halka, yarı saydam harita)
    R, cx, cy = 118, 1772, 150
    plan = Image.open(os.path.join(ROOT, "Assets", "_Project", "Art", "Map", "CarsiHarita.png")).convert("RGB")
    pw, ph = plan.size
    # oyuncu çevresi (~110 m) kırpılır, sepya
    span = pw * 110 / 200
    px, py = pw * 0.55, ph * 0.45
    crop = plan.crop((int(px - span / 2), int(py - span / 2), int(px + span / 2), int(py + span / 2))).resize((2 * R * S, 2 * R * S), Image.LANCZOS)
    a = np.asarray(crop, np.float32) / 255
    lum = np.clip((a @ np.array([0.3, 0.59, 0.11]) - 0.45) / 0.4, 0, 1)
    dark, light = np.array([60, 50, 40]), np.array([210, 196, 168])
    sep = (dark + (light - dark) * lum[..., None]).astype(np.uint8)
    mask = Image.new("L", (2 * R * S, 2 * R * S), 0)
    ImageDraw.Draw(mask).ellipse([0, 0, 2 * R * S - 1, 2 * R * S - 1], fill=200)
    # kenara doğru koyulaşma
    yy_, xx_ = np.mgrid[0:2 * R * S, 0:2 * R * S]
    dd = np.hypot(xx_ - R * S, yy_ - R * S) / (R * S)
    vign = np.clip(1.0 - np.clip((dd - 0.65) / 0.35, 0, 1) * 0.65, 0, 1)
    sep = (sep * vign[..., None]).astype(np.uint8)
    mimg = Image.fromarray(sep).convert("RGBA")
    mimg.putalpha(mask)
    c.backdrop((cx - R - 6, cy - R - 6, cx + R + 6, cy + R + 6), alpha=200, blur=10)
    c.ui.alpha_composite(mimg, ((cx - R) * S, (cy - R) * S))
    c.d.ellipse([(cx - R) * S, (cy - R) * S, (cx + R) * S, (cy + R) * S], outline=CREAM + (230,), width=int(1.6 * S))
    c.d.ellipse([(cx - R + 7) * S, (cy - R + 7) * S, (cx + R - 7) * S, (cy + R - 7) * S], outline=CREAM + (70,), width=int(1 * S))
    for k in range(4):   # dört yönde küçük çentik
        ang = k * math.pi / 2
        c.line([(cx + math.cos(ang) * (R - 2), cy + math.sin(ang) * (R - 2)), (cx + math.cos(ang) * (R + 6), cy + math.sin(ang) * (R + 6))], CREAM + (220,), 1.4)
    c.diamond(cx, cy - R, 11, fill=(20, 16, 12, 230), outline=GOLD, width=1.4)
    c.text((cx, cy - R + 1), "N", F("Montserrat-SemiBold.ttf", 11), fill=GOLD, anchor="mm", shadow=False)
    # oyuncu oku
    pts = [(cx, cy - 13), (cx + 9, cy + 9), (cx, cy + 4), (cx - 9, cy + 9)]
    c.d.polygon([(x * S, y * S) for x, y in pts], fill=CREAM, outline=(30, 24, 18), width=S)
    # takım arkadaşı
    c.diamond(cx + 46, cy - 30, 6, fill=GREEN, outline=None)
    c.text((cx + 56, cy - 30), "PlayerTwo", F("Montserrat-SemiBold.ttf", 11), fill=GREEN, anchor="lm")

    # ---------- birleştir
    fx = c.fx.filter(ImageFilter.GaussianBlur(1.5 * S))
    out = Image.alpha_composite(bg, fx)
    out = Image.alpha_composite(out, c.ui)
    out = out.resize((W, H), Image.LANCZOS).convert("RGB")
    path = os.path.join(ROOT, "Tools", "screens", "hud_sade_ornek.png")
    out.save(path)
    print("->", path)


if __name__ == "__main__":
    main()
