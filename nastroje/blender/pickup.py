# Nová karoséria pickupu 4x4 z lisovaných plechov: kabína, dvere, blatníky, kapota, maska, strecha, zrkadlá.
# Plech je obrys v rovine (u, v) položený na zakrivenú plochu; okraje sú ohnuté dovnútra, medzi plechmi ostávajú škáry.
# Súradnice sú webové v sústave uzla ram: x dopredu, y hore, z doprava. Rám, motor, interiér a miesta na časti sa nemenia.
# Použitie: blender --background <kópia vozidla-v017.blend> --python nastroje/blender/pickup.py [-- uloz]
import bpy, bmesh, math, os, sys
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from doplnky import OSI, B, Stavba, kusy, mat, obal

# sklo zrkadla má vlastný odtieň: mat() vracia hotový materiál rovnakého mena a ten by nemal lesk
LAK, GUMA, PLAST, TMAVY, KOV, CHROM, SKLO = mat('#a8762a', 1, lesk=38), mat('#17181a', 2), mat('#2b2d2e', 2), mat('#0b0c0c', 2), mat('#8f9496', 5, lesk=60), mat('#c3c8c9', 5, lesk=150), mat('#dfe8eb', 0, 0, 90, 1)
DREVO = mat('#ffffff', 13)
KOLESO, OBLUK = (1.3, .47), .535  # stred oblúka blatníka a jeho polomer


