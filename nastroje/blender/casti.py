# Jednorazové doplnenie vymeniteľných častí áut: pneumatiky, držiaky zdvihnutého pruženia, uzávierky, redukcia, navijaky, šnorchel, nárazníky s rampou, nádrž, turbo.
# Uzol alebo sieť cast_<miesto>_<možnosti> hra ukáže, keď je na aute niektorá z tých možností (KresliAuto.Namontovane).
# Čo už v súbore je, sa druhýkrát nepridá. Použitie: blender --background Modely/vozidla.blend --python nastroje/blender/casti.py
import bpy, bmesh, math, os, sys
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from doplnky import Stavba, kusy, mat, obal, posun, uzol

OCEL, TMAVA, KOV, LIATINA, CERVENA, GUMA = (mat('#2b2e30', 3, lesk=30), mat('#17181a', 2), mat('#aeb2b3', 5, lesk=90), mat('#a4a9aa', 4, lesk=30), mat('#c8431c', 1, lesk=30), mat('#4a4a48', 2))
ODRAZ, VLAKNO, CIRE = mat('#f3f4f2', 0, 10, 60, 1), mat('#fff6e4', 0, 9, 0, 1), mat('#dfe8ea', 0, 7, 90, 1)
# F: predná náprava, K: mierka, zd: zdvih, diely nárazníka, strešné svetlá a šnorchel sú rozpoznané podľa rozsahu kusov siete
AUTA = {
    '4x4': dict(F=1.3, K=1, zd=.08, kolesa=2, velke=False),
    '6x6g': dict(F=1.598, K=1.119, zd=.08 * 1.119, kolesa=3, velke=False),
    '6x6': dict(F=1.95, K=1.5, zd=.055 * 1.5, kolesa=3, velke=True),
    '8x8': dict(F=3.6, K=1.5, zd=.055 * 1.5, kolesa=4, velke=True),
}


# ---------- pneumatiky ----------
def pneumatika(druh, strana):
    """Rozmery v násobkoch K, os kolesa je z. strana: 1 pravé, -1 ľavé koleso; stred behúňa je o .12 von od čapu."""
    s, sz = Stavba(), .12 * strana
    velka = druh == 2
    R, W = (.421, .128) if druh == 0 else (.428, .165)  # polomer kostry a polovica šírky
    if velka:
        R = .426
    n = 48 if druh == 0 else 40
    pol = [(.222, .118), (.236, .128), (.27, W * .97 + .004), (.315, W + .006), (.36, W + .003), (R - .022, W * .955), (R - .006, W * .86), (R, W * .62), (R + .001, W * .25)]
    prof = [(r, -z) for r, z in pol] + [(r, z) for r, z in reversed(pol)]
    body = [(math.cos(i * math.tau / n) * r, math.sin(i * math.tau / n) * r, sz + z) for i in range(n) for r, z in prof]
    m = len(prof)
    s.pridaj(body, [(i * m + j, i * m + j + 1, (i + 1) % n * m + j + 1, (i + 1) % n * m + j) for i in range(n) for j in range(m - 1)], GUMA, True)

    def kostra(z):
        a = abs(z)
        for (r0, z0), (r1, z1) in zip(pol[4:], pol[5:]):
            if z1 <= a <= z0:
                return r0 + (r1 - r0) * (a - z0) / (z1 - z0)
        return R if a < W * .3 else pol[4][0]

    def spalik(body2, vyska, skos=.9, spod=.006):
        """Blok behúňa: body2 sú (uhol, z), vrch je kostra + výška a trochu užší."""
        c = [sum(q[i] for q in body2) / len(body2) for i in (0, 1)]
        k, p = len(body2), []
        for t, z in body2:
            r = kostra(z) - spod
            p.append((math.cos(t) * r, math.sin(t) * r, sz + z))
        for t, z in body2:
            t, z = c[0] + (t - c[0]) * skos, c[1] + (z - c[1]) * (skos + 1) / 2
            r = kostra(z) + vyska
            p.append((math.cos(t) * r, math.sin(t) * r, sz + z))
        s.pridaj(p, [(j, (j + 1) % k, k + (j + 1) % k, k + j) for j in range(k)] + [tuple(range(k, 2 * k))], GUMA)
    if druh == 0:  # tri pozdĺžne rebrá so zárezmi a jemné ramená
        u = math.tau / 48
        for i in range(48):
            for z0, z1, sk in ((-.118, -.083, .15), (-.070, -.026, .28), (-.016, .016, 0), (.026, .070, -.28), (.083, .118, -.15)):
                a = i * u + (.5 * u if abs(z0) < .03 else 0)
                spalik([(a, z0), (a + u * .86, z0), (a + u * (.86 + sk), z1), (a + u * sk, z1)], .007, .97, .004)
    else:  # veľké lopatky do blata, striedavo zľava a sprava, siahajú až na bok
        N = 18
        u = math.tau / N
        for i in range(N):
            for q in (-1, 1):
                a = (i + (.5 if q > 0 else 0)) * u
                sir = u * .37
                spalik([(a, q * .008), (a + sir, q * .008), (a + sir + u * .20, q * .100), (a + u * .20, q * .100)], .034, .86)
                spalik([(a + u * .20, q * .100), (a + sir + u * .20, q * .100), (a + sir + u * .22, q * (W * .955)), (a + u * .22, q * (W * .955))], .034, .88)
                r0, r1 = .345, R + .004  # bočné zuby
                w0, w1 = q * (W + .002), q * (W + .016)
                b, c = a + u * .24, a + sir + u * .18
                p = [(math.cos(t) * r, math.sin(t) * r, sz + z) for z in (w0, w1 if False else w1) for t, r in ((b, r0), (c, r0), (c, r1), (b, r1))]
                s.pridaj(p, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7)], GUMA)
    return s


