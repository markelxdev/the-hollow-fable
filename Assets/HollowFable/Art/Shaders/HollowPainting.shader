// THE HOLLOW FABLE — lienzo de un cuadro del Atrio: degradado de cielo, nubes que avanzan muy despacio,
// horizonte y una ondulación del pigmento al cruzarlo (_Ripple). Sin iluminación ni niebla.
Shader "HollowFable/Painting"
{
    Properties
    {
        _Top ("Cielo", Color) = (0.2, 0.25, 0.6, 1)
        _Bottom ("Tierra", Color) = (0.05, 0.05, 0.1, 1)
        _Accent ("Acento", Color) = (1, 0.8, 0.4, 1)
        _CloudTex ("Nubes", 2D) = "gray" {}
        _Ripple ("Ondulación", Range(0, 1)) = 0
        _Dim ("Oscurecido", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Top, _Bottom, _Accent;
            sampler2D _CloudTex;
            float _Ripple, _Dim;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                uv += _Ripple * 0.025 * float2(sin(uv.y * 40 + t * 18), cos(uv.x * 34 + t * 15));
                float horizon = 0.38 + 0.04 * sin(uv.x * 9.0) + 0.02 * sin(uv.x * 23.0);
                float3 sky = lerp(_Top.rgb * 0.7, _Top.rgb * 1.25, uv.y);
                float cloud = tex2D(_CloudTex, uv * float2(1.2, 0.6) + float2(t * 0.004, 0)).r;
                sky = lerp(sky, _Accent.rgb * 0.6 + _Top.rgb * 0.4, smoothstep(0.55, 0.8, cloud) * 0.5 * smoothstep(horizon, 1, uv.y));
                // Luna/sol del cuadro.
                float moon = smoothstep(0.075, 0.065, length((uv - float2(0.72, 0.74)) * float2(1, 1.3)));
                sky = lerp(sky, _Accent.rgb * 1.2, moon);
                float3 land = lerp(_Bottom.rgb, _Bottom.rgb * 1.6, uv.y / max(horizon, 0.01));
                float3 col = lerp(land, sky, smoothstep(horizon - 0.005, horizon + 0.005, uv.y));
                // Viñeta pintada.
                float2 d = i.uv - 0.5;
                col *= 1 - dot(d, d) * 1.1;
                col *= 1 - _Dim * 0.85;
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
