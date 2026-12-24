# Jednorazové doplnenie modelov pre obchod a servis: otváracia kapota, nádobky a batéria v motorovom priestore; obchod na benzínke a tovar.
# Čo už v súbore je, sa druhýkrát nepridá. Použitie: blender --background Modely/<súbor>.blend --python nastroje/blender/servis.py -- vozidla|svet
import bpy, bmesh, json, math, os, sys
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from doplnky import KOREN, OSI, Stavba, kusy, mat, obal, posun, uzol

DRUHY = ['olej', 'chladiaca', 'ostrekovac', 'brzdova', 'bateria', 'filter']
OY = lambda u: Matrix.Rotation(u, 4, 'Y')


def nalepka(s, i, x, y0, y1, w, sirka=1):
    """Etiketa na ploche otočenej do +x."""
    u, v = i % 4 / 4, 1 - i // 4 / 3
    s.obraz([(x, y0, w), (x, y0, -w), (x, y1, -w), (x, y1, w)], mat('#ffffff', 0, 0, 0, 1, 'tovar'), (u + .002, v - 1 / 3 + .003, u + sirka / 4 - .002, v - .003))


def kanister(s, farba, viecko, w, h, d, i, hrdlo=.024):
    m, k = mat(farba, 2, lesk=40), mat(viecko, 2, lesk=30)
    s.kvader(-d, d, 0, h * .80, -w, w, m, .014)
    s.kvader(-d * .82, d * .82, h * .78, h * .88, -w * .92, w * .92, m, .012)
    s.kvader(-d * .28, d * .28, h * .86, h * .98, -w * .70, -w * .50, m, .006), s.kvader(-d * .28, d * .28, h * .86, h * .98, w * .10, w * .30, m, .006)  # ucho
    s.kvader(-d * .28, d * .28, h * .95, h, -w * .72, w * .32, m, .006)
    s.valec((0, h * .86, w * .66), (0, h * .97, w * .66), hrdlo * .8, hrdlo * .8, m, 14)
    s.valec((0, h * .92, w * .66), (0, h, w * .66), hrdlo, hrdlo, k, 14)
    nalepka(s, i, d + .0015, h * .12, h * .68, min(w * .84, h * .30))


def bateria(s, etiketa=True):
    s.kvader(-.085, .085, 0, .155, -.135, .135, mat('#1b1d1f', 2, lesk=20), .008)
    s.kvader(-.088, .088, .150, .185, -.138, .138, mat('#8f2219', 2, lesk=30), .008)
    for q, f in ((-1, '#3d4144'), (1, '#b3261c')):
        s.valec((.04, .18, q * .095), (.04, .205, q * .095), .011, .010, mat('#b7bcbd', 5, lesk=90), 12)
        s.valec((.04, .182, q * .095), (.04, .190, q * .095), .020, .020, mat(f, 2), 14)
    for q in (-1, 1):
        s.kvader(-.02, .0, .185, .215, q * .10 - .008, q * .10 + .008, mat('#2b2d2f', 2), .002)
    s.kvader(-.02, .0, .208, .218, -.108, .108, mat('#2b2d2f', 2), .003)
    if etiketa:
        nalepka(s, 4, .0866, .012, .142, .070)


