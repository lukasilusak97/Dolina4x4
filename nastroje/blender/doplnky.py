# Jednorazové doplnenie modelov: pohyblivé stierače, majáky, svetelné rampy a značky (oko vodiča, výfuk, svetlá) do vozidla.blend, benzínka do svet.blend.
# Čo už v súbore je, sa druhýkrát nepridá. Použitie: blender --background Modely/<súbor>.blend --python nastroje/blender/doplnky.py -- vozidla|benzinka
import bpy, bmesh, json, math, os, sys
from mathutils import Matrix, Vector

KOREN = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OSI = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))  # web (x dopredu, y hore, z doprava) -> Blender (z hore)
B = lambda x, y, z: Vector((x, -z, y))


def lin(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c]


def mat(farba, vrstva=0, svetlo=0, lesk=0, cisty=0, obr=None):
    vrstvy = ['telo', 'lak', 'plast', 'plat', 'odliatok', 'kov', 'latka', 'sklo', 'chladic', 'ryhy', 'hrdza', 'blato', 'guma', 'drevo']
    meno = ' '.join([obr or vrstvy[vrstva], farba] + ([f'svetlo{svetlo}'] if svetlo else []) + (['cisty'] if cisty else []))
    m = bpy.data.materials.get(meno)
    if m:
        return m
    m = bpy.data.materials.new(meno)
    m['vrstva'], m['svetlo'], m['lesk'], m['cisty'] = vrstva, svetlo, lesk, cisty
    if obr:
        m['obr'] = obr
    m.diffuse_color = (*lin(farba), 1)
    m.use_nodes = True
    n = m.node_tree.nodes
    p = next(x for x in n if x.type == 'BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value = (*lin(farba), 1)
    p.inputs['Roughness'].default_value = .75 - .5 * lesk / 255
    if obr:
        t = n.new('ShaderNodeTexImage')
        t.image = bpy.data.images.load(os.path.join(KOREN, 'Assets', 'Dolina', 'Textury', obr + '.png'), check_existing=True)
        m.node_tree.links.new(t.outputs['Color'], p.inputs['Base Color'])
    return m


class Stavba:
    """Skladá sieť z kvádrov a valcov vo webových súradniciach. T posunie a otočí všetko, čo sa pridá potom."""
    T = Matrix()

    def __init__(s):
        s.bm, s.maty = bmesh.new(), []
        s.uv = s.bm.loops.layers.uv.new('UV')

    def m(s, m):
        if m not in s.maty:
            s.maty.append(m)
        return s.maty.index(m)

    def pridaj(s, body, plochy, m, hladke=False):
        i, v = s.m(m), [s.bm.verts.new(B(*(s.T @ Vector(p)))) for p in body]
        von = []
        for f in plochy:
            q = s.bm.faces.new([v[k] for k in f])
            q.material_index, q.smooth = i, hladke
            von.append(q)
        return von

    def kvader(s, x0, x1, y0, y1, z0, z1, m, skos=0.):
        x0, x1, y0, y1, z0, z1 = min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), min(z0, z1), max(z0, z1)
        p = [(x, y, z) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
        f = s.pridaj(p, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], m)
        if skos:
            r = bmesh.ops.bevel(s.bm, geom=list({e for q in f for e in q.edges}), offset=skos, segments=1, affect='EDGES', profile=.5, material=s.m(m))
            f = r['faces']
        return f

    def valec(s, a, b, r0, r1, m, n=14, kryt=True):
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        u = d.cross(Vector((0, 1, 0)) if abs(d.y) < .9 else Vector((1, 0, 0))).normalized()
        w = d.cross(u)
        p = [tuple(c + (u * math.cos(k * math.tau / n) + w * math.sin(k * math.tau / n)) * r) for c, r in ((a, r0), (b, r1)) for k in range(n)]
        s.pridaj(p, [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)], m, True)
        if kryt:
            for c in (0, n):
                s.pridaj(p[c:c + n], [tuple(range(n))], m)

    def obraz(s, rohy, m, uv=(0, 0, 1, 1)):  # rohy: ľavý dolný, pravý dolný, pravý horný, ľavý horný pri pohľade spredu
        f = s.pridaj(rohy, [(0, 1, 2, 3)], m)[0]
        for l, k in zip(f.loops, ((uv[0], uv[1]), (uv[2], uv[1]), (uv[2], uv[3]), (uv[0], uv[3]))):
            l[s.uv].uv = k

    def objekt(s, nazov, kol, rodic, **vlast):
        nie = [f for f in s.bm.faces if s.maty[f.material_index].get('obr') is None]
        bmesh.ops.recalc_face_normals(s.bm, faces=nie)
        me = bpy.data.meshes.new(nazov)
        s.bm.to_mesh(me)
        for m in s.maty:
            me.materials.append(m)
        o = bpy.data.objects.new(nazov, me)
        for k, h in vlast.items():
            o[k] = h
        o.parent = rodic
        kol.objects.link(o)
        return o


