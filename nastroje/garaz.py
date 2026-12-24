# Jednorazová úprava mapy: do stavby.json zapíše garáž s rampou, jej podlahu a prekážky z dielne, ktorú postavil nastroje/blender/chodec.py.
# Použitie: python nastroje/garaz.py
import json, math, os, sys

F = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Dolina', 'Resources', 'stavby.json')
d = json.load(open(F, encoding='utf8'))
if d.get('garaz'):
    sys.exit('garáž už v súbore je')
X, Y, Z, RY = -702, 58.53115, 652, 2.35619
c, s = math.cos(RY), math.sin(RY)
svet = lambda x, z: (round(X + c * x + s * z, 4), round(Z - s * x + c * z, 4))


def kvader(x0, x1, y0, y1, z0, z1, zvuk=4):
    x, z = svet((x0 + x1) / 2, (z0 + z1) / 2)
    d['pevne'].append({'p': [x, round(Y + (y0 + y1) / 2, 5), z], 'h': [round((x1 - x0) / 2, 4), round((y1 - y0) / 2, 4), round((z1 - z0) / 2, 4)], 'ry': RY, 'zvuk': zvuk})


for q in (-1, 1):  # stĺpy brány
    kvader(6.85, 7.15, 0, 4.4, q * 4.6 - .15, q * 4.6 + .15, 2)
kvader(5.33, 5.62, 0, 1.32, -3.16, -2.86)  # ovládací stĺpik
kvader(-2.95, -1.65, 0, 1.09, -4.88, -4.20)  # skrinka s náradím
kvader(-1.33, 1.53, 0, 2.3, 4.33, 4.87)  # regál
kvader(-6.7, -5.7, 0, 1.25, -3.1, -2.1)  # pneumatiky
kvader(2.7, 3.94, 0, 1.22, 3.95, 4.65)  # motor na stojane
kvader(-6.1, -3.1, 0, 1.02, -4.6, -3.85, 2)  # stôl
kvader(-6.4, -5.2, 0, 1.2, 3.0, 4.2, 2)  # debna
kvader(-3.3, -2.7, 0, 1.0, 3.7, 4.3)  # sud
x, z = svet(.4, 0)
d['mosty'].append({'x': x, 'z': z, 'y': round(Y + .1, 5), 'dx': round(c, 6), 'dz': round(-s, 6), 'hl': 7.5, 'hw': 5.3})
d['garaz'] = {'x': X, 'y': Y, 'z': Z, 'ry': RY}
json.dump(d, open(F, 'w', encoding='utf8'), ensure_ascii=False, separators=(',', ':'))
print('garáž zapísaná')