def hl(a, b, x):
    t = min(1, max(0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ---------- plochy ----------
def bok(x, y):
    """Polovica šírky karosérie."""
    if y > 1.37:  # nadstavba sa zužuje
        t = (y - 1.37) / .58
        return .822 - .062 * t - .012 * t * t
    z = .831 - .10 * max(0, 1.02 - y) ** 2 * 2.2 - .010 * hl(1.20, 1.235, y) + .006 * hl(1.02, 1.0, y) - .006 * hl(.955, .935, y)
    z -= .05 * max(0, (x - 1.45) / .35) ** 2
    d = math.hypot(x - KOLESO[0], y - KOLESO[1])
    return z + (.082 * (1 - hl(OBLUK + .015, OBLUK + .15, d)) * (1 - hl(1.56, 1.715, x)) if x > .72 else 0)


def blatnik_y(x):
    return 1.250 - .012 * max(0, (x - 1.5) / .3) ** 2


def kapota_y(x, z):
    a, zaklad = abs(z) / .585, 1.447 - .045 * (x - .72)
    bok_ = (zaklad - .035 - blatnik_y(x) + .016) / hl(.86, 1.02, 1)  # bočná hrana sa ponorí do žliabka za blatníkom, do motora nevidno
    return zaklad - .16 * max(0, (x - 1.64) / .16) ** 2.2 - .035 * a * a - bok_ * hl(.86, 1.02, a) + .022 * (1 - hl(.27, .33, abs(z))) * hl(.74, .86, x) * (1 - .6 * hl(1.55, 1.75, x))


def strecha_y(x, z):
    u, w = abs((x + .025) / .475), abs(z) / .765
    k = max(0, 1 - u ** 4.5) ** .42 * max(0, 1 - w ** 4.5) ** .42
    r = sum(.007 * (1 - hl(.022, .036, abs(z - q))) for q in (-.40, -.2, 0, .2, .40)) * (1 - hl(.62, .72, u))
    return 1.945 + .083 * k + r


CELO0, CELO1 = Vector((.692, 1.39, 0)), Vector((.418, 1.95, 0))  # čelné sklo dole a hore


# ---------- obrysy ----------
def zaobli(body, r, n=5):
    """Mnohouholník so zaoblenými rohmi; r je číslo alebo zoznam."""
    von, m = [], len(body)
    for i, b in enumerate(body):
        q = r[i] if isinstance(r, (list, tuple)) else r
        b, a, c = Vector(b), Vector(body[i - 1]), Vector(body[(i + 1) % m])
        if q <= 0:
            von.append(b)
            continue
        d, e = (a - b), (c - b)
        q = min(q, d.length * .49, e.length * .49)
        p0, p1 = b + d.normalized() * q, b + e.normalized() * q
        for k in range(n + 1):
            t = k / n
            von.append(p0 * (1 - t) ** 2 + b * 2 * t * (1 - t) + p1 * t * t)
    return von


def zahusti(P, krok):
    von = []
    for i, a in enumerate(P):
        b = P[(i + 1) % len(P)]
        k = max(1, math.ceil((b - a).length / krok))
        von += [a.lerp(b, j / k) for j in range(k)]
    return [p for i, p in enumerate(von) if (p - von[i - 1]).length > 1e-5]


def plocha2(P):
    return sum(P[i - 1].x * p.y - p.x * P[i - 1].y for i, p in enumerate(P)) / 2


def odsad(P, d):  # posun obrysu dovnútra (kladné d) pri kladnom obehu
    von = []
    for i, p in enumerate(P):
        a, c = (p - P[i - 1]).normalized(), (P[(i + 1) % len(P)] - p).normalized()
        n = Vector((-a.y - c.y, a.x + c.x))
        n = n.normalized() if n.length > 1e-6 else Vector((-a.y, a.x))
        von.append(p + n * d / max(.5, n.dot(Vector((-a.y, a.x)))))
    return von


def vnutri(P, q):
    je = False
    for i, b in enumerate(P):
        a = P[i - 1]
        if (a.y > q.y) != (b.y > q.y) and q.x < (b.x - a.x) * (q.y - a.y) / (b.y - a.y) + a.x:
            je = not je
    return je


class Plech(Stavba):
    def plech(s, f, obrys, m, diery=(), krok=.05, von=1, lem=.02, skos=.004, lemy=None):
        """f(u, v) dá bod plochy vo webe, von je strana, na ktorú sa plech pozerá."""
        def norm(p):
            e = 1e-3
            n = (Vector(f(p.x + e, p.y)) - Vector(f(p.x - e, p.y))).cross(Vector(f(p.x, p.y + e)) - Vector(f(p.x, p.y - e)))
            return n.normalized() * von
        slucky = []
        for i, P in enumerate([obrys, *diery]):
            P = zahusti([Vector(p) for p in P], krok)
            if (plocha2(P) > 0) != (i == 0):
                P.reverse()
            slucky.append(P)
        vnut = [odsad(P, skos) for P in slucky]
        body, hrany = [], []
        for P in vnut:
            z = len(body)
            body += P
            hrany += [(z + i, z + (i + 1) % len(P)) for i in range(len(P))]
        x0, x1, y0, y1 = min(p.x for p in body), max(p.x for p in body), min(p.y for p in body), max(p.y for p in body)
        okraj = list(body)
        for i in range(1, math.ceil((x1 - x0) / krok)):
            for j in range(1, math.ceil((y1 - y0) / krok)):
                p = Vector((x0 + i * (x1 - x0) / math.ceil((x1 - x0) / krok), y0 + j * (y1 - y0) / math.ceil((y1 - y0) / krok)))
                if vnutri(vnut[0], p) and not any(vnutri(d, p) for d in vnut[1:]) and min((q - p).length for q in okraj) > krok * .45:
                    body.append(p)
        V, _, F, *_ = delaunay_2d_cdt(body, hrany, [], 0, 1e-6)
        F = [t for t in F if vnutri(vnut[0], c := (V[t[0]] + V[t[1]] + V[t[2]]) / 3) and not any(vnutri(d, c) for d in vnut[1:])]
        s.pridaj([f(p.x, p.y) for p in V], [t if von > 0 else t[::-1] for t in F], m, True)
        for i, (P, Q) in enumerate(zip(vnut, slucky)):
            n = len(P)
            h = lem if lemy is None else lemy[i]
            N = [norm(q) for q in Q]
            r = [Vector(f(p.x, p.y)) for p in P] + [Vector(f(q.x, q.y)) - k * skos for q, k in zip(Q, N)] + [Vector(f(q.x, q.y)) - k * h for q, k in zip(Q, N)]
            s.pridaj(r, [((a * n + j), (a * n + j + n), (a * n + (j + 1) % n + n), (a * n + (j + 1) % n)) for a in (0, 1) for j in range(n)], m, True)

    def pas(s, A, C, m, uzavrety=False):  # plocha medzi radmi bodov
        n, k = len(A), len(C)
        body = [p for r in [A, *C] for p in r]
        s.pridaj(body, [(a * n + j, a * n + (j + 1) % n, (a + 1) * n + (j + 1) % n, (a + 1) * n + j) for a in range(k) for j in range(n if uzavrety else n - 1)], m, True)

    def roh(s, A, R, C, m, n=5):  # zaoblený roh medzi dvoma hranami cez vrcholové body R
        s.pas(A, [[Vector(a) * (1 - t) ** 2 + Vector(r) * 2 * t * (1 - t) + Vector(c) * t * t for a, r, c in zip(A, R, C)] for t in [(i + 1) / n for i in range(n)]], m)

    def profil(s, P, r, m, n=8, uzavrety=False, sploste=1.):
        """Rúrka alebo tesnenie po dráhe P."""
        P = [Vector(p) for p in P]
        k, body = len(P), []
        U = None
        for i, p in enumerate(P):
            a, b = (P[i - 1] if uzavrety or i else p), (P[(i + 1) % k] if uzavrety or i < k - 1 else p)
            d = (b - a).normalized()
            U = (U - d * U.dot(d)).normalized() if U else d.cross(Vector((0, 1, 0)) if abs(d.y) < .9 else Vector((1, 0, 0))).normalized()
            W = d.cross(U)
            body += [p + (U * math.cos(q * math.tau / n) + W * math.sin(q * math.tau / n) * sploste) * r for q in range(n)]
        s.pridaj(body, [(i * n + q, i * n + (q + 1) % n, (i + 1) % k * n + (q + 1) % n, (i + 1) % k * n + q) for i in range(k if uzavrety else k - 1) for q in range(n)] + ([] if uzavrety else [tuple(range(n)), tuple(range((k - 1) * n, k * n))]), m, True)

    def oblina(s, x0, x1, y0, y1, z0, z1, m, r=.01, n=2):  # kváder s oblými hranami
        p = [(x, y, z) for x in sorted((x0, x1)) for y in sorted((y0, y1)) for z in sorted((z0, z1))]
        f = s.pridaj(p, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], m, True)
        r = min(r, abs(x1 - x0) * .49, abs(y1 - y0) * .49, abs(z1 - z0) * .49)
        for q in bmesh.ops.bevel(s.bm, geom=list({e for q in f for e in q.edges}), offset=r, segments=n, affect='EDGES', profile=.5, material=s.m(m))['faces']:
            q.smooth = True

    def objekt(s, nazov, kol, rodic, **vlast):
        bmesh.ops.remove_doubles(s.bm, verts=s.bm.verts, dist=1e-4)
        von(s.bm)
        me = bpy.data.meshes.new(nazov)
        s.bm.to_mesh(me)
        for m in s.maty:
            me.materials.append(m)
        me.set_sharp_from_angle(angle=math.radians(38))
        o = bpy.data.objects.new(nazov, me)
        for k, h in vlast.items():
            o[k] = h
        o.parent = rodic
        kol.objects.link(o)
        return o


def von(bm):
    """Každý kus otočí tou stranou von, z ktorej je viac voľného miesta, inak by sa tiene v škárach napiekli z rubu."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    strom, stred, bolo = BVHTree.FromBMesh(bm), B(.1, 1.0, 0), set()
    for f0 in list(bm.faces):
        if f0 in bolo:
            continue
        kus, zas = [], [f0]
        bolo.add(f0)
        while zas:
            f = zas.pop()
            kus.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g not in bolo:
                        bolo.add(g)
                        zas.append(g)
        body = 0.
        for f in kus[::max(1, len(kus) // 60)]:
            c, n = f.calc_center_median(), f.normal
            for k in (1, -1):
                volne = sum(strom.ray_cast(c + n * k * .003, (n * k + d * .8).normalized(), 3.)[0] is None for d in (Vector((0, 0, 0)), Vector((1, 0, 0)), Vector((-1, 0, 0)), Vector((0, 1, 0)), Vector((0, -1, 0)), Vector((0, 0, 1)), Vector((0, 0, -1))))
                body += k * volne * f.calc_area()
            body += (1.5 if n.dot(c - stred) > 0 else -1.5) * f.calc_area()
        if body < 0:
            bmesh.ops.reverse_faces(bm, faces=kus)


def krivka(P, n=6):
    """Hladká dráha cez body P."""
    P = [Vector(p) for p in P]
    Q = [P[0] * 2 - P[1], *P, P[-1] * 2 - P[-2]]
    o = [((b * 2) + (c - a) * t + (a * 2 - b * 5 + c * 4 - d) * t * t + (b * 3 - a - c * 3 + d) * t ** 3) / 2 for a, b, c, d in zip(Q, Q[1:], Q[2:], Q[3:]) for t in [i / n for i in range(n)]]
    return o + [P[-1]]


# ---------- stavba ----------
def karoseria(s):
    A = lambda y: CELO0.x + (CELO1.x - CELO0.x) * (y - CELO0.y) / (CELO1.y - CELO0.y)  # x čelného stĺpika vo výške y
    ZAD, R = -.468, .045
    dvere = zaobli([(-.355, .842), (.628, .842), (.640, 1.36), (.640 - .02, 1.40), (A(1.915) - .062, 1.915), (-.355, 1.915)], [.05, .04, .03, .02, .05, .05])
    okno = zaobli([(-.275, 1.435), (.548, 1.435), (A(1.862) - .125, 1.862), (-.275, 1.862)], [.035, .03, .04, .045])
    stena = [(ZAD + R, .80), (.682, .80), (.682, 1.25), (.690, 1.385), (A(1.95) - .012, 1.95), (ZAD + R, 1.95)]
    spara = [(p.x, p.y) for p in odsad(zahusti([Vector(p) for p in dvere], .05), -.003 if plocha2([Vector(p) for p in dvere]) > 0 else .003)]
    for q in (1, -1):
        f = lambda x, y, d=0.: (x, y, (bok(x, y) + d) * q)
        von = q
        s.plech(f, stena, LAK, [spara], .075, von, lemy=[.02, .035])
        s.plech(lambda x, y: f(x, y, .001), dvere, LAK, [okno], .058, von, lemy=[.03, .035])
        s.pas([f(p[0], p[1], -.034) for p in spara], [[f(p[0] * .97 + .004, .0288 + p[1] * .98, -.036) for p in spara]], TMAVY, True)  # zárubňa v škáre
        s.profil([f(p.x, p.y, -.006) for p in zahusti(okno, .05)], .0105, GUMA, 8, True)  # tesnenie okna
        s.profil([f(x, 1.415, .005) for x in [-.34 + i * .0935 for i in range(11)]], .009, GUMA, 6)  # stierka skla
        # kľučka v miske, zámok a pánty
        s.plech(lambda x, y: f(x, y, .0035), zaobli([(-.31, 1.275), (-.155, 1.275), (-.155, 1.345), (-.31, 1.345)], .02), PLAST, krok=.04, von=von, lem=.008)
        s.oblina(-.297, -.170, 1.300, 1.324, q * .838, q * .853, CHROM, .008)
        s.valec(f(-.205, 1.250, -.002), f(-.205, 1.250, .005), .011, .011, CHROM, 14)
        for y in (.93, 1.27):
            s.oblina(.622, .668, y - .028, y + .028, q * (bok(.64, y) - .008), q * (bok(.64, y) + .011), LAK, .006)
            s.valec((.645, y - .036, q * (bok(.64, y) + .010)), (.645, y + .036, q * (bok(.64, y) + .010)), .009, .009, LAK, 10)
        # žliabok nad dverami
        s.profil([f(x, 1.943, .006) for x in [-.44 + i * .0835 for i in range(11)]], .010, LAK, 8)
        # predný stĺpik a zadný roh
        n = 13
        Y = [1.385 + (1.95 - 1.385) * i / (n - 1) for i in range(n)]
        s.roh([f(A(y) - .012 + .008 * (1 - i / (n - 1)), y) for i, y in enumerate(Y)], [(A(y) + .012, y, q * (bok(0, y) + .001)) for y in Y], [(A(y), y, q * (bok(0, y) - .040)) for y in Y], LAK)
        Y = [.80 + 1.15 * i / 22 for i in range(23)]
        s.roh([f(ZAD + R, y) for y in Y], [f(ZAD, y) for y in Y], [(ZAD, y, q * (bok(0, y) - R)) for y in Y], LAK)
        Y = [.80 + .075 * i for i in range(8)]
        s.pas([f(.655, y, -.018) for y in Y], [[f(.715, y, -.018) for y in Y]], TMAVY)  # za škárou medzi dverným stĺpikom a blatníkom
        blatnik(s, q, f)
        zrkadlo(s, q)
    # čelný rám: u je z, v ide po skle nahor
    def celo(z, v):
        p = CELO0.lerp(CELO1, v)
        return (p.x, p.y, z)
    zv = lambda v: bok(0, CELO0.y + (CELO1.y - CELO0.y) * v) - .040
    s.plech(celo, [(-zv(0), -.01), (zv(0), -.01), (zv(1), 1), (-zv(1), 1)], LAK, [zaobli([(-.722, .085), (.722, .085), (.662, .935), (-.662, .935)], .045)], .07, -1, lemy=[.015, .03])
    s.profil([Vector(celo(p.x, p.y)) for p in zahusti(zaobli([(-.722, .085), (.722, .085), (.662, .935), (-.662, .935)], .045), .06)], .013, GUMA, 8, True)
    # zadná stena s prelismi
    def zadna(z, y):
        r = sum((1 - hl(.10, .125, abs(z - c))) for c in (-.46, 0, .46)) * hl(.90, .925, y) * (1 - hl(1.32, 1.345, y))
        return (ZAD - .009 * r, y, z)
    s.plech(zadna, [(-(bok(0, .8) - R), .80), (bok(0, .8) - R, .80), *[(bok(0, y) - R, y) for y in (.95, 1.1, 1.25, 1.37, 1.6, 1.95)], *[(-(bok(0, y) - R), y) for y in (1.95, 1.6, 1.37, 1.25, 1.1, .95)]], LAK, [zaobli([(-.588, 1.478), (.588, 1.478), (.575, 1.876), (-.575, 1.876)], .06)], .06, -1, lemy=[.015, .035])
    s.profil([(ZAD - .001, p.y, p.x) for p in zahusti(zaobli([(-.588, 1.478), (.588, 1.478), (.575, 1.876), (-.575, 1.876)], .06), .06)], .013, GUMA, 8, True)
    # strecha: hladká klenba s piatimi prelismi, okraj zahnutý do žliabka
    s.plech(lambda x, z: (x, strecha_y(x, z), z), zaobli([(-.497, -.762), (.447, -.752), (.447, .752), (-.497, .762)], .09, 8), LAK, krok=.045, von=-1, lem=.012)
    # torpédo pod čelným sklom s mriežkou nasávania
    s.plech(lambda x, z: (x, 1.395 - (x - .69) * .15, z), zaobli([(.672, -.490), (.765, -.490), (.765, .490), (.672, .490)], .02), PLAST, krok=.07, von=-1, lem=.02)
    for i in range(17):
        z = -.40 + i * .05
        s.oblina(.700, .735, 1.392, 1.401, z - .016, z + .016, TMAVY, .003, 1)
    s.oblina(.668, .682, 1.20, 1.40, -.79, .79, LAK, .003, 1)
    for q in (1, -1):  # plech medzi blatníkom, kapotou a stĺpikom, okolo rohu prejde do boku
        g = lambda z, y: (.722 + .03 * hl(1.36, 1.24, y), y, z * q)
        s.plech(g, [(.594, 1.235), (.775, 1.235), (.775, 1.392), (.594, 1.401)], LAK, krok=.035, von=-q, lem=.012, skos=.001)
        Y = [1.190, 1.212, *[1.235 + .0195 * i for i in range(9)]]
        K = lambda y: [Vector((.679, y, q * (bok(.69, min(y, 1.369)) - .001))) * (1 - t) ** 2 + Vector((g(0, y)[0], y, q * bok(.69, min(y, 1.369)))) * 2 * t * (1 - t) + Vector(g(.775, y)) * t * t for t in [i / 6 for i in range(7)]]
        s.pas(K(Y[0]), [K(y) for y in Y[1:]], LAK)
        s.pas([*K(Y[-1])[::-1][:-1][::-1], *[Vector(g(z, 1.391 + (.775 - z) * .05)) for z in (.71, .65, .594)]], [[(.688, 1.396, q * z) for z in (.790, .785, .780, .775, .770, .765, .71, .65, .594)]], LAK)


def blatnik(s, q, f):
    X0, X1, Y1 = .688, 1.720, 1.195
    # bočná plocha s oblúkom kolesa
    n = 26
    a0, a1 = math.pi - math.asin((.80 - KOLESO[1]) / OBLUK), math.asin((.875 - KOLESO[1]) / OBLUK)
    obluk = [(KOLESO[0] + math.cos(a0 + (a1 - a0) * i / n) * OBLUK, KOLESO[1] + math.sin(a0 + (a1 - a0) * i / n) * OBLUK) for i in range(n + 1)]
    s.plech(f, [(X0, .80), *obluk, (X1, .875), (X1, Y1), (X0, Y1)], LAK, krok=.040, von=q, lem=.03)
    # gumový lem oblúka
    s.profil([f(x, y, .004) for x, y in obluk], .012, GUMA, 8)
    # hrana a vrch blatníka
    m = 25
    X = [X0 + (X1 - X0) * i / (m - 1) for i in range(m)]
    h = blatnik_y
    b = lambda x: bok(x, Y1)
    A, R, C = [f(x, Y1) for x in X], [(x, h(x), q * (b(x) - .004)) for x in X], [(x, h(x), q * (b(x) - .060)) for x in X]
    s.roh(A, R, C, LAK, 6)
    s.pas(C, [[(x, h(x) + .004, q * (b(x) * .5 + .30)) for x in X], [(x, h(x), q * .597) for x in X], [(x, h(x) - .006, q * .592) for x in X], [(x, 1.200, q * .590) for x in X], [(x, 1.194, q * .583) for x in X], [(x, 1.194, q * .548) for x in X], [(x, 1.212, q * .542) for x in X]], LAK)  # vnútri odtokový žliabok pod kapotou
    # skrutky na vrchu, mriežka vetrania, výstuha
    for x in (.80, 1.05, 1.30, 1.55, 1.69):
        s.valec((x, h(x) - .002, q * .625), (x, h(x) + .007, q * .625), .008, .007, KOV, 6)
    # zaoblený predný roh k maske a jeho guľatý vrch
    Y = [.875, .90, .95, 1.0, 1.05, 1.1, 1.15, Y1]
    x2, v = maska_x(OKRAJ), h(X1)
    s.roh([f(X1, y) for y in Y], [(x2, y, q * bok(X1, y)) for y in Y], [(x2, y, q * OKRAJ) for y in Y], LAK, 7)
    bz = lambda a, r, c: [Vector(a) * (1 - t) ** 2 + Vector(r) * 2 * t * (1 - t) + Vector(c) * t * t for t in [i / 7 for i in range(8)]]
    dole = bz(f(X1, Y1), (x2, Y1, q * bok(X1, Y1)), (x2, Y1, q * OKRAJ))
    dnu = bz(C[-1], (x2 - .055, v, q * (b(X1) - .060)), (x2 - .055, v, q * OKRAJ))
    s.roh(dole, [(p.x, v, p.z) for p in dole], dnu, LAK, 6)
    s.pas(dnu, [[(X1 - .004, v, q * (b(X1) - .075))] * 8], LAK)
    s.pas([(x2, y, q * OKRAJ) for y in Y], [[(x2 - .012, y, q * (OKRAJ - .004)) for y in Y], [(x2 - .016, y, q * (OKRAJ - .035)) for y in Y]], TMAVY)  # tma za škárou k maske
    z0 = b(X1) - .060
    s.pas([(X1 - .003, v - .001, q * z) for z in (z0, .65, .597)], [[(x, v - .006, q * z) for x, z in ((1.722, z0), (1.742, .65), (1.762, .597))]], LAK)


OKRAJ = .762  # kde sa maska stretne s rohom blatníka


def maska_x(z):
    return 1.806 - .055 * (abs(z) / .8) ** 2.4


def zrkadlo(s, q):
    """Kryt s vypuklým chrbtom, sklo zapustené v ráme, rúrkový držiak s dvoma pätkami na ráme dverí."""
    Z, Y = 1.050, 1.565
    def slucka(x, d):
        a, b = .090 - d, .130 - d
        return [(x, Y + p.y, q * (Z + p.x)) for p in zaobli([(-a, -b), (a, -b), (a, b), (-a, b)], max(.012, .034 - d * .6), 6)]
    s.pas(slucka(.6000, .0095), [slucka(.5900, .0090), slucka(.5875, .0060), slucka(.5890, .0015), slucka(.5940, 0), slucka(.6200, .0010), slucka(.6400, .0080), slucka(.6540, .0220), slucka(.6620, .0420), slucka(.6650, .0700)], PLAST, True)
    s.pridaj(slucka(.6650, .0700), [tuple(range(len(slucka(0, 0))))], PLAST, True)
    s.plech(lambda z, y: (.5985 - .0070 * (1 - (((z - Z) / .09) ** 2 + ((y - Y) / .13) ** 2) / 2), y, q * z), zaobli([(Z - .0825, Y - .1225), (Z + .0825, Y - .1225), (Z + .0825, Y + .1225), (Z - .0825, Y + .1225)], .0305, 6), SKLO, krok=.03, von=-q, lem=.001, skos=.0005)
    hore, dole = (.492, 1.640), (.566, 1.470)
    P = [(x, y, q * (bok(x, y) + d)) for (x, y), d in ((hore, .004), (hore, .030))] + [(.565, 1.655, q * .885), (.622, 1.655, q * .925), (.634, 1.630, q * .934), (.634, 1.565, q * .934), (.634, 1.500, q * .934), (.624, 1.475, q * .925), (.600, 1.472, q * .885)] + [(x, y, q * (bok(x, y) + d)) for (x, y), d in ((dole, .030), (dole, .004))]
    s.profil(krivka(P, 5), .0085, PLAST, 10)
    for x, y in (hore, dole):  # pätka so skrutkami
        b = bok(x, y)
        s.oblina(x - .017, x + .017, y - .030, y + .030, q * (b - .004), q * (b + .009), PLAST, .004, 2)
        for d in (-.021, .021):
            s.valec((x, y + d, q * (b + .008)), (x, y + d, q * (b + .012)), .0055, .0050, KOV, 6)
    for y in (1.520, 1.610):  # objímka na rúrke
        s.oblina(.620, .648, y - .012, y + .012, q * .922, q * .970, PLAST, .005, 2)


def maska(s):
    f = lambda z, y: (maska_x(z) - .10 * max(0, y - 1.235) ** 1.3 - .055 * (1 - math.sqrt(max(0, 1 - min(1, max(0, (y - 1.195) / .050)) ** 2))) * hl(.62, .75, abs(z)), y, z)
    svetlo = lambda q: [(q * .50 + math.cos(i * math.tau / 28) * .108, 1.10 + math.sin(i * math.tau / 28) * .108) for i in range(28)]
    otvor = zaobli([(-.352, .935), (.352, .935), (.352, 1.232), (-.352, 1.232)], .03)
    s.plech(f, zaobli([(-OKRAJ, .875), (OKRAJ, .875), (OKRAJ, 1.243), (.60, 1.272), (-.60, 1.272), (-OKRAJ, 1.243)], [.004, .004, .004, .04, .04, .004]), LAK, [otvor, svetlo(1), svetlo(-1)], .045, -1, lemy=[.02, .06, .055, .055])
    s.profil([f(p.x, p.y) for p in zahusti(otvor, .06)], .009, CHROM, 8, True)
    for q in (1, -1):
        s.profil([Vector(f(*p)) + Vector((.002, 0, 0)) for p in svetlo(q)], .010, CHROM, 8, True)
        kruh = lambda r, x: [(x, 1.10 + math.sin(i * math.tau / 28) * r, q * .50 + math.cos(i * math.tau / 28) * r) for i in range(28)]
        s.pas(kruh(.106, 1.782), [kruh(.099, 1.774), kruh(.084, 1.750), kruh(.05, 1.715)], CHROM, True)
    # mriežka: ležaté lišty so zvislými priečkami, za nimi tma
    for i in range(6):
        y = .968 + i * .0465
        s.oblina(1.755, 1.795, y, y + .016, -.350, .350, PLAST, .006, 1)
    for z in (-.235, -.118, .118, .235):
        s.oblina(1.752, 1.786, .94, 1.228, z - .006, z + .006, PLAST, .004, 1)
    s.oblina(1.775, 1.800, 1.045, 1.125, -.100, .100, PLAST, .010, 3)


def kapota(s):  # v sústave uzla ram, na uzol sa prevedie na konci
    s.plech(lambda x, z: (x, kapota_y(x, z), z), zaobli([(.722, -.585), (1.784, -.580), (1.784, .580), (.722, .585)], [.03, .07, .07, .03], 6), LAK, krok=.042, von=-1, lem=.012)
    for q in (1, -1):
        for i in range(6):  # prieduchy
            x = .84 + i * .034
            s.oblina(x, x + .022, kapota_y(x, q * .17) - .003, kapota_y(x, q * .17) + .010, q * .17 - .075, q * .17 + .075, LAK, .006, 1)
        # gumené úchytky kapoty
        x, z = 1.60, q * .545
        y = kapota_y(x, z)
        s.oblina(x - .016, x + .016, y - .05, y + .012, z + q * .012, z + q * .030, GUMA, .006, 2)
        s.valec((x - .024, y + .010, z + q * .018), (x + .024, y + .010, z + q * .018), .008, .008, KOV, 10)
        # výstuha pod plechom a pánt
        s.oblina(.80, 1.58, 1.33, 1.345, q * .40 - .02, q * .40 + .02, TMAVY, .004, 1)
        s.oblina(.728, .775, 1.352, 1.366, q * .45 - .03, q * .45 + .03, KOV, .003, 1)


def preklop(o, M):
    o.data.transform(M)


kol = bpy.data.collections['4x4']
if any(o.get('pickup') for o in kol.all_objects):
    print('PICKUP už je hotový')
    sys.exit()
naj = lambda n: next(o for o in kol.all_objects if o.get('uzol') == n)
ram, uk = naj('ram'), naj('kapota')
stary = next(o for o in kol.all_objects if o.name == '4x4.ram.001')


def v_rame(o):  # sieť dočasne v sústave uzla ram
    M = ram.matrix_world.inverted() @ o.matrix_world
    return M


# --- preč so starou karosériou ---
M = v_rame(stary)
bm = bmesh.new()
bm.from_mesh(stary.data)
bm.transform(M)
prec = 0
for k in kusy(bm):
    x0, x1, y0, y1, z0, z1 = obal(k)
    f = next((f for v in k for f in v.link_faces), None)
    m = stary.data.materials[f.material_index] if f else None
    meno, a, b = m.name if m else '', min(abs(z0), abs(z1)), max(abs(z0), abs(z1))
    lampa = 'svetlo' in meno
    n = len({f for v in k for f in v.link_faces})
    je = meno.startswith('lak #a8762a')
    je |= not lampa and x0 > -.47 and x1 < 1.83 and y0 > .82 and a > .795 and not (x0 > 1.6 and b < .80)  # všetko na bokoch
    je |= not lampa and x0 > .50 and x1 < .70 and y0 > 1.35 and a > .78  # zrkadlá
    je |= not lampa and x0 > .60 and x1 < 1.83 and a > .80 and y0 > .5 and y1 > 1.1  # nalepené blatníky
    je |= not lampa and x0 > 1.60 and x1 < 1.83 and b > .77 and y1 < 1.02  # spodná lišta masky
    je |= not lampa and x0 > 1.50 and x1 < 1.75 and .48 < a and b < .72 and y0 > 1.19 and y1 < 1.42  # staré úchytky
    je |= not lampa and x0 > 1.69 and x1 < 1.83 and .38 < a and b < .62 and y0 > .98 and y1 < 1.22  # objímky svetiel
    je |= not lampa and y0 > 1.38 and x1 < .70 and x0 > -.47 and n > 80  # rámy okien
    je |= not lampa and x0 > 1.73 and x1 < 1.82 and y0 > .93 and y1 < 1.26 and b < .39  # stará mriežka
    if je:
        prec += len(k)
        bmesh.ops.delete(bm, geom=k, context='VERTS')
for v in bm.verts:  # zadné ťažné oká spod svetiel na priečnik vedľa značky
    if v.co.x < -1.98 and .385 < abs(v.co.y) < .415 and .75 < v.co.z < .85:
        v.co.y, v.co.z = v.co.y - math.copysign(.075, v.co.y), v.co.z - .020
for v in bm.verts:  # smerovky z hrany blatníka na masku
    if 1.74 < v.co.x < 1.82 and .74 < abs(v.co.y) < .83 and 1.06 < v.co.z < 1.15:
        v.co.x, v.co.y = v.co.x - .012, v.co.y - math.copysign(.085, v.co.y)
for v in bm.verts:  # vnútorné blatníky za užším predkom
    if 1.40 < v.co.x < 1.80 and .765 < abs(v.co.y) < .83 and .5 < v.co.z < 1.12:
        v.co.y = math.copysign(.755, v.co.y)
    if 1.69 < v.co.x < 1.80 and .66 < abs(v.co.y) < .80 and .86 < v.co.z < 1.0:
        v.co.x -= .05
    if 1.60 < v.co.x < 1.75 and .28 < abs(v.co.y) < .33 and v.co.z > 1.25:  # vzpera chladiča pod kapotou
        v.co.z -= .06
bm.transform(M.inverted())
bm.to_mesh(stary.data)
bm.free()
print('PICKUP zmazaných vrcholov', prec)

# --- interiér a sklá pod užšiu nadstavbu ---
for o in kol.all_objects:
    if o.name in ('4x4.kabina', '4x4.ram.sklo'):
        M = v_rame(o)
        Mi, I = M.inverted(), 0
        sklo = o.name.endswith('sklo')
        for v in o.data.vertices:
            p = M @ v.co
            x, y, z = p.x, p.z, -p.y
            if y > 1.33 or sklo and y > 1.25:
                lim = bok(0, y) - (.016 if sklo else .034)
                if abs(z) > lim or sklo and abs(z) > .74 and x < .60 and y < 1.95 and x > -.40:
                    v.co = Mi @ B(x - (.075 if sklo and -.35 < x < -.12 else 0), y, math.copysign(lim, z))
                    I += 1
        print('PICKUP', o.name, 'posunutých', I)

for o in [o for o in kol.all_objects if o.get('uzol') is None and o.parent == uk and o.type == 'MESH']:
    bpy.data.objects.remove(o)
s = Plech()
karoseria(s), maska(s)
s.objekt('4x4.karoseria', kol, ram, pickup=1)
s = Plech()
kapota(s)
o = s.objekt('4x4.kapota.001', kol, uk, pickup=1)
bpy.context.view_layer.update()
o.data.transform(uk.matrix_world.inverted() @ ram.matrix_world)
# --- sériové nasávanie v blatníku kopíruje jeho plochu ---
o = next(o for o in kol.all_objects if o.name == '4x4.cast_snorchel_0.001')
s = Plech()
f = lambda x, y, d=0.: (x, y, bok(x, y) + d)
ram_ = lambda d: zaobli([(.920 + d, 1.066 + d), (1.100 - d, 1.066 + d), (1.100 - d, 1.176 - d), (.920 + d, 1.176 - d)], .018)
s.plech(lambda x, y: f(x, y, .013), ram_(0), PLAST, [ram_(.012)], krok=.03, lem=.012, skos=.002)
s.plech(lambda x, y: f(x, y, .007), ram_(.010), TMAVY, krok=.03, lem=.003, skos=.001)
for i in range(5):
    y = 1.084 + i * .0185
    s.pas([f(x, y, .0140) for x in [.931 + i * .0226 for i in range(8)]], [[f(x, y + .009, .0115) for x in [.931 + i * .0226 for i in range(8)]], [f(x, y + .0100, .0070) for x in [.931 + i * .0226 for i in range(8)]]], PLAST)
docas = s.objekt('nasavanie', kol, ram)
bpy.context.view_layer.update()
docas.data.transform(o.matrix_world.inverted() @ ram.matrix_world)
o.data = docas.data
bpy.data.objects.remove(docas)

# --- rovnaká chyba na ostatných autách: zadné ťažné oká cez cúvacie svetlá ---
for a, x0, x1, y0, y1, dz in (('6x6', -4.53, -4.36, 1.12, 1.28, .11), ('8x8', -4.38, -4.21, 1.12, 1.28, .11), ('6x6g', -3.58, -3.45, .83, .96, .11)):
    o = bpy.data.objects[a + '.ram.001']
    r = next(q for q in bpy.data.collections[a].all_objects if q.get('uzol') == 'ram')
    M = r.matrix_world.inverted() @ o.matrix_world
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.transform(M)
    for k in kusy(bm):
        b = obal(k)
        f = next((f for v in k for f in v.link_faces), None)
        if f and o.data.materials[f.material_index].name.startswith('lak') and x0 < b[0] and b[1] < x1 and y0 < b[2] and b[3] < y1 and .42 < min(abs(b[4]), abs(b[5])) and max(abs(b[4]), abs(b[5])) < .48:
            for v in k:
                v.co.y, v.co.z = v.co.y - math.copysign(dz, v.co.y), v.co.z - .02
    bm.transform(M.inverted())
    bm.to_mesh(o.data)
    bm.free()

# --- korba: skutočné dosky, skosené hrany, skrutky ---
kor = next(o for o in kol.all_objects if o.get('meno') == 'korba_zakladna' and o.type == 'MESH')
M = v_rame(kor)
bm = bmesh.new()
bm.from_mesh(kor.data)
bm.transform(M)
s = Plech()
for k in kusy(bm):
    x0, x1, y0, y1, z0, z1 = obal(k)
    f = next((f for v in k for f in v.link_faces), None)
    meno = kor.data.materials[f.material_index].name if f else ''
    if meno.startswith('lak'):
        if z1 - z0 > 1:
            z0, z1 = min(z0, -.807), max(z1, .807)
        elif x1 - x0 > 1:
            x0, x1 = -2.168, -.628
        s.oblina(x0, x1, y0, y1, z0, z1, DREVO, .004, 1)
        bmesh.ops.delete(bm, geom=k, context='VERTS')
    elif meno.startswith('plat') and y0 > 1.12 and y1 < 1.43 and .27 < y1 - y0 < .30:  # zvislý pás: štyri skrutky do dosiek
        for y in (1.165, 1.233, 1.309, 1.377):
            if x1 - x0 < .02:
                e = -1 if x0 < -1.5 else 1
                x = x0 if e < 0 else x1
                s.valec((x - e * .001, y, (z0 + z1) / 2), (x + e * .006, y, (z0 + z1) / 2), .0085, .0070, KOV, 8)
            else:
                e = 1 if z0 > 0 else -1
                z = z1 if e > 0 else z0
                s.valec(((x0 + x1) / 2, y, z - e * .001), ((x0 + x1) / 2, y, z + e * .006), .0085, .0070, KOV, 8)
hrany = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_length() > .012 and e.calc_face_angle(0) > 1.2 and all(len(f.verts) == 4 for f in e.link_faces)]
bmesh.ops.bevel(bm, geom=hrany, offset=.003, segments=1, affect='EDGES', profile=.5, material=-1, clamp_overlap=True)
bm.transform(M.inverted())
bm.to_mesh(kor.data)
bm.free()
s.objekt('4x4.ram.korba_zakladna.dosky', kol, ram, pickup=1, meno='korba_zakladna')
for o in kol.all_objects:
    if o.get('pickup'):
        print('PICKUP', o.name, sum(len(p.vertices) - 2 for p in o.data.polygons), 'trojuholníkov')
if 'uloz' in sys.argv:
    bpy.ops.wm.save_mainfile(compress=True)
else:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath('Build/pickup.blend'))