def uzol(kol, rodic, auto, meno, web):
    o = bpy.data.objects.new(f'{auto}.{meno}', None)
    o.empty_display_size, o['uzol'] = .06, meno
    kol.objects.link(o)
    o.parent = rodic
    o.matrix_local = OSI @ web @ OSI.inverted()
    return o


def ram_osi(p, x, y, z):
    return Matrix(((x[0], y[0], z[0], p[0]), (x[1], y[1], z[1], p[1]), (x[2], y[2], z[2], p[2]), (0, 0, 0, 1)))


posun = lambda *p: Matrix.Translation(Vector(p))
# pevné rozmery kabín sú v metroch od prvej nápravy ako vo webovej verzii (web/kabiny.js); f posúva prvú nápravu do stredu rámu
AUTA = {
    '4x4': dict(f=1.3, sklo=((-.62, 1.40), (-.86, 1.97)), stare=[(-.08, .47), (.462, .47)], y0=1.45, stierace=[(-.12, .47), (.46, .47)], strecha=2.035, oko=(-1.30, 1.735, -.373), vyfuk=((-.66, .55, -.89), (0, -.25, -1), 1, 1), rampa=(-.90, .46), majak=[(-1.45, -.42)]),
    '6x6g': dict(f=1.428 * 1.119, sklo=((-.76, 1.57), (-.98, 2.17)), stare=[(-.08, .5208), (.5115, .5208)], y0=1.62, stierace=[(-.15, .50), (.50, .50)], strecha=2.235, oko=(-1.36, 1.91, -.413), vyfuk=((-.79, .55, -.90), (0, -.25, -1), 1.119, 1), rampa=None, majak=[(-1.75, -.45)]),
    '6x6': dict(f=1.95, sklo=((1.33, 2.02), (1.14, 2.98)), stare=[(-.12, .56), (.62, .56), (-.80, -.52)], y0=2.07, stierace=[(-.27, .64), (.31, .64), (.89, .64)], strecha=3.07, oko=(.24, 2.62, -.62), vyfuk=((-.62 - .16 - .19, 3.18, -.80), (-.95, .3, 0), 1, 0), rampa=(1.10, .56), majak=None),
    '8x8': dict(f=3.6, sklo=((1.33, 2.02), (1.14, 3.12)), stare=[(-.12, .56), (.62, .56), (-.80, -.52)], y0=2.07, stierace=[(-.27, .64), (.31, .64), (.89, .64)], strecha=3.21, oko=(.24, 2.62, -.62), vyfuk=((-1.02 - .16 - .19, 3.32, -.80), (-.95, .3, 0), 1, 0), rampa=None, majak=None),
}


def kusy(bm):
    videne, von = set(), []
    for v in bm.verts:
        if v.index in videne:
            continue
        videne.add(v.index)
        k, kopa = [v], [v]
        while kopa:
            for e in kopa.pop().link_edges:
                for q in e.verts:
                    if q.index not in videne:
                        videne.add(q.index)
                        k.append(q)
                        kopa.append(q)
        von.append(k)
    return von


