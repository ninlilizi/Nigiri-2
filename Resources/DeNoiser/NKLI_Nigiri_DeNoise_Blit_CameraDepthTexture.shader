Shader "Hidden/NKLI_Nigiri_DeNoise_Blit_CameraDepthTexture"
{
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
		float2 uv : TEXCOORD0;
		float4 vertex : SV_POSITION;
	};

	Texture2D _CameraDepthNormalsTexture;
	half4 _CameraDepthNormalsTexture_ST;
	half4 _MainTex_ST;

	int stereoEnabled;

	v2f vert(appdata v)
	{
			v2f o;
			o.vertex = UnityObjectToClipPos(v.vertex);
			o.uv = v.uv;

			if (stereoEnabled) o.uv.x *= 0.5;
			o.uv = UnityStereoTransformScreenSpaceTex(o.uv);
			return o;
	}

	fixed4 frag(v2f i) : SV_Target
	{
			float4 nd = _CameraDepthNormalsTexture.Load(int3(i.uv, 0));
			return float4(nd.y, nd.z, 0, 0);
	}
		ENDCG
	}
	}
}

