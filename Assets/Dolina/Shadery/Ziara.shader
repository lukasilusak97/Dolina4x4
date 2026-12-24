Shader "Dolina/Ziara"
{ // žiara okolo rozsvietených svetiel jedného auta
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+30" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Spolocne.hlsl"
            float4 _LampP[24], _LampS[24], _LampF[24]; // miesto a polomer, smer a sila kužeľa, farba
            struct F { float4 c : SV_POSITION; half3 f : COLOR; float2 uv : TEXCOORD0; };
            F vert(float3 p : POSITION) // číslo svetla, roh
            {
                F o = (F)0; int i = (int)(p.z + .5); half3 f = _LampF[i].rgb; if (dot(f, 1.) < .001) { o.c = float4(0., 0., -2., 1.); return o; }
                float3 w = _LampP[i].xyz, d = _Kam.xyz - w; float l = length(d), r = _LampP[i].w; d /= l; float k = _LampS[i].w > 0. ? pow(saturate(dot(d, _LampS[i].xyz)), _LampS[i].w) : 1.;
                float3 e = normalize(cross(d, float3(0., 1., 0.))), h = cross(e, d); o.uv = p.xy; o.f = f * k * (1. - Hmla(w).a) * smoothstep(.3, 1.5, l); o.c = TransformWorldToHClip(Web(w + d * min(r + .06, l * .5) + (e * p.x + h * p.y) * (r * 3.2 + l * .016))); return o;
            }
            half4 frag(F i) : SV_Target { float r = length(i.uv), k = saturate(1. - r); return half4(i.f * k * (exp(-r * r * 34.) + exp(-r * r * 6.) * .22), 0.); }
            ENDHLSL
        }
    }
}