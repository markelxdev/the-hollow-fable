// Sombra circular escalonada (3 niveles) estilo N64. Se desvanece con la niebla.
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
            float4 _HF_FogParams;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(world);
                o.uv = v.uv;
                float d = distance(world, _WorldSpaceCameraPos.xyz);
                float range = _HF_FogParams.y - _HF_FogParams.x;
                o.fog = range > 0.001 ? saturate((d - _HF_FogParams.x) / range) : 0;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float r = length(i.uv * 2 - 1);
                float a = saturate(1 - r);
                a = floor(a * 3 + 0.999) / 3; // escalonado
                return float4(0, 0, 0, a * _Strength * (1 - i.fog));
            }
            ENDCG
        }
    }
    Fallback Off
}
