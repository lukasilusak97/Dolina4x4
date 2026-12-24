# Jednorazová úprava mapy: obchod na benzínke má steny, podlahu a dvere, ktorými sa dá prejsť. Model staval nastroje/blender/servis.py.
# Použitie: python nastroje/obchod.py
import json, math, os, sys

F = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Dolina', 'Resources', 'stavby.json')
d = json.load(open(F, encoding='utf8'))
b = d['benzinka']
c, s = math.cos(b['ry']), math.sin(b['ry'])
svet = lambda x, z: (round(b['x'] + c * x + s * z, 4), round(b['z'] - s * x + c * z, 4))
bx, bz = svet(0, 7.4)
stara = [p for p in d['pevne'] if abs(p['p'][0] - bx) + abs(p['p'][2] - bz) < .1 and p['h'][0] > 3]
if not stara:
    sys.exit('obchod už v súbore je')
d['pevne'].remove(stara[0])
for x0, x1, y0, y1, z0, z1 in (
        (-3.6, -.5, -.3, 3.05, 5.48, 5.62), (.8, 3.6, -.3, 3.05, 5.48, 5.62), (-3.6, 3.6, -.3, 3.05, 9.2, 9.32), (-3.62, -3.5, -.3, 3.05, 5.48, 9.32), (3.5, 3.62, -.3, 3.05, 5.48, 9.32),
        (-3.5, 1.05, .12, 2.15, 8.72, 9.2), (-3.5, -3.06, .12, 1.95, 6.0, 8.4), (1.7, 3.5, .12, 1.07, 7.3, 8.0), (2.93, 3.5, .12, 2.05, 5.6, 7.02), (.98, 1.32, .12, .75, 5.78, 6.12),
        (2.0, 3.3, -.1, .98, 4.66, 5.3)):
    x, z = svet((x0 + x1) / 2, (z0 + z1) / 2)
    d['pevne'].append({'p': [x, round(b['y'] + (y0 + y1) / 2, 5), z], 'h': [round((x1 - x0) / 2, 4), round((y1 - y0) / 2, 4), round((z1 - z0) / 2, 4)], 'ry': b['ry'], 'zvuk': 4})
x, z = svet(0, 7.4)
d['mosty'].append({'x': x, 'z': z, 'y': round(b['y'] + .12, 5), 'dx': round(c, 6), 'dz': round(-s, 6), 'hl': 3.75, 'hw': 2.05})
json.dump(d, open(F, 'w', encoding='utf8'), ensure_ascii=False, separators=(',', ':'))
print('obchod zapísaný')
