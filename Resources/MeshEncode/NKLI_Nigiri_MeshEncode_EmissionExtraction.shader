Shader "Hidden/NKLI_Nigiri_MeshEncode_EmissionExtraction"
{
    Properties
    {
        _EmissionColor("Color", Color) = (0,0,0)
    }
    SubShader
    {
        // No culling or depth
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 5.0

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float4 _EmissionColor;

            fixed4 frag(v2f i) : SV_Target
            {
                return float4(_EmissionColor.r, _EmissionColor.g, _EmissionColor.b, 0);
            }
            ENDCG
        }
    }
}
