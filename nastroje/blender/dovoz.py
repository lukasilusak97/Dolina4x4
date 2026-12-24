# Jednorazový dovoz modelov z webovej verzie do Blenderu. Vytvorí Modely/vozidla.blend a Modely/svet.blend.
# Odvtedy sú zdrojom modelov tieto dva súbory. Existujúci súbor sa neprepíše, treba ho najprv vedome zmazať alebo premenovať.
# Použitie: blender --background --factory-startup --python nastroje/blender/dovoz.py -- vozidla|svet|naklad
# naklad sa len pridá do existujúceho svet.blend, ak tam ešte nie je; ostatné modely sa nemenia.
import bpy, json, os, shutil, sys
import numpy as np
from mathutils import Matrix

KOREN = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
VSTUP, VYSTUP, OBR = (os.path.join(KOREN, *p) for p in (('nastroje', 'prenos', 'von'), ('Modely',), ('Assets', 'Dolina', 'Textury')))
VRSTVY = ['lak', 'plast', 'plat', 'odliatok', 'kov', 'latka', 'sklo', 'chladic', 'ryhy']
MIERKA = [.9, .20, .55, .30, .36, .42, .075, .10, .15]  # koľko metrov zaberie jedno opakovanie textúry
OSI = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))  # web (x dopredu, y hore, z doprava) -> Blender (z hore)
VRCHOL = np.dtype([('p', '<f4', 3), ('n', 'i1', 4), ('c', 'u1', 4), ('d', 'u1', 4), ('uv', '<f4', 2)])


def linearna(c):
    c = np.asarray(c, float)
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def obrazok(cesta):
    o = bpy.data.images.load(cesta, check_existing=True)
    return o


def rozdel_laky():  # farby deviatich vrstiev ako samostatné obrázky pre Blender
    ciel = os.path.join(VYSTUP, 'textury')
    if all(os.path.exists(os.path.join(ciel, v + '.png')) for v in VRSTVY):
        return
    os.makedirs(ciel, exist_ok=True)
    a = bpy.data.images.load(os.path.join(KOREN, 'web', 'laky.webp'))
    w, h = a.size
    px = np.empty(w * h * 4, np.float32)
    a.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    for i, v in enumerate(VRSTVY):
        o = bpy.data.images.new(v, 512, 512)
        o.pixels.foreach_set(px[h - 512:, i * 512:(i + 1) * 512].ravel())
        o.filepath_raw, o.file_format = os.path.join(ciel, v + '.png'), 'PNG'
        o.save()
        bpy.data.images.remove(o)
    bpy.data.images.remove(a)


