"""
Dükkân dokuları (kendi ürettiğimiz, telifsiz).

Çıktı: Assets/_Project/Art/Textures/Shops/
    T_Vitrin_{0..4}.png      : 3 m genişliğinde, yatay döşenebilir vitrin modülü (ahşap kasa + ışıklı cam + mal)
    T_VitrinIsik_{0..4}.png  : aynı modülün ışıma maskesi (sadece cam içi parlar)
    T_Tabela_{0..9}.png      : esnaf tabelası (ortada yazı, sağ-sol kenarı düz, kenara uzatılabilir)
    T_Mal_{0..5}.png         : tezgâh üstü mallar (yatay döşenebilir, 1,25 m x 0,55 m)
    T_Kepenk.png             : oluklu kepenk

Çalıştırma: uv run --with pillow --with numpy python -I Tools/shop_textures.py
"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Textures", "Shops")
rng = random.Random(11)


def font(size, bold=True):
    names = ["arialbd.ttf", "Arial Bold.ttf", "DejaVuSans-Bold.ttf"] if bold else ["arial.ttf", "DejaVuSans.ttf"]
    for n in names:
        try:
            return ImageFont.truetype(n, size)
        except OSError:
            pass
    return ImageFont.load_default()


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    img.save(os.path.join(OUT, name))
    print("->", name, img.size)


def noise_img(w, h, scale, amp):
    small = np.random.default_rng(rng.randint(0, 10 ** 6)).random((max(2, h // scale), max(2, w // scale)))
    im = Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    return (np.asarray(im).astype(np.float32) / 255 - 0.5) * amp


def wood(w, h, base):
    a = np.zeros((h, w, 3), np.float32) + np.array(base, np.float32)
    grain = noise_img(w, h, 3, 40)[..., None] + noise_img(w, h, 40, 30)[..., None]
    return Image.fromarray(np.clip(a + grain, 0, 255).astype(np.uint8))


# ------------------------------------------------------------------ vitrin

VITRIN_WOOD = [(92, 58, 34), (40, 78, 58), (118, 38, 34), (36, 52, 92), (128, 92, 56)]


def goods_jewelry(d, box):
    """Basamaklı kadife sergi: her basamakta düzenli kolye, yüzük, bilezik sıraları."""
    x0, y0, x1, y1 = box
    d.rectangle(box, fill=(52, 14, 22))
    steps = 3
    sh = (y1 - y0) / steps
    gold = [(246, 206, 96), (232, 186, 70), (255, 224, 140)]
    for i in range(steps):
        top = y0 + i * sh
        d.rectangle([x0, top + sh * 0.62, x1, top + sh], fill=(110, 26, 40))          # basamak yüzü
        d.line([x0, top + sh * 0.62, x1, top + sh * 0.62], fill=(170, 60, 74), width=3)
        x = x0 + 18
        k = 0
        while x < x1 - 30:
            c = gold[k % 3]
            if i == 0:     # kolyeler
                d.arc([x, top + 6, x + 34, top + sh * 0.58], 0, 180, fill=c, width=3)
                d.ellipse([x + 13, top + sh * 0.5, x + 21, top + sh * 0.6], fill=(200, 40, 50) if k % 2 else c)
                x += 44
            elif i == 1:   # bilezikler
                d.ellipse([x, top + sh * 0.25, x + 30, top + sh * 0.6], outline=c, width=4)
                x += 38
            else:          # yüzükler
                d.ellipse([x, top + sh * 0.35, x + 14, top + sh * 0.58], outline=c, width=3)
                d.ellipse([x + 4, top + sh * 0.28, x + 10, top + sh * 0.38], fill=(120, 200, 255) if k % 3 == 0 else (230, 60, 70))
                x += 24
            k += 1


def goods_lamps(d, box):
    x0, y0, x1, y1 = box
    d.rectangle(box, fill=(60, 40, 30))
    for _ in range(14):
        x, y = rng.uniform(x0 + 25, x1 - 25), rng.uniform(y0 + 30, y1 - 30)
        r = rng.uniform(14, 26)
        c = rng.choice([(255, 140, 60), (255, 80, 60), (90, 150, 255), (110, 230, 140), (255, 210, 90), (230, 100, 220)])
        d.line([x, y0, x, y - r], fill=(30, 20, 10), width=2)
        d.ellipse([x - r, y - r * 1.2, x + r, y + r * 1.2], fill=c)
        d.ellipse([x - r * 0.45, y - r * 0.6, x + r * 0.2, y], fill=tuple(min(255, v + 70) for v in c))


def goods_ceramics(d, box):
    x0, y0, x1, y1 = box
    d.rectangle(box, fill=(235, 225, 205))
    shelf_h = (y1 - y0) / 3
    for s in range(3):
        cy = y0 + shelf_h * (s + 0.5)
        x = x0 + 20
        while x < x1 - 20:
            r = rng.uniform(16, 26)
            c = rng.choice([(30, 80, 160), (20, 120, 150), (160, 40, 40), (40, 130, 90)])
            d.ellipse([x, cy - r, x + 2 * r, cy + r], fill=(245, 245, 240), outline=c, width=5)
            d.ellipse([x + r * 0.6, cy - r * 0.4, x + r * 1.4, cy + r * 0.4], fill=c)
            x += 2 * r + 6
        d.line([x0, cy + shelf_h * 0.45, x1, cy + shelf_h * 0.45], fill=(110, 80, 50), width=4)


def goods_textiles(d, box):
    """Asılı kumaşlar: her topun kıvrımları gölgeli, üstte askı çubuğu."""
    x0, y0, x1, y1 = box
    d.rectangle(box, fill=(60, 40, 30))
    x = x0 + 4
    while x < x1 - 10:
        w = rng.uniform(26, 44)
        c = rng.choice([(170, 30, 40), (200, 120, 30), (40, 70, 140), (30, 120, 90), (120, 40, 110), (220, 190, 120)])
        length = rng.uniform(0.7, 0.95) * (y1 - y0)
        for xi in range(int(w)):
            shade = 0.72 + 0.28 * math.sin(xi / w * math.pi * 3) ** 2
            col = tuple(int(v * shade) for v in c)
            d.line([x + xi, y0 + 14, x + xi, y0 + 14 + length], fill=col)
        d.polygon([(x, y0 + 14 + length), (x + w, y0 + 14 + length), (x + w / 2, y0 + 24 + length)], fill=tuple(int(v * 0.8) for v in c))
        x += w + 3
    d.rectangle([x0, y0 + 6, x1, y0 + 14], fill=(150, 110, 60))


def goods_copper(d, box):
    x0, y0, x1, y1 = box
    d.rectangle(box, fill=(50, 35, 28))
    shelf_h = (y1 - y0) / 2
    for s in range(2):
        base = y0 + shelf_h * (s + 1) - 8
        x = x0 + 10
        while x < x1 - 30:
            w = rng.uniform(30, 60)
            h = rng.uniform(30, shelf_h - 20)
            c = rng.choice([(200, 110, 50), (220, 140, 70), (180, 90, 40)])
            d.ellipse([x, base - h, x + w, base], fill=c)
            d.ellipse([x + w * 0.2, base - h * 0.9, x + w * 0.45, base - h * 0.5], fill=(255, 200, 140))
            x += w + 8
        d.line([x0, base + 4, x1, base + 4], fill=(110, 80, 50), width=5)


GOODS = [goods_jewelry, goods_lamps, goods_ceramics, goods_textiles, goods_copper]


def vitrin(k):
    W, H = 512, 598   # 3 m x 3,5 m
    img = wood(W, H, VITRIN_WOOD[k])
    emis = Image.new("RGB", (W, H), (0, 0, 0))
    d = ImageDraw.Draw(img)
    de = ImageDraw.Draw(emis)
    post = 34
    kick = int(H * 0.2)       # alt tahta (0,7 m)
    transom = int(H * 0.12)
    glass = (post, transom + 12, W, H - kick)
    # üst küçük camlar
    for i in range(4):
        x0 = post + i * (W - post) / 4 + 6
        box = [x0, 10, x0 + (W - post) / 4 - 12, transom]
        d.rectangle(box, fill=(250, 220, 150))
        de.rectangle(box, fill=(200, 170, 110))
    # içerideki mallar
    GOODS[k](d, glass)
    # içerisi sıcak ışık: üstten parlak, alta doğru sönen
    g = np.asarray(img).astype(np.float32)
    x0, y0, x1, y1 = glass
    grad = np.linspace(1.18, 0.95, y1 - y0)[:, None, None]
    g[y0:y1, x0:x1] = np.clip(g[y0:y1, x0:x1] * grad + np.array([18, 10, 0]), 0, 255)
    img = Image.fromarray(g.astype(np.uint8))
    d = ImageDraw.Draw(img)
    # cam yansıması
    # alt tahtada panel çerçevesi
    d.rectangle([post + 14, H - kick + 14, W - 14, H - 14], outline=tuple(max(0, v - 30) for v in VITRIN_WOOD[k]), width=5)
    # ışıma maskesi: cam içi
    inner = Image.fromarray((g[y0:y1, x0:x1] * 0.85).astype(np.uint8))
    emis.paste(inner, (x0, y0))
    # kasa çizgileri
    d.rectangle([0, 0, post, H], fill=tuple(max(0, v - 15) for v in VITRIN_WOOD[k]))
    d.line([post, transom + 6, W, transom + 6], fill=tuple(max(0, v - 25) for v in VITRIN_WOOD[k]), width=10)
    d.line([post, H - kick, W, H - kick], fill=tuple(max(0, v - 25) for v in VITRIN_WOOD[k]), width=8)
    de.rectangle([0, 0, post, H], fill=(0, 0, 0))
    save(img, f"T_Vitrin_{k}.png")
    save(emis, f"T_VitrinIsik_{k}.png")
    # iç mekân için: cam alanı saydam kasa (cam y: 84..474 px, x: post..W)
    rgba = img.convert("RGBA")
    a = np.asarray(rgba).copy()
    a[84:475, 0:W, 3] = 0      # dikme dahil: camın ortasında kayıt kalmaz (kenarlar 3B ahşap dikme)
    save(Image.fromarray(a, "RGBA"), f"T_VitrinCerceve_{k}.png")
    if k == 0:
        print(f"cam UV: u0={post / W:.4f} u1=1 v0={1 - 475 / H:.4f} v1={1 - 84 / H:.4f}")


# ------------------------------------------------------------------ tabela

NAMES = ["KUYUMCU", "HALICI", "BAKIRCI", "BAHARATÇI", "ANTİKACI", "ÇİNİCİ", "SARRAF", "DERİCİ", "LAMBACI", "KUMAŞÇI"]
SIGN_BG = [(28, 70, 52), (110, 28, 34), (26, 40, 82), (30, 28, 26)]


def tabela(k):
    W, H = 1024, 128
    bg = SIGN_BG[k % len(SIGN_BG)]
    img = Image.new("RGB", (W, H), bg)
    d = ImageDraw.Draw(img)
    gold = (226, 182, 92)
    d.rectangle([0, 8, W, 13], fill=gold)
    d.rectangle([0, H - 14, W, H - 9], fill=gold)
    f = font(74)
    text = NAMES[k]
    tw = d.textlength(text, font=f)
    d.text(((W - tw) / 2, 22), text, font=f, fill=gold)
    for sx in (-1, 1):  # yazının iki yanında küçük süs
        cx = W / 2 + sx * (tw / 2 + 40)
        d.regular_polygon((cx, H / 2, 14), 4, rotation=45, fill=gold)
    save(img, f"T_Tabela_{k}.png")


# ------------------------------------------------------------------ tezgâh malları

def mal(k):
    W, H = 512, 224
    img = Image.new("RGB", (W, H), (80, 55, 35))
    d = ImageDraw.Draw(img)
    if k == 0:   # baharat yığınları
        cols = [(190, 50, 30), (220, 140, 30), (230, 200, 60), (120, 70, 40), (90, 110, 40), (200, 90, 40)]
        n = 6
        for i in range(n):
            cx = (i + 0.5) * W / n
            c = cols[i % len(cols)]
            d.rectangle([cx - W / n / 2 + 4, 20, cx + W / n / 2 - 4, H - 20], fill=(150, 110, 70))
            d.ellipse([cx - 34, H / 2 - 60, cx + 34, H / 2 + 60], fill=c)
            d.ellipse([cx - 14, H / 2 - 40, cx + 6, H / 2 - 5], fill=tuple(min(255, v + 50) for v in c))
    elif k == 1:  # lokum kutuları
        x = 6
        while x < W - 6:
            w = 76
            d.rectangle([x, 20, x + w, H - 20], fill=(240, 235, 220), outline=(170, 40, 50), width=4)
            c = rng.choice([(240, 120, 150), (250, 240, 230), (150, 200, 120), (250, 200, 120)])
            for yy in range(30, H - 30, 22):
                for xx in range(int(x + 8), int(x + w - 8), 20):
                    d.rectangle([xx, yy, xx + 15, yy + 15], fill=c)
            x += w + 9
    elif k == 2:  # katlanmış kumaşlar
        x = 0
        while x < W:
            w = rng.uniform(50, 90)
            c = rng.choice([(170, 30, 40), (200, 120, 30), (40, 70, 140), (30, 120, 90), (120, 40, 110)])
            for j in range(4):
                d.rectangle([x + 4, 20 + j * 46, x + w - 4, 60 + j * 46], fill=tuple(max(0, v - j * 12) for v in c))
            x += w
    elif k == 3:  # çini kaseler
        d.rectangle([0, 0, W, H], fill=(120, 90, 60))
        for i in range(7):
            cx = (i + 0.5) * W / 7
            for cy in (H * 0.3, H * 0.72):
                c = rng.choice([(30, 80, 160), (20, 120, 150), (160, 40, 40)])
                d.ellipse([cx - 30, cy - 30, cx + 30, cy + 30], fill=(245, 245, 240), outline=c, width=6)
                d.ellipse([cx - 12, cy - 12, cx + 12, cy + 12], fill=c)
    elif k == 4:  # renkli cam lambalar (tepeden)
        d.rectangle([0, 0, W, H], fill=(55, 40, 30))
        for i in range(8):
            cx = (i + 0.5) * W / 8
            c = rng.choice([(255, 140, 60), (255, 80, 60), (90, 150, 255), (110, 230, 140), (230, 100, 220)])
            d.ellipse([cx - 26, H / 2 - 26, cx + 26, H / 2 + 26], fill=c)
            d.ellipse([cx - 10, H / 2 - 16, cx + 2, H / 2 - 4], fill=tuple(min(255, v + 80) for v in c))
    else:  # kilim
        cols = [(150, 30, 35), (200, 140, 60), (40, 50, 90), (230, 220, 190)]
        for y in range(0, H, 28):
            c = cols[(y // 28) % len(cols)]
            d.rectangle([0, y, W, y + 28], fill=c)
            for x in range(0, W, 64):
                d.polygon([(x + 32, y + 2), (x + 56, y + 14), (x + 32, y + 26), (x + 8, y + 14)],
                          fill=cols[(y // 28 + 2) % len(cols)])
    img = img.filter(ImageFilter.GaussianBlur(0.6))
    save(img, f"T_Mal_{k}.png")


def kepenk():
    W, H = 256, 512
    a = np.zeros((H, W, 3), np.float32)
    y = np.arange(H)[:, None]
    rib = 0.75 + 0.25 * np.cos(y / H * 2 * math.pi * 40)
    a[:] = np.array([140, 145, 150], np.float32) * rib[..., None]
    a += noise_img(W, H, 16, 25)[..., None]
    save(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), "T_Kepenk.png")


def ahsap_pano():
    """Tezgâh gövdesi: koyu ceviz çerçeve içinde iki pano (1 m x 1 m modül)."""
    W = H = 256
    img = wood(W, H, (96, 60, 36))
    d = ImageDraw.Draw(img)
    dark = (64, 38, 22)
    d.rectangle([0, 0, W, 18], fill=dark)                      # üst pervaz
    d.rectangle([0, H - 16, W, H], fill=dark)                  # süpürgelik
    for x0 in (14, W // 2 + 7):
        box = [x0, 32, x0 + W // 2 - 21, H - 30]
        d.rectangle(box, outline=(130, 88, 54), width=4)
        d.rectangle([box[0] + 8, box[1] + 8, box[2] - 8, box[3] - 8], outline=(58, 34, 20), width=3)
    d.line([W // 2, 18, W // 2, H - 16], fill=dark, width=8)
    save(img, "T_TezgahAhsap.png")


def ortu(name, base, pattern):
    W = H = 256
    a = np.zeros((H, W, 3), np.float32) + np.array(base, np.float32)
    a += noise_img(W, H, 4, 22)[..., None] + noise_img(W, H, 64, 18)[..., None]
    img = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    if pattern == "keten":
        for y in range(0, H, 6):
            d.line([0, y, W, y], fill=tuple(max(0, v - 14) for v in base), width=1)
    elif pattern == "kadife":
        d.rectangle([0, 0, W, 10], fill=(200, 160, 70))
        d.rectangle([0, H - 10, W, H], fill=(200, 160, 70))
    save(img, name)


if __name__ == "__main__":
    ahsap_pano()
    ortu("T_OrtuKeten.png", (214, 200, 170), "keten")
    ortu("T_OrtuKadife.png", (110, 22, 34), "kadife")
    for k in range(5):
        vitrin(k)
    for k in range(len(NAMES)):
        tabela(k)
    for k in range(6):
        mal(k)
    kepenk()
