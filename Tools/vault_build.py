"""
Kapalıçarşı tavanı (tonozlar), kemerler, tavan pencereleri ve lamba yerleri.

Mantık:
- Yürünebilir alan = bloklar ve çevre duvarları dışında kalan, bedestenden ulaşılabilen alan.
- Her noktada d = en yakın duvara uzaklık, R = o noktayı içine alan en büyük boş dairenin yarıçapı
  (yaklaşık sokak yarı genişliği). Tonoz yüksekliği yarım daire (elips) kesit:
      y = base + rise(R) * sqrt(1 - (1 - d/R')^2),  R' = min(R, FLAT_R), rise = min(R, MAX_RISE)
  Böylece dar sokakta alçak, geniş caddede yüksek tonoz; kavşaklarda kendiliğinden çapraz tonoz oluşur.
- Tavan blokların içine 0,75 m uzatılır (blok üstünün hemen altında), duvar dibinde boşluk kalmaz.
- Tavan penceresi (oculus): tonoz tepesinde ~9 m aralıkla yuvarlak delik; gün ışığı buradan girer.
- Kemer: tonoz tepesinde ~6 m aralıkla, sokağı enine kesen ve iki ucu duvara dayanan kırmızı-beyaz kemer.
- Lamba: kemerlerin ortasından sarkan lamba (her ikinci kemer).

Girdi:  Assets/_Project/Data/GrayboxBlocks.json
Çıktı:  Assets/_Project/Data/Vaults.json   (Unity: GrandBazaar → World → Tonozları Kur)
        Tools/vault_preview.png

Çalıştırma (proje kökünden):
    uv run --with opencv-python-headless --with numpy python -I Tools/vault_build.py
"""
import json
import math
import os
import random

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BLOCKS_JSON = os.path.join(ROOT, "Assets", "_Project", "Data", "GrayboxBlocks.json")
OUT_JSON = os.path.join(ROOT, "Assets", "_Project", "Data", "Vaults.json")
OUT_PREVIEW = os.path.join(ROOT, "Tools", "vault_preview.png")

MAP_MIN = (-100.0, -91.5)
MAP_MAX = (100.0, 91.5)
PX = 4                      # px / m
CELL = 0.5                  # tavan ızgarası hücre boyu (m)
BASE = 5.0                  # tonozun başladığı yükseklik (blok üstü)
MAX_RISE = 4.0              # tonozun en fazla yükselmesi
FLAT_R = 8.0                # bundan geniş alanlarda tepe düzleşir
PROFILE_K = 1.6             # kesit üssü (2 = parabol, büyüdükçe duvar dibinde daha dik)
INSET = 0.1                 # blok içindeki tavan kenarı blok üstünün bu kadar altında
EXTEND_M = 0.75             # tavanın blok içine uzaması
SKYLIGHT_SPACING = 9.0
SKYLIGHT_R = 0.7
ARCH_SPACING = 6.0
ARCH_MAX_SPAN = 13.0
SEED_POINT = (-15.0, 1.5)   # Cevahir Bedesteni (yürünebilir alan buradan dolar)

W = int(round((MAP_MAX[0] - MAP_MIN[0]) * PX))
H = int(round((MAP_MAX[1] - MAP_MIN[1]) * PX))


def to_px(x, z):
    return ((x - MAP_MIN[0]) * PX, (MAP_MAX[1] - z) * PX)


def to_world(c, r):
    return (float(c) / PX + MAP_MIN[0], MAP_MAX[1] - float(r) / PX)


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


SEGMENTS = []   # (ax, az, bx, bz, half_thickness): blok kenarları (0) ve duvar eksenleri (kalınlık/2)


