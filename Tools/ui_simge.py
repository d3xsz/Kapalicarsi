"""
Arayüz simgeleri: oyundaki eşyaların dolgun, renkli küçük çizimleri (koyu kontur, iki tonlu yüzeyler).
Çıktı: Resources/UI/Tabela/Simge_*.png (128 px, 64 birimlik tuval). Kullanım: UiTheme.Signs.cs -> SignIcon.
Çalıştırma: python -X utf8 Tools/ui_simge.py   (pillow + numpy)
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "_Project", "Resources", "UI", "Tabela")
S = 16   # 64 birim * 16 = 1024, 128'e küçülür
GOLD, GOLD_D, GOLD_L = (232, 180, 78), (176, 118, 44), (255, 226, 150)
RED, RED_D, RED_L = (172, 42, 50), (118, 26, 38), (214, 82, 76)
CREAM, CREAM_D = (246, 230, 198), (208, 182, 142)
WOOD, WOOD_D, WOOD_L = (150, 94, 56), (102, 60, 38), (190, 128, 80)
STEEL, STEEL_D, STEEL_L = (190, 200, 208), (130, 144, 156), (232, 238, 242)
NAVY, NAVY_D, NAVY_L = (58, 92, 132), (36, 60, 94), (98, 140, 182)
DARK = (44, 26, 18)
ICONS = {}


class Pen:
    def __init__(self):
        self.im = Image.new("RGBA", (64 * S, 64 * S), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)

    def poly(self, pts, c): self.d.polygon([(x * S, y * S) for x, y in pts], fill=c)
    def oval(self, x, y, rx, ry, c): self.d.ellipse([(x - rx) * S, (y - ry) * S, (x + rx) * S, (y + ry) * S], fill=c)
    def box(self, x0, y0, x1, y1, c, r=0): self.d.rounded_rectangle([x0 * S, y0 * S, x1 * S, y1 * S], r * S, fill=c)
    def arc(self, x, y, r, a, b, w, c): self.d.arc([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], a, b, fill=c, width=int(w * S))

    def line(self, pts, w, c):
        self.d.line([(x * S, y * S) for x, y in pts], fill=c, width=int(w * S), joint="curve")
        for x, y in (pts[0], pts[-1]): self.oval(x, y, w / 2, w / 2, c)

    def turn(self, deg, cx=32, cy=32):
        self.im = self.im.rotate(deg, Image.BICUBIC, center=(cx * S, cy * S))
        self.d = ImageDraw.Draw(self.im)

    def add(self, other):
        self.im = Image.alpha_composite(self.im, other.im)
        self.d = ImageDraw.Draw(self.im)


def icon(f):
    ICONS[f.__name__] = f
    return f


@icon
def Para(p):   # altın sikke yığını
    for x, y, n in ((22, 52, 4), (43, 52, 3)):
        for i in range(n):
            yy = y - i * 7.5
            p.oval(x, yy + 3, 14, 6.5, DARK if i == 0 else GOLD_D)
            p.box(x - 14, yy - 1.5, x + 14, yy + 3, GOLD_D)
            p.oval(x, yy + 2.6, 14, 6, GOLD_D)
            p.oval(x, yy - 1.5, 14, 6, GOLD)
        p.oval(x, y - (n - 1) * 7.5 - 1.5, 10, 4, GOLD_L)
        p.oval(x, y - (n - 1) * 7.5 - 1, 7.5, 2.8, GOLD)
    p.oval(44, 17, 11, 11, GOLD_D)
    p.oval(43, 16, 10, 10, GOLD)
    p.oval(43, 16, 6.8, 6.8, GOLD_L)
    p.oval(43.6, 16.6, 5.8, 5.8, GOLD)


@icon
def Araba(p):   # çizgili tenteli para arabası
    p.box(13, 22, 16, 46, WOOD_D); p.box(48, 22, 51, 46, WOOD_D)
    p.box(10, 35, 54, 49, RED); p.box(10, 45, 54, 49, RED_D); p.box(10, 35, 54, 38, GOLD)
    p.box(26, 27, 39, 36, GOLD_D, 3); p.box(26, 27, 39, 31.5, GOLD, 3)
    xs = [7, 17, 27, 37, 47, 57]
    for i in range(5):
        a, b = xs[i], xs[i + 1]
        t0, t1 = 14 + (a - 7) * 0.72, 14 + (b - 7) * 0.72
        c = RED_L if i % 2 == 0 else CREAM
        p.poly([(t0, 8), (t1, 8), (b, 22), (a, 22)], c)
        p.oval((a + b) / 2, 22, 5, 4.5, RED if i % 2 == 0 else CREAM_D)
    for x in (20, 44):
        p.oval(x, 51, 8, 8, WOOD_D); p.oval(x, 51, 5.6, 5.6, GOLD); p.oval(x, 51, 2.2, 2.2, WOOD_D)


@icon
def Verici(p):   # antenli el telsizi
    p.line([(41, 24), (45, 6)], 3.6, STEEL_D); p.oval(45, 6, 3.6, 3.6, RED_L)
    p.box(16, 20, 47, 59, NAVY_D, 5); p.box(16, 20, 42, 59, NAVY, 5)
    p.box(21, 26, 38, 37, GOLD_L, 2); p.box(21, 32, 38, 37, GOLD, 2)
    for y in (42, 47, 52): p.box(21, y, 33, y + 2.6, NAVY_D, 1)
    p.oval(38.5, 46, 3.2, 3.2, RED_L)
    for r in (8, 14): p.arc(45, 7, r, 130, 205, 3, GOLD); p.arc(45, 7, r, -25, 50, 3, GOLD)


@icon
def Yelek(p):   # çelik yelek
    p.poly([(14, 8), (24, 6), (27, 15), (37, 15), (40, 6), (50, 8), (50, 22), (56, 30), (53, 57), (11, 57), (8, 30), (14, 22)], NAVY)
    p.poly([(32, 15), (37, 15), (40, 6), (50, 8), (50, 22), (56, 30), (53, 57), (32, 57)], NAVY_D)
    p.box(17, 27, 47, 41, STEEL, 2); p.poly([(32, 27), (47, 27), (47, 41), (32, 41)], STEEL_D); p.box(17, 27, 47, 30, STEEL_L, 1)
    for x in (14, 26.5, 39): p.box(x, 45, x + 10.5, 54, WOOD, 1.5); p.box(x, 45, x + 10.5, 48, WOOD_L, 1.5)


@icon
def Kilik(p):   # fes ve bıyık
    p.poly([(19, 9), (45, 9), (51, 35), (13, 35)], RED); p.poly([(36, 9), (45, 9), (51, 35), (38, 35)], RED_D)
    p.oval(32, 35, 19, 5, RED); p.oval(32, 9.5, 13, 3.6, RED_L)
    p.line([(32, 9), (46, 13), (49, 23)], 2.6, GOLD); p.poly([(46.5, 22), (51.5, 22), (53, 33), (45.5, 33)], GOLD)
    for q in (-1, 1):
        p.poly([(32, 45), (32 + q * 9, 43), (32 + q * 18, 47), (32 + q * 26, 43), (32 + q * 24, 53), (32 + q * 15, 58), (32 + q * 6, 56), (32, 52)], WOOD_D)
        p.poly([(32 + q * 1, 46), (32 + q * 9, 44.5), (32 + q * 17, 48.5), (32 + q * 24, 46), (32 + q * 15, 51), (32 + q * 6, 50)], WOOD)


@icon
def Mermi(p):   # üç pirinç mermi
    for x, y in ((15, 8), (49, 8), (32, 3)):
        p.poly([(x - 6.5, y + 20), (x - 6, y + 11), (x - 3, y + 3), (x, y), (x + 3, y + 3), (x + 6, y + 11), (x + 6.5, y + 20)], (206, 118, 70))
        p.poly([(x + 1, y + 1), (x + 3, y + 3), (x + 6, y + 11), (x + 6.5, y + 20), (x + 2, y + 20)], (156, 80, 48))
        p.box(x - 7.5, y + 18, x + 7.5, y + 45, GOLD); p.box(x - 6, y + 18, x - 2.5, y + 45, GOLD_L); p.box(x + 3, y + 18, x + 7.5, y + 45, GOLD_D)
        p.box(x - 8.5, y + 46, x + 8.5, y + 52, GOLD_D, 1.5)


def purse(p, c, cd, cl):
    p.poly([(20, 6), (27, 10), (32, 5), (37, 10), (44, 6), (40, 21), (24, 21)], c); p.poly([(36, 10), (44, 6), (40, 21), (34, 21)], cd)
    p.poly([(24, 20), (40, 20), (51, 33), (55, 46), (50, 57), (41, 60), (23, 60), (14, 57), (9, 46), (13, 33)], c)
    p.poly([(38, 20), (40, 20), (51, 33), (55, 46), (50, 57), (41, 60), (34, 60), (44, 48), (43, 34)], cd)
    p.poly([(22, 26), (27, 25), (20, 36), (17, 46), (14, 44), (16, 34)], cl)
    p.box(21, 18, 43, 24, GOLD, 3); p.line([(40, 22), (48, 29)], 3, GOLD); p.oval(49, 30, 3, 3, GOLD)


@icon
def Tuzak(p):   # tuzaklı kese: üstünde ünlem
    purse(p, RED, RED_D, RED_L)
    p.poly([(28.5, 32), (36, 32), (34.4, 46), (30.1, 46)], GOLD_L); p.oval(32.2, 52, 3.4, 3.4, GOLD_L)


def dagger(p):
    p.poly([(32, 2), (38, 10), (37.5, 38), (26.5, 38), (26, 10)], STEEL); p.poly([(32, 2), (38, 10), (37.5, 38), (32, 38)], STEEL_D)
    p.poly([(29, 10), (31, 7), (31, 36), (29, 36)], STEEL_L)
    p.box(19, 37, 45, 43, GOLD, 2.5); p.box(19, 40.5, 45, 43, GOLD_D, 1.2)
    p.box(27.5, 43, 36.5, 57, WOOD, 1); p.box(32.5, 43, 36.5, 57, WOOD_D, 1); p.oval(32, 58, 5.2, 4.4, GOLD)


@icon
def Bicak(p):
    dagger(p); p.turn(-45)


@icon
def Intikam(p):   # çapraz hançerler
    for a in (42, -42):
        q = Pen(); dagger(q); q.turn(a)
        edge = Image.new("RGBA", q.im.size, DARK + (255,))
        edge.putalpha(q.im.getchannel("A").resize((256, 256)).filter(ImageFilter.MaxFilter(9)).resize(q.im.size))
        p.im = Image.alpha_composite(p.im, edge); p.add(q)


@icon
def Pusula(p):   # pirinç pusula
    p.oval(32, 6.5, 5, 5, GOLD_D); p.oval(32, 35, 26, 26, GOLD_D); p.oval(31.2, 34, 25, 25, GOLD); p.oval(32, 35, 19.5, 19.5, CREAM_D); p.oval(32, 35.8, 18.6, 18.6, CREAM)
    for a in range(4):
        x, y = 32 + 15.5 * math.cos(a * math.pi / 2), 35.4 + 15.5 * math.sin(a * math.pi / 2)
        p.oval(x, y, 1.8, 1.8, WOOD_D)
    c, s = math.cos(math.radians(-52)), math.sin(math.radians(-52))
    n = (-s * 5, c * 5)
    for q, a, b in ((1, RED_L, RED), (-1, NAVY, NAVY_D)):
        t = (32 + q * c * 15, 35 + q * s * 15)
        p.poly([(32 + n[0], 35 + n[1]), t, (32, 35)], a); p.poly([(32 - n[0], 35 - n[1]), t, (32, 35)], b)
    p.oval(32, 35, 2.6, 2.6, GOLD)


@icon
def Hedef(p):   # hedef tahtası ve ok
    for r, c in ((26, RED), (19.5, CREAM), (13, RED), (6.5, GOLD_L)): p.oval(29, 35, r, r, c)
    p.line([(30, 34), (50, 14)], 4, WOOD_D)
    p.poly([(46, 18), (47, 8), (55, 2), (56, 9), (63, 10), (56, 17)], GOLD); p.poly([(46, 18), (56, 9), (63, 10), (56, 17)], GOLD_D)


@icon
def Satici(p):   # çizgili tenteli tezgâh
    p.box(9, 24, 13, 58, WOOD_D); p.box(51, 24, 55, 58, WOOD_D)
    p.box(7, 38, 57, 58, WOOD); p.box(7, 38, 57, 43, WOOD_L); p.box(7, 53, 57, 58, WOOD_D)
    p.oval(20, 35, 5, 5, GOLD); p.oval(32, 34, 6, 6, RED_L); p.oval(44, 35, 5, 5, GOLD)
    for i in range(5):
        a = 4 + i * 11.2; b = a + 11.2; c = NAVY if i % 2 == 0 else CREAM
        p.poly([(10 + i * 8.8, 6), (18.8 + i * 8.8, 6), (b, 21), (a, 21)], c); p.oval((a + b) / 2, 21, 5.6, 5.5, NAVY_D if i % 2 == 0 else CREAM_D)


@icon
def Uyari(p):
    p.poly([(32, 4), (61, 55), (57, 60), (7, 60), (3, 55)], RED_L); p.poly([(32, 4), (61, 55), (57, 60), (32, 60)], RED)
    p.poly([(27.5, 22), (36.5, 22), (34.6, 42), (29.4, 42)], CREAM); p.oval(32, 50, 4.2, 4.2, CREAM)


@icon
def Kese(p):   # bulunan para: altın dolu kese
    purse(p, WOOD, WOOD_D, WOOD_L)
    p.oval(32, 43, 10, 10, GOLD_D); p.oval(31.4, 42.2, 9.2, 9.2, GOLD); p.oval(31.4, 42.2, 5.6, 5.6, GOLD_L)


@icon
def Zil(p):
    p.oval(32, 54, 6, 6, GOLD_D); p.oval(32, 8, 4.6, 4.6, GOLD_D)
    p.poly([(32, 8), (42, 12), (47, 22), (49, 39), (57, 50), (7, 50), (15, 39), (17, 22), (22, 12)], GOLD)
    p.poly([(36, 9), (42, 12), (47, 22), (49, 39), (57, 50), (40, 50), (40, 24)], GOLD_D); p.poly([(22, 18), (26, 15), (23, 38), (19, 41)], GOLD_L)
    p.box(6, 47, 58, 52, GOLD, 2)


@icon
def Ferman(p):   # mühürlü rulo
    p.box(14, 10, 50, 54, CREAM); p.box(42, 10, 50, 54, CREAM_D)
    for y in (6, 50): p.box(8, y, 56, y + 9, CREAM_D, 4.5); p.box(8, y, 56, y + 5, CREAM, 2.5); p.box(5, y + 1, 10, y + 8, RED, 2); p.box(54, y + 1, 59, y + 8, RED, 2)
    for y, w in ((21, 22), (27, 24), (33, 15)): p.box(20, y, 20 + w, y + 2.8, WOOD_L, 1)
    p.oval(40, 41, 6.5, 6.5, RED); p.oval(40, 41, 3.4, 3.4, RED_L)


@icon
def Tamam(p):
    p.oval(32, 32, 28, 28, GOLD_D); p.oval(31, 31, 26.5, 26.5, GOLD)
    p.line([(19, 33), (28, 43), (46, 21)], 8, CREAM)


def finish(name, p):
    im = p.im.resize((512, 512), Image.BOX)
    pad = Image.new("RGBA", (576, 576), (0, 0, 0, 0)); pad.paste(im, (32, 32))
    a = pad.getchannel("A")
    edge = a.filter(ImageFilter.MaxFilter(25)).filter(ImageFilter.GaussianBlur(2))   # 1,5 birim koyu kontur
    sh = np.roll(np.asarray(edge.filter(ImageFilter.GaussianBlur(9)), np.float32), 10, 0) * 0.6
    rgb = np.asarray(pad, np.float32)
    t = np.linspace(1.1, 0.92, 576)[:, None, None]   # üstten ışık
    fa = rgb[..., 3:] / 255
    col = np.clip(rgb[..., :3] * t, 0, 255) * fa + np.array(DARK, np.float32) * (1 - fa)
    ea = np.maximum(np.asarray(edge, np.float32), np.asarray(a, np.float32)) / 255
    out_a = ea + sh / 255 * (1 - ea)
    pre = np.concatenate([col * ea[..., None], out_a[..., None] * 255], 2)
    small = np.stack([np.asarray(Image.fromarray(pre[..., i].astype(np.float32)).resize((144, 144), Image.BOX)) for i in range(4)], 2)
    small[..., :3] /= np.maximum(small[..., 3:] / 255, 1e-3)
    Image.fromarray(np.clip(small + 0.5, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "Simge_" + name + ".png"))


if __name__ == "__main__":
    for n, f in ICONS.items():
        pen = Pen()
        f(pen)
        finish(n, pen)
    print(len(ICONS), "simge")