def obal(k):  # rozsah vo webe
    x, y, z = [v.co.x for v in k], [v.co.z for v in k], [-v.co.y for v in k]
    return min(x), max(x), min(y), max(y), min(z), max(z)


def vozidlo(id, a):
    kol = bpy.data.collections[id]
    ram = next(o for o in kol.all_objects if o.get('uzol') == 'ram')
    if any(o.get('uzol') == 'oko' for o in kol.all_objects):
        return print('DOPLNKY', id, 'už má doplnky')
    f = a['f']
    telo = next(o for o in kol.all_objects if o.type == 'MESH' and o.parent == ram and o.get('typ', 'telo') == 'telo' and not o.get('meno'))
    me = telo.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.index_update()
    (xa, ya), (xb, yb) = a['sklo']
    xf = lambda y: f + xa + (xb - xa) * (y - ya) / (yb - ya) + (.022 if len(a['stierace']) == 2 else .03)
    hranice = [(z - max(0, l), z + max(0, -l)) for z, l in a['stare']]
    prec, svetla, zmena = [], [], {}

    def ine(slot, svetlo):  # materiál s iným číslom svetla
        if (slot, svetlo) not in zmena:
            m = me.materials[slot]
            n = m.copy()
            n.name = m.name.replace('svetlo%d' % m['svetlo'], 'svetlo%d' % svetlo)
            n['svetlo'] = svetlo
            me.materials.append(n)
            zmena[slot, svetlo] = len(me.materials) - 1
        return zmena[slot, svetlo]
    for k in kusy(bm):
        x0, x1, y0, y1, z0, z1 = obal(k)
        if y0 > a['y0'] - .055 and y1 < a['y0'] + .075 and x0 > xf(a['y0']) - .075 and x1 < xf(a['y0']) + .065 and any(z0 > p - .035 and z1 < q + .035 for p, q in hranice):
            prec.append(k)
            continue
        plochy = {p for v in k for p in v.link_faces}
        s = {me.materials[p.material_index].get('svetlo', 0) for p in plochy}
        if len(s) != 1 or s == {0}:
            continue
        s = s.pop()
        if y0 > a['strecha'] - .12 and s in (2, 5, 7):  # na streche: maják má svetlo 8, rampa 9 a jej odrazové plochy 10
            s = {2: 9, 5: 8, 7: 10}[s]
            for p in plochy:
                p.material_index = ine(p.material_index, s)
        svetla.append((s, x0, x1, (y0 + y1) / 2, (z0 + z1) / 2, max(y1 - y0, z1 - z0) / 2))
    print('DOPLNKY', id, 'staré stierače: kusov', len(prec), 'materiálov svetiel', sorted({s[0] for s in svetla}))
    bmesh.ops.delete(bm, geom=[v for k in prec for v in k], context='VERTS')
    bm.to_mesh(me)
    bm.free()

    plast, guma, kov, ram_m = mat('#343637', 2), mat('#0b0c0c', 2), mat('#aeb2b3', 5, lesk=90), mat('#1d1e1f', 2)
    vz = Vector((xb - xa, yb - ya, 0)).normalized()  # hore po skle
    N = Vector((vz.y, -vz.x, 0))
    for i, (z, L) in enumerate(a['stierace']):
        y = a['y0'] - .03
        u = uzol(kol, ram, id, f'stierac{i}', ram_osi((xf(y), y, z), (0, 0, -1), vz, N))
        s = Stavba()  # x pozdĺž lišty, y hore po skle, z od skla
        s.valec((0, 0, -.045), (0, 0, .024), .013, .013, kov, 12)
        s.valec((0, 0, .008), (0, 0, .030), .019, .015, plast, 14)
        s.kvader(-.02, L * .30, -.010, .010, .014, .028, plast, .003)
        s.kvader(L * .28, L * .60, -.0055, .0055, .018, .024, plast, .002)
        s.kvader(L * .53, L * .63, -.010, .010, .004, .026, plast, .003)
        s.kvader(L * .22, L * .98, -.0065, .0065, -.004, .007, plast, .002)
        s.kvader(L * .36, L * .82, -.0045, .0045, .006, .011, plast)
        s.kvader(L * .20, L, -.0022, .0022, -.020, -.003, guma)
        s.objekt(f'{id}.stierac{i}', kol, u, drobne=1)

    s = Stavba()
    st = a['strecha']
    if a['rampa']:  # svetelná rampa z malých štvorcových svetiel
        x, w = f + a['rampa'][0], a['rampa'][1]
        s.kvader(x, x + .062, st + .035, st + .105, -w, w, ram_m, .008)
        for q in (-1, 1):
            s.kvader(x + .012, x + .05, st - .06, st + .045, q * (w - .10) - .012, q * (w - .10) + .012, plast, .003)
        for k in range(7):
            s.kvader(x - .012, x + .002, st + .040, st + .100, -w + .05 + k * (2 * w - .1) / 6 - .008, -w + .05 + k * (2 * w - .1) / 6 + .008, ram_m)
        n = 10
        for k in range(n):
            z0 = -w + .02 + k * (2 * w - .04) / n
            z1 = z0 + (2 * w - .04) / n
            s.kvader(x + .060, x + .0635, st + .044, st + .096, z0 + .006, z1 - .006, mat('#c9cdcc', 0, 10, 60, 1))
            s.kvader(x + .062, x + .066, st + .058, st + .082, (z0 + z1) / 2 - .014, (z0 + z1) / 2 + .014, mat('#fff6e4', 0, 9, 0, 1))
        for q in (-.5, .5):
            svetla.append((9, x, x + .07, st + .07, q * w, .11))
    for (mx, mz) in a['majak'] or []:
        x = f + mx
        s.valec((x, st - .03, mz), (x, st + .028, mz), .078, .070, ram_m, 20)
        s.valec((x, st + .028, mz), (x, st + .036, mz), .066, .066, kov, 20)
        o = mat('#e07a18', 7, 8, 40)
        s.valec((x, st + .036, mz), (x, st + .118, mz), .058, .054, o, 20, False)
        s.valec((x, st + .118, mz), (x, st + .146, mz), .054, .030, o, 20)
        svetla.append((8, x - .06, x + .06, st + .09, mz, .06))
    if s.bm.faces:
        s.objekt(f'{id}.strecha', kol, ram)

    uzol(kol, ram, id, 'oko', posun(f + a['oko'][0], *a['oko'][1:]))
    p, d, k, v_rame = a['vyfuk']
    d = Vector(d).normalized()
    z = d.cross(Vector((0, 1, 0))).normalized()
    uzol(kol, ram, id, 'vyfuk', ram_osi((p[0] * k + (0 if v_rame else f), p[1] * k, p[2] * k), d, z.cross(d), z))
    # stredy svetiel pre žiaru okolo nich a pre kužele, ktoré svietia na okolie
    ake, pouzite, c = {6: 1, 7: 2, 10: 9, 3: 3, 4: 4, 5: 5, 8: 8, 9: 9}, [], 0
    for s, x0, x1, y, z, r in sorted(svetla, key=lambda q: -q[5]):
        if s not in ake or r < .02:
            continue
        x = x0 if s in (3, 4) or s == 5 and x0 < 0 else (x0 + x1) / 2 if s == 8 else x1
        t = ake[s]
        if any(t == q[0] and (Vector((x, y, z)) - q[1]).length < .09 for q in pouzite):
            continue
        pouzite.append((t, Vector((x, y, z))))
        uzol(kol, ram, id, f'lampa_{t}_{round(r * 1000)}_{c}', posun(x, y, z))
        c += 1
    print('DOPLNKY', id, 'svetlá', sorted((t, *(round(q, 2) for q in p)) for t, p in pouzite))


