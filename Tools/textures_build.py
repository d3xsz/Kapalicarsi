"""
World design dokuları (kendi ürettiğimiz, telifsiz). Hepsi döşenebilir (kenarları birbirine uyar).

Çıktı: Assets/_Project/Art/Textures/
    T_Zemin.png     : taş döşeme (2 m x 2 m'lik bir tekrar)
    T_Siva.png      : krem kireç sıva (tavan ve duvar)
    T_Tavan.png     : tavan sıvası + kalem işi şerit (tonoz tepesi boyunca değil, döşenir)
    T_Kemer.png     : kırmızı-beyaz almaşık kemer taşı (u yönünde şeritler)
    T_Cini.png      : lamba camı / çini mozaiği (renkli)
    T_Isik.png      : ışık huzmesi için yumuşak dikey geçiş (alfa)

Çalıştırma: uv run --with opencv-python-headless --with numpy python -I Tools/textures_build.py
"""
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Textures")
rng = np.random.default_rng(3)


def tile_noise(size, scale, octaves=4):
    """Döşenebilir değer gürültüsü (0..1)."""
    acc = np.zeros((size, size), np.float32)
    amp, total = 1.0, 0.0
    s = scale
    for _ in range(octaves):
        n = max(2, int(size / s))
        small = rng.random((n, n)).astype(np.float32)
        big = cv2.resize(np.tile(small, (3, 3)), (size * 3, size * 3), interpolation=cv2.INTER_CUBIC)
        acc += amp * big[size:2 * size, size:2 * size]
        total += amp
        amp *= 0.5
        s /= 2
    acc /= total
    return (acc - acc.min()) / (acc.max() - acc.min() + 1e-6)


def save(name, img):
    os.makedirs(OUT, exist_ok=True)
    cv2.imwrite(os.path.join(OUT, name), img)
    print("->", name, img.shape)


def bgr(rgb):
    return np.array(rgb[::-1], np.float32)


def zemin():
    """Düzensiz boylu taş sıraları, 1024 px = 2 m."""
    S = 1024
    img = np.zeros((S, S, 3), np.float32)
    grout = np.zeros((S, S), np.float32)
    rows = 4
    rh = S // rows
    base_cols = [bgr((168, 160, 146)), bgr((150, 143, 131)), bgr((176, 166, 150)), bgr((140, 134, 124))]
    for r in range(rows):
        y0 = r * rh
        x = int(rng.integers(0, S // 3))
        widths = []
        while sum(widths) < S:
            widths.append(int(rng.integers(S // 5, S // 2.6)))
        widths[-1] -= sum(widths) - S
        for w in widths:
            col = base_cols[int(rng.integers(0, len(base_cols)))] * rng.uniform(0.92, 1.06)
            xs = (np.arange(x, x + w) % S)
            img[y0:y0 + rh][:, xs] = col
            grout[y0:y0 + rh][:, xs[:6]] = 1
            x += w
        grout[y0:y0 + 6, :] = 1
    n = tile_noise(S, 256)
    n2 = tile_noise(S, 32)
    img *= (0.82 + 0.3 * n[..., None]) * (0.93 + 0.12 * n2[..., None])
    big = cv2.GaussianBlur(np.tile(grout, (3, 3)), (0, 0), 2.5)
    grout = big[S:2 * S, S:2 * S]
    img = img * (1 - 0.55 * grout[..., None]) + bgr((70, 66, 60)) * 0.55 * grout[..., None] * 0
    wear = tile_noise(S, 512, 2)
    img *= (0.9 + 0.15 * wear[..., None])
    save("T_Zemin.png", np.clip(img, 0, 255).astype(np.uint8))


def siva(name, col, size=512):
    n = tile_noise(size, 128)
    n2 = tile_noise(size, 16)
    img = bgr(col)[None, None, :] * (0.9 + 0.12 * n[..., None]) * (0.96 + 0.06 * n2[..., None])
    save(name, np.clip(img, 0, 255).astype(np.uint8))
    return img


def tavan():
    """Sıva + kalem işi: seyrek rumi/lale benzeri motif ızgarası (basit geometrik)."""
    S = 512
    n = tile_noise(S, 128)
    img = bgr((240, 234, 220))[None, None, :] * (0.93 + 0.07 * n[..., None])
    motif = np.zeros((S, S), np.uint8)
    c = S // 2
    # sekiz köşeli yıldız + çevresinde dört lale yaprağı (tamamen geometrik)
    for ang in (0, 45):
        rect = ((c, c), (110, 110), ang)
        box = cv2.boxPoints(rect).astype(np.int32)
        cv2.polylines(motif, [box], True, 255, 5, cv2.LINE_AA)
    cv2.circle(motif, (c, c), 22, 255, -1, cv2.LINE_AA)
    for k in range(4):
        a = k * np.pi / 2
        px, py = int(c + 150 * np.cos(a)), int(c + 150 * np.sin(a))
        cv2.ellipse(motif, (px, py), (26, 12), np.degrees(a), 0, 360, 255, -1, cv2.LINE_AA)
    # köşelerde çeyrek yıldızlar (döşenince tam yıldız olur)
    for cx, cy in ((0, 0), (S, 0), (0, S), (S, S)):
        for ang in (0, 45):
            box = cv2.boxPoints(((cx, cy), (110, 110), ang)).astype(np.int32)
            cv2.polylines(motif, [box], True, 255, 5, cv2.LINE_AA)
    m = cv2.GaussianBlur(motif.astype(np.float32) / 255, (0, 0), 0.8)[..., None]
    ink = bgr((150, 52, 40))
    blue = bgr((40, 80, 130))
    yy, xx = np.mgrid[0:S, 0:S]
    rad = np.hypot(xx - c, yy - c)
    col = np.where((rad < 90)[..., None], ink, blue)
    img = img * (1 - 0.4 * m) + col * 0.4 * m
    save("T_Tavan.png", np.clip(img, 0, 255).astype(np.uint8))


def kemer():
    """u yönünde kırmızı-beyaz almaşık taşlar (bir tekrar = 1 kırmızı + 1 beyaz)."""
    W, H = 256, 128
    img = np.zeros((H, W, 3), np.float32)
    red = bgr((150, 58, 44))
    white = bgr((232, 222, 200))
    img[:, :W // 2] = red
    img[:, W // 2:] = white
    n = tile_noise(256, 64)[:H, :W]
    img *= (0.88 + 0.16 * n[..., None])
    for x in (0, W // 2 - 2, W // 2, W - 2):
        img[:, x:x + 2] *= 0.6
    img[:4] *= 0.75
    img[-4:] *= 0.75
    save("T_Kemer.png", np.clip(img, 0, 255).astype(np.uint8))


def cini():
    """Lamba camı: küçük renkli mozaik parçaları, koyu derzler."""
    S = 256
    cells = 16
    cs = S // cells
    palette = [bgr(c) for c in ((200, 40, 40), (230, 160, 30), (40, 110, 200), (40, 160, 90),
                                (190, 60, 160), (240, 210, 120), (30, 170, 180))]
    img = np.zeros((S, S, 3), np.float32)
    for i in range(cells):
        for j in range(cells):
            col = palette[int(rng.integers(0, len(palette)))] * rng.uniform(0.8, 1.1)
            img[j * cs + 1:(j + 1) * cs - 1, i * cs + 1:(i + 1) * cs - 1] = col
    img = img * 0.95 + 8
    save("T_Cini.png", np.clip(img, 0, 255).astype(np.uint8))


def isik():
    """Işık huzmesi: v=1 tavanda parlak, v=0 yerde sönük; u yönünde kenarlar yumuşak. RGBA."""
    W, H = 64, 256
    u = np.linspace(0, 1, W)[None, :]
    v = np.linspace(1, 0, H)[:, None]   # resim üstü = v 1
    a = (np.sin(np.pi * u) ** 2) * (v ** 1.6) * 0.9
    img = np.zeros((H, W, 4), np.float32)
    img[..., :3] = 255
    img[..., 3] = a * 255
    save("T_Isik.png", np.clip(img, 0, 255).astype(np.uint8))


def bordur():
    """Kemer kenarı kalem işi bordürü: u yönünde tekrar eden lale-baklava zinciri, iki yanda çizgi."""
    W, H = 512, 128
    n = tile_noise(512, 128)[:H, :W]
    img = bgr((238, 230, 212))[None, None, :] * (0.93 + 0.07 * n[..., None])
    red = bgr((160, 50, 40))
    blue = bgr((35, 75, 125))
    ink = np.zeros((H, W, 3), np.float32)
    a = np.zeros((H, W), np.float32)

    def stamp(mask, col):
        m = cv2.GaussianBlur(mask.astype(np.float32) / 255, (0, 0), 0.8)
        nonlocal img
        img = img * (1 - m[..., None]) + col * m[..., None]

    lines = np.zeros((H, W), np.uint8)
    cv2.rectangle(lines, (0, 8), (W, 14), 255, -1)
    cv2.rectangle(lines, (0, H - 15), (W, H - 9), 255, -1)
    stamp(lines, red)
    shapes = np.zeros((H, W), np.uint8)
    cy = H // 2
    for k in range(4):  # 4 tekrar / doku
        cx = k * 128 + 64
        diamond = np.array([(cx, cy - 28), (cx + 28, cy), (cx, cy + 28), (cx - 28, cy)], np.int32)
        cv2.polylines(shapes, [diamond], True, 255, 4, cv2.LINE_AA)
        cv2.circle(shapes, (cx, cy), 7, 255, -1, cv2.LINE_AA)
    stamp(shapes, blue)
    tulips = np.zeros((H, W), np.uint8)
    for k in range(4):
        cx = k * 128
        for sx in (cx, cx + W if cx == 0 else cx):
            # lale: ortada uzun yaprak, iki yanda dışa açılan yapraklar, altta sap
            cv2.ellipse(tulips, (sx, cy - 6), (8, 22), 0, 0, 360, 255, -1, cv2.LINE_AA)
            cv2.ellipse(tulips, (sx - 10, cy - 2), (7, 19), -22, 0, 360, 255, -1, cv2.LINE_AA)
            cv2.ellipse(tulips, (sx + 10, cy - 2), (7, 19), 22, 0, 360, 255, -1, cv2.LINE_AA)
            cv2.line(tulips, (sx, cy + 12), (sx, cy + 30), 255, 3, cv2.LINE_AA)
    stamp(tulips, red)
    save("T_Bordur.png", np.clip(img, 0, 255).astype(np.uint8))


def kiremit():
    """Turuncu alaturka kiremit: yatay sıralar, her sıra yarım kiremit kaydırılmış, alt kenarı gölgeli."""
    S = 512
    rows, cols = 8, 8
    rh, cw = S // rows, S // cols
    img = np.zeros((S, S, 3), np.float32)
    yy, xx = np.mgrid[0:S, 0:S]
    for r in range(rows):
        off = (cw // 2) * (r % 2)
        y0 = r * rh
        band = (yy >= y0) & (yy < y0 + rh)
        fx = ((xx + off) % cw) / cw          # kiremit içinde 0..1
        fy = (yy - y0) / rh
        curve = np.sin(np.pi * fx)           # yuvarlak kiremit sırtı
        shade = 0.72 + 0.28 * curve - 0.25 * np.clip(fy - 0.75, 0, 1) * 4
        img[band] = (shade[band][:, None] * bgr((196, 92, 52))[None, :])
    n = tile_noise(S, 64)
    n2 = tile_noise(S, 256, 2)
    img *= (0.88 + 0.2 * n[..., None]) * (0.9 + 0.15 * n2[..., None])
    for r in range(rows):
        img[r * rh:r * rh + 3] *= 0.55
    save("T_Kiremit.png", np.clip(img, 0, 255).astype(np.uint8))


def kursun_kubbe():
    """Açık gri kurşun levha: ince dikey dikiş çizgileri."""
    S = 256
    n = tile_noise(S, 64)
    img = bgr((178, 182, 186))[None, None, :] * (0.9 + 0.14 * n[..., None])
    for x in range(0, S, 32):
        img[:, x:x + 2] *= 0.78
    save("T_Kursun.png", np.clip(img, 0, 255).astype(np.uint8))


def ev_cephe():
    """Ev cephesi modülü (3 m x 3 m, bir kat): açık sıva (renk malzemeden), ortada ahşap kanatlı pencere."""
    S = 256
    n = tile_noise(S, 64)
    img = bgr((238, 236, 230))[None, None, :] * (0.9 + 0.1 * n[..., None])
    # kat silmesi
    img[S - 10:S] *= 0.82
    # pencere: 0,9 m x 1,4 m
    x0, x1 = int(S * 0.35), int(S * 0.65)
    y0, y1 = int(S * 0.22), int(S * 0.7)
    img[y0 - 6:y1 + 8, x0 - 6:x1 + 6] = bgr((210, 205, 195))           # pencere çerçevesi (taş)
    img[y0:y1, x0:x1] = bgr((40, 48, 58))                               # cam (koyu)
    img[y0:y1, (x0 + x1) // 2 - 2:(x0 + x1) // 2 + 2] = bgr((90, 70, 50))
    img[(y0 + y1) // 2 - 2:(y0 + y1) // 2 + 2, x0:x1] = bgr((90, 70, 50))
    # yan kepenkler
    img[y0:y1, x0 - 26:x0 - 8] = bgr((70, 96, 70))
    img[y0:y1, x1 + 8:x1 + 26] = bgr((70, 96, 70))
    for y in range(y0, y1, 8):
        img[y:y + 2, x0 - 26:x0 - 8] *= 0.7
        img[y:y + 2, x1 + 8:x1 + 26] *= 0.7
    img[y1 + 8:y1 + 14, x0 - 10:x1 + 10] = bgr((200, 196, 186))         # denizlik
    save("T_EvCephe.png", np.clip(img, 0, 255).astype(np.uint8))


if __name__ == "__main__":
    ev_cephe()
    kiremit()
    kursun_kubbe()
    zemin()
    siva("T_Siva.png", (228, 222, 208))
    siva("T_TavanSiva.png", (240, 235, 222))
    bordur()
    tavan()
    kemer()
    cini()
    isik()