def retaz(strana):
    """Snehová reťaz okolo terénnej pneumatiky: priečne články po rebríku a obvodová reťaz na oboch bokoch."""
    s, sz, c = Stavba(), .12 * strana, mat('#8f9496', 5, lesk=80)

    def clanok(a, b, i, r=.0065, w=.013):  # článok reťaze ako úzky krúžok, striedavo otočený
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        von = Vector((a.x + b.x, a.y + b.y, 0)).normalized()
        v = d.cross(von).normalized() if i % 2 else (von - d * von.dot(d)).normalized()
        a, b = a - d * r, b + d * r
        for q in (-1, 1):
            s.valec(tuple(a + v * w * q), tuple(b + v * w * q), r, r, c, 3, False)
    R, W = .433, .152
    for q in (-1, 1):
        n = 30
        for i in range(n):
            t0, t1 = i * math.tau / n, (i + 1) * math.tau / n
            clanok(*[(math.cos(t) * .352, math.sin(t) * .352, sz + q * (W + .012)) for t in (t0, t1)], i, .005, .009)
    cesta = [(.352, -W - .012), (.388, -W - .012), (.415, -W * .97), (R - .002, -W * .78)] + [(R, W * (-.58 + .29 * k)) for k in range(5)] + [(R - .002, W * .78), (.415, W * .97), (.388, W + .012), (.352, W + .012)]
    for i in range(14):
        t = i * math.tau / 14
        p = [(math.cos(t) * r, math.sin(t) * r, sz + z) for r, z in cesta]
        for j, (a, b) in enumerate(zip(p, p[1:])):
            clanok(a, b, j)
    return s


def mierka(s, k):
    bmesh.ops.scale(s.bm, vec=(k, k, k), verts=s.bm.verts)
    return s


def kolesa(id, a, kol):
    siete = {}
    for os_ in range(a['kolesa']):
        for i in (0, 1):
            u = next(o for o in kol.all_objects if o.get('uzol') == f'koleso{os_}{i}')
            stara = next(o for o in u.children if o.get('typ') == 'pneu')
            stara['meno'] = 'cast_pneu_1'
            st = 1 if (stara.matrix_local @ stara.data.vertices[0].co).y < 0 else -1  # y Blenderu mieri doľava
            if (1, st) in siete:  # všetky kolesá na jednej strane majú tú istú terénnu pneumatiku
                stara.data, stara.matrix_local = siete[1, st]
            siete[1, st] = stara.data, stara.matrix_local.copy()
            for druh in (0, 2, 3):
                if (druh, st) not in siete:
                    s = mierka(retaz(st) if druh == 3 else pneumatika(druh, st), a['K'])
                    o = s.objekt(f'{id}.koleso{os_}{i}.pneu{druh}', kol, u, typ='pneu', meno=f'cast_pneu_{druh}')
                    if druh == 3:  # reťaz ide na terénnu pneumatiku, spolu sú jedna sieť
                        bm = bmesh.new()
                        bm.from_mesh(o.data)
                        me = stara.data.copy()
                        me.transform(stara.matrix_local)
                        posunuty = len(o.data.materials)
                        bm.from_mesh(me)
                        for f in bm.faces:
                            if f.index < 0 or f.index >= len(o.data.polygons):
                                f.material_index = posunuty
                        o.data.materials.append(stara.data.materials[0])
                        bm.faces.index_update()
                        n0 = len(o.data.polygons)
                        for f in bm.faces:
                            f.material_index = posunuty if f.index >= n0 else f.material_index
                        bm.to_mesh(o.data)
                    siete[druh, st] = o.data
                else:
                    o = bpy.data.objects.new(f'{id}.koleso{os_}{i}.pneu{druh}', siete[druh, st])
                    o['typ'], o['meno'] = 'pneu', f'cast_pneu_{druh}'
                    kol.objects.link(o)
                    o.parent = u
    print('CASTI', id, 'pneumatiky', {k[0]: sum(len(p.vertices) - 2 for p in m.polygons) for k, m in siete.items() if k[0] != 1})