def tovar(s, i):
    if i == 0:
        kanister(s, '#26282a', '#c2491f', .105, .30, .062, 0)
    elif i == 1:
        kanister(s, '#2a7f58', '#e8e4d8', .115, .32, .066, 1)
    elif i == 2:
        kanister(s, '#2f78b4', '#f0ede2', .095, .27, .055, 2)
    elif i == 3:
        m = mat('#b5271d', 2, lesk=40)
        s.valec((0, 0, 0), (0, .15, 0), .040, .040, m, 20), s.valec((0, .15, 0), (0, .185, 0), .040, .016, m, 20), s.valec((0, .18, 0), (0, .212, 0), .019, .019, mat('#17181a', 2), 14)
        nalepka(s, 3, .0405, .02, .135, .026)
    elif i == 4:
        bateria(s)
    else:
        papier, kov, guma = mat('#d8c89a', 6), mat('#9aa0a2', 5, lesk=60), mat('#1c1d1e', 2)
        s.valec((0, .012, 0), (0, .228, 0), .098, .098, papier, 48)
        for k in range(24):
            u = k * math.tau / 24
            s.kvader(math.cos(u) * .099 - .002, math.cos(u) * .099 + .002, .014, .226, math.sin(u) * .099 - .002, math.sin(u) * .099 + .002, mat('#a8966a', 6))
        for y in (0, .222):
            s.valec((0, y, 0), (0, y + .018, 0), .106, .106, guma, 30)
        s.valec((0, .239, 0), (0, .242, 0), .062, .062, kov, 24)
        s.pridaj([(.104, .05, z) for z in (.05, -.05)] + [(.104, .19, z) for z in (-.05, .05)], [(0, 1, 2, 3)], guma)
        nalepka(s, 5, .1055, .055, .185, .048)


def rozdel(s, nazov, kol, rodic, **v):
    """Etikety majú vlastnú textúru, preto sú zvláštna sieť."""
    von = []
    for typ in ('telo', 'obr'):
        q = Stavba.__new__(Stavba)
        q.bm, q.maty = s.bm.copy(), s.maty
        q.uv = q.bm.loops.layers.uv['UV']
        bmesh.ops.delete(q.bm, geom=[f for f in q.bm.faces if (s.maty[f.material_index].get('obr') is not None) != (typ == 'obr')], context='FACES')
        if q.bm.faces:
            von.append(q.objekt(nazov + ('' if typ == 'telo' else '.obr.tovar'), kol, rodic, **v, **({} if typ == 'telo' else {'typ': 'obr', 'obr': 'tovar'})))
    return von


# ---------- vozidlá ----------
def nadobka(s, x0, x1, y0, y1, z0, z1, telo, viecko, r=.026, kvapalina=None):
    m = mat(telo, 2, lesk=40)
    if kvapalina:
        s.kvader(x0, x1, y0, y0 + (y1 - y0) * .55, z0, z1, mat(kvapalina, 2, lesk=50), .008), s.kvader(x0, x1, y0 + (y1 - y0) * .53, y1, z0, z1, m, .010)
    else:
        s.kvader(x0, x1, y0, y1, z0, z1, m, .012)
    x, z = (x0 + x1) / 2, (z0 + z1) / 2
    s.valec((x, y1 - .005, z), (x, y1 + .014, z), r * .8, r * .8, m, 16), s.valec((x, y1 + .010, z), (x, y1 + .034, z), r, r * .94, mat(viecko, 2, lesk=30), 18)
    return x, y1 + .03, z


