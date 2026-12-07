"""
Oyun içi harita görselini oyundaki geometriden çizer (taranmış plan yerine).

Girdi:  Assets/_Project/Data/GrayboxBlocks.json  (bloklar, kapalı alan, duvarlar)
Çıktı:  Assets/_Project/Art/Map/CarsiHarita.png  (MapUI kullanır)

Görsel, plan görseliyle aynı alanı kapsar (dünya X -100..100, Z -91.5..91.5; üst = +Z),
böylece MapUI'nin konum hesabı değişmez.

Çalıştırma (proje kökünden):
    uv run --with pillow --with numpy python -I Tools/map_render.py
"""
import json
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BLOCKS_JSON = os.path.join(ROOT, "Assets", "_Project", "Data", "GrayboxBlocks.json")
VAULTS_JSON = os.path.join(ROOT, "Assets", "_Project", "Data", "Vaults.json")   # bedesten kubbe/ayak düzeni (vault_build.py)
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Map", "CarsiHarita.png")

PLAN_W, PLAN_H = 1000, 915      # plan piksel alanı (1 px = 0.2 m)
SCALE = 2                       # çıktı 2000 x 1830
SS = 2                          # kenar yumuşatma için iki kat büyük çizip küçültülür
K = SCALE * SS

# Renkler
OUTSIDE = (196, 184, 160)
STREET = (244, 236, 218)
BLOCK = (205, 170, 128)
BLOCK_EDGE = (120, 84, 56)
SHADOW = (90, 70, 50, 70)
CLOSED_FILL = (170, 150, 122)
CLOSED_HATCH = (140, 120, 95)
WALL = (82, 58, 40)
PIER = (110, 80, 56)
DOME_LINE = (214, 196, 168)
LABEL = (78, 52, 34)
LANDMARK = (110, 30, 26)
HALO = (247, 240, 226)

# Çarşı sınırı (plan px): Perdahçılar duvarı, kapalı alanın üst kenarı, doğu duvarı,
# Kalpakçılar duvarı (ters), Yağlıkçılar duvarı (ters). Dışı koyu gösterilir.
PERIMETER = [
    (18, 136), (440, 91), (488, 94), (575, 100), (645, 92), (700, 95), (740, 107), (825, 97),
    (850, 130), (868, 192), (902, 197), (924, 310), (960, 432), (951, 456), (954, 560), (959, 640),
    (966, 746), (680, 735), (645, 724), (500, 755), (35, 868), (13, 500),
]

# Etiketler: (metin, plan px merkez, açı derece (saat yönünün tersi), tür)
LABELS = [
    ("CEVAHİR BEDESTENİ", (425, 452), 8, "landmark"),
    ("SANDAL\nBEDESTENİ", (848, 588), 4, "landmark"),
    ("Halıcılar Caddesi", (300, 348), 14, "street"),
    ("Keseciler Caddesi", (420, 596), 14, "street"),
    ("Kalpakçılar Caddesi", (330, 792), 13, "street"),
    ("Kuyumcular Cad.", (572, 410), 77, "street"),
    ("Kavaflar Sk.", (340, 254), 13, "street"),
    ("Terlikçiler Sk.", (300, 198), 11, "street"),
    ("Perdahçılar Sk.", (190, 127), 5, "street"),
    ("Yağlıkçılar Cad.", (26, 300), 88, "street"),
    ("Aynacılar Cad.", (660, 238), 6, "street"),
    ("Terziler Sk.", (600, 662), 12, "street"),
    ("Takkeciler Sk.", (306, 650), 80, "street"),
    ("Zenneciler Sk.", (160, 508), 10, "street"),
    ("Ağa Sk.", (695, 380), 12, "street"),
    ("Muhafazacılar", (825, 447), 8, "street"),
]


def world_to_px(x, z):
    return ((x / 0.2 + PLAN_W / 2) * K, (-z / 0.2 + PLAN_H / 2) * K)


def plan_to_px(p):
    return (p[0] * K, p[1] * K)


