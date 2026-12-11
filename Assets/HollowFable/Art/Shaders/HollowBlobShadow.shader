// Sombra circular suave bajo los personajes (estilo N64, sin shadow maps). Se desvanece con la niebla.
Shader "HollowFable/BlobShadow"
{
    Properties
    {
        _Strength ("Intensidad", Range(0,1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "IgnoreProjector"="True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Strength;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(world);
                o.uv = v.uv;
                float d = distance(world, _WorldSpaceCameraPos.xyz);
                // Niebla lineal de RenderSettings: 0 sin niebla, 1 niebla total.
                o.fog = unity_FogParams.z != 0 ? 1 - saturate(d * unity_FogParams.z + unity_FogParams.w) : 0;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float r = length(i.uv * 2 - 1);
                float a = saturate(1 - r);
                a = smoothstep(0, 0.85, a); // borde suave
                return float4(0, 0, 0, a * _Strength * (1 - i.fog));
            }
            ENDCG
        }
    }
    Fallback Off
}