def vozidlo(id):
    kol = bpy.data.collections[id]
    if any(o.get('uzol') == 'kapota' for o in kol.all_objects):
        return print('SERVIS', id, 'už má kapotu')
    ram = next(o for o in kol.all_objects if o.get('uzol') == 'ram')
    velke, dlhe = id in ('6x6', '8x8'), id == '8x8'
    if id == '4x4':
        P, os_ = (lambda x, y, z: (x, y, z)), (.66, 1.395)
        je = lambda x0, x1, y0, y1, z0, z1: x0 > .6 and x1 < 1.82 and y0 > 1.2 and y1 < 1.45 and abs(z0) < .7 and abs(z1) < .7 and (x1 - x0 > .1 or x0 > .76 and x1 < 1.05 and y0 > 1.36)
    elif id == '6x6g':
        P, os_ = (lambda x, y, z: (.81 + (x - .65) * 1.217, y * 1.13, z * 1.15)), (.82, 1.58)
        je = lambda x0, x1, y0, y1, z0, z1: x0 > .78 and x1 < 2.23 and y0 > 1.39 and y1 < 1.63 and abs(z0) < .78 and abs(z1) < .78 and (x1 - x0 > .1 or x0 > .92 and x1 < 1.21 and y0 > 1.54)
    else:
        q = 1.65 if dlhe else 0
        P, os_ = (lambda x, y, z: (x + q, y, z)), (3.24 + q, 1.87)
        je = lambda x0, x1, y0, y1, z0, z1: x0 > 3.05 + q and x1 < 3.33 + q and y0 > 1.2 and y1 < 1.89 and abs(z0) < .93 and abs(z1) < .93
    k = uzol(kol, ram, id, 'kapota', posun(*os_, 0))
    bpy.context.view_layer.update()
    for o in [o for o in kol.all_objects if o.type == 'MESH' and o.parent == ram and not o.get('meno') and o.name in (f'{id}.ram.001', f'{id}.ram.obr.znacky_{id}')]:
        M = ram.matrix_world.inverted() @ o.matrix_world
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.transform(M), bm.verts.index_update()
        nase = {v.index for c in kusy(bm) if je(*obal(c)) for v in c}
        if not nase:
            continue
        druhy = bm.copy()
        bm.verts.ensure_lookup_table(), druhy.verts.ensure_lookup_table()
        bmesh.ops.delete(druhy, geom=[v for v in druhy.verts if v.index not in nase], context='VERTS')
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.index in nase], context='VERTS')
        me = o.data.copy()
        druhy.to_mesh(me)
        bm.transform(M.inverted()), bm.to_mesh(o.data)
        n = bpy.data.objects.new(o.name.replace('.ram.', '.kapota.'), me)
        for key in ('typ', 'obr', 'priehladne', 'drsnost'):
            if key in o:
                n[key] = o[key]
        kol.objects.link(n)
        n.parent = k
        n.matrix_local = Matrix.Translation(-k.matrix_local.translation)
        print('SERVIS', id, o.name, 'vrcholov v kapote', len(nase))
    s, body = Stavba(), {}
    kov, tmava, plech = mat('#aeb2b3', 5, lesk=60), mat('#17181a', 2), mat('#3a3c3d', 2)
    if velke:
        for z0, z1 in ((.56, .89), (-.89, -.56)):  # poličky po stranách chladiča
            s.kvader(*[P(x, 0, 0)[0] for x in (2.80, 3.06)], 1.245, 1.265, z0, z1, plech), s.kvader(*[P(x, 0, 0)[0] for x in (2.80, 3.06)], 1.525, 1.54, z0, z1, plech), s.kvader(*[P(x, 0, 0)[0] for x in (2.79, 2.805)], 1.245, 1.80, z0, z1, plech)
        K = [((2.86, 1.54, -.88), (3.04, 1.70, -.60)), ((2.88, 1.54, .74), (3.04, 1.70, .88)), ((2.92, 1.54, .59), (3.02, 1.68, .67))]
        bat, bk, fil = P(2.95, 1.265, .725), OY(0), ((2.84, 1.395, -.735), (3.05, 1.395, -.735), .112)
        oc = P(3.075, 1.52, -.10)
        s.valec(P(3.0, 1.40, -.10), oc, .024, .024, mat('#42574f', 1), 14)
        body['vypust'] = P(2.75, 1.0, 0)
    else:
        K = [((1.38, .95, .33), (1.56, 1.15, .53)), ((1.38, .95, -.57), (1.56, 1.14, -.43)), ((.69, 1.08, -.54), (.78, 1.19, -.45))]
        for (x0, y0, z0), (x1, y1, z1) in K[:2]:
            s.kvader(*[v for a, b in zip(P(x0 - .015, y0 - .015, z0 - .015), P(x1 + .015, y0, z1 + .015)) for v in (a, b)], plech)
        s.kvader(*[v for a, b in zip(P(.79, .915, .33), P(1.01, .93, .55)) for v in (a, b)], plech)
        for x0, x1, z in ((.86, .90, .40), (1.45, 1.49, .40), (1.45, 1.49, -.47)):
            s.kvader(*[v for a, b in zip(P(x0, .78, z - .03), P(x1, .935, z + .03)) for v in (a, b)], plech)
        bat, bk, fil = P(.90, .93, .44), OY(0), None
        oc = P(1.013, 1.085, .035)
        s.valec((oc[0], oc[1] - .06, oc[2]), oc, .021, .021, mat('#42574f', 1), 14)
        body['vypust'] = P(1.45, .70, 0)
        body['filter'] = P(1.0, 1.20, -.30)
    # olej: žltý uzáver a mierka
    s.valec(oc, (oc[0] + (.02 if velke else 0), oc[1] + (.022 if velke else .028), oc[2]), .034, .031, mat('#d9a51c', 2, lesk=30), 18)
    m = P(3.05, 1.60, .10) if velke else P(1.23, 1.0, .19)
    s.valec((m[0], m[1] - .12, m[2]), m, .005, .005, kov, 8), s.valec((m[0], m[1], m[2] - .014), (m[0], m[1], m[2] + .014), .012, .012, mat('#d9a51c', 2), 12)
    body['olej'] = (oc[0], oc[1] + .03, oc[2])
    for meno, (a, b), v, kv, r in zip(('chladiaca', 'ostrekovac', 'brzdova'), K, ('#1c1e1f', '#2f78b4', '#17181a'), ('#3d9a6c', '#5a9fd0', '#b9a35c'), (.034, .034, .024)):
        a, b = P(*a), P(*b)
        body[meno] = nadobka(s, a[0], b[0], a[1], b[1], a[2], b[2], '#cfd2c6', v, r, kv)
    if fil:
        a, b, r = P(*fil[0]), P(*fil[1]), fil[2]
        s.valec(a, b, r, r, tmava, 26), s.valec((b[0] - .002, b[1], b[2]), (b[0] + .012, b[1], b[2]), r * .93, r * .86, plech, 26)
        for x in (.05, .16):
            s.valec((a[0] + x, a[1], a[2]), (a[0] + x + .014, a[1], a[2]), r + .004, r + .004, kov, 26)
        body['filter'] = (b[0] + .02, b[1], b[2])
    s.T = posun(*bat) @ bk
    bateria(s, False)
    s.T = Matrix()
    body['bateria'] = (bat[0], bat[1] + .20, bat[2])
    s.objekt(f'{id}.servis', kol, ram, drobne=1)
    for meno, p in body.items():
        uzol(kol, ram, id, 'b_' + meno, posun(*p))
    print('SERVIS', id, 'hotové')


# ---------- svet ----------
MIESTA = [-3.0 + i * .72 for i in range(6)]  # kde na zadnom regáli stojí tovar; to isté pozná hra (Stavby.Regal)


def obchod():
    kol = bpy.data.collections['stavby']
    if any(o.get('uzol') == 'dvere' for o in kol.all_objects):
        return print('SERVIS obchod už v súbore je')
    koren = next(o for o in kol.all_objects if 'koren' in o)
    d = json.load(open(os.path.join(KOREN, 'Assets', 'Dolina', 'Resources', 'stavby.json'), encoding='utf8'))['benzinka']
    web = Matrix.Translation(Vector((d['x'], d['y'], d['z']))) @ OY(d['ry'])
    b = next(o for o in kol.all_objects if o.name == 'stavby.benzinka')
    bm = bmesh.new()
    bm.from_mesh(b.data)
    bm.verts.index_update()
    prec = [v for c in kusy(bm) if (lambda x0, x1, y0, y1, z0, z1: z0 > 4.6 and z1 < 9.7 and abs(x0) < 4.1 and abs(x1) < 4.1)(*obal(c)) for v in c]
    print('SERVIS stará búdka, vrcholov', len(prec))
    bmesh.ops.delete(bm, geom=prec, context='VERTS')
    bm.to_mesh(b.data)
    beton, biela, oranz, tmava, kov, drevo, hrdza = mat('#8d8a82', 4), mat('#c9c5b8', 1, lesk=20), mat('#c2491f', 1, lesk=30), mat('#26282a', 2), mat('#9aa0a2', 5, lesk=90), mat('#7a5c3c', 6), mat('#6d4a36', 4)
    stena, strop, dlazba, skara, polica, lampa, dvierka = mat('#b9b3a2', 1), mat('#cfccc2', 1), mat('#86796a', 4, lesk=40), mat('#5d554b', 4), mat('#a7aaa6', 5, lesk=30), mat('#fff3da', 0, 11, 0, 1), mat('#e9d9b0', 0, 12, 0, 1)
    s = Stavba()
    s.kvader(-3.75, 3.75, -.3, .10, 5.35, 9.45, beton, .02)
    s.kvader(-3.5, 3.5, .09, .115, 5.4, 9.2, skara)
    for i in range(14):
        for j in range(8):
            s.kvader(-3.49 + i * .5, -3.01 + i * .5, .10, .12, 5.42 + j * .48, 5.88 + j * .48, dlazba)
    zvisle = [(-3.6, -3.2, .1, 3.05), (-.9, -.5, .1, 3.05), (.8, 1.35, .1, 3.05), (3.2, 3.6, .1, 3.05), (-3.2, -.9, .1, 1.02), (-3.2, -.9, 2.38, 3.05), (1.35, 3.2, .1, 1.02), (1.35, 3.2, 2.38, 3.05), (-.5, .8, 2.35, 3.05)]
    for x0, x1, y0, y1 in zvisle:  # predná stena: zvonka biela, zvnútra svetlá
        s.kvader(x0, x1, y0, y1, 5.5, 5.56, biela), s.kvader(x0, x1, y0, y1, 5.56, 5.6, stena)
        if y0 < .2:
            s.kvader(x0, x1, .12, .62, 5.48, 5.51, oranz)
    for x0, x1, z0, z1, x2, x3, z2, z3 in ((-3.6, -3.54, 5.5, 9.3, -3.54, -3.5, 5.6, 9.2), (3.54, 3.6, 5.5, 9.3, 3.5, 3.54, 5.6, 9.2), (-3.6, 3.6, 9.24, 9.3, -3.54, 3.54, 9.2, 9.24)):
        s.kvader(x0, x1, .1, 3.05, z0, z1, biela), s.kvader(x2, x3, .1, 3.05, z2, z3, stena)
        s.kvader(x0 - .02, x1 + .02, .12, .62, z0 - .02, z1 + .02, oranz) if x1 - x0 > 1 else s.kvader(*((x0 - .02, x0) if x0 < 0 else (x1, x1 + .02)), .12, .62, z0 - .02, z1 + .02, oranz)
    s.kvader(-3.95, 3.95, 3.06, 3.22, 4.75, 9.6, hrdza, .02), s.kvader(-3.97, 3.97, 3.05, 3.12, 4.73, 9.62, tmava), s.kvader(-3.54, 3.54, 3.0, 3.05, 5.56, 9.24, strop)
    for a, c in ((-3.2, -.9), (1.35, 3.2)):  # rámy okien
        for x in [a + (c - a) * k / 3 for k in range(4)]:
            s.kvader(x - .03, x + .03, 1.02, 2.38, 5.48, 5.60, tmava)
        for y in (1.02, 2.38):
            s.kvader(a - .05, c + .05, y - .035, y + .035, 5.46, 5.62, tmava)
    for x in (-.5, .8):
        s.kvader(x - .035, x + .035, .1, 2.38, 5.47, 5.62, tmava)
    s.kvader(-.53, 2.15, 2.33, 2.42, 5.47, 5.66, tmava)  # koľajnica dverí
    s.kvader(-1.55, 1.85, 2.52, 2.98, 5.40, 5.50, tmava, .01)
    s.obraz([(1.8, 2.55, 5.395), (-1.5, 2.55, 5.395), (-1.5, 2.95, 5.395), (1.8, 2.95, 5.395)], mat('#ffffff', 0, 0, 0, 1, 'tovar'), (.505, .345, .995, .655))
    for x in (-2.2, 0, 2.2):  # žiarivky
        s.kvader(x - .62, x + .62, 2.93, 3.0, 7.28, 7.52, tmava), s.kvader(x - .58, x + .58, 2.915, 2.935, 7.32, 7.48, lampa)
    # zadný regál, na ňom je tovar na predaj
    for x in (-3.42, -1.2, .24, 1.02):
        s.kvader(x - .02, x + .02, .12, 2.15, 8.72, 9.18, tmava)
    s.kvader(-3.42, 1.02, .12, 2.15, 9.16, 9.19, polica)
    for y in (.30, .72, 1.10, 1.62, 2.12):
        s.kvader(-3.44, 1.04, y - .03, y, 8.70, 9.17, polica), s.kvader(-3.44, 1.04, y - .045, y + .012, 8.685, 8.70, oranz)
    for i, x in enumerate(MIESTA):
        for dx, z in (((-.0, 8.84), (-.0, 9.04)) if i in (0, 1, 2, 4, 5) else ((-.11, 8.84), (.0, 8.84), (.11, 8.84), (-.06, 8.98), (.06, 8.98))):
            s.T = posun(x + dx, 1.10, z) @ OY(math.pi / 2)
            tovar(s, i)
        for y in (.30, .72) if i != 3 else ():
            for z in (8.84, 9.05):
                s.T = posun(x + .02 * (1 if y > .5 else -1), y, z) @ OY(math.pi / 2 + .06 * (i % 3 - 1))
                tovar(s, i)
    s.T = Matrix()

    def krabice(x0, x1, y, z, h, i, n, von):  # obaly potravín, von: natočenie prednej strany
        w = (x1 - x0) / n
        for k in range(n):
            s.T = von @ posun(0, y, x0 + (k + .5) * w)
            c = i + k // 3
            s.kvader(-.14, 0, 0, h, -w * .44, w * .44, mat(('#7a2f22', '#2f5d3a', '#23456b', '#a8571c')[c % 4], 2, lesk=30), .004), nalepka(s, 8 + c % 4, .001, .01, h - .01, w * .40)
        s.T = Matrix()
    for y, i in ((1.62, 0), (.302, 2)):
        krabice(-.9 if y < 1 else -3.35, -.45 if y < 1 else .95, y, 0, .26, i, 3 if y < 1 else 21, posun(0, 0, 8.80) @ OY(math.pi / 2))
    # ľavý regál
    for z in (6.05, 7.2, 8.35):
        s.kvader(-3.48, -3.08, .12, 1.95, z - .02, z + .02, tmava)
    for j, y in enumerate((.30, .72, 1.12, 1.52)):
        s.kvader(-3.49, -3.07, y - .03, y, 6.03, 8.37, polica), s.kvader(-3.07, -3.055, y - .045, y + .012, 6.03, 8.37, oranz)
        krabice(6.1, 8.3, y, 0, (.30, .26, .24, .28)[j], j, (9, 11, 13, 10)[j], posun(-3.12, 0, 0))
    # pult s pokladňou
    s.kvader(1.75, 3.5, .12, 1.02, 7.35, 7.95, stena, .01), s.kvader(1.70, 3.5, 1.02, 1.07, 7.30, 8.0, drevo, .008), s.kvader(1.74, 3.5, .20, .55, 7.33, 7.36, oranz)
    s.kvader(2.45, 2.85, 1.07, 1.17, 7.52, 7.88, tmava, .01), s.kvader(2.50, 2.80, 1.17, 1.38, 7.62, 7.70, tmava, .01), s.kvader(2.53, 2.77, 1.20, 1.35, 7.70, 7.704, dvierka), s.kvader(2.05, 2.30, 1.07, 1.10, 7.50, 7.68, kov)
    for k in range(3):
        s.valec((3.15 + k * .11, 1.07, 7.55), (3.15 + k * .11, 1.20, 7.55), .035, .042, mat('#d8d2c2', 1, lesk=40), 14)
    # chladnička
    s.kvader(2.95, 3.5, .12, 2.05, 5.70, 7.0, tmava, .01), s.kvader(2.935, 2.955, .30, 1.90, 5.76, 6.94, mat('#7f9aa3', 0, 12, 80, 1))
    s.T = posun(2.945, 0, 0) @ OY(math.pi)
    for j in range(4):
        s.kvader(-.002, .012, .30 + j * .40, .315 + j * .40, -6.94, -5.76, kov)
        for k in range(11):
            s.valec((.006, .32 + j * .40, -5.84 - k * .102), (.006, .56 + j * .40, -5.84 - k * .102), .036, .034, mat(('#2f78b4', '#a8261c', '#2f7a4c', '#c98a20')[(k // 3 + j) % 4], 2, lesk=60), 10)
    s.T = Matrix()
    s.kvader(2.925, 2.94, .30, 1.90, 6.33, 6.37, tmava)
    # rohožka, kôš, mapa na stene
    s.kvader(-.45, .75, .118, .128, 5.72, 6.5, mat('#1c1d1c', 6)), s.valec((1.15, .12, 5.95), (1.15, .75, 5.95), .15, .17, tmava, 18)
    s.kvader(-3.3, -2.3, .12, .24, 4.7, 5.3, drevo), s.valec((3.0, .12, 4.95), (3.0, .98, 4.95), .29, .29, mat('#2f5f86', 1, lesk=30), 18), s.valec((2.3, .12, 5.0), (2.3, .98, 5.0), .29, .29, oranz, 18)
    for o in rozdel(s, 'stavby.obchod', kol, koren, meno='obchod'):
        o.matrix_local = OSI @ web @ OSI.inverted()
    u = uzol(kol, koren, 'stavby', 'dvere', web @ posun(.15, 0, 5.64))  # posúvajú sa po osi x za okno
    s = Stavba()
    for x0, x1, y0, y1 in ((-.66, -.58, .13, 2.34), (.58, .66, .13, 2.34), (-.66, .66, 2.24, 2.34), (-.66, .66, .13, .24), (-.66, .66, .98, 1.05)):
        s.kvader(x0, x1, y0, y1, -.02, .02, tmava)
    s.kvader(-.6, .6, .22, 1.0, -.012, .012, oranz), s.kvader(.50, .54, 1.12, 1.5, -.045, .045, kov, .005)
    s.objekt('stavby.dvere', kol, u, meno='dvere')
    print('SERVIS obchod hotový')


def balenia():
    if 'tovar' in bpy.data.collections:
        return
    kol = bpy.data.collections.new('tovar')
    kol['vyvoz'] = 'tovar'
    bpy.context.scene.collection.children.link(kol)
    koren = bpy.data.objects.new('tovar', None)
    koren['koren'] = 1
    kol.objects.link(koren)
    for i, meno in enumerate(DRUHY):
        s = Stavba()
        tovar(s, i)
        rozdel(s, 'tovar.' + meno, kol, koren, meno=meno)
    print('SERVIS tovar hotový')


if sys.argv[sys.argv.index('--') + 1] == 'vozidla':
    for id in ('4x4', '6x6g', '6x6', '8x8'):
        vozidlo(id)
else:
    obchod(), balenia()
bpy.ops.wm.save_mainfile(compress=True)