def material(typ, obr, kluc, vfarba):
    r, g, b, vrstva, svetlo, lesk, cisty = (int(x) for x in kluc)
    casti = [obr or (VRSTVY[vrstva - 1] if vrstva else typ)] + ([] if vfarba else ['#%02x%02x%02x' % (r, g, b)])
    casti += [f'svetlo{svetlo}'] if svetlo else []
    casti += ['cisty'] if cisty else []
    meno = ' '.join(casti)
    m = bpy.data.materials.get(meno)
    if m:
        return m
    m = bpy.data.materials.new(meno)
    m['vrstva'], m['svetlo'], m['lesk'], m['cisty'] = vrstva, svetlo, lesk, 1 if cisty else 0
    farba = (1, 1, 1) if vfarba else tuple(linearna([r / 255, g / 255, b / 255]))
    m.diffuse_color = (*farba, 1)
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    p = next(x for x in n if x.type == 'BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value = (*farba, 1)
    p.inputs['Roughness'].default_value = .75 - .5 * lesk / 255
    p.inputs['Metallic'].default_value = lesk / 255
    vstup = None
    if obr or vrstva:
        t = n.new('ShaderNodeTexImage')
        t.location = (-700, 200)
        if obr:
            t.image = obrazok(os.path.join(OBR, obr + '.png'))
        else:
            t.image, t.projection, t.projection_blend = obrazok(os.path.join(VYSTUP, 'textury', VRSTVY[vrstva - 1] + '.png')), 'BOX', .1
            s, k = n.new('ShaderNodeTexCoord'), n.new('ShaderNodeMapping')
            s.location, k.location = (-1100, 200), (-900, 200)
            k.inputs['Scale'].default_value = (1 / MIERKA[vrstva - 1],) * 3
            l.new(s.outputs['Object'], k.inputs['Vector'])
            l.new(k.outputs['Vector'], t.inputs['Vector'])
        vstup = t.outputs['Color']
        if obr:
            l.new(t.outputs['Alpha'], p.inputs['Alpha'])
    if vfarba:
        a = n.new('ShaderNodeVertexColor')
        a.layer_name, a.location = 'Farba', (-700, -100)
        druha = a.outputs['Color']
    else:
        druha = None
    if vstup:
        x = n.new('ShaderNodeMix')
        x.data_type, x.blend_type, x.location = 'RGBA', 'MULTIPLY', (-350, 200)
        x.inputs['Factor'].default_value = 1
        fa, fb = [i for i in x.inputs if i.type == 'RGBA']
        l.new(vstup, fa)
        if druha:
            l.new(druha, fb)
        else:
            fb.default_value = (*farba, 1)
        l.new(next(o for o in x.outputs if o.type == 'RGBA'), p.inputs['Base Color'])
    elif druha:
        l.new(druha, p.inputs['Base Color'])
    if typ == 'sklo':
        p.inputs['Alpha'].default_value = .25
    return m


def siet(meno, typ, obr, v, t):
    P = v['p'][:, [0, 2, 1]].astype(np.float32)
    N = v['n'][:, [0, 2, 1]].astype(np.float32) / 127
    t = t.reshape(-1, 3)[:, ::-1]  # zrkadlenie osí otočí poradie vrcholov
    _, prvy, spoj = np.unique(np.round(P * 1e5).astype(np.int64), axis=0, return_index=True, return_inverse=True)
    spoj = spoj.ravel()
    f = spoj[t]
    ok = (f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])
    f, t, body = f[ok], t[ok], P[prvy]
    # rovnaká plôška druhýkrát (obojstranné plechy) dostane vlastné vrcholy, inak by ju Blender pri úprave zahodil
    _, prva = np.unique(np.sort(f, axis=1), axis=0, return_index=True)
    dvoj = np.ones(len(f), bool)
    dvoj[prva] = False
    if dvoj.any():
        u, inv = np.unique(f[dvoj], return_inverse=True)
        f[dvoj] = inv.reshape(-1, 3) + len(body)
        body = np.concatenate([body, body[u]])
    me = bpy.data.meshes.new(meno)
    me.from_pydata(body.tolist(), [], f.tolist())
    rohy = t.ravel()
    kluce = np.concatenate([v['c'][:, :3], v['d']], axis=1)
    kp = kluce[t[:, 0]]
    vfarba = len(np.unique(kluce[:, :3], axis=0)) > 24
    if vfarba:
        kp = kp.copy()
        kp[:, :3] = 255
        a = me.color_attributes.new('Farba', 'BYTE_COLOR', 'CORNER')
        a.data.foreach_set('color_srgb', (v['c'][rohy].astype(np.float32) / 255).ravel())
    u, inv = np.unique(kp, axis=0, return_inverse=True)
    for k in u:
        me.materials.append(material(typ, obr, k, vfarba))
    me.polygons.foreach_set('material_index', inv.ravel().astype(np.int32))
    if np.any(v['uv']):
        me.uv_layers.new(name='UV').data.foreach_set('uv', v['uv'][rohy].ravel())
    n = N[rohy]
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
    me.normals_split_custom_set(n.tolist())
    me.update()
    return me


def citaj(cesta):
    d = open(cesta, 'rb').read()
    n = int.from_bytes(d[:4], 'little')
    h = json.loads(d[4:4 + n])
    v = np.frombuffer(d, VRCHOL, h['vrcholov'], 4 + n)
    return h, v, np.frombuffer(d, '<u4', h['indexov'], 4 + n + h['vrcholov'] * 32)


def kolekcia(meno, rodic):
    k = bpy.data.collections.new(meno)
    rodic.children.link(k)
    return k