def benzinka():
    kol = bpy.data.collections['stavby']
    if any(o.get('meno') == 'benzinka' for o in kol.all_objects):
        return print('DOPLNKY benzínka už v súbore je')
    koren = next(o for o in kol.all_objects if 'koren' in o)
    d = json.load(open(os.path.join(KOREN, 'Assets', 'Dolina', 'Resources', 'stavby.json'), encoding='utf8'))['benzinka']
    beton, biela, oranz, tmava, kov, sklo, drevo, hrdza = mat('#8d8a82', 4), mat('#c9c5b8', 1, lesk=20), mat('#c2491f', 1, lesk=30), mat('#26282a', 2), mat('#9aa0a2', 5, lesk=90), mat('#1c2527', 0, lesk=150, cisty=1), mat('#7a5c3c', 6), mat('#6d4a36', 4)
    lampa, okno = mat('#fff3da', 0, 11, 0, 1), mat('#e9d9b0', 0, 12, 0, 1)
    ob = mat('#ffffff', 0, 0, 0, 1, 'benzinka')
    s, z0 = Stavba(), -2  # x pozdĺž cesty, z od cesty; z0 je os ostrovčeka
    s.kvader(-9, 9, -.35, .045, z0 - 5.2, z0 + 5.2, beton, .03)
    s.kvader(-4.9, 4.9, .04, .18, z0 - .62, z0 + .62, beton, .05)
    for q in (-1, 1):
        s.kvader(q * 4.55 - .3, q * 4.55 + .3, .18, .20, z0 - .6, z0 + .6, oranz)
        s.valec((q * 4.75, .15, z0), (q * 4.75, .85, z0), .06, .06, oranz, 14)
        s.valec((q * 4.2, .15, z0), (q * 4.2, 4.65, z0), .13, .13, biela, 18)
        s.valec((q * 4.2, .15, z0), (q * 4.2, .55, z0), .16, .16, tmava, 18)
        s.kvader(q * 4.2 - .28, q * 4.2 + .28, 4.48, 4.62, z0 - .28, z0 + .28, kov, .02)
    # prístrešok
    s.kvader(-6.4, 6.4, 4.62, 5.12, z0 - 3.9, z0 + 3.9, biela, .02)
    s.kvader(-6.43, 6.43, 4.70, 4.86, z0 - 3.93, z0 + 3.93, oranz)
    s.kvader(-6.2, 6.2, 5.12, 5.16, z0 - 3.7, z0 + 3.7, hrdza)
    for x in (-4, 0, 4):
        for z in (-2.1, 2.1):
            s.kvader(x - .62, x + .62, 4.585, 4.63, z0 + z - .16, z0 + z + .16, kov)
            s.kvader(x - .56, x + .56, 4.575, 4.59, z0 + z - .11, z0 + z + .11, lampa)
    for q in (-1, 1):
        z = z0 + q * 3.945
        s.obraz([(-q * 1.9, 4.66, z), (q * 1.9, 4.66, z), (q * 1.9, 5.08, z), (-q * 1.9, 5.08, z)], ob, (0, .78, 1, 1))
    # stojany
    for x in (-1.5, 1.5):
        s.kvader(x - .40, x + .40, .18, .30, z0 - .25, z0 + .25, tmava)
        s.kvader(x - .38, x + .38, .30, 1.98, z0 - .23, z0 + .23, biela, .03)
        s.kvader(x - .39, x + .39, 1.72, 1.90, z0 - .24, z0 + .24, oranz)
        for q in (-1, 1):
            z = z0 + q * .236
            s.obraz([(x - q * .30, 1.20, z), (x + q * .30, 1.20, z), (x + q * .30, 1.64, z), (x - q * .30, 1.64, z)], ob, (0, .30, .5, .76))
            s.kvader(x + q * .39 - .045, x + q * .39 + .045, .95, 1.28, z0 - .11, z0 + .11, tmava, .01)  # držiak s pištoľou a hadica
            s.kvader(x + q * .455 - .02, x + q * .455 + .02, 1.02, 1.24, z0 - .025, z0 + .025, kov, .006)
            h = [Vector((x + q * (.46 + .10 * math.sin(k / 10 * math.pi)), 1.05 - .72 * math.sin(k / 10 * math.pi) + .55 * k / 10, z0 + .02 + .10 * k / 10)) for k in range(11)]
            for a, b in zip(h, h[1:]):
                s.valec(a, b, .016, .016, tmava, 7, False)
    # búdka s pokladňou
    s.kvader(-3.75, 3.75, -.3, .12, 5.35, 9.45, beton, .02)
    s.kvader(-3.6, 3.6, .12, 3.05, 5.5, 9.3, biela)
    s.kvader(-3.62, 3.62, .12, .62, 5.48, 9.32, oranz)
    s.kvader(-3.95, 3.95, 3.05, 3.22, 4.75, 9.6, hrdza, .02)
    s.kvader(-3.97, 3.97, 3.03, 3.12, 4.73, 9.62, tmava)
    for a, b in ((-3.2, -.9), (1.35, 3.2)):
        s.kvader(a - .07, b + .07, .95, 2.45, 5.455, 5.50, tmava)
        s.kvader(a, b, 1.02, 2.38, 5.445, 5.46, okno)
        for k in range(1, 3):
            x = a + (b - a) * k / 3
            s.kvader(x - .025, x + .025, 1.02, 2.38, 5.43, 5.46, tmava)
    s.kvader(-.45, .75, .12, 2.35, 5.455, 5.50, tmava)
    s.kvader(-.35, .65, .9, 2.25, 5.44, 5.46, sklo)
    s.kvader(-.35, .65, .2, .85, 5.44, 5.46, oranz)
    s.kvader(.52, .56, 1.05, 1.35, 5.40, 5.45, kov)
    s.kvader(-3.3, -2.3, .12, .24, 4.7, 5.3, drevo)
    s.valec((3.0, .12, 4.95), (3.0, .98, 4.95), .29, .29, mat('#2f5f86', 1, lesk=30), 18)
    s.valec((2.3, .12, 5.0), (2.3, .98, 5.0), .29, .29, oranz, 18)
    # totem pri ceste
    s.kvader(-12.95, -12.05, -.3, .15, -7.45, -6.55, beton, .03)
    for q in (-1, 1):
        s.valec((-12.5, .1, -7 + q * .55), (-12.5, 6.4, -7 + q * .55), .07, .07, kov, 12)
    s.kvader(-12.62, -12.38, 3.0, 6.5, -8.0, -6.0, tmava, .02)
    for q in (-1, 1):
        x = -12.5 + q * .125
        s.obraz([(x, 3.08, -7 + q * .95), (x, 3.08, -7 - q * .95), (x, 6.42, -7 - q * .95), (x, 6.42, -7 + q * .95)], ob, (.5, 0, 1, .76))
    for (x, z) in ((-9.5, 6), (9.5, 6), (9.5, 2)):
        s.valec((x, -.2, z), (x, .9, z), .07, .07, oranz, 12)
    web = Matrix.Translation(Vector((d['x'], d['y'], d['z']))) @ Matrix.Rotation(d['ry'], 4, 'Y')
    # nápis má vlastnú textúru, preto je to zvláštny objekt
    for typ in ('telo', 'obr'):
        q = Stavba.__new__(Stavba)
        q.bm, q.maty = s.bm.copy(), s.maty
        q.uv = q.bm.loops.layers.uv['UV']
        i = s.maty.index(ob)
        bmesh.ops.delete(q.bm, geom=[f for f in q.bm.faces if (f.material_index == i) != (typ == 'obr')], context='FACES')
        o = q.objekt('stavby.benzinka' + ('' if typ == 'telo' else '.obr.benzinka'), kol, koren, meno='benzinka', **({} if typ == 'telo' else {'typ': 'obr', 'obr': 'benzinka'}))
        o.matrix_local = OSI @ web @ OSI.inverted()
        if typ == 'obr':
            n = o.data.polygons
            print('DOPLNKY nápisov', len(n))
    print('DOPLNKY benzínka hotová')


if __name__ == '__main__':
    if sys.argv[sys.argv.index('--') + 1] == 'vozidla':
        for id, a in AUTA.items():
            vozidlo(id, a)
    else:
        benzinka()
    bpy.ops.wm.save_mainfile(compress=True)
