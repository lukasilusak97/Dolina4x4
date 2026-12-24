Shader "Dolina/Castice"
{ // hrudky blata, kvapky, vodná hmla, prach a dym z výfuku; vrcholy nesú len vznik častice, let sa počíta tu
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Spolocne.hlsl"
            struct F { float4 c : SV_POSITION; half4 f : COLOR; float2 uv : TEXCOORD0; half2 t : TEXCOORD1; half4 hm : TEXCOORD2; half3 sv : TEXCOORD3; }; // t: druh, náhoda
            F vert(float3 p : POSITION, float3 v : NORMAL, half4 f : COLOR, float4 d : TEXCOORD0) // d: čas vzniku, život, veľkosť, druh * 4 + roh
            {
                F o = (F)0; float t = _Cas - d.x, L = d.y, k = floor(d.w / 4. + .01), q = d.w - k * 4., s = d.z, x = saturate(t / L); if (t < 0. || t >= L) { o.c = float4(0., 0., -2., 1.); return o; }
                float nah = frac(d.x * 7.31 + p.x * 3.7 + p.z * 5.3); o.f = half4(FastSRGBToLinear(f.rgb), f.a);
                if (k < 1.5) { p += v * t; p.y -= 4.9 * t * t; }
                else if (k < 3.5) { p += v * (1. - exp(-1.6 * t)) / 1.6; if (k < 2.5) p.y -= .35 * t * t; s += t * (k < 2.5 ? 1.5 : 1.1); o.f.a *= 1. - x; }
                else { p += v * (1. - exp(-2.2 * t)) / 2.2 + float3(.35, .55, .15) * t; p.xz += float2(sin(nah * 40. + t * 1.7), cos(nah * 31. + t * 1.3)) * .10 * t; s += t * .62; o.f.a *= pow(1. - x, 1.4) * saturate(t * 14.); }
                float2 r = float2(q == 1. || q == 2. ? 1. : -1., q >= 2. ? 1. : -1.); float l = distance(p, _Kam.xyz); if (k > 1.5) o.f.a *= smoothstep(.4, 1.6, l);
                float3 z = normalize(p - _Kam.xyz), e = normalize(cross(z, float3(0., 1., 0.))), h = cross(e, z); o.uv = r; o.t = half2(k, nah); o.hm = Hmla(p); o.sv = k > 1.5 ? Svetla(p, -z) : 0.; o.c = TransformWorldToHClip(Web(p + (e * r.x + h * r.y) * s * .5)); return o;
            }
            half4 frag(F i) : SV_Target
            {
                float2 p = i.uv; float r = length(p), an = atan2(-p.y, p.x), n = i.t.y; half a = i.f.a; half3 c = i.f.rgb;
                if (i.t.x < .5) { clip(.72 + .2 * sin(an * 3. + n * 9.) + .1 * sin(an * 7. + n * 31.) - r); c *= .55 + .75 * saturate(p.y * .6 - p.x * .3 + .5); }
                else if (i.t.x < 1.5) { a *= 1. - smoothstep(.3, 1., r); c += .35 * smoothstep(.5, .0, length(p + float2(.25, -.3))); }
                else if (i.t.x < 3.5) a *= smoothstep(1., .1, r + .18 * sin(an * 3. + n * 9.) + .1 * sin(an * 5. - n * 23.));
                else { float2 q = p * 16. + n * 190.; float b = Sum(q) * .6 + Sum(q * 2.3 + 40.) * .4; a *= smoothstep(1., .15, r + (b - .5) * 1.3 + .1); c *= .55 + .9 * b + .25 * p.y; } // kúdol dymu
                clip(a - .008); return half4(Von(c * (1. + i.sv), i.hm), a);
            }
            ENDHLSL
        }
    }
}