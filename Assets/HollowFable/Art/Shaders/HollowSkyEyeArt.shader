// THE HOLLOW FABLE — ojo del cielo pintado: cuenca (párpados y esclerótica estrellada) y un iris aparte
// que se desplaza dentro de la abertura. El iris se recorta con la forma de la abertura para que nunca
// pise los párpados. SkyEyes orienta el quad hacia el jugador y pasa la mirada en _Look (UV de la cuenca).
Shader "HollowFable/SkyEyeArt"
{
    Properties
    {
        _MainTex ("Cuenca (RGBA)", 2D) = "white" {}
        _IrisTex ("Iris (RGBA)", 2D) = "white" {}
        _IrisSize ("Tamaño del iris (fracción de la cuenca)", Float) = 0.394
        _Look ("Desplazamiento del iris (UV)", Vector) = (0, 0, 0, 0)
        _Opening ("Abertura: semiancho, semialto, pendiente", Vector) = (0.395, 0.2, 1.9, 0)
        _Brightness ("Brillo", Float) = 1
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

            sampler2D _MainTex, _IrisTex;
            float _IrisSize, _Brightness;
            float4 _Look, _Opening;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 socket = tex2D(_MainTex, i.uv);
                float2 d = i.uv - 0.5;
                // Abertura facetada: más alta en el centro, en cuña hacia los lagrimales.
                float h = _Opening.y * saturate((1 - abs(d.x) / _Opening.x) * _Opening.z);
                float edge = fwidth(d.y) * 1.5;
                float inside = smoothstep(h, h - edge, abs(d.y)) * step(abs(d.x), _Opening.x);

                float2 iuv = (i.uv - 0.5 - _Look.xy) / _IrisSize + 0.5;
                fixed4 iris = tex2D(_IrisTex, iuv);
                iris.a *= inside * step(0, iuv.x) * step(iuv.x, 1) * step(0, iuv.y) * step(iuv.y, 1);

                fixed3 col = lerp(socket.rgb, iris.rgb, iris.a);
                float a = max(socket.a, iris.a);
                return fixed4(col * _Brightness, a);
            }
            ENDCG
        }
    }
}
