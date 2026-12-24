# Jednorazová výmena vnútra kabín: palubná doska s budíkmi a kontrolkami, volant, páky, pedále, sedadlá, dvere a strop.
# Predlohy: Land Rover Series IIA (plechová doska, trojramenný volant), UAZ-469 (rad malých budíkov s kontrolkami nad nimi) a nákladné Iveco (dva veľké budíky, štyri malé, páčky pri volante).
# Čo už v súbore je, sa druhýkrát nepridá. Použitie: blender --background Modely/vozidla.blend --python nastroje/blender/interier.py
import bpy, bmesh, math, os, sys
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from doplnky import OSI, B, Stavba, kusy, mat, obal, posun, ram_osi, uzol

RZ = lambda u: Matrix.Rotation(u, 4, 'Z')
RX = lambda u: Matrix.Rotation(u, 4, 'X')
# svetlá v materiáloch, rovnaké čísla má Kreslenie/Pristroje.cs: 13 podsvietenie ciferníkov, 14 ručičky, 15 displej a stropné svetlo, 16 až 31 kontrolky
c1 = lambda f, v, l=0, sv=0: mat(f, v, sv, l, 1)
CIERNA, GUMA, KOV, CHROM, CERVENY, ZLTY = c1('#34383a', 2, 40), c1('#2a2d2e', 2, 20), c1('#8f9495', 5, 60), c1('#c3c8c9', 5, 120), c1('#a8261c', 2, 60), c1('#c9971d', 2, 50)
OBR = lambda sv=0: mat('#ffffff', 0, sv, 0, 1, 'pristroje')


