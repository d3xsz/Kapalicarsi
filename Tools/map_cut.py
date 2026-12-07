"""
Haritayı küçültür (Aralık 2026 kararı): siyah kesim çizgilerinin dışında kalan sokaklar oyundan çıkar.

Girdi:  Assets/_Project/Data/GrayboxBlocks.json  (tam çarşı)
Çıktı:  Assets/_Project/Data/MapCut.json       (kesim duvarları, kesim dışı maskesi, tezgâh yerleri; Unity: Haritayı Küçült)
        Assets/_Project/Data/ZoneMap.bytes     (yeni iç/orta/dış)
        Assets/_Project/Data/ZoneBarriers.json (yeni bölge kapıları)
        Assets/_Project/Art/Map/CarsiHarita.png (küçük harita, aynı dünya alanı)
        Tools/map_cut_preview.png

Çalıştırma (proje kökünden):
    uv run --with opencv-python-headless --with numpy --with pillow python Tools/map_cut.py
"""
import base64
import json
import os
import sys

import cv2
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import zone_map_build as zb
import map_render as mr

OUT_CUT = os.path.join(zb.ROOT, "Assets", "_Project", "Data", "MapCut.json")
OUT_PREVIEW = os.path.join(zb.ROOT, "Tools", "map_cut_preview.png")

# Kesim çizgileri (plan px, 1 px = 0,2 m): kullanıcının harita üstüne çizdiği siyah çizgiler
CUTS = [
    [(118, 334), (110, 279), (536, 173)],            # batı ucu + kuzey (Terlikçiler/Kavaflar arası bloklar)
    [(46, 360), (50, 373), (166, 846)],              # batı
    [(672, 203), (752, 487), (757, 556), (758, 746)],   # doğu: Uncuoğlu blokları -> Sandal Bedesteni batı kanadı
]

# Tezgâhlar (dünya m): haritadaki siyah noktalar
COUNTERS = [
    (-45.3, 41.6), (-8.9, 44.8), (-9.3, 33.9), (-44.8, 26.2), (-9.3, 22.0),
    (27.6, 29.4), (9.3, 26.6), (11.8, 16.8), (-4.9, 18.1), (-10.9, 17.2), (-25.5, 13.6), (-32.1, 11.5), (-36.4, 5.1),
    (-64.8, 21.7), (-82.2, 18.1), (-57.1, 12.4), (-72.5, 6.8), (-54.2, 1.5), (-69.7, -2.2),
    (-69.1, 32.2), (-61.4, 27.6), (-71.8, 25.8), (-76.4, 24.5), (-76.4, 12.5),
    (43.3, 6.3), (29.6, 3.1), (36.4, -2.2), (23.9, -4.6),
    (0.8, -8.7), (-5.7, -9.9), (-34.4, -9.9), (-23.4, -13.9), (-29.2, -14.3),
    (15.4, -14.8), (5.7, -17.6), (-48.6, -17.6), (43.7, -21.6), (-19.1, -23.7), (8.1, -24.4), (-64.0, -25.3),
    (30.4, -26.1), (-32.0, -26.9), (10.6, -34.2), (-24.7, -43.9), (-53.8, -44.7), (-53.4, -55.3),
]
COUNTERS.remove((-9.3, 22.0))

# Yeni bölge elipsleri (blok merkezi): küçülen haritada içeri çekildi
INNER = ((-13.0, 1.0), (33.0, 27.0))
MIDDLE = ((-11.6, 2.1), (53.4, 43.0))
START = (-15.0, -0.5)
CELL = 0.5


def px(p):
    """plan px -> hesap px"""
    return (p[0] * 0.2 * zb.PX_PER_M, p[1] * 0.2 * zb.PX_PER_M)