# ---------- čo už na aute je, sa len oddelí ----------
def oddel(id, kol, ram, je, rodic, meno, iba=None):
    """Kusy sietí rámu, pre ktoré platí je(x0..z1), presunie do vlastnej siete pod uzlom rodic."""
    M0, von = ram.matrix_world.inverted(), 0
    for o in [o for o in kol.all_objects if o.type == 'MESH' and o.parent == ram and not o.get('meno') and not o.get('drobne') and (not iba or iba in o.name)]:
        M = M0 @ o.matrix_world
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.transform(M), bm.verts.index_update()
        nase = {v.index for c in kusy(bm) if je(*obal(c)) for v in c}
        if not nase:
            continue
        d = bm.copy()
        bm.verts.ensure_lookup_table(), d.verts.ensure_lookup_table()
        bmesh.ops.delete(d, geom=[v for v in d.verts if v.index not in nase], context='VERTS')
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.index in nase], context='VERTS')
        me = o.data.copy()
        d.to_mesh(me)
        bm.transform(M.inverted()), bm.to_mesh(o.data)
        n = bpy.data.objects.new(f'{id}.{meno}.{o.name.split(".", 1)[1]}', me)
        for k in ('typ', 'obr', 'priehladne', 'drsnost'):
            if k in o:
                n[k] = o[k]
        kol.objects.link(n)
        n.parent = rodic
        von += len(nase)
    print('CASTI', id, meno, 'oddelených vrcholov', von)


def svetlomet(s, x, y, z, r):
    """Okrúhly prídavný reflektor otočený do +x."""
    s.valec((x - r * .75, y, z), (x, y, z), r * .45, r, TMAVA, 20), s.valec((x - .002, y, z), (x + r * .16, y, z), r * 1.04, r * 1.04, KOV, 20)
    s.valec((x + r * .10, y, z), (x + r * .18, y, z), r * .94, r * .94, CIRE, 20)
    for q in (-1, 1):  # mriežka
        s.kvader(x + r * .19, x + r * .24, y - r * .95, y + r * .95, z + q * r * .33 - .004, z + q * r * .33 + .004, TMAVA)
    s.kvader(x - r * .45, x - r * .2, y - r * 1.3, y - r * .8, z - .012, z + .012, TMAVA)


def rura(s, body, r, m, n=10):
    for a, b in zip(body, body[1:]):
        s.valec(a, b, r, r, m, n)


