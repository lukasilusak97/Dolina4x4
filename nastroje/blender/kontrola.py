# Skontroluje tvar auta tak, ako ho vidí hráč: obíde ho vo výške očí a hľadá
#   1. diely, ktoré zakrývajú alebo pretínajú svetlá,
#   2. škáry v karosérii, cez ktoré vidno do motora.
# Použitie: blender --background Modely/vozidla.blend --python nastroje/blender/kontrola.py -- 4x4 [vyb=000000000]
import bpy, bmesh, math, os, sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from doplnky import kusy, obal

a = sys.argv[sys.argv.index('--') + 1:]
kol = bpy.data.collections[a[0]]
VYB = dict(zip('prevodovka pruzenie uzavierky pneu navijak snorchel predok nadrz motor'.split(), next((x[4:] for x in a if x.startswith('vyb=')), '000000000')))
ram = next(o for o in kol.all_objects if o.get('uzol') == 'ram')
R = ram.matrix_world.inverted()


def vidno(o):
    while o:
        for m in (str(o.get('uzol', '')), str(o.get('meno', ''))):
            q = m.split('_')
            if q[0] == 'cast' and VYB.get(q[1], '0') not in q[2] or q[0] == 'korba' and m != 'korba_zakladna':
                return False
        o = o.parent
    return True


P, F, cie = [], [], []  # všetky trojuholníky auta a komu patria
lampy = []
for o in kol.all_objects:
    if o.type != 'MESH' or not vidno(o):
        continue
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.transform(R @ o.matrix_world)
    for i, k in enumerate(kusy(bm)):
        z, ids = len(P), {v: len(P) + j for j, v in enumerate(k)}
        P += [v.co.copy() for v in k]
        plochy = {f for v in k for f in v.link_faces}
        m = o.data.materials[next(iter(plochy)).material_index] if plochy and o.data.materials else None
        sv = m.get('svetlo', 0) if m else 0
        kto = (o.name, i, m.name if m else '', sv, [round(x, 2) for x in obal(k)])
        for f in plochy:
            F.append([ids[v] for v in f.verts])
            cie.append(kto)
        if sv in (1, 2, 3, 4, 5):
            lampy.append((kto, [(f.calc_center_median(), f.normal.copy(), f.calc_area()) for f in plochy]))
    bm.free()
strom = BVHTree.FromPolygons(P, F)
priehladne = lambda k: k[3] or k[2].startswith('sklo') or 'sklo' in k[0] or '.obr.' in k[0]
chyby = 0

# 1. pred svetlom do 12 cm nesmie nič stáť
for kto, plochy in lampy:
    x = sum(c.x * s for c, _, s in plochy) / sum(s for *_, s in plochy)
    smer = Vector((1 if x > 0 else -1, 0, 0))
    zle, vsetky, vinnik = 0, 0, {}
    for c, n, s in plochy:
        if n.dot(smer) < .5:  # len strana, ktorá svieti von
            continue
        vsetky += s
        od = c + smer * .004
        z = strom.ray_cast(od, smer, .12)
        while z[0] is not None and priehladne(cie[z[2]]):
            od = z[0] + smer * .001
            z = strom.ray_cast(od, smer, .12)
        if z[0] is not None:
            zle += s
            vinnik[cie[z[2]][0] + " " + cie[z[2]][2]] = 1
    if vsetky and zle / vsetky > .08:
        chyby += 1
        print('KONTROLA svetlo', kto[2], kto[4], f'zakryté {zle / vsetky:.0%}:', sorted(vinnik))

# 2. lúče od očí okolo auta: prvý zásah nesmie byť vnútri motorového priestoru
if a[0] == '4x4':
    dnu = lambda q: .80 < q.x < 1.66 and abs(q.y) < .575 and .98 < q.z < 1.36
    najdene = {}
    for k in range(48):
        u = k * math.tau / 48
        for vyska in (1.5, 1.95):
            oko = Vector((1.0 + math.cos(u) * 2.0, math.sin(u) * 1.9, vyska))
            for i in range(90):
                for q in (1, -1):
                    ciel = Vector((.72 + i * .0115, q * .585, 1.235))
                    for dy in (-.012, 0, .012, .03):
                        d = (ciel + Vector((0, 0, dy)) - oko).normalized()
                        z = strom.ray_cast(oko, d, 6)
                        if z[0] is not None and dnu(z[0]) and 'kapota' not in cie[z[2]][0] and 'karoseria' not in cie[z[2]][0]:
                            najdene.setdefault(cie[z[2]][0] + ' ' + cie[z[2]][2], []).append(tuple(round(x, 2) for x in ciel))
    for m, b in sorted(najdene.items(), key=lambda q: -len(q[1])):
        chyby += 1
        print('KONTROLA cez škáru pri kapote vidno', m, len(b), 'lúčov, napríklad', b[0])
print('KONTROLA', a[0], 'chýb', chyby)
