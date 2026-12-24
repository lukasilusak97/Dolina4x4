Shader "Dolina/Horizont"
{ // kopce za okrajom mapy a drôty: farba z vrcholov
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+60" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Spolocne.hlsl"
            struct F { float4 c : SV_POSITION; half3 f : TEXCOORD0; half4 hm : TEXCOORD1; };
            F vert(float3 p : POSITION, half3 n : NORMAL, half4 f : COLOR) { F o; float3 w = Web(TransformObjectToWorld(p)); half3 N = Web(n); if (N.y < 0.) N = -N; o.c = TransformWorldToHClip(Web(w)); o.f = f.rgb * (SLNKO * max(dot(N, _Slnko), 0.) * Mraky(w) + ZOblohy(N)); o.hm = Hmla(w); return o; }
            half4 frag(F i) : SV_Target { return half4(Von(i.f, i.hm), 1.); }
            ENDHLSL
        }
    }
}