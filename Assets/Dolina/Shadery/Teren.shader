Shader "Dolina/Teren"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+50" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #include "Spolocne.hlsl"
            #include "Teren.hlsl"

            struct A { float3 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct F { float4 c : SV_POSITION; float3 w : TEXCOORD0; half4 hm : TEXCOORD1; half3 f : TEXCOORD2; }; // f: podiel detailu, tiene mrakov, voľné

            F vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v); F o; float4x4 M = GetObjectToWorldMatrix(); float s = M._m00, st = s / 32.; float2 q = v.p.xz, p = float2(M._m03, -M._m23) + q * st; // x, z a veľkosť štvorca sú v matici
                float l = log2(s / 8.), R = l > 6.5 ? 1e9 : 20. * exp2(l) * max(1., _KolajeStred.w), ds = length(float3(p - _Kam.xz, _Kam.w)), mo = saturate((ds / R - .68) / .28); p -= fmod(q, 2.) * st * mo; // plynulý prechod do redšej siete
                float h = Vyska(p), vf = 1. - smoothstep(26., 38., ds); if (vf > 0.) { float4 b = SAMPLE_TEXTURE2D_LOD(_Povrch, sampler_Povrch, MapaUV(p), 0); h += (DetailL(p, b) + Kolaj(p)) * vf; }
                o.w = float3(p.x, h, p.y); o.c = TransformWorldToHClip(float3(p.x, h - v.p.y * st * 1.5, -p.y)); o.hm = Hmla(o.w); o.f = half3(vf, Mraky(o.w), 0); return o;
            }

            static float2 gx, gy;
            half4 Mat(float2 p, float k, float l) { return SAMPLE_TEXTURE2D_ARRAY_GRAD(_Mat, sampler_Mat, p * k, l, gx * k, gy * k); }

            half4 frag(F i) : SV_Target
            {
                float3 W = i.w; float2 xz = W.xz; float vf = i.f.x, dl = distance(W, _Kam.xyz), nr = 1. - smoothstep(30., 90., dl); gx = ddx(xz) / 2.6; gy = ddy(xz) / 2.6; float2 P = xz / 2.6, uv = MapaUV(xz);
                half4 N4 = SAMPLE_TEXTURE2D(_Normaly, sampler_Normaly, uv); float4 B = SAMPLE_TEXTURE2D(_Povrch, sampler_Povrch, uv); half3 wn = half3(N4.r * 2. - 1., 0., N4.g * 2. - 1.); wn.y = sqrt(max(.04, 1. - dot(wn, wn))); half slnko = N4.b, les = N4.a;
                float n1 = Sum(xz / 7.3), n2 = Sum(xz / 41. + .37), n3 = Sum(xz / 1.7), D = 0., R = 0.; if (nr > .01) { D = DetailL(xz, B); R = Kolaj(xz) * vf; }
                // tráva; blízky a vzdialený vzor sa miešajú, aby nebolo vidno opakovanie
                half4 g = Mat(P, .8, 0); g = half4(lerp(g.rgb, Mat(P + 2.3, .13, 0).rgb, .30 + .5 * (1. - nr)), g.a * nr + .5 * (1. - nr)); g.rgb *= lerp(half3(.98, .90, .70), half3(.60, .74, .52), smoothstep(.3, .72, n2 * .7 + n1 * .3)) * 1.02;
                half4 c = g; float rough = 1., zk = .8, zv = 0.;
                if (les > .05) { half4 f = Mat(P, .7, 4); f.rgb = lerp(f.rgb, Mat(P + 1.8, .11, 4).rgb, .35) * (.70 + .6 * n1); f.rgb = lerp(f.rgb, g.rgb * half3(.52, .72, .36), smoothstep(.55, .75, n1 * .6 + n2 * .4) * .75); c = lerp(g, f, smoothstep(.25, .6, les + (f.a - g.a) * .25 + (n1 - .5) * .3)); if (les > .42) { zk = .7; zv = 4.; } }
                float bump = c.a * .035;
                if (B.b > .02) { float2 q = wn.y < .8 ? (abs(wn.x) > abs(wn.z) ? W.zy : W.xy) : xz; half4 r = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Mat, sampler_Mat, q / 5.5, 3, gx * .47, gy * .47); float w = smoothstep(.35, .65, B.b + (r.a - c.a) * .35); r.rgb *= .75 + .5 * n1; c = lerp(c, r, w); bump = lerp(bump, r.a * .10, w); rough = lerp(rough, .82, w); if (w > .5) { zk = .47; zv = 3.; } }
                if (B.g > .02) { half4 r = Mat(P, .95, 1); r.rgb = lerp(r.rgb, Mat(P, .17, 1).rgb, .4) * (.74 + .5 * n1); float mid = Gs(abs(B.a * 12. - 6.), .34) * (1. - B.r) * smoothstep(.35, .6, n1) * .8, w = smoothstep(.3, .62, B.g + (r.a - c.a) * .3 - mid); c = lerp(c, r, w); bump = lerp(bump, r.a * .022, w); rough = lerp(rough, .88, w); if (w > .5) { zk = .95; zv = 1.; } }
                float sog = 0., hum = 0., wet = 0., pud = 0.;
                if (B.r > .02 || R < -.004)
                {
                    sog = smoothstep(.38, .62, SumL(xz / 19. + float2(3.7, 8.1))); hum = B.r * (1. - B.g) * (1. - smoothstep(.10, .5, sog + (n1 - .5) * .5)); // trsy trávy medzi bahnom
                    c.rgb *= lerp(1., half3(.60, .66, .58), smoothstep(.04, .30, B.r + (n1 - .5) * .1)); float mw = smoothstep(.20, .46, B.r + (n3 - .5) * .28 + clamp(-R * 5., 0., .5) - hum * .85);
                    if (mw > .01) { half4 r = Mat(P, .62, 2); r.rgb = lerp(r.rgb, Mat(P, .09, 2).rgb, .45); float w = smoothstep(.2, .75, mw + (.5 - c.a) * .35); wet = smoothstep(.30, .80, B.r + (n1 - .5) * .35) * (.45 + .55 * sog) + clamp(-R * 3., 0., .35);
                        r.rgb = lerp(dot(r.rgb, half3(.4, .5, .1)) * half3(1.22, 1., .74), r.rgb, .55) * lerp(1.38, .66, wet) * (.8 + .4 * n2); c = lerp(c, r, w); bump = lerp(bump, r.a * .055, w); rough = lerp(rough, lerp(.86, lerp(.62, .33, nr), wet), w); if (w > .5) { zk = .62; zv = 2.; } }
                }
                // mláky v koľajach a priehlbinách
                float low = -(D + R * .8) - .035 - .05 * (1. - B.r) + max(0., B.r - .72) * .20; pud = smoothstep(0., .035, low + (n2 - .45) * .20 * (1. - B.g * .6) + (sog - .55) * .10 - hum * .2) * smoothstep(.38, .62, B.r) * step(.9, wn.y) * lerp(.55, 1., nr);
                c.rgb = lerp(c.rgb * (1. + clamp(D + R, -.25, .1) * 1.6), half3(.040, .032, .022), pud * .88); rough = lerp(rough, .05, pud); // voda na ceste po daždi
                float rp = smoothstep(.0, .02, -D - .030 + (n2 - .52) * .10) * B.g * (1. - B.r) * step(.97, wn.y) * nr; c.rgb = lerp(c.rgb, c.rgb * .32, rp); rough = lerp(rough, .07, rp * .95); pud = max(pud, rp * .9); bump *= 1. - pud;
                half3 n = wn;
                if (nr > .01)
                { // sklon koľají a hrboľov priamo z reliéfu
                    float e = .09; float2 dx = float2(e, 0.), dz = float2(0., e); float4 Bx = SAMPLE_TEXTURE2D_LOD(_Povrch, sampler_Povrch, uv + dx / 2049., 0), Bz = SAMPLE_TEXTURE2D_LOD(_Povrch, sampler_Povrch, uv + dz / 2049., 0);
                    float2 sl = float2(DetailL(xz + dx, Bx) + Kolaj(xz + dx) * vf - D - R, DetailL(xz + dz, Bz) + Kolaj(xz + dz) * vf - D - R) / e; n = normalize(wn - half3(sl.x, 0., sl.y) * nr * (1. - pud));
                }
                float4 vo = SAMPLE_TEXTURE2D_LOD(_VodaT, sampler_VodaT, (xz + 1024.) / 2048., 0); float wl = vo.r + 44. - W.y;
                if (wl > -.6)
                { // breh a dno: mokrý pás, ktorý hladina oblizuje, a voda, ktorá s hĺbkou berie svetlo
                    float lap = .05 * sin(_Cas * .9 + n1 * 9.) + n3 * .16, wb = smoothstep(-.34, -.04, wl - lap + .1); c.rgb *= lerp(1., .48, wb); rough = lerp(rough, .42, wb * (1. - smoothstep(0., .1, wl)) * nr);
                    if (wl > 0.) { c.rgb = lerp(c.rgb, lerp(Mat(P, .9, 1).rgb, Mat(P, .3, 3).rgb, .5) * half3(.62, .58, .42), smoothstep(.05, .4, wl) * .7); float ca = abs(SumL(xz / .55 + _Cas * .9) - SumL(xz / .62 - _Cas * .7 + 9.)); c.rgb *= 1. + nr * (exp(-ca * 14.) * 1.3 - .3) * smoothstep(.02, .2, wl) * exp(-wl * 1.2); c.rgb *= exp(-wl * half3(1.5, 1.05, 1.25)); rough = 1.; n = normalize(lerp(n, wn, .5)); }
                }
                float zr = (1. - smoothstep(12., 20., dl)) * (1. - pud);
                if (zr > .01)
                { // zrno povrchu zblízka: sklon z výšky v textúre toho povrchu, ktorý prevažuje
                    const float e = .018 / 2.6; float s0 = Mat(P, zk, zv).a, s1 = Mat(P + float2(e, 0.), zk, zv).a, s2 = Mat(P + float2(0., e), zk, zv).a; n = normalize(n - half3(s1 - s0, 0., s2 - s0) * (bump / .018) * zr * 1.1);
                }
                half ao = lerp(1., .62, les); half3 V = normalize(W - _Kam.xyz), rr = reflect(V, n); half li = slnko * i.f.y; if (li > .02 && dl < 45.) li *= Tien(Web(W));
                half3 o = c.rgb * (SLNKO * max(dot(n, _Slnko), 0.) * li + (ZOblohy(n) + ODRAZ) * ao); half w = smoothstep(.6, .06, rough), Fr = .03 + .97 * pow(1. - saturate(dot(n, -V)), 5.);
                if (w > .01) o += Nebo(normalize(half3(rr.x, abs(rr.y) + .02, rr.z))) * Fr * w * .8 + SLNKO * pow(max(dot(rr, _Slnko), 0.), lerp(40., 500., w)) * w * li * .6;
                o += c.rgb * Svetla(W, n); return half4(Von(o, i.hm), 1.);
            }
            ENDHLSL
        }
    }
}