Shader "Dolina/Voda"
{ // hladina riek a jazera s odrazom oblohy a lesa
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Spolocne.hlsl"
            struct F { float4 c : SV_POSITION; float3 w : TEXCOORD0; float3 fl : TEXCOORD1; half4 hm : TEXCOORD2; };
            F vert(float3 p : POSITION, float3 f : TEXCOORD0) { F o; o.w = Web(p); o.fl = f; o.c = TransformWorldToHClip(p); o.hm = Hmla(o.w); return o; } // f: prúd x, z a hĺbka
            TEXTURE2D(_RipT); SAMPLER(sampler_RipT); float4 _Rip; // vlny za kolesami: okno 25,6 m okolo auta, výška a pena
            float3 Rip(float2 p)
            {
                float2 d = abs(p - _Rip.xy); float k = (1. - smoothstep(9., 12.4, max(d.x, d.y))) * _Rip.z; if (k <= 0.) return 0.; float2 u = p / 25.6, e = float2(1. / 128., 0.); float2 a = SAMPLE_TEXTURE2D_LOD(_RipT, sampler_RipT, u, 0).rg;
                return float3(SAMPLE_TEXTURE2D_LOD(_RipT, sampler_RipT, u + e.xy, 0).r - a.r, SAMPLE_TEXTURE2D_LOD(_RipT, sampler_RipT, u + e.yx, 0).r - a.r, a.g) * float3(5., 5., 1.) * k;
            }
            float Vl(float2 p, float2 fl) { float2 f = fl * _Cas; return Sum((p - f) / .9) * .5 + Sum((p - f * .7) / .37 + 7.) * .3 + Sum((p + float2(_Cas * .3, 0.)) / 2.6) * .8 + Sum((p + float2(_Cas * .5, _Cas * .35)) / 9.) * 1.4; }
            half4 frag(F i) : SV_Target
            {
                float3 W = i.w, V = normalize(_Kam.xyz - W); float2 xz = W.xz; float wd = distance(_Kam.xyz, W), fl = length(i.fl.xy), wf = 1. / (1. + wd * .035), dp = clamp(i.fl.z, 0., 6.); float w0 = Vl(xz, i.fl.xy); float2 ws = float2(Vl(xz + float2(.14, 0), i.fl.xy) - w0, Vl(xz + float2(0, .14), i.fl.xy) - w0) / .14;
                float3 rp = Rip(xz), N = normalize(float3(-ws.x * .055 * wf * (.5 + fl) - rp.x, 1., -ws.y * .055 * wf * (.5 + fl) - rp.y)), R = reflect(-V, N); R.y = abs(R.y); float Fr = .025 + .975 * pow(1. - saturate(dot(N, V)), 5.); Fr = lerp(Fr, Fr * .82, smoothstep(40., 300., wd));
                half3 sky = Nebo(normalize(R + float3(0., .02, 0.))); float2 q = R.xz / (R.y + .13) * 3.2 + _Cas * .006; float cl = smoothstep(.43, .66, SumL(q) * .6 + SumL(q * 2.1 + 5.) * .4); sky = lerp(sky, half3(.72, .71, .70), cl * smoothstep(0., .16, R.y) * .75);
                float az = atan2(R.z, R.x), tr = .085 + .05 * SumL(float2(az * 38., 3.)) + .04 * SumL(float2(az * 9., 40.)); sky = lerp(half3(.035, .045, .026) + sky * .08, sky, smoothstep(tr - .035, tr + .012, R.y)); // les na druhom brehu sa zrkadlí
                float rs = max(dot(R, _Slnko), 0.), sp = min(pow(rs, 700.) * 3.5 * wf + pow(rs, 30.) * .10, .8); float2 fp = xz - i.fl.xy * _Cas; float rap = smoothstep(.62, .82, Sum(fp / 1.3) * .62 + Sum((xz - i.fl.xy * _Cas * 1.2) / .42) * .38) * smoothstep(.5, 1., fl), edge = smoothstep(.62, .0, dp) * smoothstep(.45, .7, Sum(fp / .5) * .6 + Sum(fp / 2.1) * .4) * smoothstep(.2, 1., fl), fm = rp.z * smoothstep(.25, .6, Sum(fp / .33) * .55 + Sum(fp / .9) * .45 + rp.z * .25), foam = saturate(rap * .34 + edge * .30 + fm * .95) * smoothstep(-.35, .08, i.fl.z);
                half3 body = lerp(half3(.070, .060, .034), half3(.020, .029, .022), saturate(dp / 2.5)); body = lerp(body, half3(.085, .066, .040), rp.z * .7); float a = lerp(clamp(dp * .34, .0, .62) + rp.z * .3, 1., Fr) * smoothstep(-.35, .08, i.fl.z); half3 c = lerp(body, sky, saturate(Fr * 1.25)) + half3(1., .80, .55) * sp; a = saturate(a + sp * .5);
                c = lerp(c, half3(.36, .35, .31), foam) * lerp(1., .72, smoothstep(120., 700., wd)); a = max(a, foam * .85); return half4(Krivka(lerp(c, i.hm.rgb, i.hm.a)), a);
            }
            ENDHLSL
        }
    }
}