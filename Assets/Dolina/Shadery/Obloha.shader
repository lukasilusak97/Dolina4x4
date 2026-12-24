Shader "Dolina/Obloha"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+450" "RenderType" = "Background" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Spolocne.hlsl"
            struct F { float4 c : SV_POSITION; float3 d : TEXCOORD0; };
            F vert(float3 p : POSITION) { F o; o.d = Web(p); o.c = TransformWorldToHClip(_WorldSpaceCameraPos + p * 100.); o.c.z = UNITY_RAW_FAR_CLIP_VALUE * o.c.w; return o; }
            float Fb(float2 p) { return Sum(p) * .5 + Sum(p * 2.1 + 5.) * .26 + Sum(p * 4.4 + 9.) * .14 + Sum(p * 9. + 3.) * .1; }
            half4 frag(F i) : SV_Target
            {
                float3 d = normalize(i.d); half3 c = Nebo(d); float s = max(dot(d, _Slnko), 0.);
                { float y = max(d.y, 0.); float2 p = d.xz / (y + .13) * 3.2 + _Cas * .006; float a = Fb(p), b = Fb(p + _Slnko.xz * .55), k = smoothstep(.43, .66, a), li = saturate(.62 + (a - b) * 2.8); half3 cl = lerp(half3(.32, .35, .39), half3(.95, .91, .84), li) + half3(1., .75, .45) * pow(s, 8.) * .35; c = lerp(c, cl, k * smoothstep(0., .16, d.y) * .86); }
                c += half3(1., .86, .62) * smoothstep(.9988, .9996, s) * 5.; return half4(Krivka(c), 1.);
            }
            ENDHLSL
        }
    }
}