# Jednorazové doplnenie modelov pre chodiaceho hráča: hrdlo nádrže na vozidlách; vo svete dielňa so zdvíhacou rampou, voľné pištole na benzínke a postava hráča.
# Čo už v súbore je, sa druhýkrát nepridá. Použitie: blender --background Modely/<súbor>.blend --python nastroje/blender/chodec.py -- vozidla|svet
import bpy, bmesh, math, os, sys
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from doplnky import OSI, Stavba, kusy, mat, obal, posun, ram_osi, uzol

GARAZ = Matrix.Translation(Vector((-702, 58.53115, 652))) @ Matrix.Rotation(2.35619, 4, 'Y')  # os x ide halou k bráne


def loft(s, kruhy, m, n=14, kryt=(True, True)):
    """Telo z elipsovitých prierezov: (y, stred x, stred z, polomer x, polomer z)."""
    p = [(cx + rx * math.cos(k * math.tau / n), y, cz + rz * math.sin(k * math.tau / n)) for y, cx, cz, rx, rz in kruhy for k in range(n)]
    f = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(kruhy) - 1) for k in range(n)]
    if kryt[0]:
        f.append(tuple(range(n)))
    if kryt[1]:
        f.append(tuple(range((len(kruhy) - 1) * n, len(kruhy) * n)))
    s.pridaj(p, f, m, True)


def pistol(s):
    """Tankovacia pištoľ: počiatok je pri hrdle nádrže, os x smeruje von z nádrže, hadica sa pripája v (.31, -.03, 0)."""
    kov, tmava, cervena = mat('#b4b9ba', 5, lesk=110), mat('#17191a', 2), mat('#a8321c', 2, lesk=20)
    s.valec((-.13, -.022, 0), (-.03, 0, 0), .0105, .0105, kov, 12)
    s.valec((-.03, 0, 0), (.06, 0, 0), .0115, .014, kov, 12)
    s.valec((.045, 0, 0), (.075, 0, 0), .030, .024, tmava, 14)
    s.kvader(.07, .235, -.024, .026, -.021, .021, cervena, .008)
    s.valec((.225, 0, 0), (.30, -.026, 0), .020, .017, tmava, 12)
    for a, b in (((.085, -.020, 0), (.095, -.092, 0)), ((.095, -.092, 0), (.235, -.108, 0)), ((.235, -.108, 0), (.262, -.020, 0))):  # ochranný oblúk
        s.valec(a, b, .0075, .0075, tmava, 8)
    s.kvader(.115, .225, -.070, -.058, -.006, .006, kov, .002)  # páčka


def nadrze():
    # hrdlo: stred, smer von a smer nahor v metroch od prvej nápravy
    KDE = {'4x4': (1.3, (-.47, 1.135, -.832), (0, 0, -1)), '6x6g': (1.428 * 1.119, (-.50, 1.285, -.921), (0, 0, -1)), '6x6': (1.95, (-1.42, 1.235, -.92), (0, 1, 0)), '8x8': (3.6, (-3.05, 1.235, -.92), (0, 1, 0))}
    for id, (f, p, von) in KDE.items():
        kol = bpy.data.collections[id]
        if any(o.get('uzol') == 'nadrz' for o in kol.all_objects):
            continue
        ram = next(o for o in kol.all_objects if o.get('uzol') == 'ram')
        x = Vector(von)
        y = Vector((0, 1, 0)) if abs(x.y) < .5 else Vector((0, 0, -1))
        u = uzol(kol, ram, id, 'nadrz', ram_osi((p[0] + f, p[1], p[2]), x, y, x.cross(y)))
        s, velka = Stavba(), abs(x.y) > .5
        r = .062 if velka else .046
        s.valec((-.02, 0, 0), (.012, 0, 0), r + .012, r + .009, mat('#1d1e1f', 2), 20)
        s.valec((.012, 0, 0), (.030, 0, 0), r, r * .94, mat('#8f9496', 5, lesk=60), 20)
        s.kvader(.028, .044, -r * .8, r * .8, -.010, .010, mat('#2b2d2e', 2), .003)
        s.objekt(f'{id}.nadrz', kol, u, drobne=1)
        print('CHODEC hrdlo', id)


