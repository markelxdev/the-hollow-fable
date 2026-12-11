// THE HOLLOW FABLE — cielo nocturno pintado (estilo CGI de finales de los 90, sin pixelado).
// Degradado cenit → horizonte (= color de niebla) → suelo, nubes de textura pequeña filtrada
// que derivan lentamente y una luna con halo. Colores globales publicados por SceneAtmosphere.
Shader "HollowFable/Sky"
{
    Properties
    {
        _CloudTex ("Nubes (tileable)", 2D) = "black" {}
        _CloudScale ("Escala de nubes", Float) = 0.35
        _CloudSpeed ("Deriva de nubes", Float) = 0.004
        _MoonSize ("Tamaño de luna", Range(0.001, 0.05)) = 0.012
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _CloudTex;
            float _CloudScale, _CloudSpeed, _MoonSize;
            float4 _HF_SkyZenith, _HF_SkyHorizon, _HF_SkyGround, _HF_CloudColor;
            float4 _HF_MoonDir, _HF_MoonColor;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;

                // Degradado: suelo bajo el horizonte, banda de niebla y cenit profundo.
                float3 col = lerp(_HF_SkyHorizon.rgb, _HF_SkyZenith.rgb, smoothstep(0.0, 0.55, h));
                col = lerp(col, _HF_SkyGround.rgb, smoothstep(0.0, -0.15, h));

                // Nubes: proyección plana sobre la cúpula, más densas cerca del horizonte.
                float2 uv = d.xz / (abs(h) + 0.22) * _CloudScale + _Time.y * _CloudSpeed;
                float c1 = tex2D(_CloudTex, uv).r;
                float c2 = tex2D(_CloudTex, uv * 2.3 + 0.37).r;
                float cloud = saturate((c1 * 0.7 + c2 * 0.45) - 0.35) * 1.6;
                cloud *= smoothstep(-0.02, 0.12, h) * (1.0 - smoothstep(0.55, 0.95, h) * 0.6);
                col = lerp(col, _HF_CloudColor.rgb, cloud * 0.85);

                // Luna con halo suave (las nubes la tapan parcialmente).
                float m = dot(d, normalize(_HF_MoonDir.xyz));
                float disc = smoothstep(1.0 - _MoonSize, 1.0 - _MoonSize * 0.8, m);
                float halo = pow(saturate(m), 220.0) * 0.45 + pow(saturate(m), 24.0) * 0.12;
                col += _HF_MoonColor.rgb * (disc * (1.0 - cloud * 0.6) + halo);

                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
