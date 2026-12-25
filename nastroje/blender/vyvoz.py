# Vyvezie modely z .blend do Unity (Assets/Dolina/Modely/<meno>.dmodel). Vyváža každú kolekciu s vlastnosťou "vyvoz".
# Použitie: blender --background Modely/vozidla.blend --python nastroje/blender/vyvoz.py
# Formát: u32 dĺžka JSON, JSON doplnený medzerami na násobok 4, vrcholy po 32 bajtoch, indexy u32. Súradnice sú už v sústave Unity (y hore, ľavotočivá).
# Vrchol: poloha 3 x f32, normála 4 x s8, farba 3 x u8 (sRGB) + zatienenie okolím u8, údaje 4 x u8 (vrstva laku + 1, svetlo, lesk, bez blata), uv 2 x f32.
import bpy, json, os
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

KOREN = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
CIEL = os.path.join(KOREN, 'Assets', 'Dolina', 'Modely')
VRCHOL = np.dtype([('p', '<f4', 3), ('n', 'i1', 4), ('c', 'u1', 4), ('d', 'u1', 4), ('uv', '<f4', 2)])
ZRKADLO = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))


def srgb(c):
    c = np.clip(np.asarray(c, float), 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def uzol_nad(o):
    while o and 'uzol' not in o and 'koren' not in o:
        o = o.parent
    return o


def luce(n=20):  # smery v pologuli okolo +z, hustejšie pri normále
    i = np.arange(n) + .5
    r, a = np.sqrt(i / n), i * 2.399963
    return np.stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - i / n)], 1)


LUCE = luce()


def prekazky(objekty, deps):  # všetko, čo na aute stojí v základnej výbave; pneumatiky a sklo netienia
    P, F = [], []
    for o in objekty:
        m = o.get('meno', '')
        if o.type != 'MESH' or o.get('typ', 'telo') != 'telo' or o.get('obr', '') or m.startswith('cast_') or m.startswith('korba_') and not m.endswith('_zakladna') or o.get('priehladne', 0) or cast_nad(o):
            continue
        e = o.evaluated_get(deps)
        me = e.to_mesh()
        z = len(P)
        P += [o.matrix_world @ v.co for v in me.vertices]
        svieti = [bool(q and (q.get('svetlo', 0) or q.get('vrstva', 0) == 7)) for q in me.materials] or [False]  # sklá lámp netienia
        F += [tuple(z + i for i in p.vertices) for p in me.polygons if not svieti[min(p.material_index, len(svieti) - 1)]]
        e.to_mesh_clear()
    return BVHTree.FromPolygons(P, F) if F else None


def cast_nad(o):
    while o:
        if str(o.get('uzol', '')).startswith('cast_'):
            return True
        o = o.parent
    return False


def tienenie(P, N, strom, dosah):  # podiel oblohy, ktorý bod vidí, 0 až 1
    kluce, ktory = np.unique(np.round(np.hstack([P * 500, N * 6])).astype(np.int32), axis=0, return_inverse=True)
    prvy = np.zeros(len(kluce), int)
    prvy[ktory.ravel()] = np.arange(len(P))
    out = np.ones(len(kluce))
    for k, i in enumerate(prvy):
        n = N[i]
        t = np.cross(n, (0, 0, 1) if abs(n[2]) < .9 else (1, 0, 0))
        t /= np.linalg.norm(t)
        smery, z, s = LUCE @ np.stack([t, np.cross(n, t), n]), Vector(P[i] + n * .006), 0.
        for d in smery:
            q = strom.ray_cast(z, Vector(d), dosah)[3]
            s += 1. if q is None else (q / dosah) ** 1.5 * .8
        out[k] = s / len(smery)
    return out[ktory.ravel()]


