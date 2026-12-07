"""
Bölge haritasını ve bölge sınırı kepenklerini bloklardan üretir.

Mantık:
- Her blok, merkezinin düştüğü elipse göre bir bölgeye atanır (iç / orta / dış).
- İç bölge alanı = iç blokların birleşimi + aralarındaki dar sokaklar (morfolojik kapama) + içi kapalı avlular.
- Orta bölge alanı = (iç + orta blokların aynı şekilde kapanmış alanı) - iç alan. Gerisi dış.
- Böylece sınır blok cephelerinden geçer, sokakları sadece ağızlarından keser.
- Bölge alanının sınırı yürünebilir alana denk geldiği yerler sokak ağzıdır: oraya kepenk konur.

Girdi:  Assets/_Project/Data/GrayboxBlocks.json  (Tools/graybox_extract.py üretir)
Çıktı:  Assets/_Project/Data/ZoneMap.bytes       (ZoneManager okur)
        Assets/_Project/Data/ZoneBarriers.json   (Unity: Bölge Bariyerleri Yerleştir)
        Tools/zone_map_preview.png

Çalıştırma (proje kökünden):
    uv run --with opencv-python-headless --with numpy python -I Tools/zone_map_build.py
"""
import json
import math
import os
import struct

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BLOCKS_JSON = os.path.join(ROOT, "Assets", "_Project", "Data", "GrayboxBlocks.json")
PLAN = os.path.join(ROOT, "Assets", "_Project", "Art", "Reference", "CarsiPlan_Kesit.png")
OUT_MAP = os.path.join(ROOT, "Assets", "_Project", "Data", "ZoneMap.bytes")
OUT_BARRIERS = os.path.join(ROOT, "Assets", "_Project", "Data", "ZoneBarriers.json")
OUT_PREVIEW = os.path.join(ROOT, "Tools", "zone_map_preview.png")

# Harita sınırları (dünya, metre) ve çözünürlük
MAP_MIN = (-100.0, -91.5)
MAP_MAX = (100.0, 91.5)
PX_PER_M = 10                 # hesaplama çözünürlüğü
CELL = 0.5                    # Unity'ye verilen bölge haritasının hücre boyu (m)

# Blokları bölgeye atamak için kullanılan elipsler (ZoneManager ile aynı)
INNER = ((-11.6, 2.1), (53.4, 43.0))
MIDDLE = ((-10.0, 4.3), (71.0, 57.2))

BRIDGE_RADIUS_M = 5.0         # bu yarıçapın iki katından dar sokaklar bölgeye katılır
MIN_CROSSING_M = 0.8          # bundan kısa sınır geçişleri (köşe kırıntıları) atlanır
END_OVERLAP_M = 0.6

W = int(round((MAP_MAX[0] - MAP_MIN[0]) * PX_PER_M))
H = int(round((MAP_MAX[1] - MAP_MIN[1]) * PX_PER_M))


def to_px(x, z):
    return ((x - MAP_MIN[0]) * PX_PER_M, (MAP_MAX[1] - z) * PX_PER_M)


def to_world(c, r):
    return (float(c) / PX_PER_M + MAP_MIN[0], MAP_MAX[1] - float(r) / PX_PER_M)


def in_ellipse(x, z, e):
    (cx, cz), (rx, rz) = e
    return ((x - cx) / rx) ** 2 + ((z - cz) / rz) ** 2 <= 1.0


def footprint(b):
    if b["kind"] == "rect":
        cx, cz = b["center"]
        sx, sz = b["size"]
        r = math.radians(b["yaw"])
        ax = (math.cos(r) * sx / 2, -math.sin(r) * sx / 2)
        az = (math.sin(r) * sz / 2, math.cos(r) * sz / 2)
        return [(cx - ax[0] - az[0], cz - ax[1] - az[1]), (cx + ax[0] - az[0], cz + ax[1] - az[1]),
                (cx + ax[0] + az[0], cz + ax[1] + az[1]), (cx - ax[0] + az[0], cz - ax[1] + az[1])]
    p = b["points"]
    return [(p[i], p[i + 1]) for i in range(0, len(p), 2)]


