"""
Kapalıçarşı kesit planından graybox blokları çıkarır.

Çıktı: Assets/_Project/Data/GrayboxBlocks.json (dünya koordinatı, metre)
Önizleme: Tools/graybox_preview.png

Çalıştırma (proje kökünden):
    uv run --with opencv-python-headless --with numpy python -I Tools/graybox_extract.py

Ölçek varsayımı: 1 px = 0.2 m (ana cadde ~25 px ~ 5 m). Plan merkezi dünya (0, 0).
Görselin üstü +Z, sağı +X.
"""
import json
import math
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLAN = os.path.join(ROOT, "Assets", "_Project", "Art", "Reference", "CarsiPlan_Kesit.png")
OUT_JSON = os.path.join(ROOT, "Assets", "_Project", "Data", "GrayboxBlocks.json")
OUT_PREVIEW = os.path.join(ROOT, "Tools", "graybox_preview.png")

METERS_PER_PX = 0.2
BLOCK_HEIGHT = 5.0
DILATE = 2          # çizgi boşluklarını kapatma
MIN_AREA_PX = 120   # bundan küçük kapalı alanlar (harf içleri vb.) atlanır
RECT_FILL = 0.85    # bu oranın üstü dikdörtgen sayılır

# Otomatik bulunamayan bloklar (piksel koordinatı, elle ölçüldü)
MANUAL_POLYS = {
    "Sandal_SagUst": [(865, 476), (948, 468), (950, 568), (922, 568), (920, 488), (865, 488)],
    "Sandal_SagAlt": [(862, 675), (923, 675), (923, 588), (955, 588), (960, 717), (862, 713)],
    "Takkeciler_Guney": [(335, 715), (474, 685), (482, 720), (345, 755)],
}

# Tamamen kapatılan (oynanmayan) alanlar. İçine düşen otomatik bloklar atlanır.
# Kuzeydoğu: Siraodalar bölgesi, Acı Çeşme Sok. ile Aynacılar Cad. arası.
# Zincirli Han'ın kuzeye uzanan kısmı bilerek dışarıda bırakıldı.
MANUAL_FILLS = {
    "Kuzeydogu_Kapali": [(488, 94), (575, 100), (645, 92), (700, 95), (740, 107), (825, 97),
                         (850, 130), (868, 192), (838, 198), (670, 213), (558, 233)],
}

# Duvarlar (piksel, çoklu çizgi). Kalpakçılar Caddesi'nin güney çizgisi boyunca.
WALL_HEIGHT = 6.0
WALL_THICKNESS = 1.0
MANUAL_WALLS = {
    "Kalpakcilar_Guney_Duvar": [(35, 868), (500, 755), (645, 724), (680, 735), (965, 746)],
    # Doğu ucu dolgu bloğun içine girer, köşede boşluk kalmaz.
    "Perdahcilar_Kuzey_Duvar": [(18, 136), (440, 91), (505, 96)],
    # Batı: Yağlıkçılar Caddesi'nin batı kenarı, Perdahçılar duvarından Kalpakçılar duvarına.
    "Yaglikcilar_Bati_Duvar": [(18, 136), (13, 500), (35, 868)],
    # Doğu: Mahmutpaşa kapısından Çuhacıhan ve Sandal Bedesteni dışından Nuruosmaniye'ye.
    "Dogu_Duvar": [(864, 189), (902, 197), (924, 310), (960, 432), (951, 456),
                   (954, 560), (959, 640), (966, 746)],
}


def to_world(p, w, h):
    x, y = float(p[0]), float(p[1])
    return [round((x - w / 2) * METERS_PER_PX, 3), round(-(y - h / 2) * METERS_PER_PX, 3)]