def rasterize():
    data = json.load(open(BLOCKS_JSON, encoding="utf-8"))
    obst = np.zeros((H, W), np.uint8)
    SEGMENTS.clear()
    for b in data["blocks"]:
        if b["kind"] in ("rect", "poly"):
            fp = footprint(b)
            poly = np.array([to_px(*p) for p in fp], np.float32).round().astype(np.int32)
            cv2.fillPoly(obst, [poly], 1)
            for k in range(len(fp)):
                a, c = fp[k], fp[(k + 1) % len(fp)]
                SEGMENTS.append((a[0], a[1], c[0], c[1], 0.0))
        elif b["kind"] == "wall":
            p = b["points"]
            wpts = [(p[i], p[i + 1]) for i in range(0, len(p), 2)]
            pts = [to_px(*q) for q in wpts]
            th = max(1, int(round(b.get("thickness", 1.0) * PX)))
            for a, c in zip(pts, pts[1:]):
                cv2.line(obst, tuple(int(round(v)) for v in a), tuple(int(round(v)) for v in c), 1, th)
            for a, c in zip(wpts, wpts[1:]):
                SEGMENTS.append((a[0], a[1], c[0], c[1], b.get("thickness", 1.0) / 2))
    free = (1 - obst).astype(np.uint8)
    flood = free.copy()
    ff = np.zeros((H + 2, W + 2), np.uint8)
    sx, sy = (int(v) for v in to_px(*SEED_POINT))
    if flood[sy, sx] != 1:
        raise SystemExit("Başlangıç noktası yürünebilir değil")
    cv2.floodFill(flood, ff, (sx, sy), 2)
    interior = (flood == 2).astype(np.uint8)
    return obst, interior


def inscribed_radius(dist):
    """R(p): p'yi içine alan en büyük boş dairenin yarıçapı (m)."""
    R = np.zeros_like(dist)
    rmax = float(dist.max())
    r = 0.25
    while r <= rmax + 1e-6:
        centers = (dist >= r).astype(np.uint8)
        k = 2 * int(round(r * PX)) + 1
        kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k))
        covered = cv2.dilate(centers, kernel)
        R[covered == 1] = r
        r += 0.25
    return R


def vault_height(d, R):
    """Kesit: y = base + rise * (1 - (1 - t)^1.6). Duvarda eğimi sonlu olduğu için duvarın içine
    doğrusal uzatılabilir; böylece tavanın duvarla kesiştiği çizgi düz çıkar (ızgara kırığı olmaz).
    d < 0 (blok içi) için doğrusal devam eder."""
    Rp = np.maximum(np.minimum(R, FLAT_R), 0.5)
    rise = np.minimum(np.maximum(R, 0.5), MAX_RISE)
    t = np.clip(d / Rp, 0, 1)
    y = BASE + rise * (1 - (1 - t) ** PROFILE_K)
    slope = PROFILE_K * rise / Rp
    return np.where(d < 0, BASE + slope * d, y)


def exact_wall_distance(X, Z):
    """Noktaların en yakın blok kenarına / duvar yüzüne tam (analitik) uzaklığı (m, işaretsiz)."""
    best = np.full(X.shape, 1e9, np.float64)
    for ax, az, bx, bz, ht in SEGMENTS:
        dx, dz = bx - ax, bz - az
        L2 = dx * dx + dz * dz
        if L2 < 1e-9:
            continue
        t = np.clip(((X - ax) * dx + (Z - az) * dz) / L2, 0, 1)
        d = np.hypot(X - (ax + t * dx), Z - (az + t * dz)) - ht
        np.minimum(best, np.abs(d), out=best)
    return best