def siet(o, uzol, deps, strom=None, dosah=.6):
    e = o.evaluated_get(deps)
    me = e.to_mesh()
    me.calc_loop_triangles()
    nt, nl = len(me.loop_triangles), len(me.loops)
    if not nt:
        e.to_mesh_clear()
        return None
    rohy, plocha, vrch = np.empty(nt * 3, np.int32), np.empty(nt, np.int32), np.empty(nl, np.int32)
    me.loop_triangles.foreach_get('loops', rohy)
    me.loop_triangles.foreach_get('material_index', plocha)
    me.loops.foreach_get('vertex_index', vrch)
    P, N = np.empty(len(me.vertices) * 3, np.float32), np.empty(nl * 3, np.float32)
    me.vertices.foreach_get('co', P)
    me.corner_normals.foreach_get('vector', N)
    M = np.array(uzol.matrix_world.inverted() @ o.matrix_world)
    P = P.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
    N = N.reshape(-1, 3) @ np.linalg.inv(M[:3, :3])
    N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
    if np.linalg.det(M[:3, :3]) < 0:
        rohy = rohy.reshape(-1, 3)[:, ::-1].ravel()
    mat = np.repeat(plocha, 3)
    v = np.zeros(nt * 3, VRCHOL)
    v['p'] = P[vrch[rohy]][:, [0, 2, 1]]
    v['n'][:, :3] = np.round(N[rohy][:, [0, 2, 1]] * 127)
    farby, udaje = np.ones((max(1, len(me.materials)), 3)), np.zeros((max(1, len(me.materials)), 4), np.uint8)
    for i, m in enumerate(me.materials):
        if m:
            farby[i] = srgb(farba_materialu(m))
            udaje[i] = [m.get('vrstva', 0), m.get('svetlo', 0), m.get('lesk', 0), 255 if m.get('cisty') else 0]
    c, a = farby[mat], me.color_attributes.get('Farba')
    if a:
        k = np.empty(len(a.data) * 4, np.float32)
        a.data.foreach_get('color_srgb', k)
        c = c * k.reshape(-1, 4)[rohy if a.domain == 'CORNER' else vrch[rohy], :3]
    v['c'][:, :3], v['c'][:, 3], v['d'] = np.round(c * 255), 255, udaje[mat]
    if strom and o.get('typ', 'telo') == 'telo' and not o.get('obr', ''):
        W = np.array(uzol.matrix_world)
        Pw, Nw = P @ W[:3, :3].T + W[:3, 3], N @ np.linalg.inv(W[:3, :3])
        Nw /= np.maximum(np.linalg.norm(Nw, axis=1, keepdims=True), 1e-9)
        # meria sa kúsok dnu od rohu plôšky, inak by veľkú podlahu začiernili jej štyri rohy v škárach; hladké susedné plôšky sa spriemerujú
        np_ = len(me.polygons)
        kolko = np.empty(np_, np.int32)
        me.polygons.foreach_get('loop_total', kolko)
        ktora = np.repeat(np.arange(np_), kolko)
        Pr = Pw[vrch]
        stred = np.stack([np.bincount(ktora, Pr[:, i], np_) for i in range(3)], 1) / kolko[:, None]
        t = tienenie(Pr + (stred[ktora] - Pr) * .33, Nw, strom, dosah)
        spolu = np.unique(np.hstack([vrch[:, None], np.round(N * 20).astype(np.int32)]), axis=0, return_inverse=True)[1].ravel()
        t = (np.bincount(spolu, t) / np.bincount(spolu))[spolu]
        t = np.maximum(t[rohy], .12)
        v['c'][:, 3] = np.round(np.where((v['d'][:, 1] > 0) | (v['d'][:, 0] == 7), 1, t) * 255)
    if me.uv_layers.active:
        uv = np.empty(nl * 2, np.float32)
        me.uv_layers.active.data.foreach_get('uv', uv)
        v['uv'] = uv.reshape(-1, 2)[rohy]
    e.to_mesh_clear()
    u, idx = np.unique(v.view(np.dtype((np.void, VRCHOL.itemsize))).ravel(), return_inverse=True)
    return u.view(VRCHOL), idx.reshape(-1, 3)[:, ::-1].ravel().astype('<u4')


def farba_materialu(m):
    if m.use_nodes and m.node_tree:
        for n in m.node_tree.nodes:
            if n.type == 'MIX' and n.blend_type == 'MULTIPLY':  # farba násobí textúru
                b = [i for i in n.inputs if i.type == 'RGBA'][1]
                return (1, 1, 1) if b.is_linked else b.default_value[:3]
        for n in m.node_tree.nodes:
            if n.type == 'BSDF_PRINCIPLED':
                b = n.inputs['Base Color']
                return (1, 1, 1) if b.is_linked else b.default_value[:3]
    return m.diffuse_color[:3]


