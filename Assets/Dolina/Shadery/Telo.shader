Shader "Dolina/Telo"
{ // auto a stavby: farba a druh povrchu sú vo vrcholoch, blato sa lepí podľa výšky nad zemou
    Properties { _Obr ("Obrázok", 2D) = "white" {} _Laky ("Povrchy", 2DArray) = "" {} _LakyN ("Normály a drsnosť", 2DArray) = "" {} _Farba ("Farba", Color) = (1,1,1,1) _Stary ("Starý lak", Float) = 0 [Enum(UnityEngine.Rendering.CullMode)] _Strany ("Strany", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #pragma target 3.5
        #pragma multi_compile_local _ _OBR
        #pragma multi_compile_local _ _PNEU _PRUZINA
        #include "Spolocne.hlsl"
        TEXTURE2D(_Obr); SAMPLER(sampler_Obr); TEXTURE2D_ARRAY(_Laky); SAMPLER(sampler_Laky); TEXTURE2D_ARRAY(_LakyN); SAMPLER(sampler_LakyN);
        CBUFFER_START(UnityPerMaterial)
        float4 _Obr_ST; half4 _Farba; float _Strany; float4 _BlatoA, _BlatoB, _BlatoP; half4 _Ziara[32]; float4 _Kab[3], _KabA, _KabB, _KabS; float _Stary; // BlatoP: výška vrchu, kolesá, vlhkosť, výška zeme pod autom
        CBUFFER_END
        float _Zem[75]; float4 _KolP, _KolX, _KolY, _KolZ; float4 _Pruz[4]; // pneumatika: výšky zeme pod behúňom, stred + mierka, smery; pružina: konce a smery koncov, všetko vo webe

        struct A { float3 p : POSITION; half3 n : NORMAL; half4 f : COLOR; half4 d : TEXCOORD0; float2 uv : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };

        float3 Zavit(float u, float L, float k, out float3 os)
        {
            const float T = 7.4, e = .13; float r = .0082 * k, w = 2. * r * T; float3 pt = _Pruz[0].xyz, nt = _Pruz[1].xyz, pb = _Pruz[2].xyz, nb = _Pruz[3].xyz; float s = saturate((u - e) / (1. - 2. * e)), y = saturate((r + min(u, e) * w + s * (L - 2. * r - 2. * e * w) + max(0., u - 1. + e) * w) / L), h = y * y * (3. - 2. * y);
            os = pb * (1. - h) + pt * h + (nb * y * (1. - y) * (1. - y) - nt * y * y * (1. - y)) * L; float3 t = normalize(lerp(nb, nt, y)), U = normalize(float3(1., 0., 0.) - t * t.x), V = cross(t, U); float a = u * T * 6.2831853; return os + (U * cos(a) + V * sin(a)) * .058 * k;
        }
        void Tvar(A v, out float3 w, out float3 n) // poloha a normála vo webe
        {
        #if defined(_PRUZINA)
            float k = _Pruz[0].w, L = distance(_Pruz[0].xyz, _Pruz[2].xyz); float3 os, o2, z1 = Zavit(v.p.x - .002, L, k, o2), z2 = Zavit(v.p.x + .002, L, k, o2), z0 = Zavit(v.p.x, L, k, os), dl = normalize(z2 - z1), N = normalize(z0 - os - dl * dot(z0 - os, dl)), B = cross(dl, N); float a = v.p.y * 6.2831853; n = N * cos(a) + B * sin(a); w = z0 + n * .0082 * k;
        #else
            w = Web(TransformObjectToWorld(v.p)); n = normalize(Web(TransformObjectToWorldDir(v.n, false)));
        #if defined(_PNEU)
            { // pneumatika sa oprie o zem a vydúva sa do strán
                float k = _KolP.w; float3 d = (w - _KolP.xyz) / k, l = float3(dot(d, _KolX.xyz), dot(d, _KolY.xyz), dot(d, _KolZ.xyz)); float r = length(l.xy);
                if (l.y < 0. && r > .23)
                {
                    float2 t = l.xy / r * .421; float fx = clamp(t.x / .03 + 12., 0., 24.001), fz = clamp(l.z / .10 + 1., 0., 1.999); int i = min((int)fx, 23), j = (int)fz, q = j * 25 + i; float a = fx - i, b = fz - j;
                    float g = lerp(lerp(_Zem[q], _Zem[q + 1], a), lerp(_Zem[q + 25], _Zem[q + 26], a), b), pen = clamp((g - _KolP.y) / k - (_KolX.y * t.x + _KolY.y * t.y + _KolZ.y * l.z), 0., .15), h = smoothstep(.23, .395, r), s = saturate((r - .24) / .16);
                    w += (_KolY.xyz * pen * h + _KolZ.xyz * sign(l.z) * smoothstep(.08, .13, abs(l.z)) * pen * 3. * s * (1. - s)) * k;
                }
            }
        #endif
        #endif
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull [_Strany]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _BLATO
            #pragma multi_compile_local _ _VYREZ // nápis s priehľadným okolím
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            struct F { float4 c : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; half3 f : TEXCOORD2; float3 lp : TEXCOORD3; half3 ln : TEXCOORD4; half4 hm : TEXCOORD5; half4 d : TEXCOORD6; half4 z : TEXCOORD7; float2 uv : TEXCOORD8; };
            F vert(A v)
            {
                F o; float3 n; Tvar(v, o.w, n); o.n = n; o.c = TransformWorldToHClip(Web(o.w)); o.f = FastSRGBToLinear(v.f.rgb) * _Farba.rgb; o.lp = v.p; o.ln = v.n; o.hm = Hmla(o.w); int l = (int)(v.d.x * 255. + .5) - 1;
                o.d = half4(l, v.d.z, v.d.w, Mraky(o.w)); o.z = half4(_Ziara[(int)(v.d.y * 255. + .5) & 31].rgb, v.f.a); /* a: koľko oblohy bod vidí */ o.uv = v.uv;
                #if defined(_PRUZINA)
                o.f = _Farba.rgb; o.d.xyz = half3(-1, .15, 0); o.z = half4(0, 0, 0, 1); o.lp = float3(v.p.x * 2., v.p.y, 0); o.ln = half3(0, 1, 0);
                #endif
                return o;
            }
            // vrstvy: lak, plast, plát, odliatok, kov, látka, sklo, chladič, ryhovaný plech, hrdza, blato, guma, drevo
            static const float DLZKA[13] = { 1.1, .25, .9, .40, .55, .16, .075, .10, .45, .70, .85, .30, 1.872 }; // koľko metrov zaberie jedno opakovanie povrchu
            static const half KOV[13] = { 0., 0., 0., .55, 1., 0., 0., .8, .9, 0., 0., 0., 0. };
            // okolie v odraze: čím drsnejší povrch, tým rozmazanejší prechod medzi zemou a oblohou
            half3 Okolie(float3 r, half drs) { half s = smoothstep(-.12 - drs * .8, .10 + drs * .8, r.y); return lerp(lerp(half3(.070, .060, .044), Nebo(normalize(float3(r.x, max(r.y, .02), r.z))), s), ZOblohy(r) + .02, drs * drs); }
            half4 frag(F i, bool vpredu : SV_IsFrontFace) : SV_Target
            {
                half strana = vpredu ? 1. : -1.; half3 n = normalize(i.n) * strana, c = i.f; half M = i.d.y, drs = .85, kov = 0.; float3 V = normalize(i.w - _Kam.xyz); int L = (int)(i.d.x + 1.5) - 1; half film = 0., gd = 0.; bool hrdza = false; half3 mc = 0.;
                #if defined(_BLATO)
                if (i.d.z < .5)
                {
                    float d = BlatoVo(i.w.y, _BlatoA, _BlatoB, _BlatoP), f1, g1;
                    { float4 u = float4(Web(i.w), 1.); float3 l = float3(dot(_Kab[0], u), dot(_Kab[1], u), dot(_Kab[2], u)); float hore = _KabB.y + .16 * step(n.y, -.3); d *= 1. - step(_KabA.x, l.x) * step(_KabA.y, l.y) * step(_KabA.z, l.z) * step(l.y, hore) * step(l.z, _KabB.z) * step(l.x, _KabB.x) * step(dot(_KabS.xyz, l) + _KabS.w, 0.); } // vnútro kabíny
                    #if defined(_PNEU)
                    d = max(_BlatoP.y, d * .5);
                    #endif
                    Blato(i.lp, d, _BlatoP.z, mc, f1, g1); film = f1; gd = g1;
                }
                #endif
                #if defined(_OBR)
                half4 ob = SAMPLE_TEXTURE2D(_Obr, sampler_Obr, i.uv); c *= ob.rgb; i.z.rgb *= ob.rgb; drs = lerp(.85, .5, M);
                #if defined(_VYREZ)
                clip(ob.a - .5);
                #endif
                #endif
                #if defined(_PNEU)
                if (L == 1) L = 11;
                #endif
                half stare = 0.;
                #if !defined(_OBR)
                if (_Stary > .5 && L == 0) // starý lak: vyblednutý, na hranách a dole prehrdzavený
                {
                    float3 q = i.lp + _Stary, w = abs(i.ln); w *= w; w *= w; w /= w.x + w.y + w.z; // škvrny sa nanášajú kolmo na každú stenu, inak by sa na kapote ťahali do šmúh
                    float2 g = w.x > .5 ? q.zy : w.y > .5 ? q.xz : q.xy; float v = Sum(q.zy * 6.1) * w.x + Sum(q.xz * 6.1 + 7.) * w.y + Sum(q.xy * 6.1 + 3.) * w.z, e = Sum(q.zy * 27. + 5.) * w.x + Sum(q.xz * 27.) * w.y + Sum(q.xy * 27. + 9.) * w.z, d = Sum(g * 118.), r = v * .36 + e * .30 + d * .34 + .10 * saturate(1.10 - i.lp.y) + .12 * (1. - i.z.a) - .118; half sv = dot(c, half3(.3, .59, .11));
                    c = lerp(c, lerp(sv.xxx, half3(.30, .28, .25), .35), .22 + .25 * (half)v); c *= .86 + .24 * (half)d; stare = smoothstep(.57, .615, r); hrdza = r > .635; c = lerp(c, half3(.085, .062, .046), stare * .7);
                }
                #endif
                // jeden povrch na bod: hrubé blato prekryje hrdzu a tá lak, takže stačia dve čítania
                int P = gd > .5 ? 10 : hrdza ? 9 : L;
                #if defined(_OBR)
                if (P != 10) P = -1;
                #endif
                #if !defined(_PRUZINA)
                { half3 a = abs(i.ln); float2 g = float2(1., 1.) / DLZKA[max(P, 0)]; float3 dx = ddx(i.lp), dy = ddy(i.lp), T, B; float2 uv, ux, uy;
                  if (a.x >= a.y && a.x >= a.z) { uv = i.lp.zy; ux = dx.zy; uy = dy.zy; T = float3(0, 0, 1); B = float3(0, 1, 0); } else if (a.y >= a.z) { uv = i.lp.xz; ux = dx.xz; uy = dy.xz; T = float3(1, 0, 0); B = float3(0, 0, 1); } else { uv = i.lp.xy; ux = dx.xy; uy = dy.xy; T = float3(1, 0, 0); B = float3(0, 1, 0); }
                  if (P >= 0)
                  {
                      half3 t = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Laky, sampler_Laky, uv * g, P, ux * g, uy * g).rgb, m = SAMPLE_TEXTURE2D_ARRAY_GRAD(_LakyN, sampler_LakyN, uv * g, P, ux * g, uy * g).rgb; float2 k = (m.rg * 2. - 1.); drs = m.b; kov = KOV[P];
                      if (P == 10) { c = t * lerp(1.15, .55, _BlatoP.z); drs = lerp(drs, .32, _BlatoP.z); k *= saturate(gd * 2. - 1.) * .6 + .4; } else if (P == 9) c = t * half3(.50, .60, .54); else { c *= t; drs = lerp(drs, drs * .55, M); }
                      drs = lerp(drs, .85, stare * (P == 0)); n = normalize(n + Web(TransformObjectToWorldDir(T * k.x + B * k.y, false)) * strana * 1.1);
                  } }
                #endif
                if (P != 10) { half f = saturate(film * .75 + gd * .5); c = lerp(c, mc * 1.15, f); drs = lerp(drs, lerp(.92, .5, _BlatoP.z), f); kov *= 1. - f; }
                half zrkadlo = i.d.x < -.5 && i.d.z > .5 && M > .05; if (zrkadlo > .5) { c *= .01; drs = 1.; } // spätné zrkadlo: samo tmavé, ukáže len okolie
                float3 rr = reflect(V, n), h = normalize(_Slnko - V); half li = i.d.w * Tien(Web(i.w)), nl = saturate(dot(n, _Slnko)) * (1. - zrkadlo), nv = saturate(-dot(n, V)); half3 dif = c * (1. - kov), F0 = lerp(half3(.04, .04, .04), c, kov);
                float a1 = max(drs * drs, .03), a2 = a1 * a1, nh = saturate(dot(n, h)), lh = saturate(dot(_Slnko, h)), d2 = nh * nh * (a2 - 1.) + 1.00001; half lesk = min(a2 / (d2 * d2 * max(.1, lh * lh) * (a1 * 4. + 2.)), 24.); half fr = 1. - nv; fr *= fr; fr *= fr;
                half ao = i.z.a * (.55 + .45 * i.z.a); half3 o = (dif + F0 * lesk) * SLNKO * (nl * li) + dif * ao * (ZOblohy(n) + lerp(half3(.05, .045, .035), half3(.17, .19, .20), n.y * .5 + .5));
                o += Okolie(rr, drs) * lerp(F0, max(1. - drs, F0), fr) * ((.45 + .55 * li) * saturate(ao * (1.2 + .4 * drs)) / (a2 + 1.)) + i.z.rgb + zrkadlo * VZrkadle(i.w, rr) * 1.5 + (dif + F0 * .4) * (1. - zrkadlo) * Svetla(i.w, n); return half4(Von(o, i.hm), 1.);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" } Cull Off ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(A v) : SV_POSITION { float3 w, n; Tvar(v, w, n); return DoTiena(Web(w), Web(n)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}