def poisson_pick(cands, spacing, rng):
    """cands: (x, z) listesi. Birbirine spacing'den yakın olmayan alt küme."""
    rng.shuffle(cands)
    cell = spacing / math.sqrt(2)
    grid = {}
    out = []
    for x, z in cands:
        gx, gz = int(x // cell), int(z // cell)
        ok = True
        for dx in range(-2, 3):
            for dz in range(-2, 3):
                q = grid.get((gx + dx, gz + dz))
                if q and (q[0] - x) ** 2 + (q[1] - z) ** 2 < spacing ** 2:
                    ok = False
                    break
            if not ok:
                break
        if ok:
            grid[(gx, gz)] = (x, z)
            out.append((x, z))
    return out


HALL_MIN_R = 6.0        # bu yarıçaptan geniş daire sığan alanlar bedesten avlusu sayılır
HALL_MIN_AREA = 200.0   # m2
BAY_TARGET = 8.0        # kubbe bölmesi hedef boyu (m): Cevahir 5x3=15, Sandal 4x5=20 kubbe çıkar
HALL_SPRING = 5.0       # ayakların kemer başlangıç yüksekliği


def find_halls(interior, R):
    """Bedesten avluları: dikdörtgen (merkez, eksenler, boylar) ve kubbe bölme sayıları."""
    hall = ((R >= HALL_MIN_R) & (interior == 1)).astype(np.uint8)
    n, lab, stats, _ = cv2.connectedComponentsWithStats(hall)
    halls = []
    for i in range(1, n):
        if stats[i, 4] / (PX * PX) < HALL_MIN_AREA:
            continue
        ys, xs = np.nonzero(lab == i)
        box = cv2.boxPoints(cv2.minAreaRect(np.stack([xs, ys], 1).astype(np.float32)))
        P = [np.array(to_world(*p)) for p in box]
        e1, e2 = P[1] - P[0], P[3] - P[0]
        Lu, Lv = float(np.linalg.norm(e1)), float(np.linalg.norm(e2))
        u, v = e1 / Lu, e2 / Lv
        c = (P[0] + P[1] + P[2] + P[3]) / 4

        def free_frac(center, axis, other, half_other, off):
            ok = tot = 0
            for s in np.linspace(-0.85, 0.85, 40):
                q = center + axis * off + other * (s * half_other)
                qc, qr = (int(round(t)) for t in to_px(*q))
                tot += 1
                if 0 <= qr < H and 0 <= qc < W and interior[qr, qc]:
                    ok += 1
            return ok / tot

        # her kenarı dükkân cephelerine kadar it (kenar boyunca çoğunluk duvar olana kadar)
        ext = {}
        for name, axis, other, half, half_other in (("+u", u, v, Lu / 2, Lv / 2), ("-u", -u, v, Lu / 2, Lv / 2),
                                                    ("+v", v, u, Lv / 2, Lu / 2), ("-v", -v, u, Lv / 2, Lu / 2)):
            off = half
            if free_frac(c, axis, other, half_other, off) >= 0.6:
                while off < half + 4 and free_frac(c, axis, other, half_other, off + 0.1) >= 0.6:
                    off += 0.1
            else:
                while off > half - 4 and free_frac(c, axis, other, half_other, off) < 0.6:
                    off -= 0.1
            ext[name] = off
        Lu2, Lv2 = ext["+u"] + ext["-u"], ext["+v"] + ext["-v"]
        c2 = c + u * (ext["+u"] - ext["-u"]) / 2 + v * (ext["+v"] - ext["-v"]) / 2
        nu = max(2, int(Lu2 / BAY_TARGET + 0.5))
        nv = max(2, int(Lv2 / BAY_TARGET + 0.5))
        piers = []
        for a in range(1, nu):
            for b in range(1, nv):
                p = c2 + u * (-Lu2 / 2 + a * Lu2 / nu) + v * (-Lv2 / 2 + b * Lv2 / nv)
                piers.append([round(float(p[0]), 3), round(float(p[1]), 3)])
        halls.append({"cx": round(float(c2[0]), 3), "cz": round(float(c2[1]), 3),
                      "ux": round(float(u[0]), 5), "uz": round(float(u[1]), 5),
                      "lu": round(Lu2, 3), "lv": round(Lv2, 3), "nu": nu, "nv": nv,
                      "spring": HALL_SPRING, "piers": [v_ for p in piers for v_ in p]})
        print(f"Bedesten: merkez ({c2[0]:.1f}, {c2[1]:.1f}), {Lu2:.1f} x {Lv2:.1f} m, {nu}x{nv} = {nu * nv} kubbe, {len(piers)} ayak")
    return halls


def in_hall(x, z, halls, margin=0.0):
    for h in halls:
        dx, dz = x - h["cx"], z - h["cz"]
        lu = dx * h["ux"] + dz * h["uz"]
        lv = -dx * h["uz"] + dz * h["ux"]
        if abs(lu) <= h["lu"] / 2 + margin and abs(lv) <= h["lv"] / 2 + margin:
            return True
    return False


def main():
    rng = random.Random(7)
    obst, interior = rasterize()
    dist = cv2.distanceTransform(interior, cv2.DIST_L2, 5) / PX
    R = inscribed_radius(dist)
    halls = find_halls(interior, R)
    # blokların içine uzanan kenar: en yakın yürünebilir noktanın R'si ile kesit doğrusal devam eder
    dist_out, lab_out = cv2.distanceTransformWithLabels((1 - interior).astype(np.uint8), cv2.DIST_L2, 5,
                                                        labelType=cv2.DIST_LABEL_PIXEL)
    dist_out = dist_out / PX
    iy, ix = np.nonzero(interior == 1)
    R_near = np.zeros(lab_out.max() + 1, np.float32)
    R_near[lab_out[iy, ix]] = R[iy, ix]
    R_ext = np.where(interior == 1, R, R_near[lab_out])
    signed = np.where(interior == 1, dist, -dist_out)
    heights_px = vault_height(signed, R_ext)
    edge = (interior == 0) & (obst == 1) & (dist_out <= EXTEND_M)

    cols = int(round((MAP_MAX[0] - MAP_MIN[0]) / CELL))
    rows = int(round((MAP_MAX[1] - MAP_MIN[1]) / CELL))
    hv = np.full((rows + 1, cols + 1), -1.0, np.float32)   # köşe yükseklikleri, satır z ile artar
    Zg, Xg = np.mgrid[0:rows + 1, 0:cols + 1].astype(np.float64)
    Xg = MAP_MIN[0] + Xg * CELL
    Zg = MAP_MIN[1] + Zg * CELL
    Cg = np.clip(np.round((Xg - MAP_MIN[0]) * PX).astype(int), 0, W - 1)
    Rg = np.clip(np.round((MAP_MAX[1] - Zg) * PX).astype(int), 0, H - 1)
    inside = interior[Rg, Cg] == 1
    near = edge[Rg, Cg]
    dex = exact_wall_distance(Xg, Zg)
    signed_v = np.where(inside, dex, -dex)
    hv_all = vault_height(signed_v, R_ext[Rg, Cg])
    hv[inside | near] = hv_all[inside | near]

    # Tonoz tepesi adayları (sokak ekseni)
    crown = (interior == 1) & (dist >= R - 0.3) & (R >= 1.4)
    ys, xs = np.nonzero(crown)
    step = max(1, len(xs) // 40000)
    cands = [to_world(xs[k], ys[k]) for k in range(0, len(xs), step)]

    skylights = []
    for x, z in poisson_pick(list(cands), SKYLIGHT_SPACING, rng):
        c, r = (int(round(v)) for v in to_px(x, z))
        if R[r, c] < 1.6:
            continue
        skylights.append({"x": round(x, 2), "z": round(z, 2), "y": round(float(heights_px[r, c]), 2),
                          "r": SKYLIGHT_R})

    # Kemerler: tepe noktasından en yakın duvara doğru ve tersine; iki uç da duvarda olmalı
    _, labels = cv2.distanceTransformWithLabels(interior, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
    zy, zx = np.nonzero(interior == 0)
    lab_xy = np.zeros((labels.max() + 1, 2), np.int32)
    lab_xy[labels[zy, zx]] = np.stack([zx, zy], 1)

    arches = []
    lamps = []
    for x, z in poisson_pick(list(cands), ARCH_SPACING, rng):
        c, r = (int(round(v)) for v in to_px(x, z))
        wx, wy = lab_xy[labels[r, c]]
        w1 = np.array(to_world(wx, wy))
        p = np.array([x, z])
        half = float(np.linalg.norm(p - w1))
        if half < 0.8:
            continue
        n = (p - w1) / half
        # sadece düz sokak parçası: kavşakta değil (R ~ yarı genişlik) ve sokak boyunca genişlik aynı
        if R[r, c] > half + 0.5:
            continue
        tdir = np.array([-n[1], n[0]])
        straight = True
        for s in (-1.5, 1.5):
            q = p + tdir * s
            qc, qr = (int(round(v)) for v in to_px(*q))
            if not (0 <= qr < H and 0 <= qc < W) or interior[qr, qc] == 0 or abs(dist[qr, qc] - half) > 0.45:
                straight = False
                break
        if not straight:
            continue
        w2 = p + n * half
        span = 2 * half
        if span > ARCH_MAX_SPAN:
            continue
        # karşı uç duvarda mı ve aradaki çizgi boş mu?
        ok_end = False
        for extra in np.arange(-0.6, 0.9, 0.25):
            q = p + n * (half + extra)
            qc, qr = (int(round(v)) for v in to_px(*q))
            if 0 <= qr < H and 0 <= qc < W and interior[qr, qc] == 0:
                ok_end = abs(extra) <= 0.75
                w2 = p + n * (half + extra)
                break
        if not ok_end:
            continue
        span = float(np.linalg.norm(w2 - w1))
        seg = 24
        pts = []
        clear = True
        for k in range(seg + 1):
            q = w1 + (w2 - w1) * (k / seg)
            qc, qr = (int(round(v)) for v in to_px(*q))
            qc = min(W - 1, max(0, qc))
            qr = min(H - 1, max(0, qr))
            if 0 < k < seg and interior[qr, qc] == 0:
                clear = False
                break
            y = float(heights_px[qr, qc]) if interior[qr, qc] else BASE
            pts.append([round(float(q[0]), 3), round(y, 3), round(float(q[1]), 3)])
        if not clear:
            continue
        # uçları tam BASE'e oturt, ortası tavandan biraz aşağıda
        arches.append({"p": [v for q in pts for v in q], "span": round(span, 2)})
        if len(arches) % 2 == 0:
            mid = pts[len(pts) // 2]
            lamps.append({"x": mid[0], "z": mid[2], "y": mid[1]})

    # Korniş: sokağa bakan blok/duvar kenarları boyunca (ax, az, bx, bz, nx, nz; n sokağa doğru)
    cornices = []
    for ax, az, bx, bz, ht in SEGMENTS:
        dx, dz = bx - ax, bz - az
        L = math.hypot(dx, dz)
        if L < 0.5:
            continue
        nx, nz = -dz / L, dx / L
        for sgn in (1, -1):
            hits = 0
            for f in (0.2, 0.5, 0.8):
                px_, pz_ = ax + dx * f + sgn * nx * (ht + 0.4), az + dz * f + sgn * nz * (ht + 0.4)
                c, r = (int(round(v)) for v in to_px(px_, pz_))
                if 0 <= r < H and 0 <= c < W and interior[r, c]:
                    hits += 1
            if hits:
                ox, oz = sgn * nx * ht, sgn * nz * ht
                cornices.append([round(ax + ox, 3), round(az + oz, 3), round(bx + ox, 3), round(bz + oz, 3),
                                 round(sgn * nx, 4), round(sgn * nz, 4)])

    # bedesten içindekiler kubbe düzenine bırakılır
    n0 = (len(skylights), len(arches), len(lamps))
    skylights = [s for s in skylights if not in_hall(s["x"], s["z"], halls, 1.0)]
    arches = [a for a in arches if not in_hall((a["p"][0] + a["p"][-3]) / 2, (a["p"][2] + a["p"][-1]) / 2, halls, 1.0)]
    lamps = [l for l in lamps if not in_hall(l["x"], l["z"], halls, 1.0)]
    print(f"Bedesten içinden çıkarılan: pencere {n0[0] - len(skylights)}, kemer {n0[1] - len(arches)}, lamba {n0[2] - len(lamps)}")

    out = {
        "halls": halls,
        "cornices": [v for c in cornices for v in c],
        "cell": CELL, "cols": cols, "rows": rows, "originX": MAP_MIN[0], "originZ": MAP_MIN[1],
        "base": BASE, "heights": [round(float(v), 3) for v in hv.flatten()],
        "skylights": skylights, "arches": arches, "lamps": lamps,
    }
    with open(OUT_JSON, "w", encoding="utf-8") as f:
        json.dump(out, f, separators=(",", ":"))

    # önizleme
    img = np.zeros((H, W, 3), np.uint8)
    img[obst == 1] = (90, 110, 140)
    hnorm = np.clip((heights_px - BASE) / MAX_RISE, 0, 1)
    shade = (60 + 195 * hnorm).astype(np.uint8)
    img[interior == 1] = np.stack([shade, shade, shade], -1)[interior == 1]
    for a in arches:
        p0 = to_px(a["p"][0], a["p"][2])
        p1 = to_px(a["p"][-3], a["p"][-1])
        cv2.line(img, tuple(int(v) for v in p0), tuple(int(v) for v in p1), (40, 40, 220), 2)
    for s in skylights:
        cv2.circle(img, tuple(int(v) for v in to_px(s["x"], s["z"])), 4, (0, 220, 255), -1)
    for l in lamps:
        cv2.circle(img, tuple(int(v) for v in to_px(l["x"], l["z"])), 3, (0, 255, 0), -1)
    cv2.imwrite(OUT_PREVIEW, img)
    print(f"Tavan ızgarası {cols}x{rows}, pencere {len(skylights)}, kemer {len(arches)}, lamba {len(lamps)}")
    print(f"R max {R.max():.1f} m -> {OUT_JSON}")


if __name__ == "__main__":
    main()
