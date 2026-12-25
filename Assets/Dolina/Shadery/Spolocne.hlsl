#ifndef DOLINA_SPOLOCNE
#define DOLINA_SPOLOCNE
// Spoločné svetlo, hmla, tiene mrakov a farebné ladenie. Výpočty sú vo webových súradniciach (z je otočené), prevod robí Web().
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float _Cas; float3 _Slnko; float4 _Kam; // čas, smer k slnku (web), kamera vo webe + výška nad zemou
TEXTURE2D(_SumT); SAMPLER(sampler_SumT); // šum 256 x 256, ten istý číta fyzika (Sum.cs)

static const half3 SLNKO = half3(1.3687, .9200, .4940), OBLOHA = half3(.3325, .3515, .3515), ZEM = half3(.1415, .1086, .0568), ODRAZ = half3(.15, .165, .17);

float3 Web(float3 p) { return float3(p.xy, -p.z); }
float Sum(float2 p) { return SAMPLE_TEXTURE2D(_SumT, sampler_SumT, p / 256.).r; }
float SumL(float2 p) { return SAMPLE_TEXTURE2D_LOD(_SumT, sampler_SumT, p / 256., 0).r; }
float Bodky(float2 p) { return frac(52.9829189 * frac(dot(floor(p), float2(.06711056, .00583715)))); }

half3 Nebo(float3 d)
{
    float s = max(dot(d, _Slnko), 0.), y = max(d.y, 0.); half3 c = lerp(half3(.565, .585, .585), half3(.20, .30, .41), 1. - exp(-y * 3.4)); return c + half3(1., .72, .42) * (pow(s, 5.) * .20 + pow(s, 48.) * .34);
}
// hmla: farba (už v gama priestore ako na webe) a hustota
half4 Hmla(float3 p)
{
    float3 o = _Kam.xyz, fw = p - o; float fd = length(fw), k = .030, dy = fw.y; float hz = exp(-max(o.y - 38., -6.) * k) * (abs(dy) > .05 ? (1. - exp(-clamp(dy * k, -6., 40.))) / (dy * k) : 1.);
    hz *= 1. + .45 * sin(o.x * .011 + fw.x * .013 + _Cas * .042) * sin(o.z * .012 + fw.z * .015 + _Cas * .009); float a = 1. - exp(-fd * .0021 * (.50 + .95 * min(hz, 1.6))); float3 v = fw / max(fd, .01); return half4(Nebo(normalize(float3(v.x, .035, v.z))) * .92, clamp(a, 0., .985));
}
half Mraky(float3 p) { float2 c = p.xz * .0125 + _Cas * float2(.021, .009); float s = sin(c.x + 1.7 * sin(c.y * .61)) + sin(c.y * 1.13 + 1.3 * sin(c.x * .73 + 2.)) + .5 * sin(c.x * 2.3 - c.y * 1.9) + .25 * sin(c.x * 4.1 + c.y * 5.3); return 1. - .62 * smoothstep(.15, 1.25, s); }
half Tien(float3 posWS)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    return lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(posWS)), 1., GetMainLightShadowFade(posWS));
#else
    return 1.;
#endif
}
half3 ZOblohy(half3 n) { return lerp(ZEM, OBLOHA, n.y * .5 + .5); }
// filmová krivka: mäkké svetlá, tlmené farby, chladné tiene a teplé svetlá
half3 Krivka(half3 c)
{
    c *= 1.02; half l = dot(c, half3(.2126, .7152, .0722)); c = max(lerp(l.xxx, c, .66), 0.); c = (c * (2.51 * c * .72 + .03)) / (c * (2.43 * c * .72 + .59) + .14); l = dot(c, half3(.2126, .7152, .0722)); return saturate(c + lerp(half3(.0, .001, .003), half3(.018, .006, -.016), smoothstep(.05, .7, l)));
}
half3 Von(half3 c, half4 hmla) { return FastSRGBToLinear(lerp(FastLinearToSRGB(Krivka(c)), hmla.rgb, hmla.a)); }