def navijak(s, x, y, z, k, silny, vodidlo):
    """Navijak stredom na (x, y, z), bubon naprieč. vodidlo: x prednej steny nárazníka, na nej sedia valčeky."""
    L, r = (.17, .046) if not silny else (.20, .056)
    L, r = L * k, r * k
    tel = TMAVA if not silny else CERVENA
    s.kvader(x - .10 * k, x + .10 * k, y - r * 1.5, y - r * 1.25, z - L * 1.75, z + L * 1.75, OCEL, .004)
    s.valec((x, y, z - L), (x, y, z + L), r, r, mat('#c9b88a', 6) if silny else KOV, 18)  # navinuté lano
    for q in range(9):
        t = z - L * .92 + q * L * .23
        s.valec((x, y, t - .012 * k), (x, y, t + .012 * k), r * 1.07, r * 1.07, mat('#c9b88a', 6) if silny else mat('#8f9496', 5, lesk=60), 16)
    for q in (-1, 1):
        s.valec((x, y, z + q * L), (x, y, z + q * L * 1.12), r * 1.5, r * 1.5, tel, 18)
    s.valec((x, y, z - L * 1.72), (x, y, z - L * 1.1), r * 1.15, r * 1.25, tel, 18), s.valec((x, y, z + L * 1.1), (x, y, z + L * 1.66), r * 1.25, r * 1.25, tel, 18)
    s.kvader(x - r * .9, x + r * .9, y + r * 1.2, y + r * 2.1, z - L * .62, z + L * .62, tel, .008 * k)
    if silny:
        s.valec((x - r * 1.6, y + r * .2, z - L * 1.55), (x - r * 1.6, y + r * .2, z - L * .2), r * .8, r * .8, tel, 16)
    v = r * 1.5  # vodidlo lana
    for q in (-1, 1):
        s.kvader(vodidlo - .01, vodidlo + .035 * k, y - v, y + v, z + q * L * .92, z + q * L * 1.02, OCEL, .003), s.valec((vodidlo + .022 * k, y - v * .9, z + q * L * .80), (vodidlo + .022 * k, y + v * .9, z + q * L * .80), .013 * k, .013 * k, KOV, 10)
        s.valec((vodidlo + .015 * k, y + q * v * .75, z - L * .95), (vodidlo + .015 * k, y + q * v * .75, z + L * .95), .013 * k, .013 * k, KOV, 10)
    s.valec((x, y - r * .5, z), (vodidlo + .05 * k, y - r * .3, z), .007 * k, .007 * k, KOV, 8, False)
    hx, hy = vodidlo + .06 * k, y - r * .3  # hák
    rura(s, [(hx - .02 * k, hy, z), (hx + .02 * k, hy, z), (hx + .045 * k, hy - .025 * k, z), (hx + .03 * k, hy - .055 * k, z), (hx + .005 * k, hy - .05 * k, z)], .010 * k, CERVENA, 8)