class Dielna(Stavba):
    """K základným tvarom pridáva sústružené a vytiahnuté. Na paneli je x smerom k vodičovi, y hore po paneli a z doľava."""

    def sustruh(s, stred, profil, m, n=24):  # okolo osi x; profil: (x, polomer)
        _, y, z = stred
        p = [(x + stred[0], y + math.cos(k * math.tau / n) * r, z + math.sin(k * math.tau / n) * r) for x, r in profil for k in range(n)]
        s.pridaj(p, [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(profil) - 1) for k in range(n)], m, True)

    def vytiahni(s, profil, z0, z1, m, hladke=False):  # profil v rovine xy
        n = len(profil)
        p = [(x, y, z) for z in (z0, z1) for x, y in profil]
        s.pridaj(p, [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)], m, hladke)
        for z in (z0, z1):
            s.pridaj([(x, y, z) for x, y in profil], [tuple(range(n))], m)

    def prsten(s, R, r, m, n=44, k=10, vlnky=0):  # v rovine xz
        p = []
        for i in range(n):
            u = i * math.tau / n
            for j in range(k):
                w = j * math.tau / k
                q = r * (1 - (vlnky if i % 2 and math.sin(w) < 0 else 0))
                p.append((math.cos(u) * (R + math.cos(w) * q), math.sin(w) * q, math.sin(u) * (R + math.cos(w) * q)))
        s.pridaj(p, [(i * k + j, i * k + (j + 1) % k, (i + 1) % n * k + (j + 1) % k, (i + 1) % n * k + j) for i in range(n) for j in range(k)], m, True)

    def rura(s, body, r, m, n=10):
        for a, b in zip(body, body[1:]):
            s.valec(a, b, r, r, m, n)

    def kruh(s, x, a, b, r, pole, m, n=30):  # kruhový výrez textúry; a: doprava, b: hore
        u0, v0 = (pole % 4 + .5) / 4, 1 - (pole // 4 + .5) / 4
        f = s.pridaj([(x, b + math.sin(k * math.tau / n) * r, -a - math.cos(k * math.tau / n) * r) for k in range(n)], [tuple(range(n))], m)[0]
        for k, l in enumerate(f.loops):
            l[s.uv].uv = (u0 + math.cos(k * math.tau / n) * .123, v0 + math.sin(k * math.tau / n) * .123)

    def stvorec(s, x, a, b, w, h, uv, m):
        s.obraz([(x, b - h, w - a), (x, b - h, -w - a), (x, b + h, -w - a), (x, b + h, w - a)], m, uv)

    # ---- veci na paneli ----
    def budik(s, a, b, r, pole):
        s.sustruh((0, b, -a), [(0, r * 1.14), (.007, r * 1.13), (.010, r * 1.07), (.0085, r * .99), (.002, r * .97)], CIERNA, 30)
        s.sustruh((0, b, -a), [(.0092, r * 1.075), (.0104, r * 1.04), (.0092, r * 1.0)], CHROM, 30)
        s.kruh(.0022, a, b, r * .98, pole, OBR(13))

    def kontrolka(s, a, b, w, i):
        s.kvader(0, .003, b - w * 1.16, b + w * 1.16, -a - w * 1.16, -a + w * 1.16, CIERNA)
        u, v = i % 8 / 8, .25 - i // 8 / 8
        s.stvorec(.0034, a, b, w, w, (u + .003, v - .122, u + .122, v - .003), OBR(16 + i))

    def prepinac(s, a, b, zap=0):
        s.sustruh((0, b, -a), [(0, .0095), (.004, .009), (.004, .004)], CHROM, 12)
        s.valec((.003, b, -a), (.022, b + (.008 if zap else -.008), -a), .0026, .0040, CHROM, 8)

    def gombik(s, a, b, r=.017, m=None):
        s.sustruh((0, b, -a), [(0, r * 1.25), (.002, r * 1.25), (.002, r), (.018, r * .86), (.018, 0)], m or CIERNA, 16)
        s.kvader(.018, .0195, b, b + r * .8, -a - .0012, -a + .0012, c1('#d9d6c8', 2))

    def vyduch(s, a, b, w, h):
        s.kvader(-.02, .004, b - h, b + h, -a - w, -a + w, CIERNA, .003)
        for k in range(5):
            y = b - h * .72 + k * h * .36
            s.kvader(.003, .010, y - .0022, y + .0022, -a - w * .88, -a + w * .88, GUMA)


def panel(x, y, z, th):
    """Rám panelu: th je sklon dozadu."""
    c, q = math.cos(th), math.sin(th)
    return ram_osi((x, y, z), (-c, q, 0), (q, c, 0), (0, 0, -1))


P0 = dict(  # rozmery v súradniciach rámu, ako pri stierači a oku
    dx=(.35, .66), dy=(1.13, 1.435), dz=.775, vod=-.373, pod=(.332, 1.40, math.radians(32)), pw=.195, ph=.078, R=.050, r=.0285, vol=.215, hub=(.25, 1.37), sedadla=[(-.18, 1.02, .37), (-.18, 1.02, -.37)], sw=.25, sl=.47, sh=.58,
    dvere=[(-.20, .54, .92, 1.385)], strop=(-.40, .40), clona=(.42, 1.875, .30), zrkadlo=(.40, 1.86), paka=(.10, -.02), paka2=(.27, .055), podlaha=(.42, .60), farba='#5d6354', sed='#4b4035', nakl=0,
    prec=[(.34, .66, 1.18, 1.43, -.78, .78), (.32, .36, 1.26, 1.39, -.57, -.18), (.24, .67, 1.10, 1.39, -.40, -.34)], pakyprec=(.03, .37, .76, 1.41), latka=(-.5, .5))
G = dict(P0, dx=(.50, .82), dy=(1.30, 1.605), dz=.865, vod=-.413, pod=(.482, 1.572, math.radians(32)), hub=(.408, 1.54), sedadla=[(.10, 1.12, .41), (.10, 1.12, -.41), (-.70, 1.10, .41), (-.70, 1.10, -.41)],
         dvere=[(.01, .74, 1.0, 1.55), (-.75, -.06, 1.0, 1.55)], strop=(-.84, .56), clona=(.59, 2.065, .33), zrkadlo=(.56, 2.05), paka=(.10, .055), paka2=(.36, -.01), podlaha=(.58, .76), farba='#3f4a3d', sed='#3f3d38',
         prec=[(.50, .82, 1.35, 1.60, -.87, .87), (.48, .51, 1.43, 1.56, -.61, -.22), (.39, .83, 1.27, 1.56, -.44, -.38)], pakyprec=(.04, .55, .85, 1.40), latka=(-1, .7))
T = dict(P0, dx=(2.80, 3.20), dy=(1.74, 2.055), dz=1.05, vod=-.62, pod=(2.822, 2.080, math.radians(35)), pw=.234, ph=.094, R=.062, r=.033, vol=.252, hub=(2.67, 2.06), sedadla=[(1.98, 1.885, .62), (1.98, 1.885, -.62)], sw=.26, sl=.50, sh=.62,
         dvere=[(1.72, 2.86, 1.74, 1.99)], strop=(1.62, 3.0), clona=(3.05, 2.80, .36), zrkadlo=None, paka=(2.42, -.19), paka2=(2.55, .02), podlaha=(2.72, 2.88), farba='#6a6d68', sed='#33383d', nakl=1,
         prec=[(2.75, 3.19, 1.72, 2.05, -1.05, 1.05), (2.73, 2.77, 1.89, 2.02, -.82, -.42), (2.65, 2.98, 1.59, 2.07, -.65, -.59)], pakyprec=(2.38, 2.53, 1.83, 2.2), latka=(1.7, 2.6))


def posunute(p, d):
    q = dict(p)
    px = lambda t: (t[0] + d,) + tuple(t[1:])
    q.update(dx=(p['dx'][0] + d, p['dx'][1] + d), strop=(p['strop'][0] + d, p['strop'][1] + d), podlaha=(p['podlaha'][0] + d, p['podlaha'][1] + d), latka=(p['latka'][0] + d, p['latka'][1] + d), pakyprec=(p['pakyprec'][0] + d, p['pakyprec'][1] + d) + p['pakyprec'][2:])
    for k in ('pod', 'hub', 'clona', 'paka', 'paka2'):
        q[k] = px(p[k])
    q['sedadla'], q['dvere'], q['prec'] = [px(t) for t in p['sedadla']], [(a + d, b + d, c, e) for a, b, c, e in p['dvere']], [(t[0] + d, t[1] + d) + t[2:] for t in p['prec']]
    return q


def sedadlo(s, x, y, z, p):
    w, L, H = p['sw'], p['sl'], p['sh']
    m, tm, lem = c1(p['sed'], 6), c1('#23211e', 6), c1('#16171a', 2)
    s.kvader(x + .02, x + L - .03, y - .035, y + .02, z - w * .9, z + w * .9, GUMA, .01)  # rám a koľajnice
    n = 5
    d = w * 1.44 / n
    zaklad = s.T.copy()
    s.T = zaklad @ posun(x, y, z) @ RZ(.07)
    s.kvader(0, L * .97, 0, .085, -w * .96, w * .96, tm, .02)
    for k in range(n):
        s.kvader(.05, L * .985, .05, .128, -w * .72 + k * d + .003, -w * .72 + (k + 1) * d - .003, m, .016)
    for q in (-1, 1):
        s.kvader(.02, L, .03, .150, q * w * .74, q * w, tm, .022)
    s.kvader(L * .93, L + .02, .02, .118, -w * .95, w * .95, tm, .02)
    s.T = zaklad @ posun(x + .035, y + .10, z) @ RZ(.17)  # operadlo
    s.kvader(-.075, .0, 0, H, -w * .95, w * .95, tm, .03)
    for k in range(n):
        s.kvader(-.02, .035, .05, H - .06, -w * .72 + k * d + .003, -w * .72 + (k + 1) * d - .003, m, .016)
    for q in (-1, 1):
        s.kvader(-.05, .062, .04, H - .09, q * w * .74, q * w * .99, tm, .022)
        s.valec((-.03, H - .02, q * .055), (-.03, H + .07, q * .055), .006, .006, CHROM, 8)
    s.kvader(-.07, .02, H + .045, H + .20, -.125, .125, tm, .026)
    s.kvader(.012, .026, H + .065, H + .18, -.10, .10, m, .008)
    s.T = zaklad
    q = 1 if z > 0 else -1  # pás a pracka
    s.kvader(x + .04, x + .075, y + .02, y + .20, z - q * (w + .035), z - q * (w + .012), CIERNA, .004), s.kvader(x + .045, x + .07, y + .195, y + .205, z - q * (w + .034), z - q * (w + .013), CERVENY)


def interier(id, p):
    kol = bpy.data.collections[id]
    if any(o.get('uzol') == 'r_rychlost' for o in kol.all_objects):
        return print('INTERIER', id, 'už je nový')
    ram = next(o for o in kol.all_objects if o.get('uzol') == 'ram')
    vol = next(o for o in kol.all_objects if o.get('uzol') == 'volant')
    next(o for o in kol.all_objects if o.get('uzol') == 'oko').location.x -= .10  # hlava ďalej od volantu, aby bolo vidno budíky
    bpy.context.view_layer.update()
    # staré vnútro preč
    blizko = lambda b, t: all(abs(q - w) < .025 for q, w in zip(b, t))
    a = p['pakyprec']
    von = 0
    for o in [o for o in kol.all_objects if o.type == 'MESH' and o.parent == ram and not o.get('meno') and o.get('typ') != 'sklo']:
        M = ram.matrix_world.inverted() @ o.matrix_world
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.transform(M), bm.verts.index_update()
        zle = []
        for k in kusy(bm):
            b, ma = obal(k), o.data.materials[k[0].link_faces[0].material_index] if k[0].link_faces else None
            latka = ma and ma.get('vrstva') == 6 and b[0] > p['latka'][0] and b[1] < p['latka'][1]
            paka = b[0] > a[0] and b[1] < a[1] and b[2] > a[2] and b[3] < a[3] and abs(b[4]) < .24 and abs(b[5]) < .24 and b[1] - b[0] < .25 and (b[2] > a[2] + .10 or b[3] > a[3] - .35) and not p['nakl'] or p['nakl'] and b[0] > a[0] and b[1] < a[1] and b[2] > a[2] and b[3] < a[3] and -.25 < b[4] and b[5] < -.09
            if latka or paka or any(blizko(b, t) for t in p['prec']) or o.get('typ') == 'obr' and any(t[0] - .03 < b[0] < t[1] and t[2] - .02 < b[2] and b[3] < t[3] + .02 and abs(b[4]) < 1 for t in p['prec'][1:2]):
                zle += k
                von += 1
        if zle:
            bmesh.ops.delete(bm, geom=zle, context='VERTS')
            bm.transform(M.inverted()), bm.to_mesh(o.data)
    print('INTERIER', id, 'odstránených kusov', von)
    for o in [o for o in vol.children if o.type == 'MESH']:
        bpy.data.objects.remove(o)

    # okolie kabíny pre merania a tieň v kútoch
    V, F = [], []

    def okolie(o):
        M, n = ram.matrix_world.inverted() @ o.matrix_world, len(V)
        V.extend(M @ v.co for v in o.data.vertices)
        F.extend([n + i for i in f.vertices] for f in o.data.polygons)
    for o in kol.all_objects:
        if o.type == 'MESH' and o.parent == ram and not o.get('meno') and o.get('typ') != 'sklo':
            okolie(o)
    strom = BVHTree.FromPolygons(V, F)

    def luc(x, y, z, sm, inak):
        h = strom.ray_cast(B(x, y, z), B(*sm), 3)
        return h[3] if h[3] else inak
    (x0, x1), (y0, y1), zh, zv, N = p['dx'], p['dy'], p['dz'], p['vod'], p['nakl']
    lak, vinyl, sv = c1(p['farba'], 1, 20), c1('#404447', 2, 25), c1('#8b8371' if not N else '#8a8c88', 6)
    s = Dielna()

    # ---------- palubná doska ----------
    s.vytiahni([(x1, y1 - .012), (x0 + .16, y1), (x0 + .055, y1 - .004), (x0 + .018, y1 - .018), (x0, y1 - .045), (x0 + .004, y1 - .070), (x0 + .025, y1 - .085), (x1, y1 - .085)], -zh, zh, vinyl, True)
    yb, xs = y0, x0 + .05
    s.vytiahni([(x0 + .024, y1 - .084), (xs, yb + .035), (xs + .03, yb), (x1, yb), (x1, y1 - .084)], -zh, zh, lak)
    s.vytiahni([(xs - .010, yb + .042), (xs - .010, yb - .004), (xs + .05, yb - .010), (xs + .05, yb + .002), (xs + .006, yb + .042)], -zh, zh, GUMA)
    # prístrojový štít pred vodičom
    px, py, th = p['pod']
    pw, ph, R, r = p['pw'], p['ph'], p['R'], p['r']
    TP = panel(px, py, zv, th)
    s.T = TP
    s.kvader(-.13, 0, -ph, ph, -pw, pw, vinyl, .010)
    s.kvader(-.12, .034, ph - .004, ph + .010, -pw - .012, pw + .012, vinyl, .006)
    for q in (-1, 1):
        s.vytiahni([(-.12, -ph), (.006, -ph), (.030, ph), (-.12, ph)], q * pw - .006, q * pw + .006, vinyl)
        s.sustruh((0, -ph + .010, q * (pw - .014)), [(0, .005), (.002, .004), (.0025, 0)], CHROM, 8)
    s.kvader(-.002, .0015, -ph + .004, ph - .008, -pw + .008, pw - .008, c1('#3b3f42', 2, 40))
    kr = 2 * (pw - .042) / 16  # rad kontroliek hore
    for i in range(16):
        s.kontrolka(-pw + .042 + kr * (i + .5) + (.004 if i > 7 else -.004), ph - .022, kr * .42, i)
    by = -ph + R * 1.14 + .008
    miesta = {'rychlost': (-pw + .012 + R * 1.14, by, R, 2 if N else 0), 'otacky': (-pw + .018 + R * 3.42, by, R, 3 if N else 1)}
    mx, my = pw - .010 - r * 1.14, by
    for i, (meno, pole) in enumerate((('nafta', 4), ('teplota', 5), ('olej', 6), ('volty', 7))):
        miesta[meno] = (mx - (1 - i % 2) * r * 2.36, my + (r * 1.18 if i < 2 else -r * 1.18), r, pole)
    for a_, b_, r_, pole in miesta.values():
        s.budik(a_, b_, r_, pole)
    # stĺpik volantu a páčky
    s.T = Matrix()
    hx, hy = p['hub']
    os_ = Vector((-.65, .76, 0)) if not N else Vector((-.77, .64, 0))
    os_ = (Vector((-.857, .515, 0)) if not N else os_).normalized()
    H = Vector((hx, hy, zv))
    s.valec(H - os_ * .045, H - os_ * (.20 if not N else .24), .034, .046, vinyl, 18)
    s.valec(H - os_ * .16, H - os_ * (.46 if not N else .42), .024, .024, c1('#2b2d2f', 2), 14)
    for q, dl in ((-1, .15), (1, .15)):
        zac = H - os_ * .085
        kon = zac + Vector((.02, .012, q * dl))
        s.valec(zac, kon, .0055, .0065, CIERNA, 8), s.valec(zac + (kon - zac) * .72, kon, .0095, .0085, CIERNA, 10)
    if N:
        s.valec(H - os_ * .10 + Vector((0, -.01, .02)), H - os_ * .10 + Vector((.02, -.035, .12)), .006, .010, CERVENY, 8)
    s.valec(H - os_ * .12 + Vector((0, 0, .03)), H - os_ * .12 + Vector((0, 0, .056)), .014, .012, CHROM, 12)  # zapaľovanie s kľúčom
    s.kvader(hx + os_[0] * -.12 - .006, hx + os_[0] * -.12 + .006, hy - os_[1] * .12 - .012, hy - os_[1] * .12 + .012, zv + .054, zv + .082, KOV, .002)
    # panel v strede: nápis, prepínače, kúrenie, vysielačka
    vy = y1 - .084 - (yb + .035)
    TS = panel((x0 + .024 + xs) / 2, (y1 - .084 + yb + .035) / 2, 0, -math.atan2(xs - x0 - .024, vy))
    s.T = TS
    hb = vy / 2
    st = .02 if not N else .06  # stred panelu, doprava
    s.kvader(0, .004, -hb * .92, hb * .92, -st - .175, -st + .175, c1('#3b3f42', 2, 30), .002)
    s.stvorec(.0045, st - .125, hb * .60, .038, .019, (.262, .315, .488, .435), OBR())
    for i in range(6):
        s.prepinac(st - .055 + i * .036, hb * .60, i % 3 == 0)
    for i in range(3):
        s.gombik(st - .125 + i * .052, hb * .02, .016)
    s.gombik(st + .055, hb * .02, .012, CERVENY)
    s.kvader(0, .030, -hb * .30, hb * .28, -st - .165, -st - .085, CIERNA, .003)  # vysielačka
    s.stvorec(.0305, st + .118, hb * .10, .022, .010, (.76, .325, .99, .425), OBR(15)), s.gombik(st + .150, hb * .10, .007), s.gombik(st + .150, -hb * .12, .007)
    s.T = TS @ posun(.0, 0, 0)
    s.kvader(.004, .026, -hb * .86, -hb * .42, -st - .150, -st - .095, GUMA, .005)  # mikrofón a jeho šnúra
    s.rura([(.015, -hb * .86, -st - .120), (.030, -hb * 1.25, -st - .105), (.030, -hb * 1.45, -st - .060), (.020, -hb * 1.2, -st - .015), (.004, -hb * .8, -st - .005)], .0035, GUMA, 6)
    s.vyduch(st - .10, -hb * .62, .062, .020), s.vyduch(st + .035, -hb * .62, .048, .020)
    # strana spolujazdca: skrinka, madlo, vetrák
    ax = zh * .62
    s.kvader(0, .007, -hb * .80, hb * .55, -ax - .19, -ax + .19, lak, .004), s.kvader(.006, .014, hb * .28, hb * .42, -ax - .03, -ax + .03, CHROM, .003)
    s.kvader(.006, .0075, -hb * .68, hb * .42, -ax - .178, -ax + .178, c1('#4c5046', 1, 20) if not N else c1('#54575a', 1, 20))
    s.rura([(0, hb * .82, -ax - .16), (.040, hb * .84, -ax - .14), (.040, hb * .84, -ax + .14), (0, hb * .82, -ax + .16)], .009, GUMA)
    for q in (-zh + .055, zh - .055):
        s.sustruh((0, hb * .25, -q), [(0, .040), (.010, .038), (.012, .030), (.004, .028), (.004, 0)], CIERNA, 20)
        for k in range(-2, 3):
            s.kvader(.004, .010, hb * .25 + k * .010 - .0015, hb * .25 + k * .010 + .0015, -q - .026, -q + .026, GUMA)
    if N:  # vzduch bŕzd má vlastný budík vedľa štítu
        miesta['vzduch'] = (zv + pw + .10, hb * .05, .036, 8)
        s.kvader(0, .003, -hb * .75, hb * .75, -(zv + pw + .10) - .05, -(zv + pw + .10) + .05, c1('#3b3f42', 2, 30), .002)
        s.budik(*miesta['vzduch'])
    s.T = Matrix()

    # ---------- sedadlá ----------
    for x, y, z in p['sedadla']:
        sedadlo(s, x, y, z, p)

    # ---------- dvere ----------
    for a0, a1, b0, b1 in p['dvere']:
        for q in (-1, 1):
            zd = min(luc(a0 + (a1 - a0) * u, b0 + (b1 - b0) * w, q * zh * .80, (0, 0, q), 9) for u in (.2, .5, .8) for w in (.3, .6, .9)) + zh * .80
            if zd > zh + .12:
                zd = zh + .02
            zd -= .003
            Z = lambda h: (q * (zd - h), q * zd)
            k = lambda x_, X_, y_, Y_, h, m, sk=.006: s.kvader(x_, X_, y_, Y_, *Z(h), m, sk)
            k(a0, a1, b0, b1, .012, sv), k(a0 + .03, a1 - .03, b0 + (b1 - b0) * .42, b1 - .03, .020, c1(p['sed'], 6), .008)
            D = a1 - a0
            yl = b0 + (b1 - b0) * .52
            k(a0 + D * .12, a0 + D * .52, yl, yl + .035, .070, vinyl, .012)  # lakťová opierka
            s.rura([(a0 + D * .56, yl + .03, q * (zd - .015)), (a0 + D * .58, yl + .035, q * (zd - .050)), (a0 + D * .72, yl + .035, q * (zd - .050)), (a0 + D * .74, yl + .03, q * (zd - .015))], .007, CHROM, 8)
            k(a0 + D * .06, a0 + D * .30, b0 + .015, b0 + (b1 - b0) * .26, .045, vinyl, .010)  # vrecko
            cx, cy = a0 + D * .84, b0 + (b1 - b0) * .60  # kľučka okna
            s.valec((cx, cy, q * (zd - .008)), (cx, cy, q * (zd - .034)), .020, .015, CHROM, 14), s.valec((cx, cy, q * (zd - .034)), (cx - .055, cy - .050, q * (zd - .040)), .006, .005, CHROM, 8), s.valec((cx - .055, cy - .050, q * (zd - .036)), (cx - .055, cy - .050, q * (zd - .072)), .009, .011, CIERNA, 10)
            for u in range(5):
                s.kvader(a0 + D * .62, a0 + D * .86, b0 + .03 + u * .016, b0 + .036 + u * .016, *Z(.018), GUMA)
    # ---------- strop ----------
    s0, s1 = p['strop']
    yst = min(luc(s0 + (s1 - s0) * u, y1 + .25, w * zh, (0, 1, 0), 9) for u in (.15, .5, .85) for w in (-.5, 0, .5)) + y1 + .25
    yst = min(yst, y1 + 1.3) - .004
    s.kvader(s0, s1, yst - .012, yst, -zh * .86, zh * .86, sv, .004)
    for k in range(1, 4):
        x = s0 + (s1 - s0) * k / 4
        s.kvader(x - .003, x + .003, yst - .015, yst - .010, -zh * .85, zh * .85, vinyl)
    sm = (s0 + s1) / 2
    s.kvader(sm - .05, sm + .05, yst - .030, yst - .011, -.035, .035, CIERNA, .004), s.kvader(sm - .04, sm + .04, yst - .033, yst - .029, -.027, .027, c1('#cfcab8', 2, 0, 15), .003)
    cx, cy, cw = p['clona']  # slnečné clony
    for q in (-1, 1):
        s.T = posun(cx, cy, q * abs(zv)) @ RZ(.12 if not N else .35)
        s.kvader(-.15, 0, -.010, .010, -cw / 2 * 1.05, cw / 2 * 1.05, vinyl if N else sv, .007), s.rura([(0, 0, -cw / 2), (0, 0, cw / 2)], .006, CHROM, 8)
        s.T = Matrix()
    if p['zrkadlo']:
        zx, zy = p['zrkadlo']
        s.valec((zx + .06, zy + .06, 0), (zx, zy, 0), .006, .006, CIERNA, 8)
        s.T = panel(zx - .004, zy - .010, 0, -.12)
        s.kvader(-.014, 0, -.028, .028, -.115, .115, CIERNA, .008), s.stvorec(.0008, 0, 0, .108, .022, (0, 0, 1, 1), bpy.data.materials.get('telo #c9d2d4 cisty') or CHROM)
        s.T = Matrix()
    else:  # polica nad oknom s vysielačkou a reproduktormi
        lx, ly = s1 - .02, yst - .012
        s.vytiahni([(lx - .26, ly), (lx - .24, ly - .075), (lx - .16, ly - .095), (lx + .06, ly - .060), (lx + .06, ly)], -zh * .78, zh * .78, vinyl)
        s.T = panel(lx - .252, ly - .040, 0, -.26)
        s.kvader(0, .012, -.026, .026, -.10, .10, CIERNA, .003), s.stvorec(.0125, -.03, 0, .040, .016, (.76, .325, .99, .425), OBR(15)), s.gombik(.045, 0, .010), s.gombik(.078, 0, .010)
        for q in (-1, 1):
            for k in range(5):
                s.kvader(0, .003, -.026 + k * .012, -.021 + k * .012, q * .48 - .07, q * .48 + .07, GUMA)
        s.T = Matrix()

    # ---------- podlaha, pedále, páky ----------
    f0, f1 = p['podlaha']
    yp = {}
    for q in (-1, 1):
        zz = q * abs(zv)
        yp[q] = y0 - .03 - luc((f0 + f1) / 2 - .10, y0 - .03, zz, (0, -1, 0), .4)
        s.kvader(f0 - .25, f1 - .02, yp[q], yp[q] + .010, zz - .20, zz + .20, GUMA, .004)
        for k in range(7):
            s.kvader(f0 - .22 + k * .05, f0 - .21 + k * .05, yp[q] + .009, yp[q] + .014, zz - .18, zz + .18, c1('#1d1e1f', 2))
    uzly = {}
    yo = min(yp[-1] + .33, y0 + .04)
    for meno, dz, w, h in (('p_plyn', .135, .022, .055), ('p_brzda', .035, .036, .028), ('spojka', -.075, .036, .028)):
        t = Dielna()
        dl = yo - yp[-1] - .10
        t.rura([(0, 0, 0), (-.012, -dl * .6, 0), (-.045, -dl, 0)], .007, KOV, 8)
        t.T = posun(-.050, -dl, 0) @ RZ(.35)
        t.kvader(-.010, .004, -h, h, -w, w, GUMA, .004)
        for k in range(4):
            t.kvader(-.013, -.009, -h * .7 + k * h * .45, -h * .7 + k * h * .45 + .005, -w * .85, w * .85, c1('#2a2c2d', 2))
        uzly[meno] = (posun(f1 - .03, yo, zv + dz), t)
    ruka = Dielna()  # hlavná páka
    gx, gz = p['paka']
    yg = lambda x, z: y1 - .10 - luc(x, y1 - .10, z, (0, -1, 0), .45)
    ya = yg(gx, gz)
    dl = (.30 if not N else .33)
    s.T = posun(gx, ya, gz) @ Matrix.Rotation(math.pi / 2, 4, 'Z')
    s.sustruh((0, 0, 0), [(0, .062), (.010, .060), (.018, .045), (.026, .049), (.036, .034), (.044, .037), (.056, .020), (.066, .012)], GUMA, 18)
    s.T = Matrix()
    ruka.rura([(0, .04, 0), (.015, dl * .55, 0), (-.030, dl, 0)], .008, KOV, 10)
    ruka.T = posun(-.030, dl + .012, 0) @ RZ(math.pi / 2)
    ruka.sustruh((0, 0, 0), [(-.022, .010), (-.014, .022), (0, .029), (.014, .025), (.021, .015)], CIERNA, 16)
    ruka.kruh(.0212, 0, 0, .0150, 10, OBR(), 14)
    uzly['radenie'] = (posun(gx, ya, gz), ruka)
    gx, gz = p['paka2']
    ya = yg(gx, gz)
    s.T = posun(gx, ya, gz) @ Matrix.Rotation(math.pi / 2, 4, 'Z')
    s.sustruh((0, 0, 0), [(0, .040), (.010, .038), (.022, .022), (.040, .012)], GUMA, 14)
    s.T = Matrix()
    male = Dielna()
    male.rura([(0, .02, 0), (0, dl * .62, 0)], .0065, KOV, 8)
    male.T = posun(0, dl * .66, 0) @ RZ(math.pi / 2)
    male.sustruh((0, 0, 0), [(-.020, .009), (-.010, .018), (.004, .021), (.016, .015), (.020, 0)], ZLTY, 14)
    uzly['redukcia'] = (posun(gx, ya, gz), male)
    # ručná brzda, hasiaci prístroj, termoska
    bx, bz = p['sedadla'][1][0] + .30, (.0 if not N else -.30)
    yh = yg(bx - .10, bz) if not N else ya
    if not N:
        s.rura([(bx - .16, yh, bz - .035), (bx - .02, yh + .085, bz - .035)], .009, KOV, 8), s.valec((bx - .06, yh + .060, bz - .035), (bx + .015, yh + .108, bz - .035), .013, .012, GUMA, 12), s.valec((bx + .015, yh + .108, bz - .035), (bx + .024, yh + .114, bz - .035), .007, .006, CHROM, 8)
    else:
        yt = yg(p['paka2'][0] - .02, .17)
        s.valec((p['paka2'][0] - .02, yt, .17), (p['paka2'][0] - .02, yt + .20, .17), .038, .038, c1('#2f5d3a', 2, 60), 18), s.valec((p['paka2'][0] - .02, yt + .20, .17), (p['paka2'][0] - .02, yt + .255, .17), .034, .030, CHROM, 18)
        s.kvader(p['paka2'][0] - .28, p['paka2'][0] - .06, yg(p['paka2'][0] - .17, .08), yg(p['paka2'][0] - .17, .08) + .014, .0, .16, c1('#7a5c3c', 6), .003), s.kvader(p['paka2'][0] - .27, p['paka2'][0] - .07, yg(p['paka2'][0] - .17, .08) + .014, yg(p['paka2'][0] - .17, .08) + .017, .01, .15, c1('#d6d2c4', 2))
    hzx, hzz = p['sedadla'][0][0] + p['sl'] + .02, zh * .80
    yz = yg(hzx, hzz) if not N else yp[1]
    s.valec((hzx, yp[1] + .015, zh - .10), (hzx, yp[1] + .24, zh - .10), .045, .045, CERVENY, 18), s.valec((hzx, yp[1] + .24, zh - .10), (hzx, yp[1] + .275, zh - .10), .030, .014, CERVENY, 14), s.kvader(hzx - .03, hzx + .03, yp[1] + .275, yp[1] + .30, zh - .108, zh - .092, CIERNA, .003)

    # ---------- volant ----------
    v = Dielna()
    Rv = p['vol']
    v.prsten(Rv, .0145 if not N else .0165, GUMA, 60, 10, .16)
    if not N:  # tri tenké ramená, dve do strán a jedno dole
        for u in (math.radians(98), math.radians(262), math.pi):
            v.T = Matrix.Rotation(-u, 4, 'Y')
            v.vytiahni([(.03, -.038), (.10, -.026), (Rv - .006, -.004), (Rv - .006, .003), (.10, -.018), (.03, -.028)], -.013, .013, c1('#3a3e41', 5, 60))
        v.T = RZ(math.pi / 2)
        v.sustruh((0, 0, 0), [(-.050, .036), (-.030, .044), (-.016, .044), (-.008, .036), (-.004, 0)], CIERNA, 24)
        v.sustruh((0, 0, 0), [(-.0075, .024), (-.002, .022), (.0, .012), (.0005, 0)], CHROM, 20)
    else:  # dve široké ramená a mäkký stred
        for u in (math.radians(100), math.radians(260)):
            v.T = Matrix.Rotation(-u, 4, 'Y')
            v.vytiahni([(.05, -.045), (.14, -.028), (Rv - .006, -.005), (Rv - .006, .005), (.14, -.012), (.05, -.020)], -.030, .030, c1('#303437', 2, 40))
        v.T = Matrix()
        v.kvader(-.085, .055, -.050, -.010, -.090, .090, CIERNA, .018)
        v.T = RZ(math.pi / 2) @ posun(-.0095, 0, 0)
        v.stvorec(0, 0, .015, .044, .022, (.488, .435, .262, .315), OBR())
    v.T = Matrix()
    if N:  # strmší volant, aby bolo cez neho vidno budíky
        q = os_
        w = Vector((q[1], -q[0], 0))
        vol.matrix_local = OSI @ ram_osi(H, w, q, w.cross(q)) @ OSI.inverted()

    # ---------- uloženie ----------
    def ulozit(d, meno, rodic):
        von = []
        for typ in ('telo', 'obr'):
            e = Dielna()
            e.bm, e.maty = d.bm.copy(), d.maty
            e.uv = e.bm.loops.layers.uv['UV']
            bmesh.ops.delete(e.bm, geom=[f for f in e.bm.faces if (d.maty[f.material_index].get('obr') is not None) != (typ == 'obr')], context='FACES')
            bmesh.ops.delete(e.bm, geom=[x for x in e.bm.verts if not x.link_faces], context='VERTS')
            if e.bm.faces:
                von.append(e.objekt(f'{id}.{meno}' + ('' if typ == 'telo' else '.obr.pristroje'), kol, rodic, meno='kabina', drobne=1, **({} if typ == 'telo' else {'typ': 'obr', 'obr': 'pristroje'})))
        return von
    stale = ulozit(s, 'kabina', ram)
    for meno, (M, t) in uzly.items():
        t.T = Matrix()
        ulozit(t, 'kabina_' + meno, uzol(kol, ram, id, meno, M))
    ulozit(v, 'kabina_volant', vol)
    for meno, (a_, b_, r_, _) in miesta.items():
        t = Dielna()
        cer = c1('#e2481f', 2, 0, 14)
        t.vytiahni([(0, -.18 * r_), (.0012, -.18 * r_), (.0012, .80 * r_), (0, .80 * r_)], -.028 * r_ - .0004, .028 * r_ + .0004, cer), t.sustruh((0, 0, 0), [(0, .15 * r_), (.0022, .13 * r_), (.0026, 0)], c1('#5a5f62', 2, 60), 14)
        ulozit(t, 'r_' + meno, uzol(kol, ram, id, 'r_' + meno, (TS if meno == 'vzduch' else TP) @ posun(.0042, b_, -a_)))
    bpy.context.view_layer.update()

    # tieň v kútoch do farby vrcholov
    for o in stale:
        okolie(o)
    strom = BVHTree.FromPolygons(V, F)
    zlaty, smery = math.pi * (3 - math.sqrt(5)), []
    for k in range(28):
        h = math.sqrt((k + .5) / 28)
        smery.append(Vector((math.cos(k * zlaty) * math.sqrt(1 - h * h), math.sin(k * zlaty) * math.sqrt(1 - h * h), h)))
    for o in stale:
        me, pamat = o.data, {}
        at = me.color_attributes.new('Farba', 'FLOAT_COLOR', 'CORNER')
        for f in me.polygons:
            for li in f.loop_indices:
                vi = me.loops[li].vertex_index
                n = me.vertices[vi].normal if f.use_smooth else f.normal
                kluc = (vi, round(n.x, 1), round(n.y, 1), round(n.z, 1))
                k = pamat.get(kluc)
                if k is None:
                    st_ = me.vertices[vi].co.lerp(f.center, .06) + n * .003
                    otoc = n.to_track_quat('Z', 'Y')
                    volne = 0
                    for d in smery:
                        h = strom.ray_cast(st_, otoc @ d, .45)[3]
                        volne += 1 if h is None else (h / .45) * .8
                    k = pamat[kluc] = .42 + .58 * (volne / len(smery)) ** .8
                if o.get('typ') == 'obr':
                    k = .26 if me.materials[f.material_index].get('svetlo', 0) >= 16 else max(k, .85)  # zhasnutá kontrolka je tmavá
                at.data[li].color_srgb = (k, k, k, 1)
    print('INTERIER', id, 'hotový, vrcholov', sum(len(o.data.vertices) for o in kol.all_objects if o.type == 'MESH' and o.get('meno') == 'kabina'))


for id, p in (('4x4', P0), ('6x6g', G), ('6x6', T), ('8x8', posunute(T, 1.65))):
    interier(id, p)
bpy.ops.wm.save_mainfile(compress=True)
