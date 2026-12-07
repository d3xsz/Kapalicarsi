"""
Kullanıcının dükkân içi görsellerinden (Tools/dukkan_ic/<tür>.webp, tam karşıdan, ~3:1) vitrin arkası oda dokuları üretir:
Assets/_Project/Art/Textures/Shops/T_IcMekan_<k>_<v>.png  (k = vitrin türü, v = oda genişliği çeşidi)
Oda en/boy oranları WorldBuilder.RoomHWs / RoomHH ile aynı: 2.2, 3.3, 4.8 / 1.1442 -> 1.92, 2.88, 4.20.
Dar odada yanlardan, geniş odada üstten/alttan kırpılır (görsel bozulmaz, ölçeklenmez).
Çalıştırma: python Tools/dukkan_ic.py
"""
import os

from PIL import Image

ROOT = os.path.dirname(__file__)
OUT = os.path.join(ROOT, "..", "Assets", "_Project", "Art", "Textures", "Shops")
KINDS = {"kuyumcu": 0, "lokumcu": 1, "seramikci": 2, "kumasci": 3, "bakirci": 4}
HH = 1.1442
HWS = [2.2, 3.3, 4.8]
V_CENTER = 0.5   # geniş odada dikey kırpmanın merkezi (görsel yüksekliğine oran)


def main():
    for name, k in KINDS.items():
        src = None
        for ext in (".webp", ".png", ".jpg"):
            p = os.path.join(ROOT, "dukkan_ic", name + ext)
            if os.path.exists(p):
                src = p
                break
        if src is None:
            continue
        im = Image.open(src).convert("RGB")
        W, H = im.size
        for v, hw in enumerate(HWS):
            aspect = hw / HH
            if W / H >= aspect:        # görsel daha geniş: yanlardan kırp
                cw = round(H * aspect)
                box = ((W - cw) // 2, 0, (W - cw) // 2 + cw, H)
            else:                      # görsel daha dar: üst/alttan kırp
                ch = round(W / aspect)
                cy = int(H * V_CENTER)
                y0 = max(0, min(H - ch, cy - ch // 2))
                box = (0, y0, W, y0 + ch)
            out = im.crop(box)
            path = os.path.join(OUT, f"T_IcMekan_{k}_{v}.png")
            out.save(path)
            print(name, v, out.size, "->", os.path.basename(path))


if __name__ == "__main__":
    main()