def vozidlo(id, a):
    kol, F, K, zd, velke = bpy.data.collections[id], a['F'], a['K'], a['zd'], a['velke']
    if any(str(o.get('uzol', '')).startswith('cast_') for o in kol.all_objects):
        return print('CASTI', id, 'už má časti')
    ram = next(o for o in kol.all_objects if o.get('uzol') == 'ram')
    bpy.context.view_layer.update()
    kolesa(id, a, kol)
    C = lambda meno, rodic=ram: uzol(kol, rodic, id, 'cast_' + meno, Matrix())
    dopln = lambda s, meno, u: s.objekt(f'{id}.{meno}', kol, u)
    q8 = 1.65 if id == '8x8' else 0

    # --- strešná rampa a nárazník ---
    rampa, seriovy, terenny = C('predok_2'), C('predok_0'), C('predok_12')
    bpy.context.view_layer.update()
    if id in ('4x4', '6x6'):
        x0 = .385 if id == '4x4' else 3.03
        oddel(id, kol, ram, lambda a0, a1, b0, b1, c0, c1: a0 > x0, rampa, 'cast_predok_2', id + '.strecha')
    elif id == '6x6g':
        oddel(id, kol, ram, lambda a0, a1, b0, b1, c0, c1: a0 > .47 and a1 < .62 and b0 > 2.20 and abs(c0) < .8 and abs(c1) < .8, rampa, 'cast_predok_2')
    else:
        oddel(id, kol, ram, lambda a0, a1, b0, b1, c0, c1: a0 > 4.64 and a1 < 4.81 and b0 > 3.17, rampa, 'cast_predok_2')
    for o in [o for o in kol.all_objects if str(o.get('uzol', '')).startswith('lampa_9_')]:
        L = o.matrix_local.copy()
        o.parent = rampa
        o.matrix_local = L
    s = Stavba()
    c = 0
    if not velke:
        X, P = F + .69 * K, lambda x, y, z: (F + (x - 1.3) * K, y * (1.13 if K > 1 else 1), z * K)
        oddel(id, kol, ram, lambda a0, a1, b0, b1, c0, c1: a0 > F + .56 * K and c0 < -.5 * K and c1 > .5 * K and b0 > .7 * K and b1 < 1.0 * K, seriovy, 'cast_predok_0')
        y0, y1 = P(0, .69, 0)[1], P(0, .885, 0)[1]
        # stredný diel má prednú plochu tam, kde sériový nárazník, aby sedela značka a oká; krídla idú šikmo dozadu a hore
        for (xa, za, ya0, ya1), (xb, zb, yb0, yb1) in ((((F + .69 * K), .44 * K, y0, y1), ((F + .56 * K), .80 * K, y0 + .075 * K, y1 + .01 * K)), (((F + .56 * K), .80 * K, y0 + .075 * K, y1 + .01 * K), ((F + .36 * K), .93 * K, y0 + .12 * K, y1 + .01 * K))):
            for q in (-1, 1):
                p = [(x - d, y, q * z) for x, z, yy in ((xa, za, (ya0, ya1)), (xb, zb, (yb0, yb1))) for y in yy for d in (0, .10 * K)]
                s.pridaj(p, [(0, 2, 6, 4), (1, 5, 7, 3), (2, 3, 7, 6), (0, 4, 5, 1), (4, 6, 7, 5), (0, 1, 3, 2)], OCEL)
        s.kvader(F + .59 * K, F + .69 * K, y0, y1, -.44 * K, .44 * K, OCEL)
        s.pridaj([(F + .685 * K, y0, -.40 * K), (F + .685 * K, y0, .40 * K), (F + .44 * K, y0 - .13 * K, .33 * K), (F + .44 * K, y0 - .13 * K, -.33 * K), (F + .665 * K, y0, -.40 * K), (F + .665 * K, y0, .40 * K), (F + .43 * K, y0 - .11 * K, .33 * K), (F + .43 * K, y0 - .11 * K, -.33 * K)], [(0, 1, 2, 3), (4, 7, 6, 5), (0, 3, 7, 4), (1, 5, 6, 2), (2, 6, 7, 3)], LIATINA)  # kryt podvozku
        for q in (-1, 1):
            s.kvader(F + .40 * K, F + .60 * K, y0 + .03 * K, y1 - .03 * K, q * .39 * K, q * .45 * K, OCEL)
        r, h = .024 * K, P(0, 1.27, 0)[1]  # ochranný oblúk pred maskou
        xr = F + .665 * K
        rura(s, [(xr, y1 - .01, -.40 * K), (xr - .01, h - .09 * K, -.40 * K), (xr - .02, h, -.31 * K), (xr - .02, h, .31 * K), (xr - .01, h - .09 * K, .40 * K), (xr, y1 - .01, .40 * K)], r, OCEL, 12)
        for q in (-1, 1):
            rura(s, [(xr - .01, h - .12 * K, q * .40 * K), (F + .52 * K, y1, q * .56 * K)], r * .8, OCEL)
        yl, xl, rl = h - .115 * K, xr + .05 * K, .085 * K
        ys = [(yl, q * .20 * K) for q in (-1, 1)]
        s.valec((xr - .01, yl - rl * 1.15, -.40 * K), (xr - .01, yl - rl * 1.15, .40 * K), r * .75, r * .75, OCEL, 10)
    else:
        X = 3.38 + q8  # nárazník nákladiaka nesie svetlomety, preto ostáva a dostane pred seba rám
        prvy = X + .075
        for q in (-1, 1):
            s.kvader(X - .02, prvy + .03, .87, .93, q * .42 - .03, q * .42 + .03, OCEL, .004), s.kvader(X - .10, prvy + .03, 1.055, 1.10, q * .42 - .03, q * .42 + .03, OCEL, .004)
            s.kvader(prvy - .02, prvy + .03, .74, 1.50, q * .42 - .022, q * .42 + .022, OCEL, .006)
            rura(s, [(prvy, 1.46, q * .42), (prvy, 1.40, q * .85), (prvy - .02, 1.24, q * 1.10), (prvy - .06, 1.10, q * 1.12)], .028, OCEL, 12)
            rura(s, [(prvy, .80, q * .42), (prvy, .77, q * .95), (prvy - .05, .82, q * 1.13), (prvy - .06, 1.10, q * 1.12)], .028, OCEL, 12)
            s.kvader(prvy - .035, prvy - .015, 1.13, 1.38, q * .47, q * 1.02, mat('#23262a', 9))  # mriežka nad svetlometmi
        rura(s, [(prvy, 1.47, -.42), (prvy, 1.47, .42)], .028, OCEL, 12), rura(s, [(prvy, 1.27, -.42), (prvy, 1.27, .42)], .022, OCEL, 12)
        s.kvader(prvy - .02, prvy + .02, .755, .80, -.42, .42, OCEL, .006)
        rl = .095
        ys, xl = [(1.60, q * z) for q in (-1, 1) for z in (.17, .46)], prvy + .03
        s.kvader(prvy - .02, prvy + .02, 1.46, 1.50, -.52, .52, OCEL, .004)
    for y, z in ys:
        svetlomet(s, xl, y, z, rl)
        uzol(kol, terenny, id, f'lampa_9_{round(rl * 900)}_{40 + c}', posun(xl + rl * .2, y, z))
        c += 1
    dopln(s, 'cast_predok_12', terenny)

    # --- šnorchel ---
    s0, s1 = C('snorchel_0'), C('snorchel_1')
    bpy.context.view_layer.update()
    s = Stavba()
    if not velke:
        k = K
        oddel(id, kol, ram, (lambda a0, a1, b0, b1, c0, c1: a0 > .36 and a1 < 1.12 and c0 > .73 and c1 < .94 and b0 > 1.05 and (b1 - b0 > .05 and a1 < .56 or b0 > 1.8 or c1 - c0 > .1 and b1 > 1.9 or a0 > .9 and b1 < 1.2 and c0 > .81 and c1 < .86 or a0 > .55 and a1 < .66 and b0 > 1.5 and b1 < 1.56)) if id == '4x4' else
              (lambda a0, a1, b0, b1, c0, c1: a0 > .53 and a1 < 1.27 and c0 > .80 and c1 < 1.03 and b0 > 1.24 and (b1 - b0 > .05 and a1 < .73 or b0 > 2.0 or c1 - c0 > .1 and b1 > 2.1 or a0 > 1.07 and b1 < 1.39 and c0 > .90 and c1 < .95 or a0 > .71 and a1 < .82 and b0 > 1.70 and b1 < 1.74)), s1, 'cast_snorchel_1')
        x, y, z = (1.01, 1.125, .822) if id == '4x4' else (1.17, 1.315, .912)  # sériový otvor sania v blatníku
        s.kvader(x - .085 * k, x + .085 * k, y - .055 * k, y + .055 * k, z - .005, z + .016, TMAVA, .005)
        for i in range(5):
            s.kvader(x - .07 * k, x + .07 * k, y - .044 * k + i * .019 * k, y - .034 * k + i * .019 * k, z + .014, z + .024, OCEL)
        dopln(s, 'cast_snorchel_0', s0)
    else:
        oddel(id, kol, ram, lambda a0, a1, b0, b1, c0, c1: a0 > .95 + q8 * .76 and a1 < 1.35 + q8 * .76 and b0 > 2.27 and c0 > .6 and c1 < 1.0, s1, 'cast_snorchel_1')
        x = 1.17 + (1.25 if q8 else 0)
        s.valec((x, 2.27, .80), (x, 2.36, .80), .085, .085, TMAVA, 20), s.valec((x, 2.36, .80), (x, 2.43, .80), .13, .10, TMAVA, 20), s.valec((x, 2.34, .80), (x, 2.36, .80), .13, .13, KOV, 20)
        dopln(s, 'cast_snorchel_0', s0)

    # --- držiaky zdvihnutého pruženia: rám je vyššie, ramená ostali dole ---
    s = Stavba()
    for o in kol.all_objects:
        u = str(o.get('uzol', ''))
        if not (u.startswith('rameno') and len(u) == 8):
            continue
        p = ram.matrix_world.inverted() @ o.matrix_world.translation
        x, y, z = p.x, p.z, -p.y
        w, d = .045 * K, .036 * K
        for q in (-1, 1):
            s.kvader(x - w, x + w, y - zd - .045 * K, y + .05 * K, z + q * d, z + q * (d + .010 * K), CERVENA, .003)
        s.kvader(x - w, x + w, y + .030 * K, y + .045 * K, z - d, z + d, CERVENA)
        for yy, r in ((y - zd, .017), (y, .013)):
            s.valec((x, yy, z - d - .022 * K), (x, yy, z + d + .022 * K), r * K, r * K, KOV, 6)
    dopln(s, 'cast_pruzenie_12', C('pruzenie_12'))

    # --- uzávierky: ovládací valec a hadička na skrini diferenciálu ---
    for os_ in range(a['kolesa']):
        u = next(o for o in kol.all_objects if o.get('uzol') == f'os{os_}')
        pa = next(o for o in kol.all_objects if o.get('uzol') == f'pastorok{os_}')
        dz = -(u.matrix_world.inverted() @ pa.matrix_world.translation).y
        x = (u.matrix_world.translation - ram.matrix_world.translation).x
        pred, sx = x > 0, 1 if x > 0 else -1
        s, k = Stavba(), K
        zz = dz + (.10 if dz < .05 else -.10) * k
        smer = 1 if zz > dz else -1
        s.valec((sx * .10 * k, .085 * k, zz - smer * .03 * k), (sx * .10 * k, .085 * k, zz + smer * .07 * k), .036 * k, .036 * k, LIATINA, 16)
        s.valec((sx * .10 * k, .085 * k, zz + smer * .065 * k), (sx * .10 * k, .085 * k, zz + smer * .10 * k), .042 * k, .036 * k, CERVENA, 16)
        rura(s, [(sx * .10 * k, .115 * k, zz + smer * .02 * k), (sx * .10 * k, .16 * k, zz + smer * .04 * k), (sx * .05 * k, .17 * k, zz + smer * .16 * k), (0, .075 * k, zz + smer * .22 * k), (0, .068 * k, zz + smer * .34 * k)], .008 * k, mat('#1f5f9c', 2, lesk=40), 8)
        m = 'uzavierky_' + ('2' if pred else '12')
        dopln(s, f'cast_{m}.{os_}', C(m, u))

    # --- redukcia: prídavná skriňa za rozvodovkou ---
    s, k = Stavba(), K
    s.kvader(-.16 * k, .02 * k, .40 * k, .56 * k, .03 * k, .17 * k, LIATINA, .018 * k), s.kvader(-.18 * k, -.155 * k, .42 * k, .54 * k, .05 * k, .15 * k, LIATINA, .006 * k)
    for i in range(4):
        s.kvader(-.13 * k + i * .035 * k, -.12 * k + i * .035 * k, .385 * k, .405 * k, .04 * k, .16 * k, LIATINA)
    for y in (.435, .525):
        for z in (.065, .135):
            s.valec((-.19 * k, y * k, z * k), (-.178 * k, y * k, z * k), .009 * k, .009 * k, KOV, 6)
    s.kvader(-.06 * k, -.02 * k, .55 * k, .63 * k, .09 * k, .11 * k, CERVENA, .003)
    dopln(s, 'cast_prevodovka_1', C('prevodovka_1'))

    # --- navijaky ---
    for i in (1, 2):
        s = Stavba()
        if velke:
            navijak(s, 3.24 + q8, .72, 0, 1.45, i == 2, 3.37 + q8)
            for q in (-1, 1):
                s.kvader(3.02 + q8, 3.38 + q8, .615, .86, q * .44 - .015, q * .44 + .015, OCEL, .004)
        else:
            y = (.965 if id == '4x4' else 1.095) + (.006 if i == 2 else 0)
            navijak(s, F + .615 * K, y, 0, K * .82, i == 2, F + .685 * K)
        dopln(s, f'cast_navijak_{i}', C(f'navijak_{i}'))

    # --- prídavná nádrž ---
    s = Stavba()
    hlinik = mat('#b4b8b8', 5, lesk=70)
    if velke:
        y0, y1, z0, z1 = .62, 1.12, .62, 1.10
        x0, x1 = (-1.10, -.66)
        if id == '8x8':  # za kabínou naprieč rámom, po stranách už miesto nie je
            x0, x1, y0, y1, z0, z1 = 1.50, 1.96, 1.40, 1.92, -.74, .74
    else:
        x0, x1, y0, y1, z0, z1 = (-.80, -.47, .40, .67, .52, .86) if id == '4x4' else (-1.02, -.62, .46, .76, .58, .95)
    s.kvader(x0, x1, y0, y1, z0, z1, hlinik, .03 * K)
    for t in (.22, .78):
        if id == '8x8':
            z = z0 + (z1 - z0) * t
            s.kvader(x0 - .006, x1 + .006, y0 - .006, y1 + .006, z - .022, z + .022, OCEL), s.kvader(x0 - .03, x1 + .03, 1.30, y0, z - .05, z + .05, OCEL, .004)
            continue
        x = x0 + (x1 - x0) * t
        s.kvader(x - .015 * K, x + .015 * K, y0 - .006, y1 + .006, z0 - .006, z1 + .006, OCEL)
        s.kvader(x - .015 * K, x + .015 * K, y1 - .02, y1 + .05 * K, z0 + .02, z0 + .06 * K, OCEL)
    s.valec(((x0 + x1) / 2, y1 - .01, z1 - .07 * K), ((x0 + x1) / 2, y1 + .035 * K, z1 - .07 * K), .035 * K, .035 * K, CERVENA, 16)
    rura(s, [(x1 - .05, y0 + .05, z0 + .02), (x1 + .10 * K, y0 + .05, z0 - .05 * K), (x1 + .16 * K, y0 + .09, z0 - .14 * K)], .012 * K, TMAVA, 8)
    dopln(s, 'cast_nadrz_1', C('nadrz_1'))

    # --- silnejší motor: turbo, medzichladič a hliníkový kryt hláv ---
    s, modra = Stavba(), mat('#1f5f9c', 2, lesk=40)
    if velke:
        x = 3.075 + q8
        s.kvader(x - .02, x + .02, 1.25, 1.57, -.44, .44, LIATINA)
        for i in range(15):
            s.kvader(x + .018, x + .032, 1.26 + i * .021, 1.268 + i * .021, -.43, .43, hlinik)
        for q in (-1, 1):
            s.kvader(x - .035, x + .04, 1.23, 1.59, q * .44, q * .53, hlinik, .012)
            rura(s, [(x, 1.56, q * .485), (x, 1.63, q * .485), (x - .06, 1.68, q * .50), (x - .35, 1.68, q * .50)], .038, modra, 14)
            s.valec((x, 1.585, q * .485), (x, 1.60, q * .485), .044, .044, KOV, 14)
    else:
        P = (lambda x, y, z: (x, y, z)) if id == '4x4' else (lambda x, y, z: (.97 + (x - .86) * 1.34, 1.19 + (y - 1.06) * 1.3, z * 1.15))
        sk = lambda x: 1.071 + (x - .86) * .094
        for x0, x1 in ((.845, 1.515),):
            p = [P(x, sk(x) + d, z) for x in (x0, x1) for d, z in ((-.05, -.10), (-.05, .105), (.008, .105), (.016, .085), (.016, -.08), (.008, -.10))]
            s.pridaj(p, [(k, (k + 1) % 6, 6 + (k + 1) % 6, 6 + k) for k in range(6)] + [tuple(range(6)), tuple(range(6, 12))], hlinik)
        for i in range(5):
            z = -.066 + i * .012
            s.pridaj([P(x, sk(x) + d, z + e) for x in (1.10, 1.49) for d, e in ((.014, 0), (.024, 0), (.024, .005), (.014, .005))], [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (0, 3, 2, 1), (4, 5, 6, 7)], hlinik)
        r = K
        t = lambda x, y, z: P(x, y, z)
        liat = mat('#6b4636', 4)
        s.valec(t(1.36, 1.0, -.35), t(1.42, 1.0, -.35), .062 * r, .070 * r, liat, 18), s.valec(t(1.42, 1.0, -.35), t(1.455, 1.0, -.35), .040 * r, .040 * r, KOV, 14), s.valec(t(1.455, 1.0, -.35), t(1.51, 1.0, -.35), .072 * r, .058 * r, hlinik, 20), s.valec(t(1.51, 1.0, -.35), t(1.535, 1.0, -.35), .036 * r, .036 * r, hlinik, 16)
        rura(s, [t(1.36, .97, -.35), t(1.30, .93, -.30), t(1.28, .92, -.20)], .026 * r, liat, 12)
        rura(s, [t(1.48, 1.05, -.36), t(1.49, 1.13, -.33), t(1.49, 1.165, -.24), t(1.49, 1.175, .05), t(1.48, 1.13, .17), t(1.44, 1.05, .195)], .028 * r, modra, 14)
        for a_, b_ in ((t(1.49, 1.170, -.20), t(1.49, 1.171, -.175)), (t(1.49, 1.174, .01), t(1.49, 1.175, .035))):
            s.valec(a_, b_, .032 * r, .032 * r, KOV, 14)
    dopln(s, 'cast_motor_1', C('motor_1'))
    print('CASTI', id, 'hotové')


for id, a in AUTA.items():
    vozidlo(id, a)
bpy.ops.wm.save_mainfile(compress=True)
