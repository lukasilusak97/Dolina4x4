// Voda: hladina s odrazom oblohy a lesa, vlny za kolesami (malá simulácia okolo auta), striekajúca voda, hrudky blata a prach.
import * as THREE from 'three';
import { noiseTex } from './svet.js';
const { max, min, abs, floor, hypot, exp, random } = Math, clamp = (v, a, b) => min(b, max(a, v));

/* ---------- vlnky: okno 25,6 m okolo auta, bod 20 cm ---------- */
export class Ripples {
  constructor() { const n = this.n = 128; this.c = .2; this.h = new Float32Array(n * n); this.v = new Float32Array(n * n); this.m = new Float32Array(n * n); this.u = new Uint16Array(n * n * 4); this.x = this.z = 1e9; this.live = 0; this.acc = 0;
    const t = this.tex = new THREE.DataTexture(this.u, n, n, THREE.RGBAFormat, THREE.HalfFloatType); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.magFilter = t.minFilter = THREE.LinearFilter; t.needsUpdate = true; this.pos = new THREE.Vector4(1e9, 1e9, 0, 0); }
  center(x, z) { const cx = floor(x / this.c), cz = floor(z / this.c), n = this.n; if (cx === this.x && cz === this.z) return; const far = abs(cx - this.x) >= n || abs(cz - this.z) >= n, clr = k => { this.h[k] = this.v[k] = this.m[k] = 0; };
    if (far) { this.h.fill(0); this.v.fill(0); this.m.fill(0); } else { for (let i = min(cx, this.x); i < max(cx, this.x); i++) { const a = (i + 64) & 127; for (let j = 0; j < n; j++) clr(j * n + a); } for (let j = min(cz, this.z); j < max(cz, this.z); j++) { const a = (j + 64) & 127; for (let i = 0; i < n; i++) clr(a * n + i); } }
    this.x = cx; this.z = cz; this.pos.set(x, z, 0, 0); }
  add(x, z, r, dv, foam) { if (max(abs(x - this.pos.x), abs(z - this.pos.y)) > 12) return; const c = this.c, n = this.n; this.live = 5; for (let j = floor((z - r) / c); j <= (z + r) / c; j++) for (let i = floor((x - r) / c); i <= (x + r) / c; i++) { const d = hypot((i + .5) * c - x, (j + .5) * c - z) / r; if (d >= 1) continue; const w = (1 - d * d) ** 2, k = (j & 127) * n + (i & 127); this.v[k] = clamp(this.v[k] + dv * w, -2.2, 2.2); this.m[k] = min(1, this.m[k] + foam * w); } }
  step(dt) { if (this.live <= 0) return; this.live -= dt; this.acc = min(this.acc + dt, .05); const { h, v, m, u, n } = this, H = THREE.DataUtils.toHalfFloat;
    while (this.acc >= 1 / 60) { this.acc -= 1 / 60; const k2 = (2.3 / this.c) ** 2 / 60; // rýchlosť vĺn 2,3 m/s
      for (let j = 0; j < n; j++) { const p = j * n, a = ((j - 1) & 127) * n, b = ((j + 1) & 127) * n; for (let i = 0; i < n; i++) { const q = p + i; v[q] = (v[q] + (h[a + i] + h[b + i] + h[p + ((i - 1) & 127)] + h[p + ((i + 1) & 127)] - 4 * h[q]) * k2 - h[q] * .035) * .985; } }
      for (let q = 0; q < n * n; q++) { h[q] = (h[q] + v[q] / 60) * .996; m[q] *= .987; } }
    const off = this.live <= 0; for (let q = 0, o = 0; q < n * n; q++, o += 4) { if (off) h[q] = v[q] = m[q] = 0; u[o] = H(h[q]); u[o + 1] = H(m[q]); } this.tex.needsUpdate = true; }
}
export const RIP = `uniform sampler2D tRip; uniform vec4 uRip;
vec3 rip(vec2 p) { vec2 d = abs(p - uRip.xy); float k = 1. - smoothstep(9., 12.4, max(d.x, d.y)); if (k <= 0.) return vec3(0.); vec2 u = p / 25.6, e = vec2(1. / 128., 0.); vec4 a = texture2D(tRip, u);
  return vec3(texture2D(tRip, u + e.xy).r - a.r, texture2D(tRip, u + e.yx).r - a.r, a.g) * vec3(5., 5., 1.) * k; }\n`;

/* ---------- hladina riek a jazera ---------- */
export function makeWater(map, uTime, rip, sunDir) {
  const P = [], F = [], I = [], X = 6, add = (x, y, z, fx, fz, d) => (P.push(x, y, z), F.push(fx, fz, d), P.length / 3 - 1);
  for (const r of map.rivers) for (let i = 0; i < r.length; i++) { const a = r[max(0, i - 1)], b = r[min(r.length - 1, i + 1)], l = hypot(b[0] - a[0], b[1] - a[1]), tx = (b[0] - a[0]) / l, tz = (b[1] - a[1]) / l, [x, z, y, w] = r[i], W = w + 1.2; for (let k = 0; k <= X; k++) { const s = k / X * 2 - 1; add(x - tz * s * W, y, z + tx * s * W, tx * 1.2, tz * 1.2, 1 - (s * W / w) ** 2); if (i && k) { const n = P.length / 3 - 1, u = X + 1; I.push(n - u - 1, n - 1, n - u, n - u, n - 1, n); } } }
  { const L = map.lake, c = L.p.reduce((a, p) => [a[0] + p[0] / L.p.length, a[1] + p[1] / L.p.length], [0, 0]), o = add(c[0], L.level, c[1], .15, .1, 6), m = L.p.length, b = P.length / 3; for (const k of [.82, 1]) for (const p of L.p) add(c[0] + (p[0] - c[0]) * k, L.level, c[1] + (p[1] - c[1]) * k, .15, .1, k < 1 ? 3 : 0); for (let i = 0; i < m; i++) { const j = (i + 1) % m; I.push(o, b + j, b + i, b + i, b + j, b + m + i, b + j, b + m + j, b + m + i); } }
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('aF', new THREE.Float32BufferAttribute(F, 3)); g.setIndex(I);
  const m = new THREE.ShaderMaterial({ transparent: true, depthWrite: false, side: THREE.DoubleSide, fog: true, uniforms: { ...THREE.UniformsUtils.clone(THREE.UniformsLib.fog), uTime: { value: 0 }, tN: { value: null }, tRip: { value: null }, uRip: { value: null }, uSun: { value: sunDir } },
    vertexShader: `attribute vec3 aF; varying vec3 vFl, vW;\n#include <fog_pars_vertex>\nvoid main() { vFl = aF; vW = position; vec4 mvPosition = viewMatrix * vec4(position, 1.); gl_Position = projectionMatrix * mvPosition;\n#include <fog_vertex>\n}`,
    fragmentShader: `varying vec3 vFl, vW; uniform sampler2D tN; uniform float uTime; uniform vec3 uSun;\n#include <common>\n#include <fog_pars_fragment>\n${RIP}
      float n(vec2 p) { return texture2D(tN, p / 256.).r; }
      float wv(vec2 p) { vec2 f = vFl.xy * uTime; return n((p - f) / .9) * .5 + n((p - f * .7) / .37 + 7.) * .3 + n((p + vec2(uTime * .3, 0.)) / 2.6) * .8 + n((p + vec2(uTime * .5, uTime * .35)) / 9.) * 1.4; }
      void main() { vec3 V = normalize(cameraPosition - vW); float wd = distance(cameraPosition, vW), fl = length(vFl.xy), wf = 1. / (1. + wd * .035), dp = clamp(vFl.z, 0., 6.); vec2 e = vec2(.14, 0.); float w0 = wv(vW.xz); vec2 ws = vec2(wv(vW.xz + e.xy) - w0, wv(vW.xz + e.yx) - w0) / e.x; vec3 rp = rip(vW.xz);
        vec3 N = normalize(vec3(-ws.x * .055 * wf * (.5 + fl) - rp.x, 1., -ws.y * .055 * wf * (.5 + fl) - rp.y)), R = reflect(-V, N); R.y = abs(R.y);
        float F = .025 + .975 * pow(1. - clamp(dot(N, V), 0., 1.), 5.); F = mix(F, F * .82, smoothstep(40., 300., wd));
        vec3 sky = skyBase(normalize(R + vec3(0., .02, 0.))); vec2 q = R.xz / (R.y + .13) * 3.2 + uTime * .006; float cl = smoothstep(.43, .66, n(q) * .6 + n(q * 2.1 + 5.) * .4); sky = mix(sky, vec3(.72, .71, .70), cl * smoothstep(0., .16, R.y) * .75);
        float az = atan(R.z, R.x), tr = .085 + .05 * n(vec2(az * 38., 3.)) + .04 * n(vec2(az * 9., 40.)); sky = mix(vec3(.035, .045, .026) + sky * .08, sky, smoothstep(tr - .035, tr + .012, R.y)); // les na druhom brehu sa zrkadlí
        float sp = pow(max(dot(R, uSun), 0.), 700.) * 3.5 * wf + pow(max(dot(R, uSun), 0.), 30.) * .10; sp = min(sp, .8);
        vec2 fp = vW.xz - vFl.xy * uTime; float rap = smoothstep(.62, .82, n(fp / 1.3) * .62 + n((vW.xz - vFl.xy * uTime * 1.2) / .42) * .38) * smoothstep(.5, 1., fl), edge = smoothstep(.62, .0, dp) * smoothstep(.45, .7, n(fp / .5) * .6 + n(fp / 2.1) * .4) * smoothstep(.2, 1., fl);
        float fm = rp.z * smoothstep(.25, .6, n(fp / .33) * .55 + n(fp / .9) * .45 + rp.z * .25), foam = clamp(rap * .34 + edge * .30 + fm * .95, 0., 1.);
        vec3 body = mix(vec3(.070, .060, .034), vec3(.020, .029, .022), clamp(dp / 2.5, 0., 1.)); body = mix(body, vec3(.085, .066, .040), rp.z * .7);
        float a = mix(clamp(dp * .34, .0, .62) + rp.z * .3, 1., F) * smoothstep(-.35, .08, vFl.z); vec3 c = mix(body, sky, clamp(F * 1.25, 0., 1.)) + vec3(1., .80, .55) * sp; a = clamp(a + sp * .5, 0., 1.);
        c = mix(c, vec3(.36, .35, .31), foam) * mix(1., .72, smoothstep(120., 700., wd)); a = max(a, foam * .85); gl_FragColor = vec4(c, a);
        #include <fog_fragment>
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }` });
  Object.assign(m.uniforms, { uTime, tN: { value: noiseTex }, tRip: { value: rip.tex }, uRip: { value: rip.pos } });
  const w = new THREE.Mesh(g, m); w.frustumCulled = false; w.renderOrder = 5; return w;
}

/* ---------- častice: 0 hrudka, 1 kvapka, 2 vodná hmla, 3 prach ---------- */
export function makeSpray(scene, world, rip) {
  const N = 900, P = new Float32Array(N * 3).fill(-999), Q = new Float32Array(N * 4), S = new Float32Array(N * 3), v = new Float32Array(N * 3), life = new Float32Array(N), full = new Float32Array(N), g = new THREE.BufferGeometry(); let c = 0, any = 0;
  for (const [k, a, n] of [['position', P, 3], ['aC', Q, 4], ['aS', S, 3]]) g.setAttribute(k, new THREE.BufferAttribute(a, n).setUsage(THREE.DynamicDrawUsage));
  const m = new THREE.ShaderMaterial({ transparent: true, depthWrite: false, fog: true, uniforms: { ...THREE.UniformsUtils.clone(THREE.UniformsLib.fog), uH: { value: 800 } },
    vertexShader: `attribute vec4 aC; attribute vec3 aS; varying vec4 vC; varying vec2 vS; uniform float uH;\n#include <fog_pars_vertex>\nvoid main() { vC = aC; vS = aS.yz; vec4 mvPosition = viewMatrix * vec4(position, 1.); gl_Position = projectionMatrix * mvPosition; gl_PointSize = clamp(aS.x * uH * projectionMatrix[1][1] * .5 / max(.1, -mvPosition.z), 0., 380.);\n#include <fog_vertex>\n}`,
    fragmentShader: `varying vec4 vC; varying vec2 vS;\n#include <common>\n#include <fog_pars_fragment>\nvoid main() { vec2 p = gl_PointCoord * 2. - 1.; float r = length(p), an = atan(p.y, p.x), a = vC.a; vec3 c = vC.rgb;
      if (vS.x < .5) { float e = .72 + .2 * sin(an * 3. + vS.y * 9.) + .1 * sin(an * 7. + vS.y * 31.); if (r > e) discard; c *= .55 + .75 * clamp(-p.y * .6 - p.x * .3 + .5, 0., 1.); }
      else if (vS.x < 1.5) { a *= 1. - smoothstep(.3, 1., r); c += .35 * smoothstep(.5, .0, length(p + vec2(.25, .3))); }
      else { float e = r + .18 * sin(an * 3. + vS.y * 9.) + .1 * sin(an * 5. - vS.y * 23.); a *= smoothstep(1., .1, e); }
      if (a < .01) discard; gl_FragColor = vec4(c, a);\n#include <fog_fragment>\n#include <tonemapping_fragment>\n#include <colorspace_fragment>\n}` });
  const o = new THREE.Points(g, m); o.frustumCulled = false; o.renderOrder = 7; scene.add(o); const wp = new THREE.Vector3();
  const put = (t, x, y, z, vx, vy, vz, size, L, col, a) => { const q = c = (c + 1) % N; P.set([x, y, z], q * 3); v.set([vx, vy, vz], q * 3); S.set([size, t, random()], q * 3); Q.set([col[0], col[1], col[2], a], q * 4); life[q] = full[q] = L; any = 2; };
  const u = (a, b) => a + (b - a) * random(), n = k => floor(k) + (random() < k % 1 ? 1 : 0);
  return { points: o, emit(A, dt, cudzie) { const y = A.cart.yaw, fx = Math.cos(y), fz = Math.sin(y), rx = -fz, rz = fx, vc = A.car.v; const nw = A.car.ground.length, R = A.def.tyre.R, q = R / .42; if (!cudzie) rip.center(A.cart.pos.x, A.cart.pos.z);
      for (let i = 0; i < nw; i++) { const s = A.car.wheelSurf[i], t = A.car.ground[i], b = A.car.wheelOf(i), sl = A.car.slip[i], side = i % 2 ? 1 : -1; wp.setFromMatrixPosition(A.wheels[i]); const vx = b.v[0], vz = b.v[2], sp = hypot(vx, vz), spin = abs(sl), dir = Math.sign(vc) || 1;
        if (t.w > .02 && t.w < 1) { // voda: koleso ju rozhrnie do strán, za sebou nechá brázdu
          const k = min(1, t.w * 2.5), e = min(9, sp); if (sp > .25 || spin > .4) { const d = min(1.6, e * .30 + spin * .1) * k; rip.add(wp.x + vx * .05 + fx * dir * .25 * q, wp.z + vz * .05 + fz * dir * .25 * q, .5 * q, d * dt * 26, min(.9, (e * .10 + spin * .12) * k) * dt * 14); rip.add(wp.x - fx * dir * .35 * q, wp.z - fz * dir * .35 * q, .5 * q, -d * dt * 22, 0); }
          const w = (max(0, e - 1.2) * .9 + spin * .5) * k * dt * 60 * .5; for (let j = n(min(7, w)); j > 0; j--) { const o2 = u(.25, 1) * e * .42 * side; put(1, wp.x + rx * side * .16 + fx * u(-.3, .35), t.wy + .03, wp.z + rz * side * .16 + fz * u(-.3, .35), vx * u(.35, .8) + rx * o2 + u(-.4, .4), u(.4, 1) * (.8 + e * .42), vz * u(.35, .8) + rz * o2 + u(-.4, .4), u(.03, .09), u(.5, 1), [.50, .49, .44], u(.5, .85)); }
          if (e > 3 && random() < e * k * dt * 4) put(2, wp.x + rx * side * .3, t.wy + .18, wp.z + rz * side * .3, vx * .45 + rx * side * e * .16, .5 + e * .13, vz * .45 + rz * side * e * .16, u(.5, .9) + e * .06, u(.5, .9), [.40, .40, .37], .2); }
        else if (A.car.N[i] > 300 && t.m > .15) { const k = (spin * .55 + max(0, sp - 1.5) * .16) * t.m * dt * 60 * .4, back = -(Math.sign(-sl) || dir); for (let j = n(min(6, k)); j > 0; j--) { const e = min(8, 1 + spin * .8 + sp * .35) * u(.35, 1), wet = u(.7, 1.25); put(0, wp.x + fx * back * .36 * q + rx * u(-.13, .13), wp.y - .22 * q, wp.z + fz * back * .36 * q + rz * u(-.13, .13), vx * .5 + fx * back * e * .75 + rx * u(-1, 1) * e * .3, e * u(.35, .75) + .5, vz * .5 + fz * back * e * .75 + rz * u(-1, 1) * e * .3, u(.03, .06) + random() ** 4 * .10, 1.5, [.085 * wet, .060 * wet, .037 * wet], 1); }
          if (t.z > .05 && sp > .5) rip.add(wp.x, wp.z, .4, min(1, sp * .2) * dt * 9, 0); }
        else if (A.car.N[i] > 300 && s[1] > .4 && s[5] < .7) { const k = (max(0, sp - 3) * .10 + spin * .35) * dt * 10; for (let j = n(min(2, k)); j > 0; j--) put(3, wp.x - fx * dir * .4 * q, wp.y - .28 * q, wp.z - fz * dir * .4 * q, vx * .22 + u(-.3, .3), u(.2, .7), vz * .22 + u(-.3, .3), u(.5, .9), u(1.1, 1.9), [.34, .29, .22], .13); if (spin > 1 && random() < spin * dt * 5) put(0, wp.x - fx * dir * .3, wp.y - .34 * q, wp.z - fz * dir * .3, -fx * dir * spin * .5 + u(-1, 1), u(.8, 2), -fz * dir * spin * .5 + u(-1, 1), u(.02, .045), .8, [.17, .145, .11], 1); } } },
    step(dt, h) { m.uniforms.uH.value = h; rip.step(dt); if (any <= 0) return; any -= dt; for (let i = 0; i < N; i++) if (life[i] > 0) { life[i] -= dt; const t = S[i * 3 + 1], k = i * 3, soft = t > 1.5; if (soft) { S[k] += dt * (t > 2.5 ? 1.1 : 1.5); const d = exp(-dt * 1.6); v[k] *= d; v[k + 2] *= d; v[k + 1] = v[k + 1] * d - (t > 2.5 ? 0 : 1.2 * dt); Q[i * 4 + 3] = (t > 2.5 ? .13 : .2) * life[i] / full[i]; } else v[k + 1] -= 9.8 * dt;
        for (let j = 0; j < 3; j++) P[k + j] += v[k + j] * dt; if (!soft && v[k + 1] < 0 && P[k + 1] < world.height(P[k], P[k + 2]) - .05) life[i] = 0; if (life[i] <= 0) P[k + 1] = -999; else any = max(any, .5); }
      for (const k in g.attributes) g.attributes[k].needsUpdate = true; } };
}

/* ---------- blato na aute: osem pásov podľa výšky, vo vode sa zmyjú ---------- */
export function makeDirt(A, group) {
  const D = new Float32Array(8), hk = Math.max(1, A.def.size.H / 1.15), U = { uTop: { value: 1.4 * hk }, uDirt: { value: D }, uWh: { value: 0 }, uWetC: { value: 0 }, uInv: { value: A.cart.inv }, tNd: { value: noiseTex } }, wheels = new Set(), seen = new Set(); A.wheels; const isW = o => { for (let p = o; p; p = p.parent) if (p.uni) return true; return false; };
  group.traverse(o => { if (!o.isMesh || !o.material || o.material.isShaderMaterial || o.userData.clean) return; const m = o.material, w = isW(o) || o.userData.key === 'wheel' || o.userData.key === 'tire'; if (seen.has(m)) return; seen.add(m); if (w) wheels.add(m); const old = m.onBeforeCompile, key = m.customProgramCacheKey();
    m.onBeforeCompile = (sh, r) => { old.call(m, sh, r); Object.assign(sh.uniforms, U); sh.vertexShader = 'varying vec3 vLoc;\n' + sh.vertexShader.replace('#include <fog_vertex>', '#include <fog_vertex>\n vLoc = position;');
      sh.fragmentShader = 'varying vec3 vLoc; uniform float uDirt[8], uTop, uWh, uWetC; uniform mat4 uInv; uniform sampler2D tNd; float gDi, gWe, gMd; vec3 gQ;\n float mudN(vec3 q) { return texture2D(tNd, (q.xy + q.z * .73) / 64.).r * .40 + texture2D(tNd, (q.zy + q.x * .61 + 9.) / 26.).r * .28 + texture2D(tNd, (q.xz * 3.1 + q.y) / 64.).r * .20 + texture2D(tNd, (q.xy * 5.3 + q.z * 4.1) / 40.).r * .12; }\n float mudM(float n, float d) { return smoothstep(.84 - d * .8, 1.14 - d * .8, n + .24) * min(1., d * 4.); }\n float mudH(vec3 q, float d) { float n = mudN(q), m = mudM(n, d); return n * m + m * .22; }\n' + sh.fragmentShader.replace('#include <roughnessmap_fragment>', `#include <roughnessmap_fragment>
        { vec3 cp = (uInv * vec4(cameraPosition + vFog * mat3(viewMatrix), 1.)).xyz; float f = clamp(cp.y / uTop, 0., .999) * 7.; int i = int(f); float d = mix(uDirt[i], uDirt[min(i + 1, 7)], fract(f)); ${w ? 'd = max(uWh, d * .5);' : ''}
          // prach a zaschnutý povlak prechádzajú plynulo do hrubého blata; hrubé blato má vlastný reliéf
          vec3 q = vLoc * 9.; float n = mudN(q); vec3 fn = normalize(cross(dFdx(vFog), dFdy(vFog))) * mat3(viewMatrix); d *= .80 + .32 * abs(fn.y); float film = min(1., d * 1.5) * (.35 + .5 * n);
          gDi = mudM(n, d); gWe = uWetC; gMd = d; gQ = q; vec3 mc = mix(vec3(.17, .125, .078), vec3(.060, .042, .026), gWe) * (.55 + .9 * n);
          diffuseColor.rgb = mix(diffuseColor.rgb, mc * 1.15, film * .75); diffuseColor.rgb = mix(diffuseColor.rgb * (1. - .3 * gWe), mc, gDi); roughnessFactor = mix(mix(roughnessFactor, mix(.85, .58, gWe), film), mix(.95, .52, gWe) - .12 * n * gWe, gDi); }`).replace('#include <metalnessmap_fragment>', '#include <metalnessmap_fragment>\n metalnessFactor *= 1. - gDi;').replace('#include <clearcoat_normal_fragment_maps>', `#include <clearcoat_normal_fragment_maps>
        { vec3 sx = dFdx(-vViewPosition), sy = dFdy(-vViewPosition); float h0 = mudH(gQ, gMd); vec2 dh = vec2(mudH(gQ + dFdx(gQ), gMd) - h0, mudH(gQ + dFdy(gQ), gMd) - h0) * .022; vec3 r1 = cross(sy, normal), r2 = cross(normal, sx); float dt = dot(sx, r1); normal = normalize(abs(dt) * normal - sign(dt) * (dh.x * r1 + dh.y * r2)); }`).replace('#include <clearcoat_normal_fragment_begin>', '#include <clearcoat_normal_fragment_begin>').replace('#include <lights_physical_fragment>', '#include <lights_physical_fragment>\n #ifdef USE_CLEARCOAT\n material.clearcoat *= 1. - max(gDi, min(1., uDirt[2]) * .7);\n #endif'); };
    m.customProgramCacheKey = () => 'dirt' + (w ? 'w' : '') + key; m.needsUpdate = true; });
  let wet = 0; return { D, U, get mokro() { return wet; }, nastav(d, kol, mokro) { D.set(d); U.uWh.value = kol; U.uWetC.value = wet = mokro; }, get wheel() { return U.uWh.value; }, set(v) { D.fill(v); U.uWh.value = v; }, step(dt) { const G = A.car.ground, y0 = A.cart.pos.y; const nw = G.length; let mud = 0, wa = 0, lvl = -99, sp = abs(A.car.v); for (let i = 0; i < nw; i++) { const t = G[i]; mud += t.m * (A.car.N[i] > 300 ? 1 : 0) * (min(8, abs(A.car.slip[i])) * .10 + min(9, sp) * .05 + min(1, sp) * t.z * .8) / nw; if (t.w > .05) { wa += t.w / nw; lvl = max(lvl, t.wy - y0); } }
      for (let k = 0; k < 8; k++) { const h = k * .2 * hk; D[k] = clamp(D[k] + mud * dt * .34 * exp(-max(0, h / hk - .35) * 1.7) * (1 - D[k]) - (h < lvl + .05 ? .9 : h < lvl + .15 + sp * .05 ? .25 * min(1, sp * .3) : 0) * dt, 0, 1); }
      U.uWh.value = clamp(U.uWh.value + mud * dt * .55 * (1 - U.uWh.value) - wa * dt * 1.1 * (.3 + min(1, sp * .4)), 0, 1); wet = clamp(wet + (mud * 1.2 + wa * 3) * dt - dt * .03, 0, 1); U.uWetC.value = wet; } };
}