def main():
    data = json.load(open(zb.BLOCKS_JSON, encoding="utf-8"))
    H, W = zb.H, zb.W
    obst = np.zeros((H, W), np.uint8)
    block_id = np.zeros((H, W), np.int32)
    polys = []
    for b in data["blocks"]:
        if b["kind"] in ("rect", "poly"):
            poly = np.array([zb.to_px(*p) for p in zb.footprint(b)], np.float32).round().astype(np.int32)
            polys.append((b, poly))
            cv2.fillPoly(obst, [poly], 1)
            cv2.fillPoly(block_id, [poly], len(polys))
        elif b["kind"] == "wall":
            p = b["points"]
            pts = [zb.to_px(p[i], p[i + 1]) for i in range(0, len(p), 2)]
            th = max(1, int(round(b.get("thickness", 1.0) * zb.PX_PER_M)))
            for a, c in zip(pts, pts[1:]):
                cv2.line(obst, tuple(int(round(v)) for v in a), tuple(int(round(v)) for v in c), 1, th)

    # 1) kesim duvarları: çizginin yürünebilir alandan geçen parçaları
    seals = []
    sealed = obst.copy()
    for line in CUTS:
        for a, c in zip(line, line[1:]):
            a, c = np.array(px(a)), np.array(px(c))
            n = int(np.linalg.norm(c - a))
            run = None
            for i in range(n + 1):
                q = a + (c - a) * i / n
                x, y = int(round(q[0])), int(round(q[1]))
                free = 0 <= x < W and 0 <= y < H and obst[y, x] == 0
                if free and run is None:
                    run = q
                if (not free or i == n) and run is not None:
                    if np.linalg.norm(q - run) > 8:
                        seals.append((run, q))
                    run = None
            cv2.line(sealed, tuple(a.round().astype(int).tolist()), tuple(c.round().astype(int).tolist()), 1, 8)

    # 2) oynanabilir alan: Cevahir Bedesteni'nden dolgu
    lab = sealed.copy()
    ff = np.zeros((H + 2, W + 2), np.uint8)
    sx, sy = (int(v) for v in zb.to_px(*START))
    cv2.floodFill(lab, ff, (sx, sy), 2)
    play = (lab == 2).astype(np.uint8)
    used = []
    for a, c in seals:   # sadece oynanabilir alana değen duvarlar
        m = np.zeros((H, W), np.uint8)
        cv2.line(m, tuple(a.round().astype(int).tolist()), tuple(c.round().astype(int).tolist()), 1, 16)
        if np.count_nonzero(m & play):
            used.append((zb.to_world(*a), zb.to_world(*c)))
    print("kesim duvarı:", len(used))
    for a, c in used:
        print("  (%.1f, %.1f) - (%.1f, %.1f)  %.1f m" % (*a, *c, np.hypot(a[0] - c[0], a[1] - c[1])))
    print("oynanabilir sokak alanı: %.0f m2 (önce %.0f)" % (play.sum() / 100, flood_area(obst, sx, sy) / 100))

    # 3) görünür alan: sokak + çevresindeki 4 m (blok cepheleri, tonoz kenarları)
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (81, 81))
    vis = cv2.dilate(play, k)

    # 4) bölgeler
    zone_blocks = [np.zeros((H, W), np.uint8) for _ in range(3)]
    keep_blocks = []
    near = cv2.dilate(play, np.ones((5, 5), np.uint8))
    for i, (b, poly) in enumerate(polys):
        m = np.zeros((H, W), np.uint8)
        cv2.fillPoly(m, [poly], 1)
        if not np.count_nonzero(m & near):
            continue
        keep_blocks.append(b["name"])
        c = np.mean(zb.footprint(b), axis=0)
        z = 0 if zb.in_ellipse(*c, INNER) else 1 if zb.in_ellipse(*c, MIDDLE) else 2
        cv2.fillPoly(zone_blocks[z], [poly], 1)
    inner = zb.region(zone_blocks[0])
    middle = np.maximum(zb.region(np.maximum(zone_blocks[0], zone_blocks[1])), inner)
    zm = np.full((H, W), 2, np.uint8)
    zm[middle == 1] = 1
    zm[inner == 1] = 0
    barriers, visb = [], []
    for zone, reg in ((0, inner), (1, middle)):
        edge = reg & (1 - cv2.erode(reg, np.ones((3, 3), np.uint8)))
        cross = ((edge == 1) & (play == 1)).astype(np.uint8)
        n, lab2 = cv2.connectedComponents(cross, connectivity=8)
        for i in range(1, n):
            ys, xs = np.nonzero(lab2 == i)
            if len(xs) < 2:
                continue
            pts = np.stack([xs, ys], 1).astype(np.float32)
            mean = pts.mean(0)
            _, _, vt = np.linalg.svd(pts - mean, full_matrices=False)
            pr = (pts - mean) @ vt[0]
            a, c = mean + vt[0] * pr.min(), mean + vt[0] * pr.max()
            L = float(np.linalg.norm(c - a)) / zb.PX_PER_M
            if L < zb.MIN_CROSSING_M:
                continue
            ia, ic = zb.nearest_block(block_id, a), zb.nearest_block(block_id, c)
            if ia != 0 and ia == ic and L < 4.0:
                continue
            wa, wc = zb.to_world(*a), zb.to_world(*c)
            barriers.append({"zone": zone, "a": [round(wa[0], 3), round(wa[1], 3)], "b": [round(wc[0], 3), round(wc[1], 3)]})
            visb.append((zone, wa, wc))
    for z in range(3):
        print("bölge %d: %.0f m2 sokak" % (z, np.count_nonzero((zm == z) & (play == 1)) / 100))
    print("kapı: iç %d, orta %d" % (sum(b["zone"] == 0 for b in barriers), sum(b["zone"] == 1 for b in barriers)))

    zb.write_zone_map(zm)
    json.dump({"endOverlap": zb.END_OVERLAP_M, "barriers": barriers}, open(zb.OUT_BARRIERS, "w", encoding="utf-8"), indent=1)

    # 5) Unity verisi
    cols, rows = int(round(200 / CELL)), int(round(183 / CELL))
    cell = np.zeros((rows, cols), np.uint8)
    for r in range(rows):
        for c in range(cols):
            x, y = zb.to_px(zb.MAP_MIN[0] + (c + 0.5) * CELL, zb.MAP_MIN[1] + (r + 0.5) * CELL)
            cell[r, c] = (1 if play[min(H - 1, int(y)), min(W - 1, int(x))] else 0) | (2 if vis[min(H - 1, int(y)), min(W - 1, int(x))] else 0)
    json.dump({
        "walls": [{"a": [round(v, 3) for v in a], "b": [round(v, 3) for v in c]} for a, c in used],
        "counters": [v for p in COUNTERS for v in p],
        "keepBlocks": keep_blocks,
        "cols": cols, "rows": rows, "originX": zb.MAP_MIN[0], "originZ": zb.MAP_MIN[1], "cell": CELL,
        "mask": base64.b64encode(cell.tobytes()).decode(),   # bit0 oynanabilir sokak, bit1 görünür (4 m pay)
    }, open(OUT_CUT, "w", encoding="utf-8"))

    render_map(play, polys, keep_blocks, used)
    preview(zm, visb, used, play)


