// THE HOLLOW FABLE — partícula aditiva suave (chispas, brasas, llamas, polvo mágico).
// Color por vértice (el ParticleSystem lo anima), textura en escala de grises y fundido con la niebla.
Shader "HollowFable/Particle"
{
    Properties
    {
        _MainTex ("Forma", 2D) = "white" {}
        _Intensity ("Intensidad", Range(0, 4)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Intensity;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float fade : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                float dist = length(UnityObjectToViewPos(v.vertex.xyz));
                o.fade = unity_FogParams.z != 0 ? saturate(dist * unity_FogParams.z + unity_FogParams.w) : 1;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed a = tex2D(_MainTex, i.uv).r * i.color.a;
                return fixed4(i.color.rgb * a * _Intensity * i.fade, 1);
            }
            ENDCG
        }
    }
}
