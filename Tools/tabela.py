"""
Esnaf tabelaları: T_Tabela_{0..9}.png (4096 x 256, 8 m x 0,5 m'lik bant; tabela genişliğine göre ortası kesilerek kullanılır).
Oymalı koyu ahşap kenar, altın yaldız çizgiler, boydan boya zencirek (iç içe iki dalga), zeminde ton üstüne ton
sekiz kollu yıldız örgüsü, ortada kavisli uçlu kartuş içinde Cinzel yaldız yazı (koyu gölge, ince kontur, üst kenarda ışık),
kartuşun iki yanında halkalı yıldız ve kıvrık yapraklı lale.
Bant yatayda tekdüze (sadece kartuş ve yanındaki süsler ortada), bu yüzden her genişlikte kesilebilir.
Çalıştırma: python -X utf8 Tools/tabela.py   (pillow + numpy)
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Textures", "Shops")
FONT = os.path.join(ROOT, "Assets", "_Project", "Resources", "Fonts", "Cinzel-Bold.ttf")

NAMES = ["KUYUMCU", "SARRAF", "GÜMÜŞÇÜ", "SARACİYE", "MANİFATURACI", "TUHAFİYECİ", "AKTAR", "LOKUMCU", "ANTİKACI", "SERAMİKÇİ", "BAKIRCI", "TESBİHÇİ"]
# zemin renkleri: yeşil, bordo, lacivert, koyu kahve (tabela türüne göre dağıtılır)
BG = [(30, 74, 54), (112, 30, 36), (28, 44, 88), (52, 36, 26)]
SS = 2                      # süper örnekleme
W, H = 4096, 384          # 8 m x 0,75 m
GOLD_HI, GOLD, GOLD_LO = (250, 222, 150), (214, 168, 78), (130, 88, 34)
WOOD, WOOD_HI, WOOD_LO = (70, 42, 24), (112, 72, 42), (34, 20, 12)


def noise(w, h, scale, amp, seed):
    rng = np.random.default_rng(seed)
    n = rng.normal(0, 1, (max(2, h // scale), max(2, w // scale))).astype(np.float32)
    return np.asarray(Image.fromarray(n).resize((w, h), Image.BICUBIC)) * amp


def gold_fill(mask, w, h):
    """Dikey yaldız gradyanı (üst açık, alt koyu) + hafif parlama bandı."""
    y = np.linspace(0, 1, h)[:, None]
    t = np.clip(y, 0, 1)
    hi, mid, lo = (np.array(c, np.float32) for c in (GOLD_HI, GOLD, GOLD_LO))
    col = np.where(t[..., None] < 0.45, hi + (mid - hi) * (t[..., None] / 0.45), mid + (lo - mid) * ((t[..., None] - 0.45) / 0.55))
    col = np.broadcast_to(col, (h, w, 3))
    return col


def paste_gold(base, mask_img, box_h=None):
    """mask_img (L) bölgesini yaldızla boyar: koyu gölge, ince kontur, gradyan dolgu."""
    m = np.asarray(mask_img, np.float32) / 255
    h, w = m.shape
    # gölge (sağ-alt)
    sh = np.asarray(mask_img.filter(ImageFilter.GaussianBlur(3 * SS)), np.float32) / 255
    sh = np.roll(np.roll(sh, 3 * SS, 0), 2 * SS, 1)
    base[:] = base * (1 - 0.55 * sh[..., None])
    # kontur
    edge = np.asarray(mask_img.filter(ImageFilter.MaxFilter(2 * SS + 1)), np.float32) / 255
    base[:] = base * (1 - edge[..., None]) + np.array((40, 24, 10), np.float32) * edge[..., None]
    # dolgu: her harfin kendi yüksekliğine değil, bant yüksekliğine göre gradyan (tutarlı yaldız)
    ys = np.nonzero(m.max(axis=1) > 0)[0]
    if len(ys) == 0:
        return
    y0, y1 = ys[0], ys[-1] + 1
    g = np.zeros((h, w, 3), np.float32)
    g[y0:y1] = gold_fill(None, w, y1 - y0)
    # kabartma: üst-sol kenar aydınlık, alt-sağ kenar koyu
    soft = np.asarray(mask_img.filter(ImageFilter.GaussianBlur(1.6 * SS)), np.float32) / 255
    d = 2 * SS
    rel = np.roll(np.roll(soft, d, 0), d, 1) - np.roll(np.roll(soft, -d, 0), -d, 1)
    g = g * (1 - 0.42 * np.clip(rel, -1, 1)[..., None])
    base[:] = base * (1 - m[..., None]) + g * m[..., None]


def star(d, cx, cy, r, fill):
    pts = []
    for i in range(16):
        a = math.pi * i / 8 - math.pi / 2
        rr = r if i % 2 == 0 else r * 0.62
        pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    d.polygon(pts, fill=fill)


def bez(p0, p1, p2, p3, n=24):
    out = []
    for i in range(n + 1):
        t = i / n
        u = 1 - t
        out.append(tuple(u ** 3 * a + 3 * u * u * t * b + 3 * u * t * t * c + t ** 3 * e for a, b, c, e in zip(p0, p1, p2, p3)))
    return out


def tulip(d, cx, cy, s, fill):
    """İznik lalesi: sivri uçlu üç yaprak (aralarında ince boşluk), kıvrık sap yaprakları."""
    def shape(pts, c=fill):
        d.polygon([(cx + x * s, cy + y * s) for x, y in pts], fill=c)
    for q in (-1, 1):   # yan yapraklar dışa kıvrılır
        shape(bez((0, 0.06), (q * 0.46, 0.04), (q * 0.42, -0.45), (q * 0.5, -0.88))
              + bez((q * 0.5, -0.88), (q * 0.26, -0.7), (q * 0.12, -0.45), (0, 0.06)))
    mid = bez((0, 0.02), (0.3, -0.15), (0.2, -0.6), (0, -1.0)) + bez((0, -1.0), (-0.2, -0.6), (-0.3, -0.15), (0, 0.02))
    shape([(x * 1.28, y * 1.04 + 0.01) for x, y in mid], 0)
    shape(mid)
    d.line([(cx, cy), (cx, cy + s * 0.78)], fill=fill, width=max(2, int(s * 0.07)))
    for q in (-1, 1):
        shape(bez((0, 0.7), (q * 0.3, 0.66), (q * 0.6, 0.42), (q * 0.56, 0.06))
              + bez((q * 0.56, 0.06), (q * 0.42, 0.34), (q * 0.22, 0.44), (0, 0.6)))


def rosette(d, cx, cy, r, fill):
    """Halka içinde sekiz kollu yıldız, ortası boş."""
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=fill, width=max(2, int(r * 0.09)))
    star(d, cx, cy, r * 0.8, fill)
    star(d, cx, cy, r * 0.36, 0)
    d.ellipse([cx - r * 0.12, cy - r * 0.12, cx + r * 0.12, cy + r * 0.12], fill=fill)


def lattice(w, h):
    """Zemindeki ton üstüne ton yıldız örgüsü (0..1)."""
    im = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(im)
    step = 96 * SS
    for j in range(-1, h // step + 2):
        for i in range(-1, w // step + 2):
            x, y = i * step, h / 2 + (j - h // step // 2) * step
            for a in (0, math.pi / 4):   # üst üste iki kare: sekiz kollu yıldız
                q = [(x + 40 * SS * math.cos(a + math.pi / 2 * n), y + 40 * SS * math.sin(a + math.pi / 2 * n)) for n in range(5)]
                d.line(q, fill=255, width=2 * SS)
            d.line([(x + 40 * SS, y), (x + step - 40 * SS, y)], fill=255, width=2 * SS)
            d.line([(x, y + 40 * SS), (x, y + step - 40 * SS)], fill=255, width=2 * SS)
            star(d, x + step / 2, y + step / 2, 13 * SS, 255)
    return np.asarray(im.filter(ImageFilter.GaussianBlur(0.6 * SS)), np.float32) / 255


def tabela(k):
    w, h = W * SS, H * SS
    bg = np.array(BG[k % len(BG)], np.float32)
    # zemin: ortası hafif açık, kenarlara doğru koyu; ince ahşap/boya dokusu
    y = np.linspace(-1, 1, h)[:, None]
    shade = 1.08 - 0.28 * y ** 2
    a = np.broadcast_to(bg * shade[..., None], (h, w, 3)).copy()
    a += noise(w, h, 3 * SS, 4, k)[..., None] + noise(w, h, 40 * SS, 6, k + 9)[..., None]

    a *= 1 + 0.3 * lattice(w, h)[..., None]

    # ahşap kenarlar (üst/alt): koyu ceviz, iç kenarda açık pah
    bw = 40 * SS
    grain = noise(w, bw, 2 * SS, 10, k + 3)
    for y0, flip in ((0, False), (h - bw, True)):
        band = np.zeros((bw, w, 3), np.float32) + np.array(WOOD, np.float32) + grain[..., None]
        yy = np.arange(bw)[:, None]
        hi = (yy > bw - 5 * SS) if not flip else (yy < 5 * SS)
        lo = (yy < 4 * SS) if not flip else (yy > bw - 4 * SS)
        band[np.broadcast_to(hi, (bw, w))] = WOOD_HI
        band[np.broadcast_to(lo, (bw, w))] = WOOD_LO
        a[y0:y0 + bw] = band

    img = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    mask = Image.new("L", (w, h), 0)
    md = ImageDraw.Draw(mask)
    # yaldız çizgiler (ahşabın hemen içi) + rumi dalga
    for yl in (bw + 5 * SS, h - bw - 5 * SS):
        md.rectangle([0, yl - 2 * SS, w, yl + 2 * SS], fill=255)
    # zencirek: iç içe geçen iki dalga, gözlerinde nokta
    amp, per = 10 * SS, 64 * SS
    for yc in (bw + 28 * SS, h - bw - 28 * SS):
        for ph in (0, math.pi):
            pts = [(x, yc + amp * math.sin(2 * math.pi * x / per + ph)) for x in range(0, w + 1, 2 * SS)]
            md.line(pts, fill=255, width=3 * SS)
        for i in range(2 * w // per + 1):
            x = i * per / 2 + per / 4
            md.ellipse([x - 3 * SS, yc - 3 * SS, x + 3 * SS, yc + 3 * SS], fill=255)

    # kartuş: sivri uçlu (ogee) plaka
    # tek yazı boyu: en uzun ad + kartuş ~1500 px (3 m) içine sığsın (dar tabelada da tamamı görünsün)
    size = 200 * SS
    longest = max(ImageFont.truetype(FONT, size).getlength(n) for n in NAMES)
    size = int(size * min(1.0, (1500 * SS - 240 * SS - 190 * SS) / longest))
    f = ImageFont.truetype(FONT, size)
    text = NAMES[k]
    tb = md.textbbox((0, 0), text, font=f)
    tw, th = tb[2] - tb[0], tb[3] - tb[1]
    cw, chh = tw + 240 * SS, 272 * SS
    cx, cy = w / 2, h / 2
    def cart(inset):
        # kavisli uçlar: köşede içe, uçta dışa kıvrılan kaş kemer
        x0, x1 = cx - cw / 2 + inset, cx + cw / 2 - inset
        y0, y1 = cy - chh / 2 + inset, cy + chh / 2 - inset
        tip, hh = 95 * SS - inset * 0.5, (y1 - y0) / 2
        right = bez((x1, y0), (x1 + tip * 0.15, y0 + hh * 0.55), (x1 + tip * 0.55, cy - hh * 0.22), (x1 + tip, cy))
        right += [(x, 2 * cy - y) for x, y in reversed(right[:-1])]
        left = [(2 * cx - x, y) for x, y in reversed(right)]
        return [(x0, y0)] + right + left
    cd = ImageDraw.Draw(img)
    plate = tuple(int(v * 0.62) for v in BG[k % len(BG)])
    cd.polygon(cart(0), fill=plate)
    # levhanın içinde yumuşak aydınlık: yazı zeminden ayrılsın
    halo = Image.new("L", (w, h), 0)
    ImageDraw.Draw(halo).ellipse([cx - cw * 0.46, cy - chh * 0.3, cx + cw * 0.46, cy + chh * 0.3], fill=90)
    img.paste(Image.new("RGB", (w, h), BG[k % len(BG)]), (0, 0), halo.filter(ImageFilter.GaussianBlur(36 * SS)))
    md.polygon(cart(-8 * SS), fill=0)   # dalga süsü kartuşun içinden geçmesin
    for inset, lw in ((0, 6), (13 * SS, 2)):
        c = cart(inset)
        md.line(c + c[:2], fill=255, width=lw * SS, joint="curve")
    for qx in (-1, 1):   # levha köşelerinde küçük yıldız
        for qy in (-1, 1):
            star(md, cx + qx * (cw / 2 - 42 * SS), cy + qy * (chh / 2 - 42 * SS), 13 * SS, 255)
    # yan süsler: yıldız + lale
    for sx in (-1, 1):
        ex = cx + sx * (cw / 2 + 95 * SS)
        rosette(md, ex + sx * 82 * SS, cy, 54 * SS, 255)
        tulip(md, ex + sx * 215 * SS, cy + 12 * SS, 104 * SS, 255)
        rosette(md, ex + sx * 335 * SS, cy, 32 * SS, 255)
    # yazı
    md.text((cx - tw / 2 - tb[0], cy - th / 2 - tb[1] - 4 * SS), text, font=f, fill=255)

    base = np.asarray(img, np.float32).copy()
    paste_gold(base, mask)
    out = Image.fromarray(np.clip(base, 0, 255).astype(np.uint8)).resize((W, H), Image.LANCZOS)
    path = os.path.join(OUT, f"T_Tabela_{k}.png")
    out.save(path)
    print("->", os.path.basename(path), out.size)


if __name__ == "__main__":
    for k in range(len(NAMES)):
        tabela(k)
