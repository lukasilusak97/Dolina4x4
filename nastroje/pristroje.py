# Nakreslí Assets/Dolina/Textury/pristroje.png: ciferníky budíkov, kontrolky a štítky palubných dosiek. Mriežka 4 x 4 polia po 256 bodov, spodný riadok sú kontrolky po 128.
# Stupnice musia sedieť s Kreslenie/Pristroje.cs: veľký budík od -135 do 135 stupňov, malý od -90 do 90. Použitie: python nastroje/pristroje.py
import math, os
from PIL import Image, ImageDraw, ImageFont

KOREN = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
Z = 4  # kreslí sa väčšie a zmenší, aby boli čiary hladké
P = 256 * Z
W = Image.new('RGB', (1024, 1024), '#101213')
F = lambda v: ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', int(v * Z))
BIELA, CERVENA, ZELENA = '#e9e6d8', '#d8331f', '#3fae5a'


def cifernik(i, od, do, hlavne, vedlajsie, popis, nazov, rozsah, cervene=None, zelene=None, velky=True, znak=None):
    o = Image.new('RGB', (P, P), '#0c0e0f')
    d = ImageDraw.Draw(o)
    s, R = P / 2, P / 2 * .93
    uhol = lambda h: math.radians(-rozsah + 2 * rozsah * (h - od) / (do - od))
    bod = lambda h, r: (s + math.sin(uhol(h)) * R * r, s - math.cos(uhol(h)) * R * r)

    def obluk(a, b, farba):
        n = [a + (b - a) * k / 40 for k in range(41)]
        d.polygon([bod(h, .99) for h in n] + [bod(h, .90) for h in reversed(n)], fill=farba)
    if zelene:
        obluk(*zelene, ZELENA)
    if cervene:
        for c in (cervene if isinstance(cervene, list) else [cervene]):
            obluk(*c, CERVENA)
    n = round((do - od) / vedlajsie)
    for k in range(n + 1):
        h = od + k * vedlajsie
        hl = abs(h / hlavne - round(h / hlavne)) < 1e-6 or abs((h - od) / hlavne - round((h - od) / hlavne)) < 1e-6
        d.line([bod(h, .97), bod(h, .80 if hl else .88)], fill=BIELA, width=int((3.4 if hl else 1.8) * Z * (1 if velky else 1.6)))
    for h, t in popis:
        x, y = bod(h, .62 if velky else .56)
        d.text((x, y), t, font=F(25 if velky else 36), fill=BIELA, anchor='mm')
    if znak:
        z = Image.open(os.path.join(KOREN, 'Assets/Dolina/Resources/ikony', znak + '.png')).convert('RGBA').resize((int(62 * Z),) * 2, Image.LANCZOS)
        o.paste(Image.new('RGB', z.size, BIELA), (int(s - 31 * Z), int(s + 28 * Z)), z.split()[3])
    d.text((s, s + (62 if velky else 104) * Z), nazov, font=F(17 if velky else 24), fill='#b9b6a8', anchor='mm')
    W.paste(o.resize((256, 256), Image.LANCZOS), (i % 4 * 256, i // 4 * 256))


r = lambda a, b, k: [(h, str(h)) for h in range(a, b + 1, k)]
cifernik(0, 0, 100, 20, 5, r(0, 100, 20), 'km/h', 135)
cifernik(1, 0, 30, 5, 1, r(0, 30, 5), 'x100', 135, cervene=(26, 30))
cifernik(2, 0, 100, 10, 5, r(0, 100, 20), 'km/h', 135)
cifernik(3, 0, 30, 5, 1, r(0, 30, 5), 'x100', 135, cervene=(21, 30), zelene=(10, 16))
cifernik(4, 0, 4, 2, 1, [(0, '0'), (2, '1/2'), (4, '1')], '', 90, cervene=(0, .5), velky=False, znak='pumpa')
cifernik(5, 40, 120, 40, 20, [(40, '40'), (80, '80'), (120, '120')], '°C', 90, cervene=(104, 120), velky=False, znak='teplota')
cifernik(6, 0, 6, 3, 1, [(0, '0'), (3, '3'), (6, '6')], 'bar', 90, cervene=(0, .8), velky=False, znak='olej')
cifernik(7, 8, 16, 4, 2, [(8, '8'), (12, '12'), (16, '16')], 'V', 90, cervene=[(8, 11), (15, 16)], velky=False, znak='bateria')
cifernik(8, 0, 10, 5, 1, [(0, '0'), (5, '5'), (10, '10')], 'vzduch bar', 90, cervene=(0, 4.5), velky=False, znak='brzdova')

# štítky: nápis na doske, popis prepínačov, schéma radenia
o = Image.new('RGB', (P, P), '#1a1c1d')
d = ImageDraw.Draw(o)
d.rounded_rectangle((10 * Z, 70 * Z, 246 * Z, 186 * Z), 14 * Z, outline='#c9c5b4', width=4 * Z)
d.text((P / 2, P / 2), 'DOLINA', font=F(50), fill='#e4e0cf', anchor='mm')
W.paste(o.resize((256, 256), Image.LANCZOS), (256, 512))
o = Image.new('RGB', (P, P), '#15110e')
d = ImageDraw.Draw(o)
d.ellipse((6 * Z, 6 * Z, 250 * Z, 250 * Z), fill='#141516')
for x in (78, 128, 178):
    d.line((x * Z, 88 * Z, x * Z, 168 * Z), fill=BIELA, width=5 * Z)
d.line((78 * Z, 128 * Z, 178 * Z, 128 * Z), fill=BIELA, width=5 * Z)
for x, y, t in ((78, 62, 'R'), (78, 196, 'L'), (128, 62, '1'), (128, 196, '2'), (178, 62, '3'), (178, 196, '4')):
    d.text((x * Z, y * Z), t, font=F(36), fill=BIELA, anchor='mm')
W.paste(o.resize((256, 256), Image.LANCZOS), (512, 512))
o = Image.new('RGB', (P, P), '#0d1412')  # displej vysielačky
d = ImageDraw.Draw(o)
d.text((P / 2, P / 2), 'CH 19', font=F(74), fill='#ff9a3a', anchor='mm')
W.paste(o.resize((256, 256), Image.LANCZOS), (768, 512))

cer, jan, zel, mod = '#ff3a22', '#ffab2a', '#4be06a', '#4a9cff'
for i, (ikona, farba) in enumerate((('bateria', cer), ('olej', cer), ('teplota', cer), ('brzdova', cer), ('filter', jan), ('ostrekovac', jan), ('pumpa', jan), ('motor', jan), ('stretavacie', zel), ('dialkove', mod), ('rampa', zel), ('majak', jan), ('vystrazne', cer), ('uzavierka', jan), ('pohon2_1', zel), ('L', jan))):
    o = Image.new('RGB', (128, 128), '#0b0c0d')
    if ikona == 'L':
        ImageDraw.Draw(o).text((64, 64), 'L', font=ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 92), fill=farba, anchor='mm')
    else:
        z = Image.open(os.path.join(KOREN, 'Assets/Dolina/Resources/ikony', ikona + '.png')).convert('RGBA').resize((100, 100), Image.LANCZOS)
        o.paste(Image.new('RGB', z.size, farba), (14, 14), z.split()[3])
    W.paste(o, (i % 8 * 128, 768 + i // 8 * 128))
W.save(os.path.join(KOREN, 'Assets', 'Dolina', 'Textury', 'pristroje.png'))
