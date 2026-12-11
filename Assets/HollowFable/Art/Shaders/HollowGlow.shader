// THE HOLLOW FABLE — destello aditivo suave (fuego, magia, faroles, grietas).
// Billboard: el quad siempre mira a cámara desde el origen del objeto; se apaga con la niebla.
Shader "HollowFable/Glow"
{
    Properties
    {
        _MainTex ("Degradado radial", 2D) = "white" {}
        _Color ("Color", Color) = (1, 0.6, 0.25, 1)
        _Intensity ("Intensidad", Range(0, 4)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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
            fixed4 _Color;
            float _Intensity;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float fade : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                float3 centerVS = UnityObjectToViewPos(float3(0, 0, 0));
                float2 scale = float2(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21));
                float3 posVS = centerVS + float3(v.vertex.xy * scale, 0);
                o.pos = mul(UNITY_MATRIX_P, float4(posVS, 1));
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                // Niebla lineal de RenderSettings (unity_FogParams.z = -1/(fin-inicio), w = fin/(fin-inicio)).
                float dist = length(posVS);
                o.fade = unity_FogParams.z != 0 ? saturate(dist * unity_FogParams.z + unity_FogParams.w) : 1;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed a = tex2D(_MainTex, i.uv).r;
                return fixed4(_Color.rgb * a * _Intensity * i.fade, 1);
            }
            ENDCG
        }
    }
}
