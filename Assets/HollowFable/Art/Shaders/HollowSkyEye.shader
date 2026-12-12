// THE HOLLOW FABLE — ojo en el cielo (CGI de los 90): almendra con párpados, iris con estrías,
// pupila y brillo especular pintado, halo suave. Procedural, sin textura ni niebla.
// El script SkyEyes orienta el quad hacia el jugador y pasa la mirada (_Look) y el parpadeo (_Blink).
Shader "HollowFable/SkyEye"
{
    Properties
    {
        _Sclera ("Esclerótica", Color) = (0.93, 0.88, 0.8, 1)
        _Iris ("Iris", Color) = (0.85, 0.35, 0.95, 1)
        _IrisDark ("Borde del iris", Color) = (0.2, 0.05, 0.35, 1)
        _Glow ("Halo", Color) = (0.55, 0.3, 1, 1)
        _Look ("Mirada (xy)", Vector) = (0, 0, 0, 0)
        _Blink ("Parpadeo", Range(0, 1)) = 0
        _Pupil ("Dilatación", Range(0.5, 1.6)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Sclera, _Iris, _IrisDark, _Glow;
            float4 _Look;
            float _Blink, _Pupil;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv * 2 - 1; // [-1, 1]
                return o;
            }

            float aa(float d) { float w = fwidth(d) * 1.2; return smoothstep(w, -w, d); } // 1 dentro (d < 0)

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.uv;
                p.x *= 1.15;
                // Almendra: el párpado superior baja con el parpadeo.
                float open = saturate(1 - _Blink);
                float shape = pow(saturate(1 - p.x * p.x), 0.85);
                float top = 0.52 * shape * open - 0.02;
                float bottom = -0.42 * shape * lerp(0.35, 1, open);
                float inside = aa(p.y - top) * aa(bottom - p.y) * aa(abs(p.x) - 0.99);

                // Iris desplazado por la mirada (queda dentro de la almendra).
                float2 c = clamp(_Look.xy, -1, 1) * float2(0.42, 0.16);
                float2 q = p - c;
                float r = length(q);
                float irisR = 0.33;
                float ang = atan2(q.y, q.x);
                float stri = 0.75 + 0.25 * sin(ang * 23 + r * 40) * sin(ang * 7);
                float3 iris = lerp(_Iris.rgb * 1.25, _IrisDark.rgb, smoothstep(irisR * 0.35, irisR, r)) * stri;
                iris = lerp(iris, _IrisDark.rgb * 0.5, smoothstep(irisR * 0.85, irisR, r));
                float pupilR = 0.12 * _Pupil;
                float3 col = _Sclera.rgb;
                // Sombra del párpado sobre la esclerótica y vetas rojizas hacia las comisuras.
                col *= lerp(0.55, 1, saturate((top - p.y) * 6)) * lerp(0.75, 1, saturate(1 - abs(p.x) * 0.9));
                col = lerp(col, float3(0.75, 0.3, 0.3), 0.25 * saturate(abs(p.x) - 0.45) * (0.5 + 0.5 * sin(p.y * 60 + p.x * 9)));
                col = lerp(col, iris, aa(r - irisR));
                col = lerp(col, float3(0.02, 0.01, 0.03), aa(r - pupilR));
                // Brillo especular pintado.
                col = lerp(col, float3(1, 1, 1), aa(length(q - float2(-0.09, 0.09)) - 0.045) * 0.9);
                // Contorno del párpado.
                float lid = min(abs(p.y - top), abs(p.y - bottom));
                col = lerp(col, float3(0.08, 0.03, 0.1), aa(lid - 0.025) * step(abs(p.x), 1));

                // Halo exterior.
                float halo = exp(-max(0, length(p * float2(0.8, 1.4)) - 0.4) * 3.2) * 0.55;
                float alpha = max(inside, halo * (1 - inside));
                float3 outCol = lerp(_Glow.rgb, col, inside);
                return fixed4(outCol, alpha);
            }
            ENDCG
        }
    }
}