def flood_area(obst, sx, sy):
    lab = obst.copy()
    cv2.floodFill(lab, np.zeros((zb.H + 2, zb.W + 2), np.uint8), (sx, sy), 2)
    return np.count_nonzero(lab == 2)


def render_map(play, polys, keep, seals):
    """Tam haritayı çizer, küçük çarşının dışını zemin rengine boyar, sınıra duvar çizgisi çeker."""
    full = mr.OUT
    mr.LABELS = [l for l in mr.LABELS if l[0] not in
                 ("SANDAL\nBEDESTENİ", "Terlikçiler Sk.", "Perdahçılar Sk.", "Yağlıkçılar Cad.", "Muhafazacılar")]
    mr.LABELS = [("Aynacılar Cad.", (615, 238), 8, "street") if l[0] == "Aynacılar Cad." else l for l in mr.LABELS]
    mr.main()
    img = cv2.imread(full)
    h, w = img.shape[:2]
    # çarşı alanı = sokak + bloklar; sınır blokları kesim çizgisine kadar
    H, W = zb.H, zb.W
    cut = np.zeros((H, W), np.uint8)
    for line in CUTS:
        for a, c in zip(line, line[1:]):
            cv2.line(cut, tuple(int(round(v)) for v in px(a)), tuple(int(round(v)) for v in px(c)), 1, 4)
    blocks = np.zeros((H, W), np.uint8)
    for b, poly in polys:
        if b["name"] in keep and "Kapali" not in b["name"]:
            m = np.zeros((H, W), np.uint8)
            cv2.fillPoly(m, [poly], 1)
            m[cut == 1] = 0
            n, lab = cv2.connectedComponents(m, connectivity=4)
            for i in range(1, n):
                part = (lab == i).astype(np.uint8)
                # sokağa 12 px'den uzun değen parça kalır
                if np.count_nonzero(cv2.dilate(part, np.ones((7, 7), np.uint8)) & play) > 120:
                    blocks |= part
    area = play | blocks
    area = cv2.morphologyEx(area, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (13, 13)))
    area = zb.fill_holes(area)
    big = (cv2.GaussianBlur(cv2.resize(area * 255, (w, h), interpolation=cv2.INTER_LINEAR), (0, 0), 1.5) > 127).astype(np.uint8)
    img[big == 0] = mr.OUTSIDE[::-1]
    cnt, _ = cv2.findContours(big, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    cv2.drawContours(img, cnt, -1, mr.WALL[::-1], 9, cv2.LINE_AA)
    cv2.imwrite(full, img)


def preview(zm, barriers, seals, play):
    img = cv2.imread(mr.OUT)
    s = img.shape[1] / zb.W
    z = cv2.resize(zm, (img.shape[1], img.shape[0]), interpolation=cv2.INTER_NEAREST)
    tint = img.copy()
    for k, col in {0: (205, 140, 25), 1: (15, 143, 250), 2: (50, 25, 205)}.items():
        tint[z == k] = col
    bg = np.all(img == np.array(mr.OUTSIDE[::-1]), axis=2)
    out = cv2.addWeighted(img, 0.62, tint, 0.38, 0)
    out[bg] = img[bg]

    def p(w):
        q = zb.to_px(*w)
        return int(q[0] * s), int(q[1] * s)
    for zone, a, c in barriers:
        cv2.line(out, p(a), p(c), (255, 60, 0) if zone == 0 else (0, 110, 230), 9)
    for a, c in seals:
        cv2.line(out, p(a), p(c), (0, 0, 0), 12)
    for c in COUNTERS:
        cv2.circle(out, p(c), 9, (0, 0, 0), -1)
    cv2.imwrite(OUT_PREVIEW, cv2.resize(out, None, fx=0.65, fy=0.65, interpolation=cv2.INTER_AREA))


if __name__ == "__main__":
    main()