def fill_holes(mask):
    """Dışarıdan ulaşılamayan boşlukları (kapalı avlular) doldurur."""
    inv = (1 - mask).astype(np.uint8)
    flood = inv.copy()
    ff = np.zeros((H + 2, W + 2), np.uint8)
    # Kenarlardan dolgu: dışarıya bağlı boşluklar 2 olur
    for c in range(W):
        for r in (0, H - 1):
            if flood[r, c] == 1:
                cv2.floodFill(flood, ff, (c, r), 2)
    for r in range(H):
        for c in (0, W - 1):
            if flood[r, c] == 1:
                cv2.floodFill(flood, ff, (c, r), 2)
    holes = (flood == 1)
    out = mask.copy()
    out[holes] = 1
    return out


def region(block_mask):
    k = 2 * int(BRIDGE_RADIUS_M * PX_PER_M) + 1
    kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k))
    closed = cv2.morphologyEx(block_mask, cv2.MORPH_CLOSE, kernel)
    return fill_holes(closed)


def main():
    data = json.load(open(BLOCKS_JSON, encoding="utf-8"))
    blocks_all = np.zeros((H, W), np.uint8)
    block_id = np.zeros((H, W), np.int32)
    zone_blocks = [np.zeros((H, W), np.uint8) for _ in range(3)]

    bid = 0
    for b in data["blocks"]:
        if b["kind"] not in ("rect", "poly"):
            continue  # duvarlar bölge hesabına girmez
        pts = footprint(b)
        cx = sum(p[0] for p in pts) / len(pts)
        cz = sum(p[1] for p in pts) / len(pts)
        zone = 0 if in_ellipse(cx, cz, INNER) else 1 if in_ellipse(cx, cz, MIDDLE) else 2
        poly = np.array([to_px(*p) for p in pts], np.float32).round().astype(np.int32)
        bid += 1
        cv2.fillPoly(blocks_all, [poly], 1)
        cv2.fillPoly(block_id, [poly], bid)
        cv2.fillPoly(zone_blocks[zone], [poly], 1)

    # Duvarlar da yürünemez (sınır geçişi hesabında engel sayılır)
    walls = np.zeros((H, W), np.uint8)
    for b in data["blocks"]:
        if b["kind"] != "wall":
            continue
        p = b["points"]
        pts = [to_px(p[i], p[i + 1]) for i in range(0, len(p), 2)]
        th = max(1, int(round(b.get("thickness", 1.0) * PX_PER_M)))
        for a, c in zip(pts, pts[1:]):
            cv2.line(walls, tuple(int(round(v)) for v in a), tuple(int(round(v)) for v in c), 1, th)
    obstacles = np.maximum(blocks_all, walls)

    inner_region = region(zone_blocks[0])
    middle_region = np.maximum(region(np.maximum(zone_blocks[0], zone_blocks[1])), inner_region)

    zone_map = np.full((H, W), 2, np.uint8)
    zone_map[middle_region == 1] = 1
    zone_map[inner_region == 1] = 0

    # Sınır geçişleri: bölge alanının kenarı yürünebilir alana denk gelen yerler
    barriers = []
    vis_barriers = []
    for zone, reg in ((0, inner_region), (1, middle_region)):
        edge = reg & (1 - cv2.erode(reg, np.ones((3, 3), np.uint8)))
        crossing = (edge == 1) & (obstacles == 0)
        n, lab = cv2.connectedComponents(crossing.astype(np.uint8), connectivity=8)
        for i in range(1, n):
            ys, xs = np.nonzero(lab == i)
            if len(xs) < 2:
                continue
            pts = np.stack([xs, ys], 1).astype(np.float32)
            mean = pts.mean(0)
            _, _, vt = np.linalg.svd(pts - mean, full_matrices=False)
            axis = vt[0]
            proj = (pts - mean) @ axis
            a = mean + axis * proj.min()
            c = mean + axis * proj.max()
            length_m = float(np.linalg.norm(c - a)) / PX_PER_M
            if length_m < MIN_CROSSING_M:
                continue
            # Köşe kırıntısı mı? İki ucu aynı bloğa dayanıyorsa atla.
            ida = nearest_block(block_id, a)
            idc = nearest_block(block_id, c)
            if ida != 0 and ida == idc and length_m < 4.0:
                continue
            wa = to_world(*a)
            wc = to_world(*c)
            barriers.append({"zone": zone, "a": [round(wa[0], 3), round(wa[1], 3)],
                             "b": [round(wc[0], 3), round(wc[1], 3)]})
            vis_barriers.append((zone, wa, wc))

    write_zone_map(zone_map)
    with open(OUT_BARRIERS, "w", encoding="utf-8") as f:
        json.dump({"endOverlap": END_OVERLAP_M, "barriers": barriers}, f, indent=1)
    write_preview(zone_map, vis_barriers)

    counts = [sum(1 for b in barriers if b["zone"] == z) for z in (0, 1)]
    print(f"Kepenk: iç sınır {counts[0]}, orta sınır {counts[1]} -> {OUT_BARRIERS}")
    print(f"Bölge haritası -> {OUT_MAP}")


