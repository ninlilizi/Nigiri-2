Shader "Hidden/UpScaler"
{
    Properties
    {
        _MainTex("", 2D) = "white" {}
    }

    CGINCLUDE

    #include "UnityCG.cginc"

    sampler2D _MainTex;
    half4 _MainTex_ST;
    float4 _MainTex_TexelSize;

    sampler2D_float _CameraDepthTexture;
    sampler2D_float _CameraDepthNormalsTexture;
    half4 _CameraDepthTexture_ST;
    float4 _CameraDepthTexture_TexelSize;

    sampler2D_half _CameraMotionVectorsTexture;
    float4 _CameraMotionVectorsTexture_TexelSize;

    half4 _CameraMotionVectorsTexture_ST;
    int SubSampling;

    half4  _ScreenSize;


    struct v2f
    {
        float4 pos : SV_POSITION;
        float4 uv : TEXCOORD0;	
        
        #if UNITY_UV_STARTS_AT_TOP
            half4 uv2 : TEXCOORD1;
        #endif
    };
    
    v2f vert(appdata_img v)
    {
        v2f o;
        
        o.pos = UnityObjectToClipPos (v.vertex);
        o.uv = float4(v.texcoord.xy, 1, 1);		
        
        #if UNITY_UV_STARTS_AT_TOP
            o.uv2 = float4(v.texcoord.xy, 1, 1);				
            if (_MainTex_TexelSize.y < 0.0)
            o.uv.y = 1.0 - o.uv.y;
        #endif
        
        return o; 
    }



    float GetDepthTexture(float2 coord)
    {
        // #if defined(UNITY_REVERSED_Z)
        //     return 1.0 - tex2Dlod(_CameraDepthTexture, float4(coord.x, coord.y, 0.0, 0.0)).x;
        // #else
        return tex2Dlod(_CameraDepthTexture, float4(coord.x, coord.y, 0.0, 0.0)).x;
        //  #endif
    }

    float LinearizeDepth(float z)
    {
        float isOrtho = unity_OrthoParams.w;
        float isPers = 1.0 - unity_OrthoParams.w;
        z *= _ZBufferParams.x;
        return (1.0 - isOrtho * z) / (isPers * z + _ZBufferParams.y);
    }

    //---//---//----//----//-------//----//----//----//-----//----//-----//----//----BilateralBlur//---//---//----//----//-------//----//----//----//-----//----//-----//----//----
    void GetAo_Depth(sampler2D _SourceTexture, float2 uv, inout float4 AO_RO, inout float AO_Depth)
    {
        float newdepth = GetDepthTexture(uv);
        float4 SourceColor = tex2Dlod(_SourceTexture, float4(uv, 0.0, 0.0));
        AO_RO = SourceColor;
        //AO_RO.a = newdepth;
        AO_Depth = 
        //SourceColor.a;
        (newdepth);
    }

    float CrossBilateralWeight(float BLUR_RADIUS, float r, float Depth, float originDepth) 
    {
        const float BlurSigma = BLUR_RADIUS * 0.5;
        const float BlurFalloff = 1.0 / (2.0 * BlurSigma * BlurSigma);

        float dz = (originDepth - Depth) * _ProjectionParams.z * 0.25;
        return exp2(-r * r * BlurFalloff - dz * dz);
    }

    void ProcessSample(float4 AO_RO_Depth, float BLUR_RADIUS, float r, float originDepth, inout float4 totalAO_RO, inout float totalWeight)
    {
        float weight = CrossBilateralWeight(BLUR_RADIUS, r, originDepth, AO_RO_Depth.w);
        totalWeight += weight;
        totalAO_RO += weight * AO_RO_Depth;
    }


    void ProcessRadius(sampler2D _SourceTexture, float2 uv0, float2 deltaUV, float BLUR_RADIUS, float originDepth, inout float4 totalAO_RO, inout float totalWeight)
    {
        float r = 1.0;
        float z = 0.0;
        float2 uv = 0.0;
        float4 AO_RO = 0.0;

        UNITY_UNROLL
        for (; r <= BLUR_RADIUS / 2.0; r += 1.0) {
            uv = uv0 + r * deltaUV;
            GetAo_Depth(_SourceTexture, uv, AO_RO, z);
            ProcessSample(float4(AO_RO.rgb, z), BLUR_RADIUS, r, originDepth, totalAO_RO, totalWeight);
        }

        UNITY_UNROLL
        for (; r <= BLUR_RADIUS; r += 2.0) {
            uv = uv0 + (r + 0.5) * deltaUV;
            GetAo_Depth(_SourceTexture, uv, AO_RO, z);
            ProcessSample(float4(AO_RO.rgb, z), BLUR_RADIUS, r, originDepth, totalAO_RO, totalWeight);
        }
        
    }

    float4 BilateralBlur(float BLUR_RADIUS, float2 uv0, float2 deltaUV, sampler2D _SourceTexture)
    {
        float totalWeight = 1.0;
        float Depth = 0.0;
        float4 totalAOR = 0.0;
        GetAo_Depth(_SourceTexture, uv0, totalAOR, Depth);
        
        ProcessRadius(_SourceTexture, uv0, -deltaUV, BLUR_RADIUS, Depth, totalAOR, totalWeight);
        ProcessRadius(_SourceTexture, uv0, deltaUV, BLUR_RADIUS, Depth, totalAOR, totalWeight);
        
        totalAOR /= totalWeight;
        return float4(totalAOR.rgb, totalAOR.a);
    }

    float _BlurRadius;
    ////////////////////////////////-----Bilatral Sampler-----------------------------------------------------------------------------
    float4 Bilateralfilter_X(v2f_img i) : SV_Target
    {
        half2 UV = i.uv.xy;
        const float Radius = min(_BlurRadius*2,24);
        half4 colorm = tex2D(_MainTex, UV);
        float offSet = 0.0;
        //if(colorm.a<0.01)
        offSet=1.0;
        //  offSet*=SubSampling;
        half4 blurred = BilateralBlur( Radius, UV, half2((offSet) / (_ScreenSize.x), 0), _MainTex );
        
        
        return float4(blurred.rgb,colorm.a) ;
    }

    float4 Bilateralfilter_Y(v2f_img i) : SV_Target
    {
        half2 UV = i.uv.xy;
        const float Radius =min(_BlurRadius,24);;
        half4 colorm = tex2D(_MainTex, UV);
        float offSet = 0.0;
        // if(colorm.a<0.01)
        offSet=1.0;
        // offSet*=SubSampling;

        half4 blurred = BilateralBlur( Radius, UV, half2(0,(offSet)/(_ScreenSize.y)), _MainTex );;
        
        return float4(blurred.rgb, colorm.a);

        
    }



    #define PI 3.147159265
    float4x4 ProjectionMatrixInverse;


    float4 GetViewSpacePosition(float2 coord)
    {
        float depth = GetDepthTexture(coord);

        float4 viewPosition = mul(ProjectionMatrixInverse, float4(coord.x * 2.0 - 1.0, coord.y * 2.0 - 1.0, 2.0 * depth - 1.0, 1.0));
        viewPosition /= viewPosition.w;

        return viewPosition;
    }


    ENDCG
    SubShader
    {
        ZTest Off
        Cull Off
        ZWrite Off
        Fog { Mode off }
        
        Pass //0 Bilateral upsample
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            sampler2D CurrentDepth;
            sampler2D CurrentNormal;
            
            float4 frag(v2f input) : COLOR0
            {
                //  float newdepth = GetDepthTexture(uv);

                float4 blurred = tex2Dlod(_MainTex, float4(input.uv.xy,0.0,0.0));
                // float4(0.0, 0.0, 0.0, 0.0);
                float4 blurredDumb = float4(0.0, 0.0, 0.0, 0.0);
                float validWeights = 0.0;
                float depth = LinearEyeDepth(tex2Dlod(_CameraDepthTexture, float4(input.uv.xy,0.0,0.0 )));
                half3 normal = DecodeViewNormalStereo(tex2D(_CameraDepthNormalsTexture, input.uv.xy));
                float thresh = 0.28;
                float3 viewPosition = GetViewSpacePosition(input.uv.xy).xyz;
                float3 viewVector = normalize(viewPosition);
                
                float NdotV = 1.0 / (saturate(dot(-viewVector, normal.xyz)) + 0.1);
                thresh *= 1.0 + NdotV * 2.0;
                
                
                float pixelMultiplier = ((float)SubSampling / 2.0) * (1.0 / _ScreenParams.xy);
                
                float4 uv00 = float4(input.uv + float2(-1.0, 0.0) * pixelMultiplier, 0, 0);
                float4 uv10 = float4(input.uv + float2(1.0, 0.0) * pixelMultiplier, 0, 0);
                float4 uv11 = float4(input.uv + float2(0.0, 1.0) *pixelMultiplier, 0, 0);
                float4 uv01 = float4(input.uv + float2(0.0, -1.0) * pixelMultiplier, 0, 0);
                //subSample*=(float)SubSampling;
                float offSet = 1.0;//*SubSampling;
                float4 sample00 = tex2Dlod(_MainTex,uv00);
                float4 sample10 = tex2Dlod(_MainTex, uv10);
                float4 sample11 = tex2Dlod(_MainTex, uv11);
                float4 sample01 = tex2Dlod(_MainTex, uv01);
                
                float4 depthSamples = float4(0,0,0,0);
                depthSamples.x = LinearEyeDepth(tex2Dlod(CurrentDepth, uv00));
                depthSamples.y = LinearEyeDepth(tex2Dlod(CurrentDepth,uv10));
                depthSamples.z = LinearEyeDepth(tex2Dlod(CurrentDepth,uv11));
                depthSamples.w = LinearEyeDepth(tex2Dlod(CurrentDepth,uv01));
                
                half3 normal00 = DecodeViewNormalStereo(tex2D(CurrentNormal,uv00));
                half3 normal10 = DecodeViewNormalStereo(tex2D(CurrentNormal,uv10));
                half3 normal11 = DecodeViewNormalStereo(tex2D(CurrentNormal, uv11));
                half3 normal01 = DecodeViewNormalStereo(tex2D(CurrentNormal, uv01));
                
                float4 depthWeights = saturate(1.0 - abs(depthSamples - depth.xxxx) / thresh);
                float dotWeight = 2.0;
                float4 normalWeights = float4(0,0,0,0);
                normalWeights.x = pow(saturate(dot(normal00, normal)), dotWeight);
                normalWeights.y = pow(saturate(dot(normal10, normal)), dotWeight);
                normalWeights.z = pow(saturate(dot(normal11, normal)), dotWeight);
                normalWeights.w = pow(saturate(dot(normal01, normal)), dotWeight);
                
                float4 weights = depthWeights* normalWeights;
                
                float weightSum = dot(weights, float4(1.0, 1.0, 1.0, 1.0));				
                
                if (weightSum < 0.01)
                {
                    weightSum = 4.0;
                    weights = (1.0).xxxx;
                }
                
                
                weights /= weightSum;
                
                float2 fractCoord = frac(input.uv.xy * (1/pixelMultiplier) * 1.0);
                
                float4 filteredX0 = lerp(sample00 * weights.x, sample10 * weights.y, fractCoord.x);
                float4 filteredX1 = lerp(sample01 * weights.w, sample11 * weights.z, fractCoord.x);
                
                float4 filtered = lerp(filteredX0, filteredX1, fractCoord.y);
                
                filtered*=4.0;
                filtered.a = blurred.a;
                return blurred;
                //max(blurred,filtered);
                
                // filtered *= 4.0;                
                // float bw = Luminance(weights)*6.0;
                // float test = blurred.a*(bw.x);
                // float4 maxrgb =  lerp(filtered, blurred, (saturate(bw)).xxxx);
                // filtered =float4( filtered.rgb, filtered.a);
                
                // return filtered;
            }		
            ENDCG
        }
        //1
        Pass 
        {
            Name"Pass_Bilateralfilter_X"
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Bilateralfilter_X
            ENDCG
        } 
        //2

        Pass 
        {
            Name"Pass_Bilateralfilter_Y"
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Bilateralfilter_Y
            ENDCG
        } 

        Pass //3 Get camera depth texture
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            float4 frag(v2f input) : COLOR0
            {
                float2 coord = input.uv.xy;
                float4 tex = tex2D(_CameraDepthTexture, coord);				
                return tex;
            }	
            
            ENDCG
        }
        
        Pass //4 Get camera normals texture
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            
            float4 frag(v2f input) : COLOR0
            {
                float2 coord = input.uv.xy;
                float4 tex = tex2D(_CameraDepthNormalsTexture, coord);				
                return tex;
            }	
            
            ENDCG
        }	
        


    }
    Fallback off
}
