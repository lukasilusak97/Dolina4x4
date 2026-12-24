Shader "Dolina/Sklo"
{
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
            struct F { float4 c : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; half4 hm : TEXCOORD2; };
            F vert(float3 p : POSITION, half3 n : NORMAL) { F o; o.w = Web(TransformObjectToWorld(p)); o.n = Web(TransformObjectToWorldDir(n, false)); o.c = TransformWorldToHClip(Web(o.w)); o.hm = Hmla(o.w); return o; }
            half4 frag(F i) : SV_Target { half3 n = normalize(i.n), V = normalize(i.w - _Kam.xyz); if (dot(n, V) > 0.) n = -n; half3 r = reflect(V, n); half f = .05 + .95 * pow(1. - saturate(dot(n, -V)), 5.); half sp = pow(max(dot(r, _Slnko), 0.), 200.); half3 c = lerp(half3(.10, .115, .12), Nebo(normalize(half3(r.x, max(r.y, .02), r.z))), saturate(f * 1.6 + .12)) + SLNKO * sp; return half4(Von(c, i.hm), saturate(.22 + f + sp)); }
            ENDHLSL
        }
    }
}