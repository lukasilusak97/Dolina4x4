// Povrch terénu pre slabšie zariadenia: farba, sklon, lesk a blato sa zložia do textúr okolo kamery raz a potom sa len čítajú (clipmap).
// Štyri štvorce v sebe, každý má trikrát hrubší bod; posledný pokrýva celú mapu. Pri pohybe sa dokreslí len nový pás, pod kolesami len políčka s čerstvou stopou.
import * as THREE from 'three';
const { min, max, abs, floor, ceil, round } = Math, HALF = 1024, CELL = 256;
export const UROVNE = [{ E: 32, N: 1024, nr: 1, stopy: 1 }, { E: 96, N: 1024, nr: .8, stopy: 1 }, { E: 288, N: 1024, nr: .35, stopy: 0 }, { E: 2048, N: 2048, nr: 0, stopy: 0 }]; // E: strana v metroch, N: bodov, nr: koľko jemného vzoru, stopy: či v nej vidno koľaje
const KUS = 32768, ROZPOCET = 45000; // najväčší kus na jedno kreslenie a koľko bodov sa smie dorobiť za snímku

// susedné políčka sa spoja do väčších obdĺžnikov, aby stačilo menej kreslení
function spoj(S) { const Z = new Set(S), o = []; for (const k of [...S].sort((a, b) => a - b)) { if (!Z.has(k)) continue; const x = k & 4095, z = k >> 12; let w = 1, h = 1; while (Z.has(k + w)) w++; const cely = r => { for (let i = 0; i < w; i++) if (!Z.has(k + r * 4096 + i)) return false; return true; }; while (cely(h)) h++; for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) Z.delete(k + j * 4096 + i); o.push([x, z, x + w, z + h]); } return o; }

export class Klip {
  constructor(world, U, { GLSL, SUR }) { this.world = world; this.n = 0; this.hotovo = false; this.stat = { bodov: 0, kresleni: 0 }; const tx = i => UROVNE[i].E / UROVNE[i].N;
    this.L = UROVNE.map((u, i) => { const rt = new THREE.WebGLRenderTarget(u.N, u.N, { count: 2, depthBuffer: false, generateMipmaps: true, minFilter: THREE.LinearMipmapLinearFilter, magFilter: THREE.LinearFilter, wrapS: THREE.RepeatWrapping, wrapT: THREE.RepeatWrapping, anisotropy: i < 2 ? 4 : 2 }); rt.scissorTest = true; return { ...u, i, rt, tx: tx(i), x: 1e9, z: 1e9, rad: [], pas: [], mipK: 0, posun: 0, ihned: true, mip: false, vek: 0, stopy: u.stopy ? new Set() : null, krok: new Float32Array(64).fill(99) }; });
    this.uC = { value: this.L.slice(0, 3).map(() => new THREE.Vector2(1e6, 1e6)) }; this.U = { uKc: this.uC }; this.L.forEach((l, i) => { this.U['tKa' + i] = { value: l.rt.textures[0] }; this.U['tKb' + i] = { value: l.rt.textures[1] }; });
    this.v = { uOb: { value: new THREE.Vector4() }, uT: { value: new THREE.Vector4() }, uP: { value: new THREE.Vector3() } }; // obdĺžnik vo svete, dlaždica, [jemnosť, stopy, veľkosť bodu]
    const m = new THREE.ShaderMaterial({ glslVersion: THREE.GLSL3, depthTest: false, depthWrite: false, uniforms: { ...U, ...this.v }, defines: { ZLOZ: 1 }, vertexShader: 'uniform vec4 uOb; out vec2 vP; void main() { vP = uOb.xy + uv * uOb.zw; gl_Position = vec4(position.xy * 2., 0., 1.); }',
      fragmentShader: `precision highp float; precision highp sampler2DArray; layout(location = 0) out vec4 o0; layout(location = 1) out vec4 o1; in vec2 vP; uniform vec4 uT; uniform vec3 uP; uniform sampler2DArray tM; uniform sampler2D tW; vec3 vW; const float uTime = 0.;
        ${GLSL} float hAt(vec2 p) { vec2 u = clamp((p - uT.yz) / uT.w, 0., 256.); ivec2 i = min(ivec2(u), ivec2(255)); vec2 f = u - vec2(i); int l = int(uT.x); return mix(mix(texelFetch(tH, ivec3(i, l), 0).r, texelFetch(tH, ivec3(i + ivec2(1, 0), l), 0).r, f.x), mix(texelFetch(tH, ivec3(i + ivec2(0, 1), l), 0).r, texelFetch(tH, ivec3(i + 1, l), 0).r, f.x), f.y); }
        vec4 mt(vec2 p, float l) { return texture(tM, vec3(p, l)); } float gRough, gSun; vec3 gN; float gB;
        void main() { vec4 vT = uT; float vF = uP.y, nr = uP.x; vW = vec3(vP.x, hAt(vP), vP.y);
          ${SUR}
          vec2 gb = clamp(vec2(dFdx(gB), dFdy(gB)) / uP.z, -.7, .7); gN = normalize(gN - vec3(gb.x, 0., gb.y) * .8);
          o0 = vec4(sqrt(clamp(c.rgb, 0., 1.)), gRough); o1 = vec4(gN.xz * .5 + .5, gSun, A.a); }` });
    this.s = new THREE.Scene(); const q = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), m); q.frustumCulled = false; q.scale.setScalar(1); this.s.add(q); this.s.matrixWorldAutoUpdate = false; this.c = new THREE.Camera(); }
  zrus(od = 0) { for (const l of this.L) if (l.i <= 1 || !od) { l.x = l.z = 1e9; l.rad.length = l.pas.length = 0; l.stopy?.clear(); if (l.i < 3) this.uC.value[l.i].set(1e6, 1e6); } if (!od) this.hotovo = false; }
  okno(l) { return l.i === 3 ? [-HALF, -HALF, HALF, HALF] : [max(-HALF, l.x - l.E / 2), max(-HALF, l.z - l.E / 2), min(HALF, l.x + l.E / 2), min(HALF, l.z + l.E / 2)]; }
  // obdĺžnik sa rozreže na hraniciach dlaždíc terénu a tam, kde sa textúra opakuje
  kresli(l, x0, z0, x1, z1) { const o = this.okno(l), t = l.tx; x0 = floor(max(x0, o[0]) / t + .01) * t; z0 = floor(max(z0, o[1]) / t + .01) * t; x1 = ceil(min(x1, o[2]) / t - .01) * t; z1 = ceil(min(z1, o[3]) / t - .01) * t; if (x1 - x0 < t / 2 || z1 - z0 < t / 2) return;
    const rez = (a, b) => { const r = [a]; for (const k of [CELL, l.E]) for (let v = ceil(a / k + 1e-6) * k; v < b - t / 2; v += k) r.push(v); r.push(b); r.sort((p, q) => p - q); return r.filter((v, i) => !i || v - r[i - 1] > t / 2); }, X = rez(x0, x1), Z = rez(z0, z1);
    for (let j = 0; j < Z.length - 1; j++) for (let i = 0; i < X.length - 1; i++) { const a = X[i], b = Z[j], w = X[i + 1] - a, h = Z[j + 1] - b, cx = floor((a + w / 2 + HALF) / CELL), cz = floor((b + h / 2 + HALF) / CELL); let T = null; for (let L = 0; L < 4 && !T; L++) T = this.world.get(L, cx >> L, cz >> L); const k = cz * 8 + cx; if (!T) { l.krok[k] = 99; continue; } if (l.krok[k] < T.step || l.krok[k] === 99) l.krok[k] = T.step;
      this.v.uOb.value.set(a, b, w, h); this.v.uT.value.set(T.layer, T.X, T.Z, T.step); this.v.uP.value.set(l.nr, l.stopy ? 1 : 0, t); this.davka.push([l, round((a - floor((a + t / 4) / l.E) * l.E) / t), round((b - floor((b + t / 4) / l.E) * l.E) / t), round(w / t), round(h / t), this.v.uOb.value.clone(), this.v.uT.value.clone(), this.v.uP.value.clone()]); } }
  // prišla jemnejšia dlaždica: miesta zložené z hrubšej sa prerobia
  nova(t) { for (const l of this.L) for (let j = 0; j < t.step; j++) for (let i = 0; i < t.step; i++) { const cx = t.x * t.step + i, cz = t.z * t.step + j, k = cz * 8 + cx; if (cx > 7 || cz > 7 || l.krok[k] <= t.step) continue; l.krok[k] = t.step; if (l.i < 3 && l.x > 1e8) continue; this.zarad(l, cx * CELL - HALF, cz * CELL - HALF, (cx + 1) * CELL - HALF, (cz + 1) * CELL - HALF); } }
  zarad(l, x0, z0, x1, z1, kam = l.rad) { const o = this.okno(l), s = Math.sqrt(KUS) * l.tx; x0 = max(x0, o[0]); z0 = max(z0, o[1]); x1 = min(x1, o[2]); z1 = min(z1, o[3]); for (let z = floor(z0 / s) * s; z < z1; z += s) for (let x = floor(x0 / s) * s; x < x1; x += s) kam.push([max(x, x0), max(z, z0), min(x + s, x1), min(z + s, z1)]); }
  update(ren, x, z) { const { ruts } = this.world; if (!this.world.get(3, 0, 0)) return; this.davka = []; this.n++; this.robil = 0; /* 1 pás, 2 zmenšeniny, 4 stopy */ if (this.n % 2) ruts.posli(ren);
    if (ruts.vsetko) { ruts.vsetko = false; ruts.nove.clear(); this.zrus(1); }
    if (ruts.nove.size) { for (const k of ruts.nove) for (const l of this.L) l.stopy?.add(k); ruts.nove.clear(); }
    if (!this.hotovo) { this.hotovo = true; this.kresli(this.L[3], -HALF, -HALF, HALF, HALF); }
    for (let i = 2; i >= 0; i--) { const l = this.L[i], s = l.E / 16, X = round(x / s) * s, Z = round(z / s) * s, dx = X - l.x, dz = Z - l.z, h = l.E / 2; if (!dx && !dz) continue; if (max(abs(dx), abs(dz)) < .02 * s) continue; const vel = max(abs(dx), abs(dz)) > h; l.x = X; l.z = Z; this.uC.value[i].set(X, Z);
      l.ihned = vel; if (l.posun) { while (l.pas.length) { this.robil |= 1; this.kresli(l, ...l.pas.shift()); } while (l.mip && l.bol && l.posun) this.mipy(ren, l); } l.posun = 1; if (vel) { this.robil |= 1; l.rad.length = l.pas.length = 0; l.stopy?.clear(); l.krok.fill(99); this.kresli(l, X - h, Z - h, X + h, Z + h); continue; }
if (dx) this.zarad(l, dx > 0 ? X + h - dx : X - h, Z - h, dx > 0 ? X + h : X - h - dx, Z + h, l.pas); if (dz) this.zarad(l, X - h, dz > 0 ? Z + h - dz : Z - h, X + h, dz > 0 ? Z + h : Z - h - dz, l.pas); }
    for (const [i, kazdu] of [[0, 6], [1, 36]]) { const l = this.L[i]; if (this.n % kazdu || !l.stopy.size) continue; this.robil |= 4; for (const [a, b, c, d] of spoj(l.stopy)) this.kresli(l, a * 2 - HALF - .15, b * 2 - HALF - .15, c * 2 - HALF + .15, d * 2 - HALF + .15); l.stopy.clear(); }
    // nový pás leží za hranicou, kde sa úroveň ešte nečíta, preto sa môže dokresliť po kúskoch počas niekoľkých snímok
    let r = ROZPOCET; for (const kde of ['pas', 'rad']) for (const l of this.L) while (l[kde].length && r > 0) { const q = l[kde].shift(); if (kde === 'pas') this.robil |= 1; r -= (q[2] - q[0]) * (q[3] - q[1]) / l.tx ** 2; this.kresli(l, ...q); }
    if (this.davka.length) { this.davka.sort((a, b) => a[0].i - b[0].i); const rt0 = ren.getRenderTarget(), ac = ren.autoClear; ren.autoClear = false;
      for (const [l, px, py, w, h, o, T, P] of this.davka) { l.mip = true; l.rt.viewport.set(px, py, w, h); l.rt.scissor.set(px, py, w, h); /* mobilný čip potom načíta a zapíše len tento kúsok textúry */ this.v.uOb.value.copy(o); this.v.uT.value.copy(T); this.v.uP.value.copy(P); ren.setRenderTarget(l.rt); ren.render(this.s, this.c); this.stat.bodov += w * h; this.stat.kresleni++; if (!l.bol) { l.bol = true; this.stupne(ren, l); } }
      ren.setRenderTarget(rt0); ren.autoClear = ac; }
    this.zmensi(ren); }
  // Zmenšeniny textúry sú na mobilnom čipe drahé. Za snímku sa prerobia najviac pre jednu úroveň: po posune hneď (nový pás je dovtedy za hranicou, kde sa úroveň už nečíta), po stopách občas.
  zmensi(ren) { if (this.robil & 1 && !this.L.some(l => l.ihned && l.mip)) return; let naj = null, v = 0; for (const l of this.L) { l.vek++; if (!l.mip) continue; if (l.ihned) { l.ihned = false; this.mipy(ren, l); this.mipy(ren, l); continue; } if (l.pas.length) continue; if (l.i === 3 && l.rad.length && l.vek < 60) continue; const p = l.posun ? 1000 - l.i : l.mipK ? 900 : l.vek > 40 ? l.vek : 0; if (p > v) { v = p; naj = l; } } if (naj) this.mipy(ren, naj); }
  mipy(ren, l) { const gl = ren.getContext(), t = l.rt.textures[l.mipK]; this.robil |= 2; this.stat.mip = (this.stat.mip || 0) + 1; ren.state.bindTexture(gl.TEXTURE_2D, ren.properties.get(t).__webglTexture); gl.generateMipmap(gl.TEXTURE_2D); ren.state.unbindTexture(); l.mipK ^= 1; if (!l.mipK) { l.mip = false; l.posun = l.vek = 0; } } // farba a sklon zvlášť, každé v inej snímke
  stupne(ren, l) { const gl = ren.getContext(); for (const t of l.rt.textures) { t.generateMipmaps = false; ren.state.bindTexture(gl.TEXTURE_2D, ren.properties.get(t).__webglTexture); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAX_LEVEL, 4); } ren.state.unbindTexture(); }
}

export const KLIP = `uniform vec2 uKc[3]; uniform sampler2D tKa0, tKa1, tKa2, tKa3, tKb0, tKb1, tKb2, tKb3;
  void povrch(vec2 p, out vec4 a, out vec4 b) { a = b = vec4(0.); float z = 1.; vec2 u0 = p / 32., u1 = p / 96., u2 = p / 288., u3 = p / 2048., d; float f;
    d = abs(p - uKc[0]) / 16.; f = 1. - smoothstep(.72, .87, max(d.x, d.y)); if (f > 0.) { a += texture(tKa0, u0) * f; b += texture(tKb0, u0) * f; z -= f; }
    if (z > 0.) { d = abs(p - uKc[1]) / 48.; f = z * (1. - smoothstep(.72, .87, max(d.x, d.y))); if (f > 0.) { a += texture(tKa1, u1) * f; b += texture(tKb1, u1) * f; z -= f; } }
    if (z > 0.) { d = abs(p - uKc[2]) / 144.; f = z * (1. - smoothstep(.72, .87, max(d.x, d.y))); if (f > 0.) { a += texture(tKa2, u2) * f; b += texture(tKb2, u2) * f; z -= f; } }
    if (z > 0.) { a += texture(tKa3, u3) * z; b += texture(tKb3, u3) * z; } }`;
