// Zvuk patrí motoru, nie vozidlu. MOTORY má všetko, čo znie z motora, VOZIDLA len povie, ktorý motor je namontovaný a čo je okolo neho.
// start: kedy v nahrávke štartovania motor chytí a odkedy má auto ťah (sekundy)
// Motor: slučky (rovnaké id ako v zvuky.json), otáčky, turbo (väčšie nabieha pomalšie, hlas a odfuk sú len to, čo sa pridá k nahrávke; sériové turbo je už v nej), hlasitosť
export const MOTORY = {
  'diesel-r4': { nazov: 'Štvorvalec z dodávky', start: { chyti: 1.1, ide: 1.6 }, volnobeh: 830, max: 2500, turbo: { velkost: .8, hlas: 0, odfuk: 0 }, hlas: 1 },
  'diesel-vozik': { nazov: 'Štvorvalec z malého nákladiaka', start: { chyti: 1.1, ide: 1.6 }, volnobeh: 830, max: 2700, turbo: { velkost: .8, hlas: 0, odfuk: 0 }, hlas: 1 },
  'diesel-r6': { nazov: 'Šesťvalec z ťahača', start: { chyti: 1.5, ide: 2 }, volnobeh: 610, max: 1950, turbo: { velkost: 1.1, hlas: 0, odfuk: 0 }, hlas: 1 },
  'diesel-bus': { nazov: 'Šesťvalec z autobusu', start: { chyti: 1.5, ide: 2 }, volnobeh: 690, max: 1900, turbo: { velkost: 1, hlas: 0, odfuk: 0 }, hlas: 1 }
};
// Vozidlo: namontovaný motor, najvyššie otáčky kardanu, prevody (podiel najvyššej rýchlosti na každom stupni), čas radenia,
// tah: podiel najvyšších otáčok, pri ktorom motor drží najvyššiu rýchlosť (má byť tam, kde má nahrávka dlhý ustálený kus),
// výfuk (dĺžka rúry v metroch, otvor 0 sériový až 1 bez tlmiča), brzdy. Prevody sa prispôsobia otáčkam motora, preto sedí každý motor.
export const VOZIDLA = {
  '4x4': { nazov: '4×4 terénne', motor: 'diesel-vozik', kardan: 1200, stupne: [.5, 1], radenie: .5, vyfuk: { dlzka: 2.6, otvor: 0 }, brzdy: 'kvapalina' },
  '6x6g': { nazov: '6×6 terénne', motor: 'diesel-vozik', tah: .78, kardan: 1050, stupne: [.5, 1], radenie: .55, vyfuk: { dlzka: 2.8, otvor: 0 }, brzdy: 'kvapalina' },
  '6x6': { nazov: '6×6 nákladiak', motor: 'diesel-r6', kardan: 740, stupne: [.48, 1], radenie: .7, vyfuk: { dlzka: 1.9, otvor: 0 }, brzdy: 'vzduch' },
  '8x8': { nazov: '8×8 nákladiak', motor: 'diesel-r6', tah: .84, kardan: 740, stupne: [.48, 1], radenie: .8, vyfuk: { dlzka: 1.9, otvor: 0 }, brzdy: 'vzduch' }
};
// Vylepšenie = rozdiel. Číslo nahradí hodnotu, funkcia ju prepočíta, preto to isté vylepšenie sedí na každý motor aj vozidlo.
export const VYLEPSENIA = {
  'vyfuk-sport': { nazov: 'Športový', zmena: { vyfuk: { otvor: .5, dlzka: d => d * .8 } } },
  'vyfuk-priamy': { nazov: 'Bez tlmiča', zmena: { vyfuk: { otvor: 1, dlzka: d => d * .6 }, hlas: h => h * .95 } },
  'turbo-velke': { nazov: 'Väčšie', zmena: { turbo: { velkost: v => v * 1.7, hlas: h => h + .9, odfuk: o => o + .8 } } }
};
// Hotový zvukový profil: vozidlo + motor (bez zadania ten, čo je v ňom) + vylepšenia
export function zostav(vozidlo, motor = VOZIDLA[vozidlo].motor, vylepsenia = []) {
  const uprav = (a, z) => { const o = { ...a }; for (const k in z) o[k] = typeof z[k] === 'function' ? z[k](a[k]) : z[k] && typeof z[k] === 'object' && !Array.isArray(z[k]) ? uprav(a[k] || {}, z[k]) : z[k]; return o; };
  const v = VOZIDLA[vozidlo], m = MOTORY[motor], p = { ...v, ...m, motor, prevody: v.stupne.map(s => (v.tah || .87) * m.max / (v.kardan * s)) };
  return vylepsenia.reduce((p, id) => VYLEPSENIA[id] ? uprav(p, VYLEPSENIA[id].zmena) : p, p);
}
