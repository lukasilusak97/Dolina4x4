// Zvuk hry: spája fyziku auta so zvukovým motorom. Fyziku len číta (car.zvuk()), jazdu nemení.
import { nacitaj, ZvukVozidla, vystup } from './zvuk.js';
import { Pohon } from './pohon.js';
import { zostav } from './profily.js';
import { ZvukOkolia } from './okolie.js';
const { min, max, abs, exp, hypot } = Math, clamp = (v, a, b) => min(b, max(a, v));
export function makeSound(base) {
  const AC = window.AudioContext || window.webkitAudioContext, Z = { ticho: false, stav: 'nic' }; try { Z.ticho = localStorage.getItem('dolina-zvuk') === 'vypnuty'; } catch { }
  if (!AC) return { ...Z, chyba: true, auto() { }, step() { }, cudzi: () => ({ krok() { }, zavri() { } }), prepni() { } };
  const ctx = new AC({ latencyHint: 'balanced' }), hlavny = vystup(ctx, Z.ticho ? 0 : 1), svet = ctx.createGain(), dial = ctx.createBiquadFilter(); dial.type = 'lowpass'; dial.frequency.value = 20000; dial.Q.value = .4; dial.connect(svet).connect(hlavny);
  let B = null, V = null, O = null, P = null, id = null, p = null, ziad = 0, m = 0, volba = {};
  const zobud = () => { if (!document.hidden && ctx.state !== 'running') ctx.resume().catch(() => { }); }; for (const n of ['pointerup', 'touchend', 'click', 'keydown']) addEventListener(n, zobud, { passive: true, capture: true }); // prehliadač dovolí zvuk až po dotyku
  document.addEventListener('visibilitychange', () => { document.hidden ? ctx.suspend() : zobud(); });
  const zhasni = () => { if (V) { const o = V; V = null; o.zavri(); } if (O) { O.zavri(); O = null; } P = null; };
  // vozidlo sa zmenilo: načíta len jeho motor, starý pustí z pamäte
  async function auto(nove, v = {}) { const kto = ++ziad; volba = v; const q = zostav(nove, v.motor, v.vylepsenia); id = nove; p = q; zhasni(); Z.stav = 'nacitava'; try { if (!B || !B.motory[q.motor]) { const n = await nacitaj(ctx, new URL('zvuky/', base), [q.motor], B); if (kto !== ziad) return; B = n; } P = new Pohon(q); Z.stav = 'pripraveny'; } catch (e) { if (kto === ziad) Z.stav = 'chyba'; console.warn('Zvuk sa nenačítal', e); } }
  // motor.stav: 0 zhasnutý, 1 štartuje, 2 beží (motor.js). Štartovanie ide presne s časom hry, aj keď sa zvuk načíta alebo povolí neskôr
  let nabeh = null; const spusti = A => { V = new ZvukVozidla(ctx, dial, B, p); O = new ZvukOkolia(ctx, dial, B, { k: A.def.k, vzduch: p.brzdy === 'vzduch' }); nabeh = null; }, stis = () => { if (nabeh) { const t = ctx.currentTime; nabeh.hlas.setTargetAtTime(0, t, .15); try { nabeh.stop(t + .9); } catch { } nabeh = null; } };
  function kluc(motor) { const { stav, t } = motor;
    if (stav === 0) { stis(); if (P.bezi) { P.stop(); V.raz('stop-' + p.motor, .9); } return; }
    if (stav === 1 && !nabeh && t < p.start.chyti) nabeh = V.raz('start-' + p.motor, .9, 1, t);
    if (!P.bezi && (stav === 2 || t >= p.start.chyti)) { P.start(); stis(); } } // motor chytil: od tejto chvíle hrá slučka motora a štartér doznie
  function step(dt, A, { plyn, brzda, motor, tc, top, stupen, volno, d }) { const car = A.car, f = car.zvuk();
    if (!P || ctx.state !== 'running') return; if (!V) spusti(A); kluc(motor);
    // ťah motora z fyziky kolíše každú chvíľu, lebo regulátor drží rýchlosť; zvuk dostane jeho pokojný priemer a pod plynom motor vždy ťahá
    m += (clamp(f.t ? f.mot / f.t : 0, 0, 1) - m) * (1 - exp(-dt / .5)); const kol = abs(car.oe) * A.def.tyre.R / top; // podiel najvyššej rýchlosti v zaradenom pohone
    P.krok(dt, { kardan: kol * p.kardan, zataz: plyn ? .6 + .4 * m : 0, plyn, volno, stupen, brzdi: tc[1] === 'L' });
    for (const [k, g] of P.udalosti.splice(0)) if (k === 'odfuk' && g > .02) V.raz(k, g * .5);
    V.krok({ rpm: P.ot, zataz: P.zataz, tlak: P.tlak, v: 0 });
    const N0 = car.D.N0, c = car.cable; O.krok(dt, { f, v: car.v, brzda, navijak: c && { taha: c.pull, sila: c.T / (car.D.MB * 9.81 * 1.4) }, kolesa: car.ground.map((g, i) => { const b = car.wheelOf(i); return [hypot(b.v[0], b.v[2]), car.slip[i], car.N[i] / N0, g.m || 0, g.w || 0, g.z || 0]; }) });
    const t = ctx.currentTime, r = A.def.size.L * 1.5 + 2; svet.gain.setTargetAtTime(d < r ? 1 : (r / d) ** 1.2, t, .1); dial.frequency.setTargetAtTime(clamp(20000 * (r * 2 / max(d, r * 2)), 900, 20000), t, .1); }
  // motor iného hráča: použije nahrávku, ktorú už máme v pamäti, aby telefón nemusel držať ďalšiu
  function cudzi(vozidlo) { const g = ctx.createGain(); g.gain.value = 0; g.connect(hlavny); let v = null, b = null, q = null; const prec = () => { v?.zavri(); v = null; };
    return { krok({ ot, zataz, tlak, bezi, d }) { if (!B || ctx.state !== 'running') return; if (v && (b !== B || d > 110)) prec(); if (!v) { if (d > 95 || !bezi) return; b = B; const m = zostav(vozidlo).motor; q = zostav(vozidlo, B.motory[m] ? m : Object.keys(B.motory)[0]); v = new ZvukVozidla(ctx, g, B, q); }
      v.krok({ rpm: ot * q.max, zataz, tlak, v: 0 }); g.gain.setTargetAtTime(.8 * min(1, 9 / max(d, 1)) ** 1.2, ctx.currentTime, .1); }, zavri() { prec(); setTimeout(() => g.disconnect(), 600); } }; }
  return Object.assign(Z, { ctx, cudzi, auto, step, vylepsi(v) { volba = { ...volba, ...v }; if (volba.motor && volba.motor !== p.motor) return auto(id, volba); p = zostav(id, volba.motor, volba.vylepsenia); P?.nastav(p); V?.nastav(p); },
    prepni() { Z.ticho = !Z.ticho; hlavny.gain.setTargetAtTime(Z.ticho ? 0 : .85, ctx.currentTime, .03); try { localStorage.setItem('dolina-zvuk', Z.ticho ? 'vypnuty' : 'zapnuty'); } catch { } zobud(); }, vystup: hlavny, stavba: () => ({ P, V, O, p }) });
}