def footprint(b):
    if b["kind"] == "rect":
        cx, cz = b["center"]
        sx, sz = b["size"]
        r = math.radians(b["yaw"])
        ax = (math.cos(r) * sx / 2, -math.sin(r) * sx / 2)
        az = (math.sin(r) * sz / 2, math.cos(r) * sz / 2)
        pts = [(cx - ax[0] - az[0], cz - ax[1] - az[1]), (cx + ax[0] - az[0], cz + ax[1] - az[1]),
               (cx + ax[0] + az[0], cz + ax[1] + az[1]), (cx - ax[0] + az[0], cz - ax[1] + az[1])]
    else:
        p = b["points"]
        pts = [(p[i], p[i + 1]) for i in range(0, len(p), 2)]
    return [world_to_px(x, z) for x, z in pts]


def main():
    data = json.load(open(BLOCKS_JSON, encoding="utf-8"))
    W, H = PLAN_W * K, PLAN_H * K

    img = Image.new("RGB", (W, H), OUTSIDE)
    d = ImageDraw.Draw(img)

    # Oynanabilir alan (sokak zemini)
    d.polygon([plan_to_px(p) for p in PERIMETER], fill=STREET)

    blocks = [b for b in data["blocks"] if b["kind"] in ("rect", "poly")]
    walls = [b for b in data["blocks"] if b["kind"] == "wall"]

    # Gölgeler (ayrı katman, bulanık)
    shadow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    off = 3 * K
    for b in blocks:
        pts = [(x + off, y + off) for x, y in footprint(b)]
        sd.polygon(pts, fill=SHADOW)
    shadow = shadow.filter(ImageFilter.GaussianBlur(3 * K))
    img.paste(shadow, (0, 0), shadow)
    d = ImageDraw.Draw(img)

    # Bloklar
    for b in blocks:
        pts = footprint(b)
        if "Kapali" in b["name"]:
            d.polygon(pts, fill=CLOSED_FILL)
            hatch(img, pts)
            d = ImageDraw.Draw(img)
            d.polygon(pts, outline=BLOCK_EDGE, width=2 * K)
        else:
            d.polygon(pts, fill=BLOCK, outline=BLOCK_EDGE, width=int(1.5 * K))

    # Duvarlar
    for w in walls:
        p = w["points"]
        pts = [world_to_px(p[i], p[i + 1]) for i in range(0, len(p), 2)]
        width = int(w.get("thickness", 1.0) / 0.2 * K)
        d.line(pts, fill=WALL, width=width, joint="curve")
        for q in pts:
            r = width / 2
            d.ellipse([q[0] - r, q[1] - r, q[0] + r, q[1] + r], fill=WALL)

    # Bedestenler: kubbe bölmeleri (ince daire) ve ayaklar (koyu kare)
    pier_polys = []
    if os.path.exists(VAULTS_JSON):
        vaults = json.load(open(VAULTS_JSON, encoding="utf-8"))
        for h in vaults.get("halls", []):
            ux, uz = h["ux"], h["uz"]
            vx, vz = -uz, ux
            bu, bv = h["lu"] / h["nu"], h["lv"] / h["nv"]
            for i in range(h["nu"]):
                for j in range(h["nv"]):
                    a = -h["lu"] / 2 + (i + 0.5) * bu
                    b = -h["lv"] / 2 + (j + 0.5) * bv
                    cx, cz = h["cx"] + ux * a + vx * b, h["cz"] + uz * a + vz * b
                    r = min(bu, bv) * 0.42
                    pts = [world_to_px(cx + r * math.cos(t) * ux + r * math.sin(t) * vx,
                                       cz + r * math.cos(t) * uz + r * math.sin(t) * vz)
                           for t in np.linspace(0, 2 * math.pi, 48)]
                    d.line(pts, fill=DOME_LINE, width=K)
            pp = h["piers"]
            for k in range(0, len(pp), 2):
                s_ = 0.9   # yarım genişlik (m), kaide dahil
                corners = [(pp[k] + ux * a_ * s_ + vx * b_ * s_, pp[k + 1] + uz * a_ * s_ + vz * b_ * s_)
                           for a_, b_ in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
                poly = [world_to_px(x, z) for x, z in corners]
                d.polygon(poly, fill=PIER, outline=BLOCK_EDGE, width=K)
                pier_polys.append(poly)

    # Etiketlerin değmemesi gereken alan: bloklar, duvarlar ve çarşı dışı.
    blocked_img = Image.new("L", (W, H), 255)
    bd = ImageDraw.Draw(blocked_img)
    bd.polygon([plan_to_px(p) for p in PERIMETER], fill=0)
    for b in blocks:
        bd.polygon(footprint(b), fill=255)
    for w in walls:
        p = w["points"]
        pts = [world_to_px(p[i], p[i + 1]) for i in range(0, len(p), 2)]
        bd.line(pts, fill=255, width=int(w.get("thickness", 1.0) / 0.2 * K))
    for poly in pier_polys:
        bd.polygon(poly, fill=255)
    blocked = np.array(blocked_img) > 0

    # Etiketler
    fonts = {
        "landmark": ImageFont.truetype("C:/Windows/Fonts/palab.ttf", 16 * K),
        "street": ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf", 10 * K),
    }
    for text, pos, angle, kind in LABELS:
        overlap = draw_label(img, text, plan_to_px(pos), angle, fonts[kind],
                             LANDMARK if kind == "landmark" else LABEL, blocked)
        if overlap > 0:
            print(f"  uyarı: '{text}' bloklara {overlap} px değiyor")

    out = img.resize((PLAN_W * SCALE, PLAN_H * SCALE), Image.LANCZOS)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    out.save(OUT)
    print(f"Harita -> {OUT} ({out.size[0]}x{out.size[1]})")


def hatch(img, pts):
    """Kapalı alanı çapraz çizgilerle tarar."""
    W, H = img.size
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).polygon(pts, fill=255)
    lines = Image.new("RGB", (W, H), CLOSED_FILL)
    ld = ImageDraw.Draw(lines)
    step = 14 * K
    for c in range(-H, W, step):
        ld.line([(c, 0), (c + H, H)], fill=CLOSED_HATCH, width=2 * K)
    img.paste(lines, (0, 0), mask)


def draw_label(img, text, center, angle, font, color, blocked, search_radius=26, step=2):
    """
    Hafif hale ile döndürülmüş etiket. Verilen merkezin çevresinde (plan px cinsinden
    search_radius kadar) bloklara/duvarlara en az değen, eşitlikte en yakın konumu seçer.
    Döndürür: seçilen konumda bloklara değen piksel sayısı.
    """
    tmp_d = ImageDraw.Draw(img)
    bbox = tmp_d.textbbox((0, 0), text, font=font)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    pad = 3 * K
    layer = Image.new("RGBA", (tw + 2 * pad, th + 2 * pad), (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    stroke = max(2, int(1.4 * K))
    ld.text((pad - bbox[0], pad - bbox[1]), text, font=font, fill=color + (255,),
            stroke_width=stroke, stroke_fill=HALO + (230,), align="center")
    rot = layer.rotate(angle, resample=Image.BICUBIC, expand=True)
    alpha = np.array(rot.split()[-1]) > 40
    rh, rw = alpha.shape
    H, W = blocked.shape

    best = None
    r = search_radius * K
    s = step * K
    for dy in range(-r, r + 1, s):
        for dx in range(-r, r + 1, s):
            x = int(center[0] + dx - rw / 2)
            y = int(center[1] + dy - rh / 2)
            if x < 0 or y < 0 or x + rw > W or y + rh > H:
                continue
            overlap = int(np.count_nonzero(alpha & blocked[y:y + rh, x:x + rw]))
            key = (overlap, dx * dx + dy * dy)
            if best is None or key < best[0]:
                best = (key, x, y)
    if best is None:
        x = int(center[0] - rw / 2)
        y = int(center[1] - rh / 2)
        overlap = -1
    else:
        (overlap, _), x, y = best
    img.paste(rot, (x, y), rot)
    return overlap


if __name__ == "__main__":
    main()