def main():
    img = cv2.imread(PLAN, cv2.IMREAD_GRAYSCALE)
    if img is None:
        raise SystemExit(f"Plan okunamadı: {PLAN}")
    H, W = img.shape

    dark = cv2.dilate((img < 160).astype(np.uint8), np.ones((3, 3), np.uint8), DILATE)
    n, lab, stats, _ = cv2.connectedComponentsWithStats((1 - dark).astype(np.uint8), connectivity=4)

    blocks = []
    vis = cv2.cvtColor(img, cv2.COLOR_GRAY2BGR)
    fills = [np.array(p, np.float32) for p in MANUAL_FILLS.values()]

    for i in range(1, n):
        a = stats[i, cv2.CC_STAT_AREA]
        x, y, w, h = stats[i, :4]
        if a < MIN_AREA_PX or x == 0 or y == 0 or x + w >= W or y + h >= H:
            continue
        m = (lab == i).astype(np.uint8)
        m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
        m = cv2.dilate(m, np.ones((3, 3), np.uint8), DILATE + 1)
        cs, _ = cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        c = max(cs, key=cv2.contourArea)
        rect = cv2.minAreaRect(c)
        fill = cv2.contourArea(c) / max(rect[1][0] * rect[1][1], 1)

        centre = (float(rect[0][0]), float(rect[0][1]))
        if any(cv2.pointPolygonTest(f, centre, False) >= 0 for f in fills):
            continue  # kapatılan alanın içinde

        if fill > RECT_FILL:
            box = cv2.boxPoints(rect)
            blocks.append(rect_block(f"Blok_{len(blocks):03d}", box, W, H))
            cv2.polylines(vis, [box.astype(np.int32)], True, (0, 160, 0), 2)
        else:
            poly = cv2.approxPolyDP(c, 2.5, True).reshape(-1, 2)
            blocks.append(poly_block(f"Blok_{len(blocks):03d}", poly, W, H))
            cv2.polylines(vis, [poly.astype(np.int32)], True, (0, 0, 220), 2)

    for name, pts in MANUAL_FILLS.items():
        blocks.append(poly_block(name, np.array(pts, np.float32), W, H))
        cv2.polylines(vis, [np.array(pts, np.int32)], True, (0, 140, 255), 3)

    for name, pts in MANUAL_POLYS.items():
        blocks.append(poly_block(name, np.array(pts, np.float32), W, H))
        cv2.polylines(vis, [np.array(pts, np.int32)], True, (220, 120, 0), 2)

    for name, pts in MANUAL_WALLS.items():
        blocks.append({
            "name": name,
            "kind": "wall",
            "points": [v for pt in pts for v in to_world(pt, W, H)],
            "height": WALL_HEIGHT,
            "thickness": WALL_THICKNESS,
        })
        cv2.polylines(vis, [np.array(pts, np.int32)], False, (160, 0, 160), 3)

    data = {
        "metersPerPixel": METERS_PER_PX,
        "imageSize": [W, H],
        "blocks": blocks,
    }
    os.makedirs(os.path.dirname(OUT_JSON), exist_ok=True)
    with open(OUT_JSON, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
    cv2.imwrite(OUT_PREVIEW, vis)
    print(f"{len(blocks)} blok yazıldı -> {OUT_JSON}")


def rect_block(name, box, W, H):
    p = [to_world(pt, W, H) for pt in box]
    e1 = (p[1][0] - p[0][0], p[1][1] - p[0][1])
    e2 = (p[2][0] - p[1][0], p[2][1] - p[1][1])
    cx = sum(q[0] for q in p) / 4
    cz = sum(q[1] for q in p) / 4
    yaw = math.degrees(math.atan2(-e1[1], e1[0]))
    return {
        "name": name,
        "kind": "rect",
        "center": [round(cx, 3), round(cz, 3)],
        "size": [round(math.hypot(*e1), 3), round(math.hypot(*e2), 3)],
        "yaw": round(yaw, 3),
        "height": BLOCK_HEIGHT,
    }


def poly_block(name, poly, W, H):
    return {
        "name": name,
        "kind": "poly",
        # Unity JsonUtility iç içe dizi okuyamadığı için düz liste: x0, z0, x1, z1, ...
        "points": [v for pt in poly for v in to_world(pt, W, H)],
        "height": BLOCK_HEIGHT,
    }


if __name__ == "__main__":
    main()
