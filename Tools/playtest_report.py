"""Playtest raporu: maç kayıtlarından (Playtest/mac_*.csv) ısı haritası ve özet üretir.

Kullanım (proje klasöründe):
    uv run --with pillow --with numpy Tools/playtest_report.py [csv dosyaları veya klasör ...]

Varsayılan girdi: Playtest/ ve Builds/Win/Playtest/ içindeki tüm mac_*.csv dosyaları.
Çıktı: Playtest/rapor/
    - <maç>_isi_arama.png   : arama fazında insan oyuncuların konum ısı haritası + olaylar
    - <maç>_isi_saklama.png : saklama fazı hareketleri + saklanan dükkânlar
    - toplam_isi.png        : tüm maçların arama fazı ısı haritası
    - rapor.md              : maç başına ve toplam metrikler
"""
from __future__ import annotations

import csv
import sys
from collections import Counter, defaultdict
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent.parent
MAP_PNG = ROOT / "Assets/_Project/Art/Map/CarsiHarita.png"
OUT = ROOT / "Playtest/rapor"

# Harita: X -100..100, Z -91.5..91.5 ; 2000x1830 px (0,1 m/px), üst = +Z
X0, X1, Z0, Z1 = -100.0, 100.0, -91.5, 91.5

ZONE_TR = {"Inner": "İç", "Middle": "Orta", "Outer": "Dış", "": "?"}
TEAM_COL = {"A": (40, 110, 230), "B": (230, 120, 30)}


def font(size: int):
    for name in ("arial.ttf", "DejaVuSans.ttf", "segoeui.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default()


def kv(detail: str) -> dict:
    out = {}
    for part in (detail or "").split(";"):
        if "=" in part:
            k, v = part.split("=", 1)
            out[k] = v
    return out


def load(path: Path) -> list[dict]:
    with path.open(encoding="utf-8") as f:
        rows = list(csv.DictReader(f))
    for r in rows:
        r["t"] = float(r["t"] or 0)
        r["x"] = float(r["x"]) if r["x"] else None
        r["z"] = float(r["z"]) if r["z"] else None
        r["bot"] = r["bot"] == "1"
        r["kv"] = kv(r["detail"])
    return rows


def to_px(x: float, z: float, w: int, h: int) -> tuple[float, float]:
    return (x - X0) / (X1 - X0) * w, (Z1 - z) / (Z1 - Z0) * h


def heat_layer(points, size, sigma_px=28) -> Image.Image:
    w, h = size
    grid = np.zeros((h // 4, w // 4), dtype=np.float32)
    for x, z in points:
        px, py = to_px(x, z, w // 4, h // 4)
        ix, iy = int(px), int(py)
        if 0 <= ix < grid.shape[1] and 0 <= iy < grid.shape[0]:
            grid[iy, ix] += 1
    if grid.max() <= 0:
        return Image.new("RGBA", size, (0, 0, 0, 0))
    s = sigma_px / 4
    k = np.exp(-0.5 * (np.arange(-int(3 * s), int(3 * s) + 1) / s) ** 2)
    k /= k.sum()
    a = np.apply_along_axis(lambda v: np.convolve(v, k, mode="same"), 0, grid)
    a = np.apply_along_axis(lambda v: np.convolve(v, k, mode="same"), 1, a)
    a = a / a.max()
    a = np.sqrt(a)  # az ziyaret edilen yerler de görünsün
    # renk: mavi -> yeşil -> sarı -> kırmızı
    r = np.clip(a * 2 - 0.5, 0, 1)
    g = np.clip(1 - np.abs(a - 0.55) * 2.2, 0, 1)
    b = np.clip(1 - a * 2.2, 0, 1)
    # kenar yumuşak sönsün (çekirdek 3 sigma'da kesildiği için köşeli görünmesin)
    alpha = np.clip((a - 0.15) / 0.25, 0, 1) * (0.3 + a * 0.45)
    rgba = np.stack([r, g, b, alpha], axis=-1) * 255
    layer = Image.fromarray(rgba.astype(np.uint8), "RGBA")
    return layer.resize(size, Image.BILINEAR)


def base_map() -> Image.Image:
    img = Image.open(MAP_PNG).convert("RGBA")
    # haritayı biraz soldur, ısı katmanı öne çıksın
    white = Image.new("RGBA", img.size, (255, 255, 255, 255))
    return Image.blend(img, white, 0.35)


def draw_marker(d: ImageDraw.ImageDraw, x, z, size, shape, fill, outline=(0, 0, 0, 255), r=14):
    px, py = to_px(x, z, *size)
    if shape == "circle":
        d.ellipse([px - r, py - r, px + r, py + r], fill=fill, outline=outline, width=3)
    elif shape == "square":
        d.rectangle([px - r, py - r, px + r, py + r], fill=fill, outline=outline, width=3)
    elif shape == "x":
        d.line([px - r, py - r, px + r, py + r], fill=fill, width=6)
        d.line([px - r, py + r, px + r, py - r], fill=fill, width=6)
    elif shape == "star":
        pts = []
        for i in range(10):
            ang = np.pi / 2 + i * np.pi / 5
            rr = r * 1.4 if i % 2 == 0 else r * 0.6
            pts.append((px + rr * np.cos(ang), py - rr * np.sin(ang)))
        d.polygon(pts, fill=fill, outline=outline)
    elif shape == "ring":
        d.ellipse([px - r, py - r, px + r, py + r], outline=fill, width=5)


PANEL = 720


def legend(img: Image.Image, title: str, lines: list[tuple[str, tuple, str]]) -> Image.Image:
    """Açıklamayı haritanın sağına eklenen panele yazar; yeni görseli döndürür."""
    out = Image.new("RGBA", (img.width + PANEL, img.height), (250, 248, 243, 255))
    out.paste(img, (0, 0))
    img = out
    d = ImageDraw.Draw(img)
    f_title, f = font(40), font(28)
    x0 = img.width - PANEL + 30
    d.line([x0 - 30, 0, x0 - 30, img.height], fill=(120, 110, 100, 255), width=3)
    for i, part in enumerate(title.split(" · ")):
        d.text((x0, 40 + i * 52), part, fill=(20, 20, 20, 255), font=f_title)
    y = 170
    for label, col, shape in lines:
        dd = d
        cx, cy = x0 + 20, y + 14
        if shape == "circle":
            dd.ellipse([cx - 12, cy - 12, cx + 12, cy + 12], fill=col, outline=(0, 0, 0, 255), width=2)
        elif shape == "square":
            dd.rectangle([cx - 12, cy - 12, cx + 12, cy + 12], fill=col, outline=(0, 0, 0, 255), width=2)
        elif shape == "x":
            dd.line([cx - 12, cy - 12, cx + 12, cy + 12], fill=col, width=5)
            dd.line([cx - 12, cy + 12, cx + 12, cy - 12], fill=col, width=5)
        elif shape == "star":
            dd.regular_polygon((cx, cy, 15), 5, fill=col, outline=(0, 0, 0, 255))
        elif shape == "ring":
            dd.ellipse([cx - 12, cy - 12, cx + 12, cy + 12], outline=col, width=4)
        d.text((x0 + 52, y - 2), label, fill=(20, 20, 20, 255), font=f)
        y += 50
    return img


def render(rows, phase, title, out_path, events=True):
    img = base_map()
    size = img.size
    pts = [(r["x"], r["z"]) for r in rows
           if r["event"] == "pos" and r["phase"] == phase and not r["bot"] and r["x"] is not None]
    img = Image.alpha_composite(img, heat_layer(pts, size))
    d = ImageDraw.Draw(img)
    lines = [("Isı: insan oyuncuların", (230, 60, 40, 255), "square"),
             ("bulunduğu yerler (sn başına)", (0, 0, 0, 0), "none")]
    if events:
        for r in rows:
            if r["x"] is None:
                continue
            e, k = r["event"], r["kv"]
            team = r["team"] or k.get("team", "")
            col = TEAM_COL.get(team, (120, 120, 120)) + (255,)
            if phase == "Hide" and e in ("hide", "hide_auto"):
                draw_marker(d, r["x"], r["z"], size, "square", col)
            elif phase == "Search" and r["phase"] == "Search":
                if e == "search" and k.get("result") == "found":
                    draw_marker(d, r["x"], r["z"], size, "star", (255, 215, 0, 255), r=18)
                elif e == "search" and k.get("result") == "empty":
                    draw_marker(d, r["x"], r["z"], size, "circle", (200, 200, 200, 255), r=8)
                elif e == "shot":
                    res = k.get("result")
                    c = {"correct": (30, 170, 60, 255), "miss": (110, 110, 110, 255)}.get(res, (220, 30, 30, 255))
                    draw_marker(d, r["x"], r["z"], size, "x", c)
                elif e == "respawn":
                    draw_marker(d, r["x"], r["z"], size, "ring", (150, 40, 200, 255))
        if phase == "Hide":
            lines += [("A takımı sakladığı dükkân", TEAM_COL["A"] + (255,), "square"),
                      ("B takımı sakladığı dükkân", TEAM_COL["B"] + (255,), "square")]
        else:
            lines += [("Eşya bulundu", (255, 215, 0, 255), "star"),
                      ("Boş dükkân arandı", (200, 200, 200, 255), "circle"),
                      ("Doğru vuruş (atıcı yeri)", (30, 170, 60, 255), "x"),
                      ("Yanlış vuruş (atıcı yeri)", (220, 30, 30, 255), "x"),
                      ("Iska", (110, 110, 110, 255), "x"),
                      ("Yeniden doğma (öldüğü/kaldığı yer)", (150, 40, 200, 255), "ring")]
    img = legend(img, title, lines)
    img.convert("RGB").save(out_path, optimize=True)
    return len(pts)


def fmt_t(sec: float | None) -> str:
    if sec is None:
        return "–"
    return f"{int(sec) // 60}:{int(sec) % 60:02d}"


def analyze(name: str, rows: list[dict]) -> tuple[list[str], dict]:
    md = [f"## {name}", ""]
    search_start = next((r["t"] for r in rows if r["event"] == "phase_search"), None)
    end = next((r for r in rows if r["event"] == "match_end"), None)
    endk = end["kv"] if end else {}
    hide_len = search_start
    search_len = (end["t"] - search_start) if end and search_start is not None else None

    humans = {r["pid"]: r["team"] for r in rows if r["event"] == "pos" and not r["bot"]}
    bots = {r["pid"] for r in rows if r["event"] == "pos" and r["bot"]}
    team_count = Counter(humans.values())

    md.append(f"- Oyuncular: {len(humans)} insan (A {team_count.get('A', 0)}, B {team_count.get('B', 0)}), {len(bots)} bot")
    md.append(f"- Saklama fazı süresi: {fmt_t(hide_len)} · Arama fazı süresi: {fmt_t(search_len)}")
    if end:
        win = {"A": "A takımı", "B": "B takımı", "draw": "berabere"}.get(endk.get("winner"), endk.get("winner"))
        md.append(f"- Sonuç: **{win}** · Puan A {endk.get('A')} – B {endk.get('B')} "
                  f"(eşya A {endk.get('foundA')}, B {endk.get('foundB')}; doğru vuruş A {endk.get('hitsA')}, B {endk.get('hitsB')})")
    else:
        md.append("- Sonuç: kayıt maç bitmeden kesilmiş")

    # Saklama
    md += ["", "**Saklama**", ""]
    hides = [r for r in rows if r["event"] in ("hide", "hide_auto")]
    md.append("| Takım | Bölge | Dükkân | Zaman | Nasıl |")
    md.append("|---|---|---|---|---|")
    for r in hides:
        team = r["team"] or r["kv"].get("team", "")
        md.append(f"| {team} | {ZONE_TR.get(r['zone'], r['zone'])} | {r['kv'].get('spot')} | {fmt_t(r['t'])} | "
                  f"{'oyuncu' if r['event'] == 'hide' else 'otomatik (süre bitti)'} |")
    fails = Counter(r["kv"].get("result") for r in rows if r["event"] == "hide_fail")
    if fails:
        md.append("")
        md.append("Reddedilen saklama denemeleri: " + ", ".join(f"{k} {v}" for k, v in fails.items()))
    last_hide = max((r["t"] for r in hides if r["event"] == "hide"), default=None)
    if last_hide is not None and hide_len:
        md.append(f"\nSon eşya saklandığında saklama fazının %{last_hide / hide_len * 100:.0f}'i geçmişti.")

    # Arama
    md += ["", "**Arama**", ""]
    searches = [r for r in rows if r["event"] == "search"]
    found = [r for r in searches if r["kv"].get("result") == "found"]
    empty = [r for r in searches if r["kv"].get("result") == "empty"]
    md.append(f"- Arama denemesi: {len(searches)} (bulunan {len(found)}, boş {len(empty)}, uzak {sum(1 for r in searches if r['kv'].get('result') == 'too_far')})")
    for r in found:
        rel = r["t"] - search_start if search_start is not None else None
        md.append(f"  - {r['team']} takımı {ZONE_TR.get(r['zone'], r['zone'])} bölgedeki eşyayı buldu: arama başladıktan {fmt_t(rel)} sonra ({r['kv'].get('spot')})")
    lost = [r for r in rows if r["event"] == "zone_closed"]
    for r in lost:
        k = r["kv"]
        rel = r["t"] - search_start if search_start is not None else None
        txt = f"- {ZONE_TR.get(k.get('zone'), k.get('zone'))} bölge kapandı ({fmt_t(rel)})"
        gone = [t for t in ("A", "B") if k.get(f"lost{t}") == "1"]
        if gone:
            txt += f": bulunmamış eşya kayboldu ({', '.join(gone)})"
        md.append(txt)

    # Atış
    shots = [r for r in rows if r["event"] == "shot"]
    res = Counter(r["kv"].get("result") for r in shots)
    md += ["", "**Revolver**", ""]
    md.append(f"- Atış: {len(shots)} (doğru {res.get('correct', 0)}, yanlış NPC {res.get('wrong_npc', 0)}, "
              f"takım arkadaşı {res.get('wrong_teammate', 0)}, ıska {res.get('miss', 0)})")
    if shots:
        dists = [float(r["kv"].get("dist", 0)) for r in shots]
        md.append(f"- Ortalama atış mesafesi: {np.mean(dists):.1f} m")
        if res.get("correct", 0) + res.get("wrong_npc", 0) + res.get("wrong_teammate", 0):
            acc = res.get("correct", 0) / (res.get("correct", 0) + res.get("wrong_npc", 0) + res.get("wrong_teammate", 0))
            md.append(f"- Doğru kişiyi vurma oranı: %{acc * 100:.0f}")
    resp = Counter(r["kv"].get("reason") for r in rows if r["event"] == "respawn")
    md.append(f"- Yeniden doğma: vurularak {resp.get('shot', 0)}, kapanan bölgede kalarak {resp.get('zone_closed', 0)}")

    # Hareket / bölge kullanımı
    md += ["", "**Arama fazında bölge kullanımı (insan oyuncular, zamanın yüzdesi)**", ""]
    pos = [r for r in rows if r["event"] == "pos" and r["phase"] == "Search" and not r["bot"]]
    zc = Counter(r["zone"] for r in pos)
    tot = sum(zc.values()) or 1
    md.append(" · ".join(f"{ZONE_TR.get(z, z)} %{zc.get(z, 0) / tot * 100:.0f}" for z in ("Inner", "Middle", "Outer")))
    # kişi başı yürünen yol (ışınlanmalar hariç: 1 sn'de 6 m'den fazla sıçrama sayılmaz)
    path = defaultdict(float)
    last = {}
    for r in pos:
        p = (r["x"], r["z"])
        if r["pid"] in last:
            dx = np.hypot(p[0] - last[r["pid"]][0], p[1] - last[r["pid"]][1])
            if dx < 6:
                path[r["pid"]] += dx
        last[r["pid"]] = p
    if path and search_len:
        avg = np.mean(list(path.values()))
        md.append(f"\nOrtalama yürünen yol: {avg:.0f} m (ortalama hız {avg / search_len:.2f} m/s; NPC 1,4 m/s yürür, "
                  f"bundan çok yüksekse oyuncular koşarak kendini ele veriyor olabilir)")

    stats = {"found": len(found), "searches": len(searches), "shots": res, "zones": zc,
             "search_len": search_len, "winner": endk.get("winner")}
    return md, stats


def main(argv: list[str]):
    inputs = [Path(a) for a in argv] or [ROOT / "Playtest", ROOT / "Builds/Win/Playtest"]
    files: list[Path] = []
    for p in inputs:
        if p.is_dir():
            files += sorted(p.glob("mac_*.csv"))
        elif p.exists():
            files.append(p)
    if not files:
        print("Maç kaydı bulunamadı (Playtest/mac_*.csv).")
        return 1
    OUT.mkdir(parents=True, exist_ok=True)

    md = ["# Playtest raporu", "", f"Maç sayısı: {len(files)}", ""]
    all_rows = []
    winners = Counter()
    for f in files:
        rows = load(f)
        all_rows += rows
        name = f.stem
        part, st = analyze(name, rows)
        winners[st["winner"]] += 1
        n1 = render(rows, "Search", f"{name} · Arama fazı", OUT / f"{name}_isi_arama.png")
        render(rows, "Hide", f"{name} · Saklama fazı", OUT / f"{name}_isi_saklama.png")
        md += part
        md += ["", f"![Arama]({name}_isi_arama.png)", f"![Saklama]({name}_isi_saklama.png)", ""]
        print(f"{f.name}: {len(rows)} satır, arama ısı noktası {n1}")

    if len(files) > 1:
        render(all_rows, "Search", f"Tüm maçlar ({len(files)}) · Arama", OUT / "toplam_isi.png", events=False)
        md.insert(4, "Kazananlar: " + ", ".join(f"{k} {v}" for k, v in winners.items()) + "\n\n![Toplam](toplam_isi.png)\n")

    (OUT / "rapor.md").write_text("\n".join(md), encoding="utf-8")
    print(f"Rapor: {OUT / 'rapor.md'}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
