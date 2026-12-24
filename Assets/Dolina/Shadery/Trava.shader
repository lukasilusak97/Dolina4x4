Shader "Dolina/Trava"
{ // tráva a lístie okolo kamery; poloha je koreň trsu, tvar je v TEXCOORD1
    Properties { _Obr ("Obrázok", 2D) = "white" {} _Od ("Mizne od", Float) = 23 _Do ("Zmizne pri", Float) = 33 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+10" "RenderType" = "TransparentCutout" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off AlphaToMask On Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _LISTIE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #include "Spolocne.hlsl"
            TEXTURE2D(_Obr); SAMPLER(sampler_Obr);
            CBUFFER_START(UnityPerMaterial)
            float4 _Obr_ST; float _Od, _Do;
            CBUFFER_END
            struct F { float4 c : SV_POSITION; float2 uv : TEXCOORD0; half3 f : TEXCOORD1; half4 hm : TEXCOORD2; half2 s : TEXCOORD3; float3 w : TEXCOORD4; half3 sv : TEXCOORD5; };
            F vert(float3 p : POSITION, half4 f : COLOR, float2 uv : TEXCOORD0, float3 t : TEXCOORD1)
            {
                F o; float3 a = Web(p), d = Web(t); float k = 1. - smoothstep(_Od, _Do, distance(a.xz, _Kam.xz)); d *= k; o.uv = uv; o.f = f.rgb * 2.;
                #if !defined(_LISTIE)
                d.x += sin(_Cas * 1.7 + a.x * .7 + a.z * .4) * .07 * d.y; o.f *= .42 + .75 * uv.y; o.s = half2(f.a, .4 + .7 * uv.y);
                #else
                o.s = half2(f.a, .62 + .38 * f.a);
                #endif
                o.w = a + d; o.s.x *= Mraky(o.w); o.c = TransformWorldToHClip(Web(o.w)); o.hm = Hmla(o.w); o.sv = Svetla(o.w, normalize(_Kam.xyz - o.w)); return o;
            }
            half4 frag(F i) : SV_Target { half4 t = SAMPLE_TEXTURE2D(_Obr, sampler_Obr, i.uv); half a = saturate((t.a - .38) / max(fwidth(t.a), .0001) + .5); clip(a - .05); return half4(Von(t.rgb * i.f * (SLNKO * _Slnko.y * i.s.x * Tien(Web(i.w)) + OBLOHA * i.s.y + i.sv * i.s.y), i.hm), a); }
            ENDHLSL
        }
    }
}