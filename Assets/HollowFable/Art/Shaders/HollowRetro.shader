// THE HOLLOW FABLE — shader retro N64 / PS1 / CGI 1998.
// - Vertex shading con luz direccional global + ambiente (sin normal maps, sin shadow maps).
// - Jitter de vértices (snap a rejilla de baja resolución) y mapeo de textura afín.
// - Niebla de distancia opaca y color de 15 bits con dither ordenado 4x4.
// - Ondulación onírica cuando la Lucidez cae (_HF_Dream).
// Variables globales publicadas por LucidityDirector. Sin LightMode: funciona en URP y Built-in.
Shader "HollowFable/Retro"
{
    Properties
    {
        _MainTex ("Textura (32-128px)", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Emission ("Emisión", Color) = (0,0,0,0)
        _Affine ("Mapeo afín (PS1)", Range(0,1)) = 0.6
        _Jitter ("Jitter de vértices", Range(0,1)) = 1
        _DreamWobble ("Ondulación onírica", Range(0,3)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Cull [_Cull]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float4 _Emission;
            float _Affine;
            float _Jitter;
            float _DreamWobble;

            float4 _HF_FogColor;
            float4 _HF_FogParams;   // x: inicio, y: fin
            float4 _HF_SnapRes;     // xy: resolución de la rejilla de snap
            float4 _HF_LightDir;    // dirección HACIA la luz (mundo)
            float4 _HF_LightColor;
            float4 _HF_Ambient;
            float _HF_Dream;
            float _HF_Time;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 uvAffine : TEXCOORD0; // uv * w, w
                float2 uv : TEXCOORD1;
                float3 light : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;

                // Ondulación onírica.
                float w = _HF_Dream * _DreamWobble;
                world.x += sin(world.y * 1.7 + _HF_Time * 1.3 + world.z * 0.9) * 0.09 * w;
                world.y += sin(world.x * 1.1 + _HF_Time * 0.9) * 0.05 * w;
                world.z += cos(world.y * 1.3 + _HF_Time * 1.1 + world.x * 0.7) * 0.09 * w;

                float4 clip = UnityWorldToClipPos(world);

                // Snap de vértices a una rejilla de baja resolución (tembleque PS1).
                float2 res = max(_HF_SnapRes.xy, float2(64, 48)) * 0.5;
                float2 ndc = clip.xy / clip.w;
                float2 snapped = floor(ndc * res + 0.5) / res;
                clip.xy = lerp(clip.xy, snapped * clip.w, _Jitter);
                o.pos = clip;

                float2 uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.uv = uv;
                o.uvAffine = float3(uv * clip.w, clip.w);

                // Vertex shading (Lambert + ambiente), cuantizado en 4 bandas suaves.
                float3 n = UnityObjectToWorldNormal(v.normal);
                float ndl = saturate(dot(n, normalize(_HF_LightDir.xyz + float3(0, 1e-4, 0))));
                o.light = _HF_Ambient.rgb + _HF_LightColor.rgb * ndl;

                // Niebla lineal por distancia.
                float d = distance(world, _WorldSpaceCameraPos.xyz);
                float range = _HF_FogParams.y - _HF_FogParams.x;
                o.fog = range > 0.001 ? saturate((d - _HF_FogParams.x) / range) : 0;
                return o;
            }

            static const float bayer[16] =
            {
                 0,  8,  2, 10,
                12,  4, 14,  6,
                 3, 11,  1,  9,
                15,  7, 13,  5
            };

            float4 frag (v2f i) : SV_Target
            {
                float2 uvAff = i.uvAffine.xy / i.uvAffine.z;
                float2 uv = lerp(i.uv, uvAff, _Affine);
                float4 tex = tex2D(_MainTex, uv);

                float3 c = tex.rgb * _Color.rgb * i.light + _Emission.rgb;
                c = lerp(c, _HF_FogColor.rgb, i.fog);

                // Color de 15 bits (5 por canal) con dither ordenado.
                int2 p = int2(i.pos.xy) & 3;
                float dither = (bayer[p.y * 4 + p.x] / 16.0 - 0.5) / 31.0;
                c = floor(saturate(c + dither) * 31.0 + 0.5) / 31.0;
                return float4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
