Shader "Dolina/Les"
{ // vzdialené stromy: jeden obdĺžnik s odfoteným modelom, svetlo sa počíta vo vrcholoch
    Properties { _Obr ("Fotky stromov", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Spolocne.hlsl"
            TEXTURE2D(_Obr); SAMPLER(sampler_Obr); float _Blizko; // odkiaľ začínajú obdĺžniky
            struct F { float4 c : SV_POSITION; float2 uv : TEXCOORD0; half3 s : TEXCOORD1; half4 hm : TEXCOORD2; float d : TEXCOORD3; };
            F vert(float3 p : POSITION, float4 r : TEXCOORD0, float4 q : TEXCOORD1) // r: roh x, y, výška, druh; q: natočenie 0..1, svetlo
            {
                F o; float3 a = Web(p); float2 e = _Kam.xz - a.xz; o.d = length(e); e /= max(o.d, .01); float3 rt = float3(-e.y, 0., e.x), n = normalize(float3(e.x, .55 + r.y * .3, e.y) * .75 + rt * (r.x - .5) * -2.2), w = a + (rt * (.5 - r.x) * .5 + float3(0., r.y, 0.)) * r.z * step(_Blizko - 9., o.d);
                half3 t = lerp(half3(.80, .95, .72), half3(1.45, .96, .52), frac(q.x * 5.3) * (r.w < .5 ? .22 : 1.)); o.s = t * (SLNKO * max(dot(n, _Slnko), 0.) * q.y * Mraky(w) + ZOblohy(n) * (.62 + .38 * q.y) + Svetla(w, n)); o.uv = float2((r.x + r.w * 2. + step(.5, frac(q.x * 3.7))) / 6., r.y); o.c = TransformWorldToHClip(Web(w)); o.hm = Hmla(w); return o;
            }
            half4 frag(F i) : SV_Target { half4 t = SAMPLE_TEXTURE2D_BIAS(_Obr, sampler_Obr, i.uv, -.4); half a = t.a * (1. + smoothstep(60., 400., i.d) * .9); a = saturate((a - .32) / max(fwidth(a), .0001) + .5); clip(a - .05); if (i.d < _Blizko) clip((i.d - _Blizko + 8.) / 8. - Bodky(i.c.xy)); return half4(Von(t.rgb * t.rgb * i.s, i.hm), a); }
            ENDHLSL
        }
    }
}