"""
Yuvarlak mini harita çerçevesi (Tools/ui_harita_yuvarlak.jpg, kullanıcının görseli) -> Resources/UI/Ref3/HaritaYuvarlak.png
Sadece yuvarlak kısım alınır: halka + N rozeti + yan/alt elmaslar. İçteki örnek harita ve dıştaki bulanık zemin saydam.
Halka ölçüleri görselden: merkez (623, 604), dış yarıçap 546, iç (harita) sınırı ~511.
Çıktı 560x560 (oyunda ~280 px gösterilir, 2x çözünürlük; mipmap + trilinear).
Çalıştırma: uv run --with pillow --with numpy Tools/ui_harita_yuvarlak.py
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(__file__)
SRC = os.path.join(ROOT, "ui_harita_yuvarlak.jpg")
OUT = os.path.join(ROOT, "..", "Assets", "_Project", "Resources", "UI", "Ref3", "HaritaYuvarlak.png")

CX, CY, R_OUT, R_IN = 623.0, 604.0, 546.0, 511.0
HALF = 590            # kare kırpma yarı boyu
SIZE = 560            # çıktı

BADGES = [
    [(625.5, 12), (548, 91), (625.5, 179), (703, 91)],                      # N
    [(81.5, 574), (43, 610), (81.5, 645), (117, 610)],                      # sol
    [(1170, 575), (1135, 611.5), (1170, 646), (1205, 611.5)],               # sağ
    [(626, 1066), (613, 1121), (591, 1135), (611, 1151), (626, 1187),       # alt yıldız
     (641, 1151), (661, 1135), (639, 1121)],
]


def main():
    im = Image.open(SRC).convert("RGB")
    h, w = im.size[1], im.size[0]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.hypot(xx + 0.5 - CX, yy + 0.5 - CY)
    ring = np.clip((d - (R_IN - 2)) / 4, 0, 1) * np.clip((R_OUT + 1 - d) / 3, 0, 1)

    # rozetler: 4x örneklemeyle kenar yumuşatılmış çokgen
    k = 4
    big = Image.new("L", (w * k, h * k), 0)
    dr = ImageDraw.Draw(big)
    for poly in BADGES:
        dr.polygon([(x * k, y * k) for x, y in poly], fill=255)
    badge = np.asarray(big.resize((w, h), Image.LANCZOS), np.float32) / 255

    alpha = np.maximum(ring, badge)
    rgba = np.dstack([np.asarray(im), (alpha * 255).astype(np.uint8)])
    out = Image.fromarray(rgba, "RGBA").crop((int(CX - HALF), int(CY - HALF), int(CX + HALF), int(CY + HALF)))
    # saydam piksellerin rengi kenara yakın olsun (küçültmede koyu/açık hale çıkmasın): premultiply ile küçült
    arr = np.asarray(out, np.float32) / 255
    pm = arr.copy(); pm[..., :3] *= pm[..., 3:4]
    small = np.asarray(Image.fromarray((pm * 255).astype(np.uint8), "RGBA").resize((SIZE, SIZE), Image.LANCZOS), np.float32) / 255
    a = small[..., 3:4]
    rgb = np.where(a > 0.003, small[..., :3] / np.maximum(a, 1e-4), 0)
    res = np.dstack([np.clip(rgb, 0, 1), a]) * 255
    Image.fromarray(res.astype(np.uint8), "RGBA").save(OUT)
    s = SIZE / (2 * HALF)
    print("HaritaYuvarlak", SIZE, "iç yarıçap", R_IN * s, "dış", R_OUT * s, "ölçek", s)

    # kontrol görseli (magenta zemin)
    chk = Image.new("RGBA", (SIZE, SIZE), (255, 0, 255, 255))
    chk.alpha_composite(Image.open(OUT))
    chk.save(os.path.join(ROOT, "screens", "harita_yuvarlak_kontrol.png"))


if __name__ == "__main__":
    main()
