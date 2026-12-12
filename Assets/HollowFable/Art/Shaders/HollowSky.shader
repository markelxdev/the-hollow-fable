// THE HOLLOW FABLE — cielo nocturno pintado (CGI de finales de los 90, liso y sin pixelado).
// Según Docs/ArtReferences: degradado índigo/cobalto, nubes pintadas en remolino con el interior
// iluminado y borde lavanda hacia la luna, acentos cobalto eléctrico, nebulosa violeta, estrellas que
// titilan (algunas con destello en cruz) y una luna grande con cráteres y halo azul.
// Todo procedural (ruido de valor suave): no hay texturas que pixelar. Colores globales de SceneAtmosphere.
Shader "HollowFable/Sky"
{
    Properties
    {
        _CloudTex ("(sin uso, compatibilidad)", 2D) = "black" {}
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

            float4 _HF_SkyZenith, _HF_SkyMid, _HF_SkyHorizon, _HF_SkyGround;
            float4 _HF_CloudShadow, _HF_CloudColor, _HF_CloudRim, _HF_Cobalt, _HF_Nebula;
            float4 _HF_SkyParams;   // x cobertura, y estrellas, z deriva, w tamaño de luna
            float4 _HF_CloudParams; // x escala
            float4 _HF_MoonDir, _HF_MoonColor, _HF_MoonHalo;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i), b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1)), d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 5; k++) { s += a * Noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return s;
            }

            // Estrellas en una rejilla sobre la esfera; las brillantes llevan destello en cruz.
            float Stars(float3 d, float density, float scale, float flare)
            {
                float3 sp = d * scale;
                float3 cell = floor(sp);
                float r = Hash31(cell);
                if (r < 1.0 - density) return 0.0;
                float3 local = frac(sp) - 0.5;
                float3 t1 = normalize(cross(d, float3(0.0, 1.0, 0.001)));
                float3 t2 = cross(d, t1);
                float2 q = float2(dot(local, t1), dot(local, t2));
                float core = exp(-length(q) * (flare > 0.0 ? 22.0 : 40.0));
                float cross4 = flare * (exp(-abs(q.x) * 70.0) * exp(-abs(q.y) * 7.0) + exp(-abs(q.y) * 70.0) * exp(-abs(q.x) * 7.0));
                float twinkle = 0.55 + 0.45 * sin(_Time.y * (1.5 + r * 4.0) + r * 60.0);
                return (core + cross4) * twinkle;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;
                float3 moonDir = normalize(_HF_MoonDir.xyz);
                float m = dot(d, moonDir);
                float t = _Time.y * _HF_SkyParams.z;

                // Degradado: horizonte (= niebla) → franja media índigo → cénit profundo.
                float3 col = lerp(_HF_SkyHorizon.rgb, _HF_SkyMid.rgb, smoothstep(0.0, 0.28, h));
                col = lerp(col, _HF_SkyZenith.rgb, smoothstep(0.25, 0.85, h));

                // Nebulosa: banda inclinada con estructura de ruido.
                float3 nAxis = normalize(float3(0.35, 0.3, -0.88));
                float band = exp(-pow(dot(d, nAxis), 2.0) * 9.0);
                float2 nuv = float2(atan2(d.x, d.z) * 1.6, d.y * 3.0);
                float neb = band * smoothstep(0.38, 0.78, Fbm(nuv * 1.7 + 3.1));
                col += _HF_Nebula.rgb * neb * _HF_Nebula.a * 2.2 * smoothstep(0.02, 0.25, h);

                // Estrellas finas y algunas grandes con destello.
                float starMask = smoothstep(0.04, 0.25, h);
                float stars = Stars(d, 0.03 * _HF_SkyParams.y, 210.0, 0.0) + Stars(d, 0.01 * _HF_SkyParams.y, 55.0, 1.0) * 1.4;
                float3 starCol = float3(0.78, 0.8, 0.96) * stars * starMask;

                // Nubes en remolino: proyección plana sobre la cúpula con deformación de dominio.
                float2 uv = d.xz / (h + 0.18) * _HF_CloudParams.x;
                float2 warp = float2(Fbm(uv * 0.8 + t * 0.5), Fbm(uv * 0.8 + 5.2 - t * 0.3));
                float n = Fbm(uv + warp * 1.6 + t);
                float cover = _HF_SkyParams.x;
                float dens = smoothstep(cover, cover + 0.14, n) * smoothstep(-0.02, 0.16, h);
                float inner = Fbm(uv * 1.3 + warp * 2.0 + 7.7 + t);
                float3 cloud = lerp(_HF_CloudShadow.rgb, _HF_CloudColor.rgb, smoothstep(0.45, 0.8, inner));
                cloud = lerp(cloud, _HF_Cobalt.rgb, smoothstep(0.55, 0.85, Fbm(uv * 0.6 - warp + 2.4)) * 0.6);
                // Borde lavanda solo en la orilla de cada nube, más vivo hacia la luna.
                float edge = smoothstep(0.0, 0.3, dens) * (1.0 - smoothstep(0.3, 0.85, dens));
                float towardMoon = pow(saturate(m * 0.5 + 0.5), 4.0);
                cloud += _HF_CloudRim.rgb * edge * (0.12 + 0.75 * towardMoon);

                col += starCol * (1.0 - dens);
                col = lerp(col, cloud, dens * 0.92);

                // Luna: disco con cráteres y halo doble; las nubes la velan.
                float size = _HF_SkyParams.w;
                float disc = smoothstep(1.0 - size, 1.0 - size * 0.9, m);
                float3 t1 = normalize(cross(moonDir, float3(0.0, 1.0, 0.001)));
                float3 t2 = cross(moonDir, t1);
                float2 mq = float2(dot(d, t1), dot(d, t2)) / sqrt(2.0 * size);
                float crater = Fbm(mq * 3.5 + 1.3);
                float3 moonCol = _HF_MoonColor.rgb * (0.7 + 0.55 * crater);
                col = lerp(col, moonCol, disc * (1.0 - dens * 0.35));
                float off = 1.0 - m;
                float halo = exp(-off / (size * 1.6)) * 0.55 + exp(-off / (size * 14.0)) * 0.3;
                col += _HF_MoonHalo.rgb * halo * (1.0 - disc) * (1.0 - dens * 0.4);

                // Bajo el horizonte: suelo oscuro.
                col = lerp(col, _HF_SkyGround.rgb, smoothstep(0.0, -0.12, h));
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
