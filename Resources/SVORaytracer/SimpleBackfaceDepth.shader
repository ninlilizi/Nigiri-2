// Upgrade NOTE: replaced 'mul(UNITY_MATRIX_MVP,*)' with 'UnityObjectToClipPos(*)'

// Upgrade NOTE: replaced 'mul(UNITY_MATRIX_MVP,*)' with 'UnityObjectToClipPos(*)'

//  Copyright (c) 2015, Ben Hopkins (kode80)
//  All rights reserved.
//  
//  Redistribution and use in source and binary forms, with or without modification, 
//  are permitted provided that the following conditions are met:
//  
//  1. Redistributions of source code must retain the above copyright notice, 
//     this list of conditions and the following disclaimer.
//  
//  2. Redistributions in binary form must reproduce the above copyright notice, 
//     this list of conditions and the following disclaimer in the documentation 
//     and/or other materials provided with the distribution.
//  
//  THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY 
//  EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF 
//  MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL 
//  THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, 
//  SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT 
//  OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) 
//  HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT 
//  (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, 
//  EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.


Shader "Hidden/SimpleBackfaceDepth" 
{
    SubShader 
    {



        Pass 
        {
            Tags { "RenderType"="Opaque" }
            //Cull back
            
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct v2f {
                float4 position : POSITION;
                float linearDepth : TEXCOORD0;
                float3  normal : TEXCOORD1;
                float3  worldPos : TEXCOORD3;
                float2 depth : TEXCOORD2;


            };
            
            v2f vert( appdata_base v) 
            {
                v2f output;
                output.position = UnityObjectToClipPos(v.vertex);
                output.linearDepth = COMPUTE_DEPTH_01;
                output.worldPos = mul (unity_ObjectToWorld, v.vertex);

                // UNITY_TRANSFER_DEPTH(output.depth);

                output.normal = UnityObjectToWorldNormal(v.normal);
                //UNITY_TRANSFER_DEPTH(output.depth);

                return output;
            }
            
            float4 frag( v2f input) : COLOR 
            {
                //UNITY_OUTPUT_DEPTH(input.depth);

                //float depth = pow(input.position.z,1);
                //return float4((depth).xxx,1);
                return float4(input.worldPos.rgb,input.depth.x);
                //float4(input.position.xyz,1);
            }

            ENDCG
        }


        // Pass 
        // {
            //     Tags { "RenderType"="Opaque" }
            //     //Cull back
            
            //     CGPROGRAM

            //     #pragma vertex vert
            //     #pragma fragment frag
            //     #include "UnityCG.cginc"

            //     struct v2f {
                //         float4 position : POSITION;
                //         float linearDepth : TEXCOORD0;
                //         float3  normal : TEXCOORD1;
                //         float3  worldPos : TEXCOORD3;
                //         float2 depth : TEXCOORD2;
            //     };
            
            //     v2f vert( appdata_base v) 
            //     {
                //         v2f output;
                //         output.position = UnityObjectToClipPos(v.vertex);
                //         output.linearDepth = COMPUTE_DEPTH_01;
                //         output.worldPos = mul (unity_ObjectToWorld, v.vertex);

                //         // UNITY_TRANSFER_DEPTH(output.depth);

                //         output.normal = UnityObjectToWorldNormal(v.normal);
                //         //UNITY_TRANSFER_DEPTH(output.depth);

                //         return output;
            //     }
            
            //     float4 frag( v2f input) : COLOR 
            //     {

                //         return float4(input.normal.rgb,input.depth.x);
            //     }

            //     ENDCG
        // }
        
    }
}