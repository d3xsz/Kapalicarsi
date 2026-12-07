"""
Maç arayüzü görselleri (MatchHud, MapUI) -> Assets/_Project/Resources/UI/
- Firca.png    : fırça darbesi koyu şerit (iki ucu sönen, kenarları pürüzlü) — ipucu ve bildirim zemini
- Tabanca.png  : revolver silueti (krem, düz) — mermi göstergesi
- Sancak.png   : takım sancağı (sağ ucu sivri), beyaz — kodda takım rengiyle boyanır
- Cerceve.png  : süslü çerçeve (koyu dolgu, ince çift altın kenar, köşede baklava) — 9 dilim, kenar 28 px
- Kemer.png    : küçük kemer/mihrap amblemi (altın çizgi) — süre kartının tepesi
Çalıştırma: uv run --with pillow --with numpy Tools/ui_textures.py
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "_Project", "Resources", "UI")
GOLD = (212, 160, 23)
CREAM = (244, 232, 208)
DARK = (24, 20, 18)
SS = 4


def firca(w=512, h=96, seed=3):
    rng = np.random.default_rng(seed)
    W, H = w * SS, h * SS
    img = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(img)
    # üst ve alt kenarı pürüzlü bir şerit
    top, bot = [], []
    for i in range(0, W + 1, SS * 6):
        t = i / W
        bulge = math.sin(t * math.pi) * 0.08
        top.append((i, H * (0.16 - bulge) + rng.normal(0, H * 0.025)))
        bot.append((i, H * (0.84 + bulge) + rng.normal(0, H * 0.025)))
    d.polygon(top + bot[::-1], fill=255)
    # fırça izleri: yatay ince çizgiler (biraz eksik/dolu)
    for _ in range(40):
        y = rng.uniform(0.2, 0.8) * H
        x0 = rng.uniform(0, 0.4) * W
        x1 = x0 + rng.uniform(0.3, 0.7) * W
        d.line([(x0, y), (x1, y + rng.normal(0, 2 * SS))], fill=int(rng.uniform(170, 235)), width=int(SS * rng.uniform(1, 3)))
    a = np.asarray(img.filter(ImageFilter.GaussianBlur(SS * 0.8))).astype(np.float32) / 255
    # iki uçta sönme
    x = np.linspace(0, 1, W)[None, :]
    fade = np.clip(np.minimum(x / 0.22, (1 - x) / 0.22), 0, 1) ** 1.3
    a = a * fade * 0.86
    rgba = np.zeros((H, W, 4), np.uint8)
    rgba[..., 0], rgba[..., 1], rgba[..., 2] = DARK
    rgba[..., 3] = (a * 255).astype(np.uint8)
    return Image.fromarray(rgba).resize((w, h), Image.LANCZOS)


def tabanca(w=256, h=128):
    W, H = w * SS, h * SS
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = CREAM + (255,)
    s = W / 256.0
    def P(pts):
        return [(x * s, y * s) for x, y in pts]
    # namlu (sağa doğru)
    d.polygon(P([(96, 34), (236, 30), (240, 34), (240, 50), (96, 52)]), fill=c)
    d.rectangle([232 * s, 24 * s, 238 * s, 32 * s], fill=c)                 # arpacık
    # topluk (silindir)
    d.rounded_rectangle([88 * s, 30 * s, 150 * s, 72 * s], radius=8 * s, fill=c)
    for k in range(3):
        y = (40 + k * 10) * s
        d.line([(96 * s, y), (144 * s, y)], fill=(0, 0, 0, 0), width=int(2 * s))
    # gövde ve horoz
    d.polygon(P([(70, 28), (96, 28), (100, 74), (74, 78)]), fill=c)
    d.polygon(P([(62, 30), (74, 18), (82, 22), (74, 34)]), fill=c)
    # tetik korkuluğu
    d.arc([96 * s, 62 * s, 132 * s, 96 * s], 20, 200, fill=c, width=int(5 * s))
    d.line([(112 * s, 72 * s), (110 * s, 88 * s)], fill=c, width=int(5 * s))
    # kabza (aşağı-geri eğik)
    d.polygon(P([(70, 70), (100, 70), (82, 118), (46, 116), (40, 108)]), fill=c)
    d.ellipse([40 * s, 104 * s, 84 * s, 122 * s], fill=c)
    # kabza kaplaması (koyu çizgiler)
    for k in range(4):
        d.line([((60 + k * 7) * s, 80 * s), ((50 + k * 7) * s, 108 * s)], fill=(150, 130, 100, 255), width=int(2 * s))
    return img.resize((w, h), Image.LANCZOS)


def sancak(w=256, h=64):
    W, H = w * SS, h * SS
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    tip = W * 0.9
    body = [(0, H * 0.06), (tip, H * 0.06), (W - 1, H * 0.5), (tip, H * 0.94), (0, H * 0.94)]
    d.polygon(body, fill=(255, 255, 255, 235))
    # içte ince açık çizgi (kenar süsü)
    inset = [(SS * 6, H * 0.18), (tip - SS * 4, H * 0.18), (W - SS * 22, H * 0.5), (tip - SS * 4, H * 0.82), (SS * 6, H * 0.82)]
    d.line(inset + [inset[0]], fill=(255, 255, 255, 255), width=SS * 2)
    a = np.asarray(img).astype(np.float32)
    # dolguyu biraz koyulaştır (çizgi açık kalsın): alfa ile renk ayrımı yok, beyaz dolgu * 0.82, çizgi 1.0
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).line(inset + [inset[0]], fill=255, width=SS * 2)
    m = np.asarray(mask).astype(np.float32)[..., None] / 255
    a[..., :3] = a[..., :3] * (0.78 + 0.22 * m)
    return Image.fromarray(a.clip(0, 255).astype(np.uint8)).resize((w, h), Image.LANCZOS)


def cerceve(size=96, border=28):
    W = size * SS
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    r = 6 * SS
    d.rounded_rectangle([SS * 3, SS * 3, W - SS * 3, W - SS * 3], radius=r, fill=(30, 25, 22, 225))
    g = GOLD + (255,)
    d.rounded_rectangle([SS * 3, SS * 3, W - SS * 3, W - SS * 3], radius=r, outline=g, width=int(SS * 1.6))
    o = SS * 9
    d.rectangle([o, o, W - o, W - o], outline=GOLD + (150,), width=int(SS * 1.0))
    # köşelerde baklava + küçük nokta
    for (x, y) in [(o, o), (W - o, o), (o, W - o), (W - o, W - o)]:
        k = SS * 6
        d.polygon([(x, y - k), (x + k, y), (x, y + k), (x - k, y)], fill=(30, 25, 22, 255), outline=g)
        d.ellipse([x - SS * 1.6, y - SS * 1.6, x + SS * 1.6, y + SS * 1.6], fill=g)
    return img.resize((size, size), Image.LANCZOS)


def kemer(w=64, h=48):
    W, H = w * SS, h * SS
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    g = GOLD + (255,)
    cx = W / 2
    # sivri kemer (iki yay)
    pts_l, pts_r = [], []
    for t in np.linspace(0, 1, 30):
        a = t * math.pi / 2
        pts_l.append((cx - W * 0.34 + W * 0.34 * (1 - math.cos(a)) * 0.98, H * 0.92 - H * 0.72 * math.sin(a)))
    pts_r = [(2 * cx - x, y) for x, y in pts_l]
    d.polygon([(cx - W * 0.42, H * 0.95)] + pts_l + pts_r[::-1] + [(cx + W * 0.42, H * 0.95)], fill=(30, 25, 22, 240))
    d.line(pts_l + [(cx, H * 0.16)] + pts_r[::-1], fill=g, width=int(SS * 2.2))
    d.line([(cx - W * 0.42, H * 0.95), (cx + W * 0.42, H * 0.95)], fill=g, width=int(SS * 2))
    d.ellipse([cx - SS * 3, H * 0.5 - SS * 3, cx + SS * 3, H * 0.5 + SS * 3], fill=g)
    return img.resize((w, h), Image.LANCZOS)


def main():
    os.makedirs(OUT, exist_ok=True)
    firca().save(os.path.join(OUT, "Firca.png"))
    tabanca().save(os.path.join(OUT, "Tabanca.png"))
    sancak().save(os.path.join(OUT, "Sancak.png"))
    cerceve().save(os.path.join(OUT, "Cerceve.png"))
    kemer().save(os.path.join(OUT, "Kemer.png"))
    print("ok", os.path.abspath(OUT))


if __name__ == "__main__":
    main()
