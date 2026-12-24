# Jednorazová úprava mapy: pri Hlavnej ceste zarovná plochu pre benzínku, odstráni z nej stromy a zapíše prekážky, miesto na mape a dosah stojana.
# Budovu pridáva do Modely/svet.blend skript nastroje/blender/doplnky.py. Použitie: python nastroje/benzinka.py
import json, math, os, struct, sys, zlib
import numpy as np

R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Dolina', 'Resources')
S, POL = 2049, 1024
cita = lambda f: json.load(open(os.path.join(R, f), encoding='utf8'))
mapa, stavby = cita('mapa.json'), cita('stavby.json')
if stavby.get('pumpy'):
    sys.exit('benzínka už na mape je')
cesta = np.array(next(c for c in mapa['cesty'] if c['nazov'] == 'Hlavná cesta')['p']).reshape(-1, 3)
I, OD_OSI = 146, 14.5
t = cesta[I + 1, :2] - cesta[I - 1, :2]
t /= np.hypot(*t)
nn = np.array([-t[1], t[0]])
stred = cesta[I, :2] + nn * OD_OSI

d = np.frombuffer(zlib.decompress(open(os.path.join(R, 'teren.bytes'), 'rb').read(), -15), np.uint8)
n = S * S
v = np.cumsum((d[:n].astype(np.uint16) | (d[n:2 * n].astype(np.uint16) << 8)).reshape(S, S), axis=1, dtype=np.uint16)
K = [np.cumsum(d[k * n:(k + 1) * n].reshape(S, S), axis=1, dtype=np.uint8) for k in range(2, 8)]  # slnko, les, blato, cesta, skala, os
Z, X = np.mgrid[0:S, 0:S].astype(float) - POL
u, w = (X - stred[0]) * t[0] + (Z - stred[1]) * t[1], (X - stred[0]) * nn[0] + (Z - stred[1]) * nn[1]
hl = lambda a: (lambda q: q * q * (3 - 2 * q))(np.clip(a, 0, 1))
H = mapa['y0'] + v / 256
blizko = cesta[(np.hypot(*(cesta[:, :2] - stred).T) < 26)]
y = float(np.median(H[(abs(u) < 14) & (w > -OD_OSI + 3) & (w < -OD_OSI + 5)]))
mimo = np.maximum(np.maximum(abs(u) - 16, w - 11), 0)  # vzdialenosť od plochy
kraj = hl((w + OD_OSI - 3.2) / 4.5)  # pri ceste sa napojí na jej výšku
a = hl(1 - mimo / 9) * kraj
plocha = (a > 0) & (w > -OD_OSI)
H2 = np.where(plocha, H + (y - H) * a, H)
v2 = np.where(plocha, np.round((H2 - mapa['y0']) * 256).clip(0, 65535), v).astype(np.uint16)
b = hl(1 - np.maximum(np.maximum(abs(u) - 15, w - 10), 0) / 4) * (w > -OD_OSI + 2.2)
meso = lambda k, na, sila: np.where(b > 0, np.round(k + (na - k.astype(float)) * b * sila), k).clip(0, 255).astype(np.uint8)
K[0], K[1], K[2], K[3] = meso(K[0], 235, .9), meso(K[1], 0, 1), meso(K[2], 6, 1), meso(K[3], 235, 1)
K[5] = np.where((b > 0) & (w > -OD_OSI + 4.2), 255, K[5]).astype(np.uint8)  # ďaleko od osi, aby tu neboli koľaje
print('výška plochy', round(y, 2), 'najväčší zásyp a výkop', round(float((H2 - H).max()), 2), round(float((H2 - H).min()), 2))
dv = np.diff(v2, axis=1, prepend=np.zeros((S, 1), np.uint16)).astype(np.uint16)
von = [(dv & 255).astype(np.uint8), (dv >> 8).astype(np.uint8)] + [np.diff(k, axis=1, prepend=np.zeros((S, 1), np.uint8)).astype(np.uint8) for k in K]
z = zlib.compressobj(9, zlib.DEFLATED, -15)
open(os.path.join(R, 'teren.bytes'), 'wb').write(z.compress(b''.join(x.tobytes() for x in von)) + z.flush())

s = open(os.path.join(R, 'stromy.bytes'), 'rb').read()
N = struct.unpack('<i', s[:4])[0]
T = np.frombuffer(s, np.dtype([('p', '<f4', 3), ('h', 'u1'), ('d', 'u1'), ('s', 'u1'), ('r', 'u1')]), N, 1028).copy()
pocty = np.frombuffer(s, '<i4', 256, 4)
stvorec = np.repeat(np.arange(256), pocty)
tu, tw = (T['p'][:, 0] - stred[0]) * t[0] + (T['p'][:, 2] - stred[1]) * t[1], (T['p'][:, 0] - stred[0]) * nn[0] + (T['p'][:, 2] - stred[1]) * nn[1]
nechaj = ~((abs(tu) < 19) & (tw > -OD_OSI) & (tw < 13.5))
ix = lambda p: (np.round(p + POL).astype(int)).clip(0, S - 1)
kde = (ix(T['p'][:, 2]), ix(T['p'][:, 0]))
T['p'][:, 1] += (H2 - H)[kde]  # stromy na svahu okolo plochy ostanú na zemi
print('odstránených rastlín', int((~nechaj).sum()))
open(os.path.join(R, 'stromy.bytes'), 'wb').write(struct.pack('<i', int(nechaj.sum())) + np.bincount(stvorec[nechaj], minlength=256).astype('<i4').tobytes() + T[nechaj].tobytes())

ry = math.atan2(-t[1], t[0])


def pevne(pu, pw, hu, hy, hw, y0=0.):
    p = stred + t * pu + nn * pw
    stavby['pevne'].append({'p': [round(float(p[0]), 5), round(y + y0 + hy, 5), round(float(p[1]), 5)], 'h': [hu, hy, hw], 'ry': round(ry, 5), 'zvuk': 4})


pevne(0, -2, 4.9, .09, .62)  # ostrovček, stĺpy, stojany, budova, totem
for q in (-1, 1):
    pevne(q * 4.2, -2, .16, 2.3, .16), pevne(q * 1.5, -2, .42, .95, .27, .18)
pevne(0, 7.4, 3.6, 1.6, 1.9)
pevne(-12.5, -7, .32, 3.2, .3)
stavby['pumpy'] = [{'x': round(float((stred - nn * 2)[0]), 3), 'z': round(float((stred - nn * 2)[1]), 3), 'r': 9}]
stavby['benzinka'] = {'x': round(float(stred[0]), 4), 'y': round(y, 4), 'z': round(float(stred[1]), 4), 'ry': round(ry, 6)}
mapa['miesta'].append({'id': 'pump', 'nazov': 'Benzínka', 'x': round(float(stred[0]), 2), 'z': round(float(stred[1]), 2), 'y': y, 'r': 18})
for f, o in (('mapa.json', mapa), ('stavby.json', stavby)):
    json.dump(o, open(os.path.join(R, f), 'w', encoding='utf8'), ensure_ascii=False, separators=(',', ':'))
print('benzínka', stavby['benzinka'], stavby['pumpy'])