def nearest_block(block_id, p, radius=6):
    c, r = int(round(p[0])), int(round(p[1]))
    best, best_d = 0, 1e9
    for dr in range(-radius, radius + 1):
        for dc in range(-radius, radius + 1):
            rr, cc = r + dr, c + dc
            if 0 <= rr < H and 0 <= cc < W and block_id[rr, cc] != 0:
                d = dr * dr + dc * dc
                if d < best_d:
                    best, best_d = block_id[rr, cc], d
    return best


def write_zone_map(zone_map):
    """Unity için düşük çözünürlüklü harita: satır z'ye göre artar (z = MAP_MIN[1] satır 0)."""
    cols = int(round((MAP_MAX[0] - MAP_MIN[0]) / CELL))
    rows = int(round((MAP_MAX[1] - MAP_MIN[1]) / CELL))
    out = bytearray()
    out += struct.pack("<iifff", cols, rows, MAP_MIN[0], MAP_MIN[1], CELL)
    for row in range(rows):
        z = MAP_MIN[1] + (row + 0.5) * CELL
        for col in range(cols):
            x = MAP_MIN[0] + (col + 0.5) * CELL
            c, r = to_px(x, z)
            c = min(W - 1, max(0, int(c)))
            r = min(H - 1, max(0, int(r)))
            out.append(int(zone_map[r, c]))
    with open(OUT_MAP, "wb") as f:
        f.write(bytes(out))


def write_preview(zone_map, barriers):
    plan = cv2.imread(PLAN)
    ph, pw = plan.shape[:2]
    # Plan 1000x915 px, 1 px = 0.2 m; bölge haritasını plan boyutuna getir
    zm = cv2.resize(zone_map, (pw, ph), interpolation=cv2.INTER_NEAREST)
    colors = {0: (165, 95, 24), 1: (10, 120, 222), 2: (32, 0, 128)}  # BGR
    tint = plan.copy()
    for z, col in colors.items():
        tint[zm == z] = col
    out = cv2.addWeighted(plan, 0.65, tint, 0.35, 0)

    def ppx(x, z):
        return (int(round(x / 0.2 + pw / 2)), int(round(-z / 0.2 + ph / 2)))

    for zone, a, c in barriers:
        col = (255, 60, 0) if zone == 0 else (0, 140, 255)
        cv2.line(out, ppx(*a), ppx(*c), (0, 0, 0), 7)
        cv2.line(out, ppx(*a), ppx(*c), col, 4)
    cv2.imwrite(OUT_PREVIEW, out)


if __name__ == "__main__":
    main()
