#ifndef DOLINA_TEREN
#define DOLINA_TEREN
// Výška a povrch terénu. Funkcia Detail je tá istá ako Teren.Detail v C#, po ktorej idú kolesá.
Texture2D _Vysky; TEXTURE2D(_Povrch); SAMPLER(sampler_Povrch); TEXTURE2D(_Normaly); SAMPLER(sampler_Normaly); TEXTURE2D(_KolajeT); SAMPLER(sampler_KolajeT); TEXTURE2D(_VodaT); SAMPLER(sampler_VodaT); TEXTURE2D_ARRAY(_Mat); SAMPLER(sampler_Mat);
float4 _KolajeStred; float _Y0;

float2 MapaUV(float2 p) { return (p + 1024.5) / 2049.; }
float Bod(int2 i) { float2 v = _Vysky.Load(int3(i, 0)).rg; return _Y0 + v.r * (255. / 256.) + v.g * 255.; }
float Vyska(float2 p) { float2 u = clamp(p + 1024., 0., 2048.); int2 i = min(int2(u), 2047); float2 f = u - i; return lerp(lerp(Bod(i), Bod(i + int2(1, 0)), f.x), lerp(Bod(i + int2(0, 1)), Bod(i + 1), f.x), f.y); }
float Gs(float x, float w) { return exp(-(x * x) / (w * w)); }
float Detail(float2 p, float4 b, float n1, float n2, float n3)
{
    float d = abs(b.a * 12. - 6.), on = b.g * (1. - saturate((d - 2.6) / 1.2)); float rut = Gs(d - .80, .33) - .36 * Gs(d - .26, .22) - .42 * Gs(d - 1.32, .26);
    float wide = b.g * saturate((b.r - .4) * 3.) * saturate((n3 - .34) * 4.), side = Gs(d - 2.75, .36) - .4 * Gs(d - 3.35, .26) - .4 * Gs(d - 2.1, .24) + Gs(d - 4.45, .38) - .4 * Gs(d - 5.05, .26);
    return -rut * on * (.025 + .145 * b.r) * (.35 + 1.1 * n2) - side * wide * .15 * (.3 + 1.1 * n2) + (n1 - .5) * (.05 - .034 * b.g * (1. - b.r) + .13 * b.r) - saturate((n2 - .66) * 5.) * .045 * b.g * (1. - b.r);
}
float DetailL(float2 p, float4 b) { return Detail(p, b, SumL(p / 1.1), SumL(p / 4.3 + float2(31.5, 7.5)), SumL(p / 13. + float2(5.5, 61.5))); }
float Kolaj(float2 p) { float2 d = abs(p - _KolajeStred.xy); return max(d.x, d.y) < 31. ? SAMPLE_TEXTURE2D_LOD(_KolajeT, sampler_KolajeT, p / 64., 0).r - .50196 : 0.; }
#endif