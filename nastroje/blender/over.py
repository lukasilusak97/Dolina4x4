# Porovná vývoz z Blenderu s tým, čo prišlo z webovej verzie: rozmery, plochu povrchu a priemernú farbu. Použitie: python nastroje/blender/over.py
import json, os
import numpy as np

KOREN = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
VRCHOL = np.dtype([('p', '<f4', 3), ('n', 'i1', 4), ('c', 'u1', 4), ('d', 'u1', 4), ('uv', '<f4', 2)])


def miery(f):
    d = open(f, 'rb').read()
    n = int.from_bytes(d[:4], 'little')
    h = json.loads(d[4:4 + n])
    v = np.frombuffer(d, VRCHOL, h['vrcholov'], 4 + n)
    t = np.frombuffer(d, '<u4', h['indexov'], 4 + n + h['vrcholov'] * 32)
    o = []
    for s in h['siete']:
        q, i = v[s['v0']:s['v0'] + s['nv']], t[s['i0']:s['i0'] + s['ni']].reshape(-1, 3)
        a, b, c = (q['p'][i[:, k]].astype(float) for k in range(3))
        x = np.cross(b - a, c - a)
        S = np.linalg.norm(x, axis=1) / 2
        w = np.repeat(S, 3) / max(S.sum() * 3, 1e-12)
        k = i.ravel()
        smer = np.sum(x * q['n'][i[:, 0], :3].astype(float), axis=1)
        o.append(np.concatenate([q['p'].min(0), q['p'].max(0), [S.sum(), (S * (smer > 0)).sum() / max(S.sum(), 1e-12)], (q['c'][k, :3] * w[:, None]).sum(0) / 255, (q['d'][k] * w[:, None]).sum(0) / 255, (q['uv'][k] * w[:, None]).sum(0)]))
    return np.array(sorted(map(tuple, np.round(o, 3)))), h


zle = 0
for a, b in [('priroda', 'priroda'), ('stavby', 'stavby')] + [('vozidla/' + x, x) for x in ('4x4', '6x6g', '6x6', '8x8')]:
    (A, ha), (B, hb) = miery(os.path.join(KOREN, 'nastroje/prenos/von', a + '.bytes')), miery(os.path.join(KOREN, 'Assets/Dolina/Modely', b + '.dmodel'))
    if A.shape != B.shape:
        print(b, 'iný počet sietí', A.shape, B.shape)
        zle = 1
        continue
    # každá sieť sa spáruje s najpodobnejšou
    r = max(np.abs(B - x).max(1).min() for x in A)
    print(f"{b}: najväčší rozdiel {r:.4f}, plôch otočených von {A[:, 7].min():.2f}/{B[:, 7].min():.2f}, trojuholníkov {ha['indexov'] // 3} -> {hb['indexov'] // 3}")
    zle |= r > .02
raise SystemExit(int(zle))
