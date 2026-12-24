Shader "Dolina/Telo"
{ // auto a stavby: farba a druh povrchu sú vo vrcholoch, blato sa lepí podľa výšky nad zemou
    Properties { _Obr ("Obrázok", 2D) = "white" {} _Laky ("Povrchy", 2DArray) = "" {} _Farba ("Farba", Color) = (1,1,1,1) _Stary ("Starý lak", Float) = 0 [Enum(UnityEngine.Rendering.CullMode)] _Strany ("Strany", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #pragma target 3.5
        #pragma multi_compile_local _ _OBR
        #pragma multi_compile_local _ _PNEU _PRUZINA
        #include "Spolocne.hlsl"
        TEXTURE2D(_Obr); SAMPLER(sampler_Obr); TEXTURE2D_ARRAY(_Laky); SAMPLER(sampler_Laky);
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
            struct F { float4 c : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; half3 f : TEXCOORD2; float3 lp : TEXCOORD3; half3 ln : TEXCOORD4; half4 hm : TEXCOORD5; half4 d : TEXCOORD6; half3 z : TEXCOORD7; float2 uv : TEXCOORD8; };
            F vert(A v)
            {
                F o; float3 n; Tvar(v, o.w, n); o.n = n; o.c = TransformWorldToHClip(Web(o.w)); o.f = FastSRGBToLinear(v.f.rgb) * _Farba.rgb; o.lp = v.p; o.ln = v.n; o.hm = Hmla(o.w); int l = (int)(v.d.x * 255. + .5) - 1; if (l == 3) o.f *= .5; // kov odráža menej rozptýleného svetla
                o.d = half4(l, v.d.z, v.d.w, Mraky(o.w)); o.z = _Ziara[(int)(v.d.y * 255. + .5) & 31].rgb; o.uv = v.uv;
                #if defined(_PRUZINA)
                o.f = _Farba.rgb; o.d.xyz = half3(-1, .15, 0); o.z = 0; o.lp = float3(v.p.x * 2., v.p.y, 0); o.ln = half3(0, 1, 0);
                #endif
                return o;
            }
            static const float DLZKA[9] = { .9, .20, .55, .30, .36, .42, .075, .10, .15 }; // koľko metrov zaberie jedno opakovanie povrchu
            half4 frag(F i, bool vpredu : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(i.n) * (vpredu ? 1. : -1.), c = i.f; half M = i.d.y; float3 V = normalize(i.w - _Kam.xyz);
                #if defined(_OBR)
                half4 ob = SAMPLE_TEXTURE2D(_Obr, sampler_Obr, i.uv); c *= ob.rgb; i.z *= ob.rgb;
                #if defined(_VYREZ)
                clip(ob.a - .5);
                #endif
                #else
                { half3 a = abs(i.ln); int l = max(0, (int)(i.d.x + .5)); float2 uv = (a.x >= a.y && a.x >= a.z ? i.lp.zy : a.y >= a.z ? i.lp.xz : i.lp.xy) * float2(1., -1.) / DLZKA[l]; half3 t = SAMPLE_TEXTURE2D_ARRAY(_Laky, sampler_Laky, uv, l).rgb; if (i.d.x > -.5) c *= t;
                  if (_Stary > .5 && abs(i.d.x) < .5) // starý lak: vyblednutý, na hranách a dole prehrdzavený
                  {
                      float3 q = i.lp + _Stary; float v = Sum(q.xy * 3.1 + q.z * 2.3) * .55 + Sum(q.zy * 5.3 + q.x * 3.7) * .45, d = Sum(q.xy * 31. + q.z * 23.) * .55 + Sum(q.zy * 57. + q.x * 41.) * .45, r = v * .62 + d * .38 + .16 * saturate(1.25 - i.lp.y); half h = smoothstep(.60, .66, r), okraj = smoothstep(.55, .60, r) * (1. - h); half sv = dot(c, half3(.3, .59, .11));
                      c = lerp(c, lerp(sv.xxx, half3(.30, .28, .25), .35), .30 + .25 * (half)v); c *= .82 + .30 * (half)d; c = lerp(c, half3(.075, .055, .042), okraj * .6); c = lerp(c, lerp(half3(.085, .031, .012), half3(.155, .058, .021), (half)d), h); M *= lerp(.35, .04, h);
                  } }
                #endif
                #if defined(_BLATO)
                if (i.d.z < .5)
                {
                    float d = BlatoVo(i.w.y, _BlatoA, _BlatoB, _BlatoP), film, gd; half3 mc;
                    { float4 u = float4(Web(i.w), 1.); float3 l = float3(dot(_Kab[0], u), dot(_Kab[1], u), dot(_Kab[2], u)); float hore = _KabB.y + .16 * step(n.y, -.3); d *= 1. - step(_KabA.x, l.x) * step(_KabA.y, l.y) * step(_KabA.z, l.z) * step(l.y, hore) * step(l.z, _KabB.z) * step(l.x, _KabB.x) * step(dot(_KabS.xyz, l) + _KabS.w, 0.); } // vnútro kabíny
                    #if defined(_PNEU)
                    d = max(_BlatoP.y, d * .5);
                    #endif
                    Blato(i.lp, d, _BlatoP.z, mc, film, gd); c = lerp(lerp(c, mc * 1.15, film * .75), mc, gd); M *= (1. - gd) * (1. - film * .6);
                }
                #endif
                half zrkadlo = i.d.x < -.5 && i.d.z > .5 && M > .05; if (zrkadlo > .5) { c *= .06; M = 0.; } // spätné zrkadlo: samo tmavé, ukáže len okolie
                half3 rr = reflect(V, n); half li = i.d.w * Tien(Web(i.w)); half3 o = c * (SLNKO * max(dot(n, _Slnko), 0.) * li * (1. - M * .5) + (ZOblohy(n) + lerp(half3(.05, .045, .035), half3(.17, .19, .20), n.y * .5 + .5)) * (1. - M * .5));
                o += Nebo(normalize(half3(rr.x, max(rr.y, .02), rr.z))) * smoothstep(-.35, .25, rr.y) * (M * c * .5 + M * .03) + SLNKO * pow(max(dot(rr, _Slnko), 0.), 40.) * M * .25 * li + i.z + zrkadlo * Odraz(rr) * .8; o += c * Svetla(i.w, n) * (1. - M * .5); return half4(Von(o, i.hm), 1.);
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