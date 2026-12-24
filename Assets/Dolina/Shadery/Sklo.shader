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
            CBUFFER_END
            struct F { float4 c : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; half4 hm : TEXCOORD2; float3 lp : TEXCOORD3; half4 f : TEXCOORD4; }; // f: farba skla a koľko svetla zadrží
            F vert(float3 p : POSITION, half3 n : NORMAL, half4 f : COLOR)
            {
                F o; o.lp = p; o.w = Web(TransformObjectToWorld(p)); o.n = Web(TransformObjectToWorldDir(n, false)); o.c = TransformWorldToHClip(Web(o.w)); o.hm = Hmla(o.w);
                half3 t = FastSRGBToLinear(f.rgb); half svetle = step(.2, t.g); o.f = half4(t * lerp(.5, .35, svetle), lerp(.50, .16, svetle)); return o; // okno je tmavé, sklo svetlometu číre
            }
            // okolie, ktoré sa v skle odráža: zem, nerovný okraj lesa a nad ním obloha
            half3 Odraz(float3 r)
            {
                float2 s = r.xz / max(length(r.xz), .01); float les = .10 + .16 * SumL(s * 22.) + .06 * SumL(s * 90.); half3 z = lerp(half3(.045, .038, .026), half3(.020, .026, .017), smoothstep(-.12, .02, r.y)); return lerp(z, Nebo(float3(r.x, max(r.y, .02), r.z)), smoothstep(les - .03, les + .03, r.y));
            }
            half4 frag(F i) : SV_Target
            {
                half3 n = normalize(i.n); float3 V = normalize(i.w - _Kam.xyz); half von = step(dot(n, V), 0.); if (von < .5) n = -n; float3 r = reflect(V, n);
                half f = saturate((.04 + .96 * pow(1. - saturate(dot(n, -V)), 5.)) * 1.8) * von, sp = pow(max(dot(r, _Slnko), 0.), 400.) * von, t = i.f.a * von; // odráža a stmavuje len vonkajšia plocha, tabuľa má totiž dve
                half a = f + t * (1. - f); half3 c = (Odraz(r) * f + i.f.rgb * t * (1. - f)) / max(a, .001) + SLNKO * sp; a = saturate(a + sp);
                float d = BlatoVo(i.w.y, _BlatoA, _BlatoB, _BlatoP), film, gd; half3 mc; Blato(i.lp, d, _BlatoP.z, mc, film, gd); half kryje = saturate(film * .55 + gd * .95) * von; mc *= SLNKO * max(dot(n, _Slnko), 0.) * .8 + ZOblohy(n) + .12; // blato zakrýva sklo: tenký povlak presvitá, škvrny nie
                a = kryje + a * (1. - kryje); c = lerp(c, mc, kryje / max(a, .001)); return half4(Von(c, i.hm), a);
            }
            ENDHLSL
        }
    }
}