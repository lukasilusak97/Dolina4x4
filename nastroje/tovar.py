# Nakreslí Assets/Dolina/Textury/tovar.png: etikety tovaru, nápis obchodu a obaly do regálov. Mriežka 4 x 3 polia.
# Použitie: python nastroje/tovar.py
import os
from PIL import Image, ImageDraw, ImageFont

P, W = 256, Image.new('RGB', (1024, 768), '#d8d4c8')
F = lambda v, tucne=True: ImageFont.truetype('C:/Windows/Fonts/' + ('arialbd.ttf' if tucne else 'arial.ttf'), v)


def pole(i, podklad, s=1):
    o = Image.new('RGB', (P * s, P), podklad)
    return o, ImageDraw.Draw(o), (i % 4 * P, i // 4 * P)


def text(d, x, y, t, v, farba, tucne=True):
    d.text((x, y), t, font=F(v, tucne), fill=farba, anchor='mm', align='center')


def etiketa(i, podklad, pas, hore, velke, dole, farba='#f4f1e8'):
    o, d, k = pole(i, podklad)
    d.rectangle((0, 62, P, 176), fill=pas)
    text(d, 128, 34, hore, 25, farba)
    text(d, 128, 119, velke, 52 if len(velke) < 8 else 36, '#ffffff')
    text(d, 128, 214, dole, 30, farba)
    W.paste(o, k)


etiketa(0, '#1d1f20', '#b8481e', 'MOTOROVÝ OLEJ', '15W-40', '8 litrov')
etiketa(1, '#17513c', '#2c8a5e', 'NEMRZNÚCA ZMES', '−35 °C', 'chladič 10 l')
etiketa(2, '#1c4a78', '#3a86c0', 'OSTREKOVAČ', 'ZIMA', '4 litre')
etiketa(3, '#8c1f18', '#c9a02c', 'BRZDOVÁ', 'DOT 4', '1 liter')
etiketa(4, '#202224', '#a8261c', 'AUTOBATÉRIA', '12 V', '100 Ah  850 A')
etiketa(5, '#d9b13a', '#2a2c2e', 'VZDUCHOVÝ', 'FILTER', 'nákladné autá', '#1c1d1e')
o, d, k = pole(6, '#c2491f', 2)
n = Image.new('L', (1400, 330)) # nápis sa na tabuľu natiahne do šírky, preto je tu zúžený
ImageDraw.Draw(n).text((700, 165), 'OBCHOD', font=F(330), fill=255, anchor='mm')
o.paste('#f6efe0', (256 - 135, 34), n.resize((270, 188)))
W.paste(o, k)
for i, (a, b, t, u) in enumerate((('#7a2f22', '#e0b23c', 'KÁVA', 'mletá'), ('#2f5d3a', '#d9d2b6', 'MAPA', 'dolina 1:25 000'), ('#23456b', '#cfd6da', 'VODA', 'pramenitá'), ('#a8571c', '#f0e2c0', 'KEKSY', 'maslové'))):
    o, d, k = pole(8 + i, a)
    d.ellipse((38, 70, 218, 250), fill=b)
    text(d, 128, 38, t, 46, '#ffffff'), text(d, 128, 160, u, 22, a)
    W.paste(o, k)
W.save(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Dolina', 'Textury', 'tovar.png'))
