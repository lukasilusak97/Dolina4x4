# Zloží povrchy áut a stavieb z CC0 materiálov (ambientCG, Poly Haven) do dvoch obrázkov s 13 vrstvami vedľa seba:
#   laky.png   farba; vrstvy 0 až 8 násobia farbu vrcholu, 9 až 11 (hrdza, blato, guma) majú vlastnú
#   lakyn.png  R, G normála (OpenGL), B drsnosť
# Použitie: python -I nastroje/materialy.py <priečinok s textúrami> <koreň projektu>
import sys
import numpy as np
from PIL import Image

ZDROJ, KOREN, N = sys.argv[1], sys.argv[2], 1024


def rgb(f):
    return np.asarray(Image.open(f).convert('RGB').resize((N, N), Image.LANCZOS), np.float32) / 255


def ac(a, m):
    return rgb(f'{ZDROJ}/ambientcg/{a}/{a}_2K-JPG_{m}.jpg')


def ph(a, m):
    return rgb(f'{ZDROJ}/polyhaven/{a}/{a}_{m}.jpg')


def jas(c):
    return c @ np.float32([.3, .59, .11])


def sivy(c, sila, stred):  # kresba bez vlastného odtieňa: stred je priemerný jas
    j = jas(c)
    return np.repeat(np.clip(stred * (1 + (j / j.mean() - 1) * sila), 0, 1)[..., None], 3, 2)


def hladko(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def norm(c, sila=1.):
    n = c[..., :2] * 2 - 1
    n = (n - n.mean((0, 1))) * sila
    return np.clip(n * .5 + .5, 0, 1)


def zvysky(h, sila):  # normála z kresby, okraje nadväzujú
    dx, dy = (np.roll(h, 1, 1) - np.roll(h, -1, 1)) * sila, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * sila
    d = np.sqrt(dx * dx + dy * dy + 1)
    return np.stack([dx / d, dy / d], -1) * .5 + .5


def drs(r, stred, sila=1.):
    return np.clip(stred + (r - r.mean()) * sila, .05, 1)


stare = np.asarray(Image.open(f'{KOREN}/nastroje/laky-kresba.png').convert('RGB'), np.float32) / 255


def kresba(i):
    s = stare.shape[0]
    return np.asarray(Image.fromarray((stare[:, i * s:(i + 1) * s] * 255).astype(np.uint8)).resize((N, N), Image.BICUBIC), np.float32) / 255


V = []
# 0 lak: odreniny a jemné zvlnenie plechu
V.append((sivy(ph('green_metal_rust', 'Diffuse'), .55, .9), norm(ph('green_metal_rust', 'nor_gl'), 1.2), drs(ph('green_metal_rust', 'arm')[..., 1], .42)))
# 1 plast
V.append((sivy(ac('Plastic010', 'Color'), 1.5, .88), norm(ac('Leather037', 'NormalGL'), 1.6), drs(ac('Plastic010', 'Roughness')[..., 0], .62)))
# 2 plát a rám: tmavý náter, miestami prehrdzavený
h = hladko(.50, .58, jas(ac('Rust009', 'Color')) * .6 + (1 - jas(ph('rusty_metal_02', 'Diffuse'))) * .55)[..., None]
V.append((np.float32([.17, .18, .19]) * sivy(ac('Metal046A', 'Color'), 1.5, 1.) * (1 - h) + ph('rust_coarse_01', 'Diffuse') * .85 * h, norm(ac('Rust009', 'NormalGL'), .9), drs(ac('Metal046A', 'Roughness')[..., 0], .52) * (1 - h[..., 0]) + .88 * h[..., 0]))
# 3 odliatok: zrnitý povrch
V.append((sivy(ac('Metal046A', 'Color'), 1.6, .82), norm(ac('Rubber004', 'NormalGL'), 1.8), drs(ac('Metal046A', 'Roughness')[..., 0], .6)))
# 4 kov
V.append((sivy(ac('Metal046A', 'Color'), .9, .9), norm(ac('Metal046A', 'NormalGL'), 1.3), drs(ac('Metal046A', 'Roughness')[..., 0], .36, 1.3)))
# 5 látka
V.append((sivy(kresba(5), .35, .85), norm(ac('Fabric083', 'NormalGL'), 1.3), drs(ac('Fabric083', 'Roughness')[..., 0], .88)))
# 6 sklo svetla, 7 chladič: pôvodná kresba, normála z nej
V.append((kresba(6), zvysky(jas(kresba(6)), 3.), np.full((N, N), .14, np.float32)))
V.append((kresba(7), zvysky(jas(kresba(7)), 2.5), np.full((N, N), .5, np.float32)))
# 8 ryhovaný plech
V.append((sivy(ac('DiamondPlate008C', 'Color'), 1.2, .72), norm(ac('DiamondPlate008C', 'NormalGL'), 1.2), drs(ac('DiamondPlate008C', 'Roughness')[..., 0], .5)))
# 9 hrdza, 10 blato, 11 guma
V.append((np.clip(ac('Rust009', 'Color') * np.float32([.72, .70, .75]), 0, 1), norm(ac('Rust009', 'NormalGL'), 1.3), drs(ac('Rust009', 'Roughness')[..., 0], .86)))
V.append((ph('brown_mud_03', 'Diffuse') * (.45 + .55 * ph('brown_mud_03', 'arm')[..., :1]), norm(ph('brown_mud_03', 'nor_gl')), drs(ph('brown_mud_03', 'arm')[..., 1], .8)))
V.append((sivy(ac('Rubber004', 'Color'), .8, .85), norm(ac('Rubber004', 'NormalGL'), 1.2), drs(ac('Rubber004', 'Roughness')[..., 0], .82)))

# 12 drevo: 13 dosiek na 1,872 m, posunuté tak, aby kresba sadla na dosky korby (škára vo výške 1,271 m)
def dosky(c):
    return np.roll(c, -27, 0)


V.append((np.clip(dosky(ph('weathered_brown_planks', 'Diffuse')) * 1.9, 0, 1), dosky(norm(ph('weathered_brown_planks', 'nor_gl'), 1.4)), dosky(drs(ph('weathered_brown_planks', 'arm')[..., 1], .82))))

A, B = np.zeros((N, N * len(V), 3), np.uint8), np.zeros((N, N * len(V), 3), np.uint8)
for i, (c, n, r) in enumerate(V):
    y, x = 0, i * N
    A[y:y + N, x:x + N] = np.round(np.clip(c, 0, 1) * 255)
    B[y:y + N, x:x + N] = np.round(np.dstack([n, r]) * 255)
Image.fromarray(A).save(f'{KOREN}/Assets/Dolina/Textury/laky.png')
Image.fromarray(B).save(f'{KOREN}/Assets/Dolina/Textury/lakyn.png')
print('vrstiev', len(V))