def dielna(kol, koren):
    if any(o.get('uzol') == 'rampa' for o in kol.all_objects):
        return print('CHODEC dielňa už v súbore je')
    # stredný stĺp v bráne by zavadzal autám
    spat = (OSI @ GARAZ @ OSI.inverted()).inverted()
    zmazane = 0
    for o in kol.all_objects:
        if o.type != 'MESH' or not o.name.startswith('stavby.stavby.obr.dosky'):
            continue
        bm = bmesh.new()
        bm.from_mesh(o.data)
        M = spat @ o.matrix_world
        prec = [f for f in bm.faces if (lambda q: abs(q.x - 7) < .3 and abs(q.y) < .3 and -.1 < q.z < 4.3)(M @ f.calc_center_median())]
        if prec:
            zmazane += len(prec)
            bmesh.ops.delete(bm, geom=prec, context='FACES')
            bm.to_mesh(o.data)
        bm.free()
    print('CHODEC stredný stĺp, plôch', zmazane)
    ocel, zlta, cierna, kov, cervena, modra, beton = mat('#4b5052', 5, lesk=40), mat('#d19a1c', 1, lesk=20), mat('#17181a', 2), mat('#a9aeb0', 5, lesk=100), mat('#9c2c1c', 1, lesk=40), mat('#2c5878', 1, lesk=30), mat('#0d0d0e', 4)
    guma, drevo, lampa, papier = mat('#1a1b1b', 2), mat('#8a6a45', 6), mat('#fff3da', 0, 11, 0, 1), mat('#b59468', 6)
    # rampa: dve dráhy na piestoch, spustená je v rovine s podlahou
    u = uzol(kol, koren, 'stavby', 'rampa', GARAZ)
    s = Stavba()
    for q in (-1, 1):
        s.kvader(-5.1, 5.0, -.02, .112, q * .36, q * 1.36, ocel, .01)
        for z in (.36, 1.36):
            s.kvader(-5.1, 5.0, .02, .118, q * z - .02, q * z + .02, zlta)
        for x in range(26):  # protišmykové rebrá
            s.kvader(-4.95 + x * .39, -4.92 + x * .39, .11, .117, q * .42, q * 1.30, kov)
        for x in (-3.4, 3.3):
            s.valec((x, -1.25, q * .86), (x, -.02, q * .86), .085, .085, kov, 18)
            s.valec((x, -.09, q * .86), (x, -.02, q * .86), .14, .14, cierna, 18)
    for x in (-4.4, -1.5, 1.4, 4.3):
        s.kvader(x - .09, x + .09, -.14, -.02, -1.30, 1.30, ocel)
    s.objekt('stavby.rampa', kol, u, meno='rampa')
    s = Stavba()  # jama a výstražné pruhy
    s.kvader(-5.14, 5.04, .09, .1035, -1.40, 1.40, beton)
    for q in (-1, 1):
        for i in range(51):
            s.kvader(-5.14 + i * .2, -5.14 + (i + 1) * .2, .09, .1045, q * 1.41, q * 1.53, zlta if i % 2 else cierna)
        for i in range(14):
            s.kvader((-5.26 if q < 0 else 5.05), (-5.15 if q < 0 else 5.16), .09, .1045, -1.4 + i * .2, -1.4 + (i + 1) * .2, zlta if i % 2 else cierna)
    # ovládací stĺpik rampy
    s.kvader(5.35, 5.60, .1, 1.05, -3.12, -2.90, zlta, .02)
    s.kvader(5.33, 5.62, 1.02, 1.32, -3.16, -2.86, cierna, .02)
    for x, m in ((5.41, mat('#3d8a3a', 1, lesk=60)), (5.54, cervena)):
        s.valec((x, 1.18, -2.86), (x, 1.18, -2.835), .032, .030, m, 14)
    # skrinka s náradím
    s.kvader(-2.9, -1.7, .2, 1.05, -4.85, -4.25, cervena, .015)
    s.kvader(-2.95, -1.65, 1.05, 1.09, -4.88, -4.20, cierna, .01)
    for i in range(4):
        s.kvader(-2.86, -1.74, .26 + i * .2, .43 + i * .2, -4.25, -4.235, mat('#b03a26', 1, lesk=40), .004)
        s.kvader(-2.6, -2.0, .375 + i * .2, .395 + i * .2, -4.235, -4.205, kov)
    for x in (-2.8, -1.8):
        for z in (-4.75, -4.35):
            s.valec((x, .16, z - .02), (x, .16, z + .02), .06, .06, guma, 14)
    # regál s dielmi
    for x in (-1.3, .1, 1.5):
        for z in (4.35, 4.85):
            s.kvader(x - .025, x + .025, .1, 2.3, z - .025, z + .025, modra)
    for y in (.35, 1.0, 1.65, 2.25):
        s.kvader(-1.33, 1.53, y, y + .035, 4.33, 4.87, ocel)
    for x, y, w, h, m in ((-1.1, .385, .34, .30, papier), (-.65, .385, .40, .38, modra), (.4, .385, .55, .42, papier), (1.1, .385, .30, .28, cervena), (-.9, 1.035, .60, .34, drevo), (.35, 1.035, .36, .30, papier), (.85, 1.035, .36, .36, papier), (-1.0, 1.685, .36, .28, cervena), (-.4, 1.685, .5, .36, papier), (1.0, 1.685, .6, .25, drevo)):
        s.kvader(x - w / 2, x + w / 2, y, y + h, 4.42, 4.80, m, .008)
    # pneumatiky
    for i in range(4):
        y = .1 + i * .29
        for a, b, r in ((0, .05, .48), (.05, .23, .53), (.23, .28, .48)):
            s.valec((-6.2, y + a, -2.6), (-6.2, y + b, -2.6), r, r, guma, 26)
        s.valec((-6.2, y + .279, -2.6), (-6.2, y + .284, -2.6), .27, .27, beton, 20)
    # motor na stojane
    s.kvader(2.7, 3.9, .16, .24, 3.95, 4.05, zlta), s.kvader(2.7, 3.9, .16, .24, 4.55, 4.65, zlta), s.kvader(3.82, 3.94, .16, .95, 4.24, 4.36, zlta)
    for x in (2.75, 3.85):
        for z in (4.0, 4.6):
            s.valec((x, .15, z - .03), (x, .15, z + .03), .055, .055, guma, 12)
    odl = mat('#6d726f', 4)
    s.kvader(2.75, 3.75, .62, 1.05, 4.10, 4.50, odl, .03), s.kvader(2.8, 3.7, 1.05, 1.22, 4.17, 4.43, mat('#42574f', 1), .03), s.kvader(2.85, 3.6, .45, .62, 4.16, 4.44, cierna, .03)
    for i in range(4):
        s.valec((2.9 + i * .23, 1.12, 4.43), (2.9 + i * .23, 1.05, 4.60), .035, .035, mat('#7a4a34', 4), 10)
    s.valec((2.85, 1.05, 4.60), (3.65, 1.05, 4.60), .045, .045, mat('#7a4a34', 4), 12)
    s.valec((2.70, .83, 4.30), (2.76, .83, 4.30), .20, .20, kov, 22)
    # žiarivky pod strechou a panel s náradím
    for x in (-3.6, 0, 3.6):
        for q in (-1, 1):
            s.kvader(x - .75, x + .75, 4.18, 4.26, q * 2.9 - .09, q * 2.9 + .09, cierna)
            s.kvader(x - .70, x + .70, 4.155, 4.182, q * 2.9 - .06, q * 2.9 + .06, lampa)
            for a in (-.6, .6):
                s.valec((x + a, 4.25, q * 2.9), (x + a, 5.0, q * 2.9), .008, .008, cierna, 6)
    stena = mat('#6e7470', 1)  # štíty pod strechou
    for x in (-6.98, 6.98):
        s.pridaj([(x - .03, 4.3, -5.0), (x - .03, 4.3, 5.0), (x - .03, 5.66, 0), (x + .03, 4.3, -5.0), (x + .03, 4.3, 5.0), (x + .03, 5.66, 0)], [(0, 1, 2), (3, 5, 4), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], stena)
    s.kvader(-6.5, -3.4, 1.35, 2.35, -4.93, -4.90, mat('#5a6063', 1))
    for i in range(9):  # kľúče od najväčšieho
        x, h = -6.2 + i * .18, .52 - i * .035
        s.kvader(x - .018, x + .018, 2.2 - h, 2.2, -4.90, -4.885, kov), s.valec((x, 2.2 - h, -4.90), (x, 2.2 - h, -4.882), .038, .038, kov, 10), s.valec((x, 2.2, -4.90), (x, 2.2, -4.882), .034, .034, kov, 10)
    for x in (-4.3, -3.9):
        s.kvader(x - .02, x + .02, 1.55, 2.0, -4.90, -4.86, drevo), s.kvader(x - .10, x + .10, 2.0, 2.10, -4.90, -4.84, kov, .01)
    s.objekt('stavby.dielna', kol, koren, meno='dielna').matrix_local = OSI @ GARAZ @ OSI.inverted()
    print('CHODEC dielňa hotová')


