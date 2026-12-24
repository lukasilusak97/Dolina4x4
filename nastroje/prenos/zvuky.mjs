// Skopíruje nahrávky z web/zvuky do hry a prepíše zvuky.json na zoznamy, ktoré vie čítať Unity. Použitie: node nastroje/prenos/zvuky.mjs
import { readFileSync, writeFileSync, copyFileSync, existsSync, mkdirSync } from 'node:fs';
const K = new URL('../../', import.meta.url), WEB = new URL('web/zvuky/', K), VON = new URL('Assets/Dolina/Resources/zvuky/', K), J = JSON.parse(readFileSync(new URL('zvuky.json', WEB)));
mkdirSync(VON, { recursive: true }); const zoznam = (o, f) => Object.entries(o || {}).map(([id, s]) => ({ id, ...f(s) }));
const subor = m => { const f = new URL(m + '.mp3', WEB); if (!existsSync(f)) return false; copyFileSync(f, new URL(m + '.mp3', VON)); console.log(m); return true; };
for (const m of ['spolocne', 'podvozok']) subor(m);
writeFileSync(new URL('zvuky.json', VON), JSON.stringify({ znacka: J.znacka / J.fs, motory: Object.keys(J.motory).filter(subor).map(id => ({ id, kusy: J.motory[id].kusy.map(k => ({ t: k.t, z: k.z })), razy: zoznam(J.motory[id].razy, s => ({ od: s.od, d: s.d })) })),
  spolocne: zoznam(J.zvuky, s => ({ od: s.od / J.fs, d: s.n / J.fs })), podvozok: zoznam(J.podvozok, s => ({ od: s.od, d: s.d })) }));