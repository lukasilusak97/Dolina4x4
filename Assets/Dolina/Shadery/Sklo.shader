Shader "Dolina/Sklo"
{ // tmavé sklo: cez neho vidno stíšený vnútrajšok, pri šikmom pohľade zosilnie odraz oblohy a lesa
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Spolocne.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BlatoA, _BlatoB, _BlatoP; // ako na karosérii
            float4 _StierP[3], _StierX, _StierY, _StierU; float _StierN, _Vnutri; // stierače: čap a dĺžka, smery na skle; U: uhol, smer pohybu, podiel blata pred lištou a za ňou
            CBUFFER_END
            struct F { float4 c : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; half4 hm : TEXCOORD2; float3 lp : TEXCOORD3; half4 f : TEXCOORD4; }; // f: farba skla a koľko svetla zadrží
            F vert(float3 p : POSITION, half3 n : NORMAL, half4 f : COLOR)
            {
                F o; o.lp = p; o.w = Web(TransformObjectToWorld(p)); o.n = Web(TransformObjectToWorldDir(n, false)); o.c = TransformWorldToHClip(Web(o.w)); o.hm = Hmla(o.w);
                half3 t = FastSRGBToLinear(f.rgb); half svetle = step(.2, t.g); o.f = half4(t * lerp(.5, .35, svetle), lerp(.50, .16, svetle)); return o; // okno je tmavé, sklo svetlometu číre
            }
            float Zotrete(float3 p)
            {
                float k = 1.; for (int j = 0; j < (int)_StierN; j++)
                {
                    float3 q = p - _StierP[j].xyz; float L = _StierP[j].w, a = dot(q, _StierX.xyz), b = dot(q, _StierY.xyz), r = length(float2(a, b)); q -= a * _StierX.xyz + b * _StierY.xyz; if (dot(q, q) > .02 || r > L) continue;
                    float u = atan2(b, a), m = smoothstep(.20, .23, r / L) * smoothstep(1., .975, r / L) * smoothstep(.05, .08, u) * smoothstep(1.95, 1.92, u); k = min(k, lerp(1., (_StierU.x - u) * _StierU.y > 0. ? _StierU.w : _StierU.z, m));
                }
                return k;
            }
            half4 frag(F i) : SV_Target
            {
                half3 n = normalize(i.n); float3 V = normalize(i.w - _Kam.xyz); half von = step(dot(n, V), 0.); if (von < .5) n = -n; float3 r = reflect(V, n);
                half dnu = 1. - .75 * _Vnutri, f = saturate((.04 + .96 * pow(1. - saturate(dot(n, -V)), 5.)) * 1.8) * von * dnu, sp = pow(max(dot(r, _Slnko), 0.), 400.) * von, t = i.f.a * von * dnu; // odráža a stmavuje len vonkajšia plocha, tabuľa má totiž dve
                half a = f + t * (1. - f); half3 c = (Odraz(r) * f + i.f.rgb * t * (1. - f)) / max(a, .001) + SLNKO * sp; a = saturate(a + sp);
                float d = BlatoVo(i.w.y, _BlatoA, _BlatoB, _BlatoP) * Zotrete(i.lp), film, gd; half3 mc; Blato(i.lp, d, _BlatoP.z, mc, film, gd); half kryje = saturate(film * .55 + gd * .95) * von; mc *= SLNKO * max(dot(n, _Slnko), 0.) * .8 + ZOblohy(n) + .12; // blato zakrýva sklo: tenký povlak presvitá, škvrny nie
                a = kryje + a * (1. - kryje); c = lerp(c, mc, kryje / max(a, .001)); return half4(Von(c, i.hm), a);
            }
            ENDHLSL
        }
    }
}