def pistole(kol, koren):
    if any(o.get('meno') == 'pistol0' for o in kol.all_objects):
        return
    b = next(o for o in kol.all_objects if o.name == 'stavby.benzinka')
    bm = bmesh.new()
    bm.from_mesh(b.data)
    bm.verts.index_update()
    prec = []
    for k in kusy(bm):
        x0, x1, y0, y1, z0, z1 = obal(k)
        if y0 > .25 and y1 < 1.75 and z0 > -2.08 and z1 < -1.80 and any(min(abs(x0 - p), abs(x1 - p)) > .43 and max(abs(x0 - p), abs(x1 - p)) < .60 for p in (-1.5, 1.5)):
            prec += k
    print('CHODEC staré pištole a hadice, vrcholov', len(prec))
    bmesh.ops.delete(bm, geom=prec, context='VERTS')
    bm.to_mesh(b.data)
    bm.free()
    tmava = mat('#17191a', 2)
    for i, (p, q) in enumerate((p, q) for p in (-1.5, 1.5) for q in (-1, 1)):
        s = Stavba()
        x, z = p + q * .468, -2.0
        s.T = ram_osi((x, 1.02, z), (0, 1, 0), (-q, 0, 0), (0, 0, q))  # visí hrdlom nadol, oblúk od stojana
        pistol(s)
        s.T = Matrix()
        h = [Vector((x + q * (.03 + .16 * math.sin(k / 14 * math.pi)), 1.33 - .95 * math.sin(k / 14 * math.pi * .62), z + .01 + .13 * k / 14)) for k in range(15)]
        for a, c in zip(h, h[1:]):
            s.valec(a, c, .014, .014, tmava, 8, False)
        s.objekt(f'stavby.pistol{i}', kol, koren, meno=f'pistol{i}').matrix_local = b.matrix_local.copy()


def postava():
    if 'postava' in bpy.data.collections:
        return
    kol = bpy.data.collections.new('postava')
    kol['vyvoz'] = 'postava'
    bpy.context.scene.collection.children.link(kol)
    koren = bpy.data.objects.new('postava', None)
    koren['koren'] = 1
    kol.objects.link(koren)
    bunda, tmavsia, nohavice, topanka, podrazka, koza, rukavica = mat('#ffffff', 6), mat('#b8b8b8', 6), mat('#3b4048', 6), mat('#4a3423', 2, lesk=30), mat('#16130f', 2), mat('#c08d6c', 6), mat('#6b5535', 6)
    vlasy, ciapka, oko, pery = mat('#33241a', 6), mat('#2b2f34', 6), mat('#14100d', 2, lesk=80), mat('#9c6250', 6)
    U = lambda r, m, *p: uzol(kol, r, 'postava', m, posun(*p))
    trup = U(koren, 'trup', 0, .96, 0)
    s = Stavba()  # bunda, počiatok v páse
    loft(s, [(-.13, 0, 0, .142, .196), (-.10, 0, 0, .146, .200), (.04, .004, 0, .134, .186), (.18, .008, 0, .134, .188), (.32, .004, 0, .140, .206), (.41, -.004, 0, .128, .212), (.455, -.010, 0, .110, .196), (.49, -.014, 0, .092, .150), (.525, -.016, 0, .072, .092)], bunda, 24)
    s.kvader(.11, .149, -.12, .36, -.011, .011, tmavsia, .004)  # zips
    for q in (-1, 1):
        s.kvader(.08, .127, .20, .31, q * .095 - .042, q * .095 + .042, tmavsia, .006), s.kvader(.08, .124, -.05, .06, q * .10 - .048, q * .10 + .048, tmavsia, .006)
    loft(s, [(.49, -.012, 0, .082, .100), (.55, -.018, 0, .078, .086), (.575, -.022, 0, .074, .080)], tmavsia, 18, (False, False))  # golier
    s.objekt('postava.bunda', kol, trup, meno='bunda')
    s = Stavba()
    loft(s, [(-.16, 0, 0, .110, .165), (-.08, 0, 0, .124, .178), (-.04, 0, 0, .126, .180)], nohavice, 18)
    s.objekt('postava.boky', kol, trup)
    hlava = U(trup, 'hlava', -.012, .55, 0)
    s = Stavba()
    loft(s, [(-.05, -.004, 0, .052, .055), (.05, .0, 0, .050, .053)], koza, 14)
    loft(s, [(.030, .030, 0, .030, .030), (.045, .026, 0, .062, .052), (.075, .018, 0, .084, .066), (.12, .010, 0, .094, .075), (.17, .006, 0, .098, .079), (.22, .000, 0, .094, .077), (.265, -.006, 0, .072, .060), (.288, -.008, 0, .035, .030)], koza, 18)
    loft(s, [(.045, .028, 0, .066, .056), (.075, .020, 0, .088, .070), (.105, .010, 0, .094, .076)], vlasy, 18, (True, False))  # brada
    s.pridaj([(.098, .175, 0), (.103, .125, -.016), (.103, .125, .016), (.130, .132, 0)], [(0, 1, 3), (0, 3, 2), (1, 2, 3)], koza)
    s.kvader(.092, .106, .092, .100, -.022, .022, pery, .002)
    for q in (-1, 1):
        s.valec((.088, .172, q * .031), (.0985, .172, q * .032), .0095, .008, oko, 10), s.kvader(.090, .104, .187, .194, q * .032 - .017, q * .032 + .017, vlasy, .002)
        loft(s, [(.12, -.004, q * .077, .008, .006), (.15, -.006, q * .083, .019, .009), (.18, -.008, q * .083, .015, .008)], koza, 8)
    loft(s, [(.11, -.040, 0, .062, .078), (.17, -.022, 0, .080, .083), (.20, -.012, 0, .092, .083)], vlasy, 16, (True, False))
    loft(s, [(.196, -.004, 0, .106, .089), (.235, -.006, 0, .106, .089), (.275, -.010, 0, .088, .074), (.300, -.012, 0, .045, .040), (.304, -.012, 0, .010, .010)], ciapka, 20)
    s.pridaj([(.075, .208, -.070), (.155, .197, -.058), (.182, .192, 0), (.155, .197, .058), (.075, .208, .070), (.075, .198, -.070), (.155, .188, -.058), (.182, .183, 0), (.155, .188, .058), (.075, .198, .070)], [(0, 1, 2, 3, 4), (5, 6, 7, 8, 9), (0, 1, 6, 5), (1, 2, 7, 6), (2, 3, 8, 7), (3, 4, 9, 8)], ciapka)
    s.objekt('postava.hlava', kol, hlava)

    def pazuha(s, q):
        loft(s, [(-.30, .004, 0, .046, .047), (-.27, .002, 0, .050, .050), (-.14, 0, 0, .057, .056), (-.03, 0, 0, .064, .060), (.015, 0, 0, .058, .054), (.042, 0, -q * .008, .040, .038), (.056, 0, -q * .014, .014, .014)], bunda, 14)

    def predlaktie(s):
        loft(s, [(-.235, 0, 0, .040, .038), (-.225, 0, 0, .043, .041), (-.12, 0, 0, .046, .045), (.0, 0, 0, .050, .049), (.03, 0, 0, .040, .040)], bunda, 14)

    def dlan(s, q):
        loft(s, [(-.215, 0, 0, .036, .033), (-.26, 0, 0, .037, .025), (-.31, .002, 0, .044, .022), (-.35, .006, 0, .043, .023), (-.385, .012, -q * .012, .036, .021), (-.405, .016, -q * .020, .020, .014)], rukavica, 12)
        s.valec((.030, -.275, 0), (.058, -.325, -q * .012), .015, .011, rukavica, 8)
    for q, k in ((-1, 'L'), (1, 'P')):
        r = U(trup, 'ruka' + k, -.010, .420, q * .212)
        s = Stavba(); pazuha(s, q); s.objekt('postava.ruka' + k, kol, r, meno='bunda')
        p = U(r, 'pred' + k, 0, -.285, 0)
        s = Stavba(); predlaktie(s); s.objekt('postava.pred' + k, kol, p, meno='bunda')
        s = Stavba(); dlan(s, q); s.objekt('postava.dlan' + k, kol, p)
        n = U(trup, 'noha' + k, 0, -.06, q * .098)
        s = Stavba()
        loft(s, [(-.44, .004, 0, .062, .062), (-.40, .002, 0, .066, .066), (-.22, 0, 0, .080, .080), (-.06, 0, 0, .092, .088), (.02, 0, 0, .085, .078)], nohavice, 14)
        s.objekt('postava.noha' + k, kol, n)
        l = U(n, 'lytko' + k, 0, -.42, 0)
        s = Stavba()
        loft(s, [(-.36, 0, 0, .062, .058), (-.33, 0, 0, .064, .060), (-.14, -.008, 0, .064, .062), (.0, .002, 0, .066, .064), (.03, .002, 0, .054, .054)], nohavice, 14)
        loft(s, [(-.445, -.005, 0, .052, .046), (-.34, -.005, 0, .053, .050), (-.27, -.005, 0, .056, .054)], topanka, 14)
        loft(s, [(-.460, .040, 0, .128, .050), (-.425, .036, 0, .126, .048), (-.395, .018, 0, .098, .044), (-.365, .0, 0, .060, .044)], topanka, 16)
        loft(s, [(-.480, .040, 0, .134, .053), (-.455, .040, 0, .134, .053)], podrazka, 16)
        s.objekt('postava.lytko' + k, kol, l)
    drzi = U(koren, 'pistol', 0, 1, 0)
    s = Stavba()
    pistol(s)
    s.objekt('postava.pistol', kol, drzi, meno='pistol')
    s = Stavba()  # ruka na pištoli pre pohľad z prvej osoby
    x, y = Vector((.05, -.99, .10)).normalized(), Vector((-.80, .30, -.52)).normalized()
    z = x.cross(y).normalized(); y = z.cross(x)
    s.T = ram_osi(Vector((.16, -.03, 0)) - y * -.33, x, y, z)
    dlan(s, 1)
    loft(s, [(-.235, 0, 0, .042, .040), (-.10, 0, 0, .050, .048), (.10, 0, 0, .058, .056), (.30, 0, 0, .064, .062)], mat('#56603f', 6), 14)
    s.objekt('postava.rukaPistol', kol, drzi, meno='rukaPistol')
    print('CHODEC postava hotová')


if sys.argv[sys.argv.index('--') + 1] == 'vozidla':
    nadrze()
else:
    kol = bpy.data.collections['stavby']
    koren = next(o for o in kol.all_objects if 'koren' in o)
    dielna(kol, koren), pistole(kol, koren), postava()
bpy.ops.wm.save_mainfile(compress=True)
