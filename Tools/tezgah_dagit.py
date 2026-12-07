"""Tezgâhları (saklama/arama noktaları) sokaklara eşit aralıkla dağıtır.
Girdi: Tools/spots.txt (GrandBazaar/World/Tezgâhları Dağıt/1 Dışa Aktar). Çıktı: Data/Tezgahlar.json ve Tools/tezgah_dagilim.png
Her bölgeye yürünebilir alanı kadar pay düşer. Yürüme mesafesine göre kümelenir (k-medoid), birbirine yakın seçimler cezalıdır.
Araba yolunu daraltan, satıcıya, dilenciye ya da doğma noktasına yakın dükkânlar seçilmez."""
import collections, json, math, random
import numpy as np
from PIL import Image, ImageDraw
TOTAL, MIN_GAP, CART = 45, 16.0, 1.3
S, N, O = [], {}, []
for l in open('Tools/spots.txt', encoding='utf-8-sig').read().splitlines():
    f = l.split(';')
    if f[0] == 'S':
        S.append(dict(name=f[1], zone={'Inner': 0, 'Middle': 1, 'Outer': 2}[f[2]], on=f[3] == '1', p=np.array([float(f[4]), float(f[5])]),
                      f=np.array([float(f[6]), float(f[7])]), w=float(f[8]), open=float(f[9]), tw=float(f[10]), td=float(f[11]), tz=float(f[13]), clear=f[14] == '1'))
    elif f[0] == 'N':
        if f[3] != '-1': N[(int(f[1]), int(f[2]))] = int(f[3])
    else: O.append((f[0], np.array([float(f[2]), float(f[3])])))
R = np.array(json.load(open('Assets/_Project/Data/CartRoute.json'))['points']).reshape(-1, 3)[:, [0, 2]]
cells = list(N); idx = {c: i for i, c in enumerate(cells)}; zone = np.array([N[c] for c in cells]); P = np.array(cells, float)

def why(s):
    td = s['td'] or 0.6; tz = s['tz'] or 0.46; half = (s['tw'] or min(max(s['w'] - .8, 1), 3.2)) / 2
    side = np.array([s['f'][1], -s['f'][0]]); front = tz + td / 2
    s['clear'] = min(np.hypot(*(R - (s['p'] + s['f'] * front + side * t)).T).min() for t in np.linspace(-half, half, 7))
    ok = OK[s['name']]
    if not ok: return 'önü dolu'
    if s['w'] < 2.2: return 'dar cephe'
    if s['open'] - front < 2.6: return 'dar sokak'
    if s['clear'] < CART: return 'araba'
    stand = s['p'] + s['f'] * (front + .6)
    for k, q in O:
        if np.hypot(*(q - stand)) < {'V': 6, 'B': 6, 'P': 2.0}[k]: return {'V': 'satıcı', 'B': 'dilenci', 'P': 'doğma'}[k]
OK = {s['name']: s['clear'] for s in S}
for s in S: s['why'] = why(s)
print('elenen', collections.Counter(s['why'] for s in S), '| şimdikilerden elenen', collections.Counter(s['why'] for s in S if s['on']))
C = [s for s in S if s['why'] is None]
print('şimdiki tezgâhların araba yoluna en yakını', sorted(round(s['clear'], 2) for s in S if s['on'])[:5])

def field(s):
    st = s['p'] + s['f'] * 2
    a = idx[min(cells, key=lambda c: (c[0] - st[0]) ** 2 + (c[1] - st[1]) ** 2)]
    import heapq
    D = np.full(len(cells), 1e3); D[a] = 0; H = [(0, a)]
    while H:
        d, u = heapq.heappop(H)
        if d > D[u]: continue
        x, z = cells[u]
        for dx in (-1, 0, 1):
            for dz in (-1, 0, 1):
                v = idx.get((x + dx, z + dz))
                if v is None: continue
                n = d + math.hypot(dx, dz)
                if n < D[v] - 1e-9: D[v] = n; heapq.heappush(H, (n, v))
    return D
F = np.array([field(s) for s in C]); XY = np.array([s['p'] for s in C]); CZ = np.array([s['zone'] for s in C])
E = np.hypot(XY[:, None, 0] - XY[None, :, 0], XY[:, None, 1] - XY[None, :, 1])
area = np.bincount(zone, minlength=3); want = [round(TOTAL * a / area.sum()) for a in area]; want[2] += TOTAL - sum(want)
want = [min(w, int((CZ == z).sum())) for z, w in enumerate(want)]
print('alan', area, 'pay', want, 'aday', np.bincount(CZ, minlength=3))
PEN = np.clip(MIN_GAP - E, 0, None) ** 2 * 60; np.fill_diagonal(PEN, 0)
def cost(sel): return (np.minimum(F[sel].min(0), 60) ** 2).sum() + PEN[np.ix_(sel, sel)].sum() / 2
best = None; rnd = random.Random(4)
for start in range(6):
    sel = [i for z in range(3) for i in rnd.sample(list(np.where(CZ == z)[0]), want[z])]; c = cost(sel); go = True
    while go:
        go = False
        for k in range(len(sel)):
            for j in np.where(CZ == CZ[sel[k]])[0]:
                if j in sel: continue
                t = sel[:]; t[k] = j; n = cost(t)
                if n < c - 1: sel, c, go = t, n, True
    print('deneme', start, round(c))
    if best is None or c < best[0]: best = (c, sel)
sel = best[1]
def near(p): e = np.hypot(p[:, None, 0] - p[None, :, 0], p[:, None, 1] - p[None, :, 1]); np.fill_diagonal(e, 1e9); return np.sort(e.min(1))
old = np.array([s['p'] for s in S if s['on']]); new = XY[sel]
for n, p in (('önce', old), ('sonra', new)): q = near(p); print(n, 'en yakın komşu: en az %.1f, orta %.1f m' % (q[0], np.median(q)))
names = sorted(C[i]['name'] for i in sel)
print(len(names), 'tezgâh,', sum(C[i]['on'] for i in sel), 'tanesi yerinde; yürüme mesafesi en uzak %.0f, ort %.1f m' % (F[sel].min(0).max(), F[sel].min(0).mean()))
json.dump({'names': names}, open('Assets/_Project/Data/Tezgahlar.json', 'w'), indent=0)
k = 6; W = lambda q: ((q[0] + 98) * k, (70 - q[1]) * k)
im = Image.new('RGB', (190 * k, 145 * k), (25, 22, 20)); d = ImageDraw.Draw(im)
for c in cells: a, b = W(c); d.rectangle((a - 3, b - 3, a + 2, b + 2), fill=[(150, 90, 80), (150, 125, 70), (80, 105, 140)][N[c]])
d.line([W(r) for r in R] + [W(R[0])], fill=(230, 220, 90), width=2)
for s in S: a, b = W(s['p']); d.ellipse((a - 2, b - 2, a + 2, b + 2), fill=(200, 200, 200) if s['why'] is None else (200, 60, 50))
for i in sel: a, b = W(XY[i]); d.ellipse((a - 8, b - 8, a + 8, b + 8), fill=(60, 220, 80), outline=(0, 0, 0))
for t, q in O:
    if t != 'P': a, b = W(q); d.rectangle((a - 5, b - 5, a + 5, b + 5), fill=(255, 255, 255) if t == 'V' else (180, 120, 255))
im.save('Tools/tezgah_dagilim.png')