// okolie, ktoré sa v skle a zrkadle odráža: zem, nerovný okraj lesa a nad ním obloha
half3 Odraz(float3 r)
{
    float2 s = r.xz / max(length(r.xz), .01); float les = .10 + .16 * SumL(s * 22.) + .06 * SumL(s * 90.); half3 z = lerp(half3(.045, .038, .026), half3(.020, .026, .017), smoothstep(-.12, .02, r.y)); return lerp(z, Nebo(float3(r.x, max(r.y, .02), r.z)), smoothstep(les - .03, les + .03, r.y));
}
// spätné zrkadlo: zem za autom so štrkom a trávou, okraj lesa s kmeňmi a obloha
half3 VZrkadle(float3 w, float3 r)
{
    float2 s = r.xz / max(length(r.xz), .01); float a = atan2(s.y, s.x), les = .13 + .10 * SumL(float2(a * 9., 3.)) + .11 * SumL(float2(a * 34., 11.)) + .04 * SumL(float2(a * 120., 5.));
    float t = 1.5 / max(-r.y, .015); float2 q = w.xz + r.xz * t; float d = saturate(t / 45.), sum = Sum(q * .35) * .5 + lerp(Sum(q * 3.1), .5, saturate(t / 30.)) * .5;
    half3 zem = lerp(half3(.085, .070, .046), half3(.055, .062, .026), smoothstep(.45, .7, Sum(q * .11 + 4.))) * (.1 + 1.8 * sum), strom = half3(.022, .031, .017) * (.5 + SumL(float2(a * 60., r.y * 14.)));
    return lerp(lerp(lerp(zem, half3(.05, .052, .036), d), strom, smoothstep(-.035, -.01, r.y)), Nebo(float3(r.x, max(r.y, .02), r.z)), smoothstep(les - .02, les + .02, r.y));
}
// blato na aute: d je množstvo v danej výške, von farba, tenký povlak a hrubá vrstva
float BlatoVo(float y, float4 a, float4 b, float4 p) { float f = clamp((y - p.w) / p.x, 0., .999) * 7.; float h[8] = { a.x, a.y, a.z, a.w, b.x, b.y, b.z, b.w }; int k = (int)f; return lerp(h[k], h[min(k + 1, 7)], frac(f)); }
void Blato(float3 lp, float d, float vlhko, out half3 c, out float film, out float vrstva)
{
    float3 q = lp * 9.; float s = Sum((q.xy + q.z * .73) * 6.4) * .6 + Sum((q.zy + q.x * .61) * 12.2) * .4; vrstva = smoothstep(.84 - d * .8, 1.14 - d * .8, s + .24) * min(1., d * 4.); film = min(1., d * 1.5) * (.35 + .5 * s); c = lerp(half3(.17, .125, .078), half3(.060, .042, .026), vlhko) * (.55 + .9 * s);
}

// svetlá áut (Reflektory.cs): poloha a dosah, smer a druh, farba
#define SVETIEL 10
float _SvetN; float4 _SvetP[SVETIEL], _SvetS[SVETIEL], _SvetF[SVETIEL];
half3 Svetla(float3 w, half3 n)
{
    half3 o = 0; int m = (int)_SvetN;
    for (int i = 0; i < m; i++)
    {
        float3 d = w - _SvetP[i].xyz; float r2 = dot(d, d), R = _SvetP[i].w; if (r2 > R * R) continue;
        float3 l = d * rsqrt(max(r2, .01)), s = _SvetS[i].xyz; float f = dot(l, s), u = 1. - r2 / (R * R), k = _SvetS[i].w, t;
        if (k < .5) { float3 h = normalize(float3(0., 1., 0.) - s * s.y), b = cross(s, h); float q = 1. / max(f, .05), y = dot(l, h) * q, x = dot(l, b) * q; t = step(.05, f) * smoothstep(.035, -.02, y - .10 * saturate(x)) * exp(-x * x * 1.7 + min(y, 0.) * 3.2); } // stretávacie: ostrá hranica, vpravo stúpa
        else if (k < 1.5) t = pow(max(f, 0.), 70.) + .10 * pow(max(f, 0.), 8.); // diaľkové
        else if (k < 2.5) t = pow(max(f, 0.), 5.); // rampa
        else if (k < 3.5) t = max(f, 0.); // zadné
        else { float2 h = l.xz / max(length(l.xz), .01); t = pow(abs(dot(h, s.xz)), 26.) * (1. - l.y * l.y) + .03; } // maják sa otáča a svieti na dve strany
        o += _SvetF[i].rgb * (t * u * u / (r2 + 1.5) * (saturate(-dot(n, l)) * .88 + .12));
    }
    return o;
}

float3 _LightDirection;
float4 DoTiena(float3 p, float3 n) { float4 c = TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection)); return ApplyShadowClamping(c); }
#endif