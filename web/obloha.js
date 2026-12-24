// Obloha, hmla a farebné ladenie: nízke jesenné slnko cez rozbitú oblačnosť, opar v údolí. Hmla platí pre všetky materiály.
import * as THREE from 'three';
import { noiseTex } from './svet.js';
export function makeSky(ren, scene, sunDir) {
  const S = `vec3(${sunDir.toArray().map(v => v.toFixed(4)).join(',')})`, uTime = { value: 0 };
  const SKY = `vec3 skyBase(vec3 d) { float s = max(dot(d, ${S}), 0.), y = max(d.y, 0.); vec3 c = mix(vec3(.565, .585, .585), vec3(.20, .30, .41), 1. - exp(-y * 3.4)); return c + vec3(1., .72, .42) * (pow(s, 5.) * .20 + pow(s, 48.) * .34); }`;
  // hmla a tiene mrakov; s HMLA_V sa počítajú vo vrcholoch (terén na slabších zariadeniach), inak v každom bode
  const HMLA = `vec3 fw = vFog * mat3(viewMatrix); float fd = length(fw), y0 = cameraPosition.y, y1 = y0 + fw.y, k = .030, dy = y1 - y0; /* opar je najhustejší dole pri vode */
      float hz = exp(-max(y0 - 38., -6.) * k) * (abs(dy) > .05 ? (1. - exp(-clamp(dy * k, -6., 40.))) / (dy * k) : 1.); hz *= 1. + .45 * sin(cameraPosition.x * .011 + fw.x * .013 + fogColor.x * 2.) * sin(cameraPosition.z * .012 + fw.z * .015 + fogColor.y); float fa = 1. - exp(-fd * (fogDensity * .50 + fogDensity * .95 * min(hz, 1.6))); vec3 fv = fw / max(fd, .01);`, MRAK = `vec2 cp = (cameraPosition + vFog * mat3(viewMatrix)).xz * .0125 + fogColor.xy; float cs = sin(cp.x + 1.7 * sin(cp.y * .61)) + sin(cp.y * 1.13 + 1.3 * sin(cp.x * .73 + 2.)) + .5 * sin(cp.x * 2.3 - cp.y * 1.9) + .25 * sin(cp.x * 4.1 + cp.y * 5.3);`;
  THREE.ShaderChunk.fog_pars_vertex = '#ifdef USE_FOG\n varying vec3 vFog;\n#ifdef HMLA_V\n uniform vec3 fogColor; uniform float fogDensity; varying vec4 vHm; varying float vMrak; ' + SKY + '\n#endif\n#endif';
  THREE.ShaderChunk.fog_vertex = `#ifdef USE_FOG
    vFog = mvPosition.xyz;
    #ifdef HMLA_V
    { ${HMLA} vHm = vec4(skyBase(normalize(vec3(fv.x, .035, fv.z))) * .92, clamp(fa, 0., .985)); } { ${MRAK} vMrak = 1. - fogColor.z * smoothstep(.15, 1.25, cs); }
    #endif
  #endif`;
  THREE.ShaderChunk.fog_pars_fragment = '#ifdef USE_FOG\n uniform vec3 fogColor; uniform float fogDensity; varying vec3 vFog;\n#ifdef HMLA_V\n varying vec4 vHm; varying float vMrak;\n#endif\n' + SKY + '\n#endif';
  THREE.ShaderChunk.fog_fragment = `#ifdef USE_FOG
    
      #ifdef HMLA_V
      gl_FragColor.rgb = mix(gl_FragColor.rgb, vHm.rgb, vHm.a);
      #else
      { ${HMLA}
      gl_FragColor.rgb = mix(gl_FragColor.rgb, skyBase(normalize(vec3(fv.x, .035, fv.z))) * .92, clamp(fa, 0., .985)); }
      #endif
  #endif`;
  // tiene mrakov plávajú po celej krajine: posun a sila idú cez farbu hmly, ktorú vlastná hmla nepoužíva
  THREE.ShaderChunk.lights_fragment_begin = THREE.ShaderChunk.lights_fragment_begin.replace('getDirectionalLightInfo( directionalLight, directLight );', `getDirectionalLightInfo( directionalLight, directLight );
    #ifdef USE_FOG
    
    #ifdef HMLA_V
    directLight.color *= vMrak;
    #else
    { ${MRAK} directLight.color *= 1. - fogColor.z * smoothstep(.15, 1.25, cs); }
    #endif
    #endif`);
  // slabšie zariadenia: mäkký okraj tieňa zo 4 čítaní namiesto 16
  THREE.ShaderChunk.shadowmap_pars_fragment = THREE.ShaderChunk.shadowmap_pars_fragment.replace('#if defined( SHADOWMAP_TYPE_PCF )', `#if defined( LACNE )
      { vec2 st = 1. / shadowMapSize, su = shadowCoord.xy * shadowMapSize - .5, sf = fract(su); su = (floor(su) + .5) * st;
        shadow = mix(mix(texture2DCompare(shadowMap, su, shadowCoord.z), texture2DCompare(shadowMap, su + vec2(st.x, 0.), shadowCoord.z), sf.x), mix(texture2DCompare(shadowMap, su + vec2(0., st.y), shadowCoord.z), texture2DCompare(shadowMap, su + st, shadowCoord.z), sf.x), sf.y); }
    #elif defined( SHADOWMAP_TYPE_PCF )`);
  // filmová krivka: mäkké svetlá, tlmené farby, chladné tiene a teplé svetlá
  THREE.ShaderChunk.tonemapping_pars_fragment = THREE.ShaderChunk.tonemapping_pars_fragment.replace('vec3 CustomToneMapping( vec3 color ) { return color; }', `vec3 CustomToneMapping( vec3 color ) { color *= toneMappingExposure; float l = dot(color, vec3(.2126, .7152, .0722)); color = max(mix(vec3(l), color, .66), 0.);
    color = (color * (2.51 * color * .72 + .03)) / (color * (2.43 * color * .72 + .59) + .14); l = dot(color, vec3(.2126, .7152, .0722)); color += mix(vec3(.0, .001, .003), vec3(.018, .006, -.016), smoothstep(.05, .7, l)); return clamp(color, 0., 1.); }`);
  ren.toneMapping = THREE.CustomToneMapping;
  const mat = new THREE.ShaderMaterial({ side: THREE.BackSide, depthWrite: false, fog: false, uniforms: { tN: { value: noiseTex }, uTime, uEnv: { value: 0 } },
    vertexShader: 'varying vec3 vD; void main() { vD = position; vec4 p = projectionMatrix * vec4(mat3(modelViewMatrix) * position, 1.); gl_Position = p.xyww; }',
    fragmentShader: `varying vec3 vD; uniform sampler2D tN; uniform float uTime, uEnv; ${SKY}
      float n(vec2 p) { return texture2D(tN, p / 256.).r; } float fb(vec2 p) { return n(p) * .5 + n(p * 2.1 + 5.) * .26 + n(p * 4.4 + 9.) * .14 + n(p * 9. + 3.) * .1; }
      void main() { vec3 d = normalize(vD), c = skyBase(d); float s = max(dot(d, ${S}), 0.);
        if (d.y > 0.) { vec2 p = d.xz / (d.y + .13) * 3.2 + uTime * .006; float a = fb(p), b = fb(p + ${S}.xz * .55), k = smoothstep(.43, .66, a), li = clamp(.62 + (a - b) * 2.8, 0., 1.);
          vec3 cl = mix(vec3(.32, .35, .39), vec3(.95, .91, .84), li) + vec3(1., .75, .45) * pow(s, 8.) * .35; c = mix(c, cl, k * smoothstep(0., .16, d.y) * .86); }
        c += vec3(1., .86, .62) * smoothstep(.9988, .9996, s) * 5. * (1. - uEnv); if (d.y < 0.) c = mix(c, vec3(.10, .09, .065), smoothstep(0., -.12, d.y) * uEnv); gl_FragColor = vec4(c, 1.);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }` });
  const dome = new THREE.Mesh(new THREE.SphereGeometry(1, 32, 20), mat); dome.frustumCulled = false; dome.renderOrder = 9;
  const es = new THREE.Scene(); mat.uniforms.uEnv.value = 1; es.add(dome); const pm = new THREE.PMREMGenerator(ren); const tm = ren.toneMapping; ren.toneMapping = THREE.NoToneMapping; dome.scale.setScalar(50); scene.environment = pm.fromScene(es, 0, .1, 100).texture; ren.toneMapping = tm; pm.dispose();
  dome.scale.setScalar(1); mat.uniforms.uEnv.value = 0; scene.add(dome); scene.fog = new THREE.FogExp2('#9a9c94', .0021); scene.environmentIntensity = .55; scene.add(new THREE.HemisphereLight('#cbd0d0', '#8a7a5a', 1.75));
  const sun = new THREE.DirectionalLight('#ffd6a2', 4.3); sun.castShadow = true; sun.shadow.mapSize.set(2048, 2048); Object.assign(sun.shadow.camera, { left: -4.5, right: 4.5, top: 4.5, bottom: -4.5, near: 1, far: 40 }); sun.shadow.bias = -.0006; sun.shadow.normalBias = .02; scene.add(sun, sun.target);
  return { uTime, sun, dome, follow(p) { scene.fog.color.setRGB(uTime.value * .021, uTime.value * .009, .62); sun.target.position.copy(p); sun.position.copy(p).addScaledVector(sunDir, 20); } };
}
