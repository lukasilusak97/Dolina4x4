Shader "Dolina/Priroda"
{ // blízke stromy, kríky, kmene, balvany a skalné steny; jedna dávka kreslí mnoho kusov
    Properties { _Obr ("Obrázok", 2D) = "white" {} _Farba ("Farba", Color) = (1,1,1,1) _Vietor ("Vietor", Float) = 0 _Dosah ("Dosah", Float) = 42 [Enum(UnityEngine.Rendering.CullMode)] _Strany ("Strany", Float) = 2 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+20" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull [_Strany]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ _LIST _KAMEN _STENA
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #include "Spolocne.hlsl"
            #include "Teren.hlsl"
            TEXTURE2D(_Obr); SAMPLER(sampler_Obr);
            CBUFFER_START(UnityPerMaterial)
            float4 _Obr_ST; half4 _Farba; float _Vietor, _Dosah, _Strany;
            CBUFFER_END
            UNITY_INSTANCING_BUFFER_START(P)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Udaj) // svetlo, odtieň
            UNITY_INSTANCING_BUFFER_END(P)
            struct A { float3 p : POSITION; half3 n : NORMAL; half4 f : COLOR; float2 uv : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct F { float4 c : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; half3 f : TEXCOORD2; float2 uv : TEXCOORD3; half4 hm : TEXCOORD4; half4 s : TEXCOORD5; }; // s: slnko, vzdialenosť / 256, mraky, výška v modeli
            F vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v); F o; float4 u = UNITY_ACCESS_INSTANCED_PROP(P, _Udaj); float3 p = v.p, st = Web(TransformObjectToWorld(float3(0, 0, 0))); if (_Vietor > 0.) p.xz += float2(sin(_Cas * 1.3 + st.x + p.y * 6.), cos(_Cas * 1.1 + st.z + p.x * 9.)) * .010 * p.y * _Vietor;
                o.w = Web(TransformObjectToWorld(p)); o.n = normalize(Web(TransformObjectToWorldNormal(v.n, false))); o.c = TransformWorldToHClip(Web(o.w)); o.f = FastSRGBToLinear(v.f.rgb) * _Farba.rgb * lerp(half3(.80, .95, .72), half3(1.45, .96, .52), u.y); o.uv = v.uv; o.hm = Hmla(o.w); o.s = half4(u.x, distance(st.xz, _Kam.xz) / 256., Mraky(o.w), v.p.y); return o;
            }
            half4 Sk(float2 p) { return SAMPLE_TEXTURE2D_ARRAY(_Mat, sampler_Mat, p, 3); }
            half4 frag(F i) : SV_Target
            {
                clip(Bodky(i.c.xy) - (i.s.y * 256. - _Dosah + 8.) / 8.); half3 n = normalize(i.n), c;
                #if defined(_KAMEN) || defined(_STENA)
                { half3 a = abs(n); float3 q = i.w; half3 r = Sk(q.zy * .38).rgb * a.x + Sk(q.xz * .38).rgb * a.y + Sk(q.xy * .38).rgb * a.z; half ms = smoothstep(.55, .95, n.y + r.g * .4 - .15); c = lerp(r * .62, r * half3(.42, .50, .24), ms * .75);
                #if defined(_STENA)
                float ly = q.y + sin(q.x * .35 + q.z * .27) * .5, kx = a.x / (a.x + a.z + .001), cr = lerp(Sk(float2(q.x, ly * 1.7) * .16).a, Sk(float2(q.z, ly * 1.7) * .16).a, kx); half3 big = lerp(Sk(q.xy * .09).rgb, Sk(q.zy * .09).rgb, kx); c *= (.55 + .75 * smoothstep(.2, .7, cr)) * (.55 + big * 1.5) * lerp(.45, 1., smoothstep(0., .38, i.s.w)) * half3(1.02, .97, .88);
                #endif
                }
                #else
                half4 t = SAMPLE_TEXTURE2D(_Obr, sampler_Obr, i.uv); c = t.rgb * i.f;
                #if defined(_LIST)
                clip(t.a - .42); clip(distance(i.w, _Kam.xyz) - 1.2 - 2.2 * Bodky(i.c.xy + 7.)); // vetva tesne pred kamerou nezakryje výhľad
                #endif
                #endif
                half li = i.s.x, sl = li * i.s.z; if (i.s.y < .12) sl *= Tien(Web(i.w)); half3 am = ZOblohy(n);
                #if defined(_KAMEN) || defined(_STENA)
                am += ODRAZ;
                #endif
                return half4(Von(c * (SLNKO * max(dot(n, _Slnko), 0.) * sl + am * (.62 + .38 * li) + Svetla(i.w, n)), i.hm), 1.);
            }
            ENDHLSL
        }
    }
}