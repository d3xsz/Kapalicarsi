"""
Kapalıçarşı süsleme dokuları (WorldBuilder.Decor.cs kullanır):
- T_Bayrak.png       : Türk bayrağı (oranlar resmi çizimden: yükseklik G, en 1,5G)
- T_DuvarSiva.png    : kum rengi duvar sıvası, hafif çatlaklı (4 m x 5 m, dünya ölçeğinde UV ile)
- T_Poster_PMGC.png  : kullanıcının verdiği poster görseli (--poster <yol>)
Çalıştırma: uv run --with pillow --with numpy Tools/decor_textures.py --flag <bayrak> --poster <webp/png>
"""
import argparse
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "_Project", "Art", "Textures", "Decor")

RED = (227, 10, 23)
WHITE = (255, 255, 255)
COBALT = (28, 52, 150)
DEEP = (18, 32, 98)
TURQ = (40, 150, 160)
CORAL = (196, 40, 38)
CREAM = (246, 241, 228)
GREEN = (40, 110, 70)


def flag(h=512):
    """Türk bayrağı. Wikipedia SVG'si (G = 60000 birim): beyaz daire cx 22500 r 15000, kırmızı daire cx 26250 r 12000,
    yıldız merkezi 45399, dış yarıçap 13430, ucu direğe (sola) bakar."""
    ss = 3
    G = h * ss
    W = int(G * 1.5)
    img = Image.new("RGB", (W, G), RED)
    d = ImageDraw.Draw(img)
    k = G / 60000.0
    cy = G / 2

    def circle(cx, r, col):
        d.ellipse([cx * k - r * k, cy - r * k, cx * k + r * k, cy + r * k], fill=col)

    circle(22500, 15000, WHITE)
    circle(26250, 12000, RED)
    cx, R = 45399 * k, 13430 * k
    r_in = R * 0.381966
    pts = []
    for i in range(10):
        ang = math.pi + i * math.pi / 5      # ilk uç sola
        rr = R if i % 2 == 0 else r_in
        pts.append((cx + rr * math.cos(ang), cy + rr * math.sin(ang)))
    d.polygon(pts, fill=WHITE)
    return img.resize((W // ss, G // ss), Image.LANCZOS)


def tile_motif(size):
    """Tek çini karo (size x size): krem zemin, kobalt ogee kafes, ortada kırmızı lale/rozet, turkuaz yapraklar."""
    ss = 4
    s = size * ss
    img = Image.new("RGB", (s, s), CREAM)
    d = ImageDraw.Draw(img)
    c = s / 2
    def rosette(x, y, r, petal, inner):
        for i in range(8):
            ang = i * math.pi / 4 + math.pi / 8
            px, py = x + math.cos(ang) * r, y + math.sin(ang) * r
            d.ellipse([px - petal, py - petal, px + petal, py + petal], fill=COBALT)
        d.ellipse([x - inner, y - inner, x + inner, y + inner], fill=CREAM)
        d.ellipse([x - inner * 0.6, y - inner * 0.6, x + inner * 0.6, y + inner * 0.6], fill=CORAL)

    # köşelerde çeyrek rozetler (komşu karolarla birleşince tam rozet)
    for (x, y) in [(0, 0), (s, 0), (0, s), (s, s)]:
        rosette(x, y, s * 0.13, s * 0.07, s * 0.09)
    # ogee kafes: kenar ortalarından merkeze kıvrık kobalt dallar, uçlarında turkuaz yaprak
    w = max(2, int(s * 0.022))
    for ang in range(4):
        a = ang * math.pi / 2
        pts = []
        for t in np.linspace(0, 1, 40):
            r = (0.5 - 0.5 * t) * s
            off = math.sin(t * math.pi) * s * 0.1
            pts.append((c + math.cos(a) * r - math.sin(a) * off, c + math.sin(a) * r + math.cos(a) * off))
        d.line(pts, fill=COBALT, width=w)
        lx, ly = c + math.cos(a + 0.45) * s * 0.3, c + math.sin(a + 0.45) * s * 0.3
        d.polygon([(lx + math.cos(a + 1.2) * s * 0.06, ly + math.sin(a + 1.2) * s * 0.06),
                   (lx + math.cos(a + 2.8) * s * 0.025, ly + math.sin(a + 2.8) * s * 0.025),
                   (lx - math.cos(a + 1.2) * s * 0.06, ly - math.sin(a + 1.2) * s * 0.06),
                   (lx - math.cos(a + 2.8) * s * 0.025, ly - math.sin(a + 2.8) * s * 0.025)], fill=TURQ)
    # merkez: kırmızı lale (üç taç yaprak) ve yeşil sap
    d.line([(c, c + s * 0.2), (c, c + s * 0.02)], fill=GREEN, width=w)
    d.ellipse([c - s * 0.05, c - s * 0.13, c + s * 0.05, c + s * 0.04], fill=CORAL)
    d.ellipse([c - s * 0.11, c - s * 0.09, c - s * 0.01, c + s * 0.04], fill=CORAL)
    d.ellipse([c + s * 0.01, c - s * 0.09, c + s * 0.11, c + s * 0.04], fill=CORAL)
    d.ellipse([c - s * 0.1, c + s * 0.1, c - s * 0.01, c + s * 0.15], fill=GREEN)
    d.ellipse([c + s * 0.01, c + s * 0.1, c + s * 0.1, c + s * 0.15], fill=GREEN)
    img = img.resize((size, size), Image.LANCZOS)
    return img


def band(w, h):
    """Kalem işi bordür: kobalt zemin, beyaz rumi kıvrım, kırmızı noktalar. w = 0,5 m."""
    ss = 4
    W, H = w * ss, h * ss
    img = Image.new("RGB", (W, H), COBALT)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, W, H * 0.08], fill=DEEP)
    d.rectangle([0, H * 0.92, W, H], fill=DEEP)
    pts = []
    for x in np.linspace(0, W, 120):
        y = H / 2 + math.sin(x / W * 2 * math.pi * 2) * H * 0.22
        pts.append((x, y))
    d.line(pts, fill=WHITE, width=int(H * 0.07))
    for i in range(4):
        x = (i + 0.5) * W / 4
        y = H / 2 - math.sin((i + 0.5) / 4 * 2 * math.pi * 2) * H * 0.22
        d.ellipse([x - H * 0.13, y - H * 0.13, x + H * 0.13, y + H * 0.13], fill=CORAL)
        d.ellipse([x - H * 0.05, y - H * 0.05, x + H * 0.05, y + H * 0.05], fill=WHITE)
    return img.resize((w, h), Image.LANCZOS)


def panel(px_per_m=256, height_m=2.5):
    """1 m genişlik: üstte ve altta ince kırmızı-kobalt şerit, arada 4 sıra karo (0,5 m karo, 2 sütun)."""
    W = px_per_m
    H = int(px_per_m * height_m)
    img = Image.new("RGB", (W, H), CREAM)
    tile = tile_motif(W // 2)
    top = int(px_per_m * 0.12)
    rows = (H - 2 * top) // (W // 2) + 1
    for r in range(rows):
        for col in range(2):
            img.paste(tile, (col * (W // 2), top + r * (W // 2)))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, W, top], fill=DEEP)
    d.rectangle([0, top - 6, W, top], fill=CORAL)
    d.rectangle([0, H - top, W, H], fill=DEEP)
    d.rectangle([0, H - top, W, H - top + 6], fill=CORAL)
    # üst şeritte beyaz nokta dizisi
    for i in range(8):
        x = (i + 0.5) * W / 8
        d.ellipse([x - 5, top / 2 - 5, x + 5, top / 2 + 5], fill=WHITE)
        d.ellipse([x - 5, H - top / 2 - 5, x + 5, H - top / 2 + 5], fill=WHITE)
    # hafif sır parlaklığı/eskime
    arr = np.asarray(img).astype(np.float32)
    rng = np.random.default_rng(3)
    noise = rng.normal(0, 4, arr.shape[:2])[..., None]
    arr = np.clip(arr + noise, 0, 255).astype(np.uint8)
    return Image.fromarray(arr)


def flag_from_image(path, h=512):
    """Verilen bayrak görselinden kırmızı alanı kırpar (kenardaki beyaz/filigran dışarıda kalır)."""
    im = Image.open(path).convert("RGB")
    a = np.asarray(im).astype(int)
    red = (a[..., 0] > 150) & (a[..., 1] < 90) & (a[..., 2] < 90)
    ys, xs = np.where(red)
    box = (xs.min() + 2, ys.min() + 2, xs.max() - 1, ys.max() - 1)
    im = im.crop(box)
    # filigran temizliği: beyaz olmayan (kırmızı) piksellerde yeşil/maviyi kırmızının gölgesine bağla
    c = np.asarray(im).astype(np.float32)
    redish = c[..., 1] < 175
    c[..., 1] = np.where(redish, np.minimum(c[..., 1], c[..., 0] * 0.13), c[..., 1])
    c[..., 2] = np.where(redish, np.minimum(c[..., 2], c[..., 0] * 0.15), c[..., 2])
    im = Image.fromarray(c.clip(0, 255).astype(np.uint8))
    return im.resize((int(h * 1.5), h), Image.LANCZOS)


def wall_plaster(ppm=256, width_m=4.0, height_m=5.0, seed=11):
    """Düz kum rengi sıva, hafif çatlaklar ve lekeler (dünya ölçeğinde: yatayda 4 m'de bir tekrar, dikeyde 0-5 m).
    Çatlaklar ince ve az; çoğu duvarın alt yarısında. Yatay kenarlar sarmalanır (dikiş görünmez)."""
    W, H = int(ppm * width_m), int(ppm * height_m)
    rng = np.random.default_rng(seed)

    def smooth_noise(cell):
        g = rng.normal(0, 1, (H // cell + 2, W // cell + 1)).astype(np.float32)
        g = np.concatenate([g, g[:, :1]], axis=1)        # yatay sarmalama
        im = Image.fromarray(((g - g.min()) / (np.ptp(g) + 1e-6) * 255).astype(np.uint8))
        im = im.resize(((W // cell + 1) * cell * 1, (H // cell + 2) * cell), Image.BICUBIC).crop((0, 0, W, H))
        return np.asarray(im).astype(np.float32) / 255 - 0.5

    base = np.zeros((H, W, 3), np.float32)
    base[:] = (226, 214, 188)                            # kum rengi
    base *= (1 + smooth_noise(96) * 0.08)[..., None]
    base *= (1 + smooth_noise(24) * 0.04)[..., None]
    base += rng.normal(0, 2.5, (H, W, 1)).astype(np.float32)
    # alt kısımda hafif kirlenme (zemin nemi/el izi), yukarı doğru söner
    yy = np.arange(H, dtype=np.float32)[:, None] / ppm     # üstten metre
    h = height_m - yy
    grime = np.clip(1 - h / 0.9, 0, 1) * (0.06 + smooth_noise(48) * 0.05)
    base *= (1 - grime)[..., None]

    img = Image.fromarray(np.clip(base, 0, 255).astype(np.uint8))
    crack = Image.new("L", (W, H), 0)
    cd = ImageDraw.Draw(crack)

    def walk(x, y, steps, ang, width):
        pts = [(x, y)]
        base_ang = ang
        for _ in range(steps):
            ang += rng.normal(0, 0.28)                   # kırık ama ana yönünü koruyan çizgi
            ang = ang * 0.85 + base_ang * 0.15
            ln = rng.uniform(3, 8)
            x += math.cos(ang) * ln
            y += math.sin(ang) * ln
            pts.append((x, y))
            if rng.random() < 0.08 and width > 1:
                walk(x, y, int(steps * 0.35), ang + rng.choice([-1, 1]) * rng.uniform(0.6, 1.2), 1)
        # yatay sarmalama: kenardan taşan parçayı öbür taraftan da çiz
        for dx in (-W, 0, W):
            cd.line([(px + dx, py) for px, py in pts], fill=255, width=width)

    for _ in range(7):
        x = rng.uniform(0, W)
        y = H - rng.uniform(0.1, 2.6) * ppm                  # çoğu alt yarıda
        walk(x, y, int(rng.uniform(25, 60)), -math.pi / 2 + rng.uniform(-0.9, 0.9), 2)   # yukarı doğru
    for _ in range(3):                                       # üstte birkaç kısa kılcal
        walk(rng.uniform(0, W), rng.uniform(0.2, 2.0) * ppm, int(rng.uniform(10, 25)), rng.uniform(0, math.pi), 1)
    crack = crack.filter(ImageFilter.GaussianBlur(0.7))
    halo = crack.filter(ImageFilter.GaussianBlur(3))
    a = np.asarray(img).astype(np.float32)
    c = np.asarray(crack).astype(np.float32)[..., None] / 255
    hl = np.asarray(halo).astype(np.float32)[..., None] / 255
    a *= 1 - 0.25 * c                                    # çatlak çizgisi (hafif)
    a *= 1 - 0.06 * hl                                   # çevresinde çok hafif gölge
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--poster", default=None)
    ap.add_argument("--flag", default=None, help="bayrak görseli (verilmezse çizilir)")
    a = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    (flag_from_image(a.flag) if a.flag else flag()).save(os.path.join(OUT, "T_Bayrak.png"))
    wall_plaster().save(os.path.join(OUT, "T_DuvarSiva.png"))
    if a.poster:
        im = Image.open(a.poster).convert("RGB")
        im.thumbnail((1024, 1280), Image.LANCZOS)
        im.save(os.path.join(OUT, "T_Poster_PMGC.png"))
        print("poster", im.size)
    print("ok", os.path.abspath(OUT))


if __name__ == "__main__":
    main()