def vyvez(kol):
    # skryté kolekcie (ostatné korby) sa pri vyhodnotení musia zapnúť, súbor sa po vývoze neukladá
    for k in kol.children_recursive:
        k.hide_viewport = False
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    vsetky = list(kol.all_objects)
    koren = next(o for o in vsetky if 'koren' in o)
    uzly = [o for o in vsetky if 'uzol' in o]
    uzly.sort(key=lambda o: (len([1 for _ in iter_rodicia(o)]), o.name))
    kam = {o: i for i, o in enumerate(uzly)}
    ju = []
    for o in uzly:
        r = uzol_nad(o.parent)
        p, q, _ = (ZRKADLO @ (r.matrix_world.inverted() @ o.matrix_world) @ ZRKADLO).decompose()
        ju.append({'meno': o['uzol'], 'rodic': kam.get(r, -1), 'p': [round(x, 6) for x in p], 'q': [round(x, 7) for x in (q.x, q.y, q.z, q.w)]})
    js, V, I, nv, ni = [], [], [], 0, 0
    auto = kol['vyvoz'] in ('4x4', '6x6', '6x6g', '8x8')
    hotove = {}
    strom = prekazky(vsetky, deps) if kol['vyvoz'] in ('4x4', '6x6', '6x6g', '8x8') else None
    for o in sorted((o for o in vsetky if o.type == 'MESH'), key=lambda o: o.name):
        u = uzol_nad(o.parent) or koren
        kluc = (o.data.name, len(o.modifiers) and o.name, *(round(x, 3) + 0. for r in u.matrix_world.inverted() @ o.matrix_world for x in r))
        if kluc in hotove:
            js.append({**hotove[kluc], 'nazov': o.name, 'uzol': kam.get(u, -1), 'meno': o.get('meno', '')})
            continue
        lahka = None
        if auto and not o.get('obr', '') and o.get('typ', 'telo') != 'sklo':  # ľahká sieť na diaľku
            dalej = o.modifiers.new('dalej', 'DECIMATE')
            dalej.ratio = .30
            bpy.context.view_layer.update()
            deps = bpy.context.evaluated_depsgraph_get()
            lahka = siet(o, u, deps, strom)
            o.modifiers.remove(dalej)
            bpy.context.view_layer.update()
            deps = bpy.context.evaluated_depsgraph_get()
        d = siet(o, u, deps, strom)
        if not d:
            continue
        v, i = d
        # rovnaké siete (kolesá) sú v súbore raz, dovoz z nich spraví jeden Mesh
        v0, i0 = nv, ni
        js.append({'nazov': o.name, 'uzol': kam.get(u, -1), 'typ': o.get('typ', 'telo'), 'obr': o.get('obr', ''), 'meno': o.get('meno', ''), 'drobne': o.get('drobne', 0), 'drsnost': o.get('drsnost', 1.0), 'priehladne': o.get('priehladne', 0), 'v0': v0, 'nv': len(v), 'i0': i0, 'ni': len(i)})
        hotove[kluc] = js[-1]
        V.append(v), I.append(i)
        nv, ni = nv + len(v), ni + len(i)
        if lahka and len(lahka[1]) < len(i) * .8:
            v, i = lahka
            js[-1].update(v1=nv, nv1=len(v), i1=ni, ni1=len(i))
            V.append(v), I.append(i)
            nv, ni = nv + len(v), ni + len(i)
    j = json.dumps({'vrcholov': nv, 'indexov': ni, 'uzly': ju, 'siete': js}, ensure_ascii=False).encode()
    j += b' ' * (-len(j) % 4)
    os.makedirs(CIEL, exist_ok=True)
    f = os.path.join(CIEL, kol['vyvoz'] + '.dmodel')
    with open(f, 'wb') as w:
        w.write(len(j).to_bytes(4, 'little') + j)
        for v in V:
            w.write(v.tobytes())
        for i in I:
            w.write(i.tobytes())
    print(f"VYVOZ {kol['vyvoz']}: uzlov {len(ju)}, sietí {len(js)}, vrcholov {nv}, trojuholníkov {ni // 3}, {os.path.getsize(f) // 1024} kB")


def iter_rodicia(o):
    while o.parent:
        o = o.parent
        yield o


for k in list(bpy.data.collections):
    if 'vyvoz' in k:
        vyvez(k)
