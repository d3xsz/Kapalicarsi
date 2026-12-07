"""
Tabela tarzı arayüz görselleri (dükkân tabelalarıyla aynı dil): Resources/UI/Tabela/
- Baslik: ana menünün büyük tabelası (yazısı içinde).  Zincir: düğmelerin asıldığı zincir halkası.
- Tabela_*: büyük düğme / başlık (üç dilim).  Levha_*: küçük düğme, gösterge zemini (üç dilim).
- Pano_*: büyük panel, PanoK_*: küçük panel (dokuz dilim).  Tus: dolu tuş zemini.  Madalyon: portre çerçevesi.  HaritaHalka: mini harita çerçevesi.
Ölçüler arayüz birimidir (1080p'de 1 piksel). UiTheme.Signs.cs içindeki sayılarla aynı kalmalı.
Çalıştırma: python -X utf8 Tools/ui_tabela.py   (pillow + numpy)
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

import tabela as T

OUT = os.path.join(T.ROOT, "Assets", "_Project", "Resources", "UI", "Tabela")
COLORS = {"Ceviz": (84, 48, 36), "Bordo": (112, 26, 34)}
PEARL = (232, 220, 196)
MID = 8
S = OVER = 0


def scale(out, over):
    global S, OVER
    OVER, S = over, out * over
    T.SS = S // 2


def px(*v):
    return [a * S for a in v]


def cart(x0, x1, y0, y1, tip):
    """Kavisli uçlu kartuş (tabela.py ile aynı eğri); x0/x1 köşeler, uçlar tip kadar dışarı çıkar."""
    cy, hh = (y0 + y1) / 2, (y1 - y0) / 2
    right = T.bez((x1, y0), (x1 + tip * 0.15, y0 + hh * 0.55), (x1 + tip * 0.55, cy - hh * 0.22), (x1 + tip, cy))
    right += [(x, 2 * cy - y) for x, y in reversed(right[:-1])]
    left = [(x0 + x1 - x, y) for x, y in reversed(right)]
    return [(x * S, y * S) for x, y in [(x0, y0)] + right + left]


def loop(d, pts, w):
    d.line(pts + pts[:2], fill=255, width=max(1, round(w * S)), joint="curve")


def diamond(d, x, y, rx, ry, fill):
    d.polygon([(a * S, b * S) for a, b in ((x - rx, y), (x, y - ry), (x + rx, y), (x, y + ry))], fill=fill)


def shade(w, h, bg, y0, y1):
    """Dikey yumuşak ışık (üst açık, alt koyu)."""
    t = np.clip((np.arange(h) / S - y0) / (y1 - y0), 0, 1)[:, None, None]
    return np.broadcast_to(np.array(bg, np.float32) * (1.22 - 0.5 * t), (h, w, 3)).copy()


def to_img(a):
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def finish(name, rgb, alpha, pad, drop=0.75):
    """Alttaki yumuşak gölge + küçültme."""
    sh = np.asarray(alpha.filter(ImageFilter.GaussianBlur(pad * 0.3 * S)), np.float32) / 255
    n = int(pad * 0.22 * S)
    sh = np.roll(sh, n, 0) * drop
    sh[:n] = 0
    a = np.asarray(alpha, np.float32) / 255
    out_a = a + sh * (1 - a)
    h, w = a.shape
    small = []
    for i in range(4):
        ch = (np.clip(rgb[..., i], 0, 255) * a if i < 3 else out_a * 255).astype(np.float32)
        small.append(np.asarray(Image.fromarray(ch).resize((w // OVER, h // OVER), Image.BOX)))
    small = np.stack(small, 2)
    small[..., :3] /= np.maximum(small[..., 3:] / 255, 1e-3)
    os.makedirs(OUT, exist_ok=True)
    im = Image.fromarray(np.clip(small + 0.5, 0, 255).astype(np.uint8), "RGBA")
    im.save(os.path.join(OUT, name + ".png"))
    print(name, im.size)


def column(d, g, ad, ex, y0, y1, r, rings):
    """Tornalı uç sütunu: ceviz gövde, altın bilezikler, iki uçta topuz."""
    xs = np.linspace(-1, 1, int(2 * r * S))
    for i, t in enumerate(xs):
        x = (ex - r) * S + i
        d.line([(x, y0 * S), (x, y1 * S)], fill=tuple(int(v * (1.35 - 0.95 * abs(t + 0.35))) for v in T.WOOD))
    ad.rectangle(px(ex - r, y0, ex + r, y1), fill=255)
    for y in rings:
        g.rounded_rectangle(px(ex - r * 1.25, y - r * 0.4, ex + r * 1.25, y + r * 0.4), r * 0.35 * S, fill=255)
    for y in (y0 - r * 0.65, y1 + r * 0.65):
        g.ellipse(px(ex - r * 0.7, y - r * 0.7, ex + r * 0.7, y + r * 0.7), fill=255)


def rail(d, x0, x1, y0, y1):
    """Ceviz pervaz: üst kenarı aydınlık, altı koyu."""
    e = (y1 - y0) * 0.2
    d.rectangle(px(x0, y0, x1, y1), fill=T.WOOD)
    d.rectangle(px(x0, y0, x1, y0 + e), fill=T.WOOD_HI)
    d.rectangle(px(x0, y1 - e, x1, y1), fill=T.WOOD_LO)


def sign(name, bg):
    scale(3, 4)
    H, CAP, PAD = 72, 88, 8
    w, h = int((2 * CAP + MID) * S), int((H + 2 * PAD) * S)
    X0, X1, Y0, Y1 = PAD, 2 * CAP + MID - PAD, PAD, PAD + H
    cx, cy = (X0 + X1) / 2, (Y0 + Y1) / 2
    img = to_img(shade(w, h, bg, Y0, Y1))
    d = ImageDraw.Draw(img)
    alpha = Image.new("L", (w, h), 0)
    ad = ImageDraw.Draw(alpha)
    ad.rectangle(px(X0 + 3, Y0, X1 - 3, Y1), fill=255)
    plate = cart(cx - 34, cx + 34, Y0 + 11, Y1 - 11, 17)
    d.polygon(plate, fill=tuple(int(v * 0.5) for v in bg))
    rail(d, X0, X1, Y0, Y0 + 7)
    rail(d, X0, X1, Y1 - 7, Y1)
    gold = Image.new("L", (w, h), 0)
    g = ImageDraw.Draw(gold)
    for y in (Y0 + 8.2, Y1 - 8.2):
        g.rectangle(px(X0, y - 0.6, X1, y + 0.6), fill=255)
    loop(g, plate, 1.5)
    loop(g, cart(cx - 31, cx + 31, Y0 + 14.5, Y1 - 14.5, 14), 0.7)
    for q in (-1, 1):
        T.tulip(g, (cx + q * 64) * S, (cy + 2) * S, 15 * S, 255)
        column(d, g, ad, X0 + 5 if q < 0 else X1 - 5, Y0, Y1, 4, (Y0 + 1.5, Y0 + 11, cy, Y1 - 11, Y1 - 1.5))
    base = np.asarray(img, np.float32).copy()
    T.paste_gold(base, gold)
    full = np.maximum(np.asarray(alpha), np.asarray(gold.filter(ImageFilter.MaxFilter(5))))
    finish(name, base, Image.fromarray(full), PAD)


def small_plate(name, bg):
    scale(4, 4)
    H, CAP, PAD = 38, 32, 5
    w, h = int((2 * CAP + MID) * S), int((H + 2 * PAD) * S)
    X0, X1, Y0, Y1 = PAD, 2 * CAP + MID - PAD, PAD, PAD + H
    img = to_img(shade(w, h, tuple(v * 0.85 for v in bg), Y0, Y1))
    alpha = Image.new("L", (w, h), 0)
    outer = cart(X0 + 16, X1 - 16, Y0, Y1, 16)
    ImageDraw.Draw(alpha).polygon(outer, fill=255)
    d = ImageDraw.Draw(img)
    d.line(outer + outer[:2], fill=T.WOOD, width=int(5 * S), joint="curve")
    gold = Image.new("L", (w, h), 0)
    loop(ImageDraw.Draw(gold), cart(X0 + 17.5, X1 - 17.5, Y0 + 3, Y1 - 3, 13), 1.3)
    base = np.asarray(img, np.float32).copy()
    T.paste_gold(base, gold)
    finish(name, base, alpha, PAD)


def panel(name, bg, big):
    """Dokuz dilim panel: ceviz kenar, altın çizgi, koyu yarı saydam zemin; büyüğünde köşeleri oyuk ince ikinci çizgi ve yıldız."""
    scale(2, 4)
    C, PAD, B = (44, 8, 5.5) if big else (18, 5, 3)
    n = int((2 * C + MID) * S)
    E0, E1 = PAD, 2 * C + MID - PAD
    img = Image.new("RGB", (n, n), tuple(int(v * 0.36) for v in bg))
    d = ImageDraw.Draw(img)
    alpha = Image.new("L", (n, n), 0)
    ad = ImageDraw.Draw(alpha)
    r = 3 if big else 2
    ad.rounded_rectangle(px(E0, E0, E1, E1), r * S, fill=255)
    ad.rectangle(px(E0 + B, E0 + B, E1 - B, E1 - B), fill=222)
    for i in range(int(B * S)):   # pervaz: dışı ve içi koyu, ortası aydınlık
        t = i / (B * S)
        k = 0.55 + 0.75 * math.sin(math.pi * min(1, t * 1.15))
        e = E0 * S + i
        d.rectangle([e, e, n - e, n - e], outline=tuple(int(v * k) for v in T.WOOD))
    gold = Image.new("L", (n, n), 0)
    g = ImageDraw.Draw(gold)
    lw = 1.3 if big else 1.0
    g.rectangle(px(E0 + B, E0 + B, E1 - B, E1 - B), outline=255, width=round(lw * S))
    if big:
        i0, i1, q = E0 + B + 6, E1 - B - 6, 11
        for (x, y, a) in ((i0, i0, 0), (i1, i0, 90), (i1, i1, 180), (i0, i1, 270)):
            g.arc(px(x - q, y - q, x + q, y + q), a, a + 90, fill=255, width=round(0.8 * S))
            T.star(g, (x + (1.2 if x == i0 else -1.2)) * S, (y + (1.2 if y == i0 else -1.2)) * S, 4.6 * S, 255)
        for t in (i0, i1):
            g.line(px(i0 + q, t, i1 - q, t), fill=255, width=round(0.8 * S))
            g.line(px(t, i0 + q, t, i1 - q), fill=255, width=round(0.8 * S))
    base = np.asarray(img, np.float32).copy()
    T.paste_gold(base, gold)
    finish(name, base, Image.fromarray(np.maximum(np.asarray(alpha), np.asarray(gold))), PAD, 0.6)


def ring(name, r_out, r_in, pad, fill, studs):
    """Yuvarlak çerçeve: ceviz halka, iki yanında altın çizgi; studs > 0 ise sedef/altın baklavalar."""
    scale(2, 4)
    n = int(2 * (r_out + pad) * S)
    c = n / 2
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    dx, dy = (xx - c) / S, (yy - c) / S
    rr = np.hypot(dx, dy)
    t = np.clip((rr - r_in) / (r_out - r_in), 0, 1)
    k = 0.55 + 0.75 * np.sin(np.pi * t) - 0.18 * dy / np.maximum(rr, 1)
    base = np.array(T.WOOD, np.float32) * k[..., None]
    aa = lambda v: np.clip(v * S + 0.5, 0, 1)
    body = aa(r_out - rr)
    if fill:
        base = np.where((rr < r_in)[..., None], np.array(fill, np.float32) * 0.5, base)
    else:
        body = body * aa(rr - r_in)
    img = to_img(base)
    d = ImageDraw.Draw(img)
    gold = Image.new("L", (n, n), 0)
    g = ImageDraw.Draw(gold)
    u = c / S
    for q in (r_in + 0.6, r_out - 1.2):
        g.ellipse(px(u - q, u - q, u + q, u + q), outline=255, width=round(1.2 * S))
    m = (r_in + r_out) / 2
    for i in range(studs):
        a = 2 * math.pi * i / studs
        s = (r_out - r_in) * (0.2 if i % 2 else 0.3)
        ux, uy = math.cos(a), math.sin(a)
        pts = [(u + ux * m + ux * s, u + uy * m + uy * s), (u + ux * m - uy * s * 1.5, u + uy * m + ux * s * 1.5),
               (u + ux * m - ux * s, u + uy * m - uy * s), (u + ux * m + uy * s * 1.5, u + uy * m - ux * s * 1.5)]
        pts = [(x * S, y * S) for x, y in pts]
        (g.polygon(pts, fill=255) if i % 2 else d.polygon(pts, fill=PEARL))
    base = np.asarray(img, np.float32).copy()
    T.paste_gold(base, gold)
    finish(name, base, Image.fromarray((body * 255).astype(np.uint8)), pad, 0.0 if not fill else 0.6)


def chain():
    """Dikey zincir: yandan ve önden görünen iki halka, üst üste eklenir (8 x 20)."""
    scale(4, 4)
    w, h = int(10 * S), int(20 * S)
    gold = Image.new("L", (w, 3 * h), 0)
    g = ImageDraw.Draw(gold)
    for k in range(-1, 4):
        y = k * 20
        g.rounded_rectangle(px(1.6, y - 1.5, 8.4, y + 11.5), 3.4 * S, outline=255, width=round(1.7 * S))
        g.rounded_rectangle(px(4, y + 8.5, 6, y + 21.5), 1 * S, fill=255)
    base = np.zeros((3 * h, w, 3), np.float32)
    m = np.asarray(gold, np.float32) / 255
    rel = np.roll(m, S // 2, 1) - np.roll(m, -S // 2, 1)
    base += np.array((176, 132, 58), np.float32) * (1 - 0.4 * np.clip(rel, -1, 1))[..., None]
    edge = gold.filter(ImageFilter.MaxFilter(S // 2 * 2 - 1))
    base = base * m[..., None] + np.array((36, 22, 10), np.float32) * (1 - m[..., None])
    finish("Zincir", base[h:2 * h], edge.crop((0, h, w, 2 * h)), 1, 0)


def key():
    """Tuş: çerçevesiz dolu ceviz kare, üstü aydınlık, altı kalın (32 x 32)."""
    scale(4, 4)
    n = int(36 * S)
    alpha = Image.new("L", (n, n), 0)
    ImageDraw.Draw(alpha).rounded_rectangle(px(2, 2, 34, 34), 7 * S, fill=255)
    img = Image.new("RGB", (n, n), (58, 37, 25))
    face = Image.new("L", (n, n), 0)
    ImageDraw.Draw(face).rounded_rectangle(px(2, 2, 34, 30.5), 7 * S, fill=255)
    t = np.linspace(1.12, 0.9, n)[:, None, None]
    top = np.broadcast_to(np.array((122, 84, 56), np.float32) * t, (n, n, 3))
    img.paste(to_img(top), (0, 0), face)
    finish("Tus", np.asarray(img, np.float32).copy(), alpha, 2, 0.6)


def title(text="KAPALIÇARŞI"):
    """Ana menünün büyük tabelası: dükkân tabelalarıyla aynı parçalar, üstünde tepelik."""
    scale(2, 3)
    W, H, TOP, PAD = 800, 160, 34, 12
    bg = COLORS["Bordo"]
    w, h = int((W + 2 * PAD) * S), int((H + TOP + 2 * PAD) * S)
    X0, X1, Y0, Y1 = PAD, PAD + W, PAD + TOP, PAD + TOP + H
    cx, cy = (X0 + X1) / 2, (Y0 + Y1) / 2
    a = shade(w, h, bg, Y0, Y1) + T.noise(w, h, 3 * S, 3, 1)[..., None]
    a *= 1 + 0.32 * T.lattice(w, h)[..., None]
    img = to_img(a)
    d = ImageDraw.Draw(img)
    alpha = Image.new("L", (w, h), 0)
    ad = ImageDraw.Draw(alpha)
    ad.rectangle(px(X0 + 6, Y0, X1 - 6, Y1), fill=255)
    gold = Image.new("L", (w, h), 0)
    g = ImageDraw.Draw(gold)

    plate = cart(cx - 290, cx + 290, Y0 + 26, Y1 - 26, 36)
    # zencirek
    for yc in (Y0 + 20.5, Y1 - 20.5):
        for ph in (0, math.pi):
            g.line([(x, yc * S + 2.6 * S * math.sin(2 * math.pi * x / (17 * S) + ph)) for x in range((X0 + 14) * S, (X1 - 14) * S, 2)], fill=255, width=round(0.9 * S))
    ImageDraw.Draw(gold).polygon(plate, fill=0)
    d.polygon(plate, fill=tuple(int(v * 0.46) for v in bg))
    halo = Image.new("L", (w, h), 0)
    ImageDraw.Draw(halo).ellipse(px(cx - 260, cy - 36, cx + 260, cy + 36), fill=110)
    img.paste(Image.new("RGB", (w, h), bg), (0, 0), halo.filter(ImageFilter.GaussianBlur(20 * S)))
    d = ImageDraw.Draw(img)
    loop(g, plate, 2.4)
    loop(g, cart(cx - 285, cx + 285, Y0 + 32, Y1 - 32, 31), 0.9)

    # tepelik
    bx, top = 78, PAD + 2
    crest = T.bez((cx - bx, Y0 + 3), (cx - bx * 0.75, Y0 - 12), (cx - bx * 0.3, Y0 - 16), (cx, top))
    crest += [(2 * cx - x, y) for x, y in reversed(crest)]
    cp = [(x * S, y * S) for x, y in crest]
    d.polygon(cp, fill=T.WOOD)
    ad.polygon(cp, fill=255)
    inner = [(cx + (x - cx) * 0.9, Y0 + 2 + (y - Y0 - 2) * 0.84) for x, y in crest]
    g.line([(x * S, y * S) for x, y in inner], fill=255, width=round(1.3 * S), joint="curve")
    rail(d, X0, X1, Y0, Y0 + 13)
    rail(d, X0, X1, Y1 - 13, Y1)
    T.star(g, cx * S, (Y0 - 10) * S, 8.5 * S, 255)
    for q in (-1, 1):
        diamond(d, cx + q * 26, Y0 - 5, 5, 3.2, PEARL)
    for y in (Y0 + 14.6, Y1 - 14.6):
        g.rectangle(px(X0, y - 0.9, X1, y + 0.9), fill=255)
    for i in range(-17, 18):
        for y in (Y0 + 6.5, Y1 - 6.5):
            x = cx + i * 22
            diamond(d, x, y, 5.5, 2.8, PEARL) if i % 2 == 0 else diamond(g, x, y, 2.4, 1.8, 255)

    for q in (-1, 1):
        T.tulip(g, (cx + q * 361) * S, (cy + 3) * S, 27 * S, 255)
        column(d, g, ad, cx + q * (W / 2 - 8), Y0, Y1, 7, (Y0 + 3, Y0 + 22, cy, Y1 - 22, Y1 - 3))

    f = ImageFont.truetype(T.FONT, 200)
    f = ImageFont.truetype(T.FONT, int(200 * 530 * S / f.getlength(text)))
    tb = g.textbbox((0, 0), "KAPALI", font=f)   # Ç ve Ş kuyruğu ortalamayı kaydırmasın
    g.text((cx * S - f.getlength(text) / 2, cy * S - (tb[1] + tb[3]) / 2), text, font=f, fill=255)
    base = np.asarray(img, np.float32).copy()
    T.paste_gold(base, gold)
    full = np.maximum(np.asarray(alpha), np.asarray(gold.filter(ImageFilter.MaxFilter(5))) * (np.asarray(alpha) == 0) * 1)
    # zencirek ve yaldız çizgi tabelanın dışına taşmasın (sadece sütun topuzları ve bilezikler dışarıda)
    m = np.zeros((h, w), bool)
    m[:, int((X0 - 1) * S):int((X1 + 1) * S)] = True
    finish("Baslik", base, Image.fromarray((full * m).astype(np.uint8)), PAD)


if __name__ == "__main__":
    for n, c in COLORS.items():
        sign("Tabela_" + n, c)
        small_plate("Levha_" + n, c)
    for n in COLORS:
        panel("Pano_" + n, COLORS[n], True)
        panel("PanoK_" + n, COLORS[n], False)
    ring("Madalyon", 35, 29.5, 3, COLORS["Ceviz"], 0)
    ring("HaritaHalka", 132, 117, 3, None, 48)
    chain()
    key()
    title()