def dovez(cesta, meno, posun, obrazky=None):
    h, v, t = citaj(cesta)
    for s in h['siete']:
        s['obr'] = (obrazky or {}).get(s.get('obr', ''), s.get('obr', ''))
    kol = kolekcia(meno, bpy.context.scene.collection)
    kol['vyvoz'] = meno  # podľa tohto skript vyvoz.py pozná, čo ide do Unity a pod akým menom
    koren = bpy.data.objects.new(meno, None)
    koren.empty_display_size, koren.location = .5, posun
    koren['koren'] = 1
    kol.objects.link(koren)
    uzly, pod = [], {}
    for u in h.get('uzly') or []:
        o = bpy.data.objects.new(f"{meno}.{u['meno']}", None)
        o.empty_display_size = .08
        o['uzol'] = u['meno']
        kol.objects.link(o)
        o.parent = uzly[u['rodic']] if u['rodic'] >= 0 else koren
        e = u['m']
        o.matrix_local = OSI @ Matrix([[e[c * 4 + r] for c in range(4)] for r in range(4)]) @ OSI.inverted()
        uzly.append(o)
    for i, s in enumerate(h['siete']):
        uzol = uzly[s['uzol']] if 'uzol' in s else koren
        cast = s.get('meno', '')
        nazov = '.'.join(x for x in ((uzol.name if uzly else meno), cast, '' if s.get('typ', 'telo') == 'telo' else s['typ'], s.get('obr', '')) if x)
        me = siet(nazov, s.get('typ', 'telo'), s.get('obr', ''), v[s['v0']:s['v0'] + s['nv']], t[s['i0']:s['i0'] + s['ni']])
        o = bpy.data.objects.new(nazov, me)
        o.parent = uzol
        for k in ('typ', 'obr', 'meno', 'drobne', 'drsnost', 'priehladne'):
            if s.get(k):
                o[k] = s[k]
        ciel = kol
        if cast:
            ciel = pod.get(cast) or kolekcia(f'{meno}.{cast}', kol)
            pod[cast] = ciel
        ciel.objects.link(o)
    for cast, k in pod.items():  # naraz je vidno len základnú korbu
        if cast.startswith('korba_') and cast != 'korba_zakladna':
            k.hide_viewport = k.hide_render = True
    print(f"DOVOZ {meno}: uzlov {len(uzly)}, sietí {len(h['siete'])}, trojuholníkov {h['indexov'] // 3}")


def pridaj_naklad():
    ciel = os.path.join(VYSTUP, 'svet.blend')
    bpy.ops.wm.open_mainfile(filepath=ciel)
    if 'naklad' in bpy.data.collections:
        sys.exit('náklad už v svet.blend je, neprepíšem ho')
    # rovnaký obrázok, aký už majú sklady, sa použije znova
    mam = {}
    for f in sorted(os.listdir(OBR)):
        if f.endswith('.png'):
            mam.setdefault(open(os.path.join(OBR, f), 'rb').read(), f[:-4])
    cesta, mena = os.path.join(VSTUP, 'naklad.bytes'), {}
    for f in sorted(os.listdir(os.path.join(VSTUP, 'obrazky'))):
        d = open(os.path.join(VSTUP, 'obrazky', f), 'rb').read()
        if d not in mam:
            shutil.copy(os.path.join(VSTUP, 'obrazky', f), os.path.join(OBR, f))
            mam[d] = f[:-4]
        mena[f[:-4]] = mam[d]
        print('DOVOZ obrázok', f[:-4], '->', mam[d])
    dovez(cesta, 'naklad', (-1100, 0, 0), mena)
    bpy.ops.wm.save_as_mainfile(filepath=ciel, compress=True, relative_remap=True)


def main():
    co = sys.argv[sys.argv.index('--') + 1]
    if co == 'naklad':
        return pridaj_naklad()
    ciel = os.path.join(VYSTUP, co + '.blend')
    if os.path.exists(ciel):
        sys.exit(f'{ciel} už existuje, neprepíšem ho')
    os.makedirs(VYSTUP, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rozdel_laky()
    if co == 'vozidla':
        for i, f in enumerate(('4x4', '6x6g', '6x6', '8x8')):
            dovez(os.path.join(VSTUP, 'vozidla', f + '.bytes'), f, (0, i * 5, 0))
    else:
        for f in ('priroda', 'stavby'):
            dovez(os.path.join(VSTUP, f + '.bytes'), f, (0, 0, 0))
    sv = bpy.data.objects.new('Slnko', bpy.data.lights.new('Slnko', 'SUN'))
    sv.data.energy, sv.rotation_euler = 3, (.8, .2, .6)
    bpy.context.scene.collection.objects.link(sv)
    bpy.context.scene.world = bpy.data.worlds.new('Svet')
    bpy.context.scene.world.color = (.35, .4, .45)
    bpy.ops.wm.save_as_mainfile(filepath=ciel, compress=True, relative_remap=True)
    print('DOVOZ uložené', ciel, os.path.getsize(ciel) // 1024, 'kB')


main()
