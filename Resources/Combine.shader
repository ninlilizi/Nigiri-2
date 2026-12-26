Shader "Hidden/Combine_Alt"
{
    Properties
    {
        _MainTex("", 2D) = "white" {}
    }
    CGINCLUDE

    #include "UnityCG.cginc"
    sampler2D _CameraReflectionsTexture,_CameraGBufferTexture0, _SceneColor_RT, _BlurredGI, _BlurredReflections;
    sampler2D _MainTex;
    half4 _MainTex_ST;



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

    v2f vert (appdata v)
    {
        v2f o;
        o.vertex = UnityObjectToClipPos(v.vertex);
        o.uv = v.uv;
        return o;
    }

    half3 Combine_IndirectDiffuse(v2f i) : SV_Target {

        half2 UV = i.uv.xy;
        half3 BaseColor = tex2D(_CameraGBufferTexture0, UV);
        half3 SceneColor = tex2D(_MainTex, UV);
        half3 ReflectionColor = tex2D(_CameraReflectionsTexture, UV);
        half3 DeferredLighting = SceneColor - ReflectionColor;
        half3 DirectIrradiance = DeferredLighting / BaseColor;
        half3 IndirectIrradiance = tex2D(_BlurredGI, UV);
        half3 IndirectReflections = tex2D(_BlurredReflections, UV);
        return SceneColor;
        return (IndirectIrradiance * BaseColor) + DeferredLighting + ReflectionColor+IndirectReflections;
    }




    ENDCG

    SubShader
    {
        ZTest Always 
        ZWrite Off
        Cull Front

        Pass 
        {
            Name"Pass_CombineIndirectDiffuse"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment Combine_IndirectDiffuse
            ENDCG
        }

        

    }
}
