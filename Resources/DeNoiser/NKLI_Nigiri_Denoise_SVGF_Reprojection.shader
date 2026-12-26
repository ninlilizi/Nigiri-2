
/**********************************************************************************************************************
# Copyright (c) 2018, NVIDIA CORPORATION. All rights reserved.
#
# Redistribution and use in source and binary forms, with or without modification, are permitted provided that the
# following conditions are met:
#  * Redistributions of code must retain the copyright notice, this list of conditions and the following disclaimer.
#  * Neither the name of NVIDIA CORPORATION nor the names of its contributors may be used to endorse or promote products
#    derived from this software without specific prior written permission.
#
# THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS ``AS IS'' AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
# LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED.  IN NO EVENT
# SHALL THE COPYRIGHT OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR
# CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA,
# OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT
# LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF
# ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
**********************************************************************************************************************/

Shader "Hidden/NKLI_Nigiri_DeNoise_SVGF_Reprojection"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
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
            #pragma fragmentoption ARB_precision_hint_fastest 

            #include "UnityCG.cginc"
            #include "NKLI_Nigiri_Denoise_SVGF_Common.cginc"
            #include "NKLI_Nigiri_Denoise_SVGF_PackNormal.cginc"
            #include "NKLI_Nigiri_Denoise_SVGF_EdgeStoppingFunctions.cginc"

            struct appdata
            {
                half4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                half4 vertex : SV_POSITION;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            cbuffer PerImageCB : register(b0)
            {
                Texture2D   _CameraMotionVectorsTexture;
                Texture2D   gDirect;
                Texture2D   gIndirect;
                Texture2D   gPrevDirect;
                Texture2D   gPrevIndirect;
                Texture2D   gPrevMoments;
                //Texture2D   gAlbedo;
                Texture2D   _CameraDepthNormalsTexture; // depth
                Texture2D   gPrevLinearZ; // prev depth

                Texture2D   gHistoryLength;

                float       gAlpha; // What does this do?
                float       gMomentsAlpha; // What does this do?
                //bool        gPerformDemodulation;
            };

            half3 demodulate(half3 x, half3 albedo)
            {
                return x / max(albedo, half3(0.001, 0.001, 0.001));
            }

            void loadDirectIndirect(int2 fragCoord, out half3 direct, out half3 indirect)
            {
                //half3 albedo = gAlbedo[fragCoord].rgb;
                half3 d = gDirect[fragCoord].rgb;
                half3 i = gIndirect[fragCoord].rgb;

                //direct   = gPerformDemodulation ? demodulate(d, albedo) : d;
                //indirect = gPerformDemodulation ? demodulate(i, albedo) : i;
                direct = d;
                indirect = i;
            }

            bool isReprjValid(int2 coord, float Z, float Zprev, float fwidthZ, half3 normal, half3 normalPrev, float fwidthNormal)
            {
                const int2 imageDim = getTextureDims(gDirect, 0);
                // check whether reprojected pixel is inside of the screen
                if (any(lessThan(coord, int2(1, 1))) || any(greaterThan(coord, imageDim - int2(1, 1)))) return false;
                // check if deviation of depths is acceptable
                if (abs(Zprev - Z) / (fwidthZ + 1e-4) > 2.0) return false;
                // check normals for compatibility
                if (distance(normal, normalPrev) / (fwidthNormal + 1e-2) > 16.0) return false;

                return true;
            }

            bool loadPrevData(float2 fragCoord, out half4 prevDirect, out half4 prevIndirect, out half4 prevMoments, out float historyLength)
            {
                const int2 ipos = fragCoord;
                const float2 imageDim = float2(getTextureDims(gDirect, 0));

                // xy = motion, z = length(fwidth(pos)), w = length(fwidth(normal))
                half4 motion = _CameraMotionVectorsTexture[ipos];

                // +0.5 to account for texel center offset
                const int2 iposPrev = int2(float2(ipos)+motion.xy * imageDim + float2(0.5, 0.5));

                // stores: Z, fwidth(z), z_prev

                // Correct depth sampling
                half4 nd = _CameraDepthNormalsTexture.Load(int3(ipos, 0));
                half4 depth = half4(nd.y, nd.z, 0, 0);

                half3 normal = octToDir(asuint(depth.w));

                prevDirect = half4(0, 0, 0, 0);
                prevIndirect = half4(0, 0, 0, 0);
                prevMoments = half4(0, 0, 0, 0);

                bool v[4];
                const float2 posPrev = floor(fragCoord.xy) + motion.xy * imageDim;
                int2 offset[4] = { int2(0, 0), int2(1, 0), int2(0, 1), int2(1, 1) };

                // check for all 4 taps of the bilinear filter for validity
                bool valid = false;
                for (int sampleIdx = 0; sampleIdx < 4; sampleIdx++)
                {
                    int2 loc = int2(posPrev)+offset[sampleIdx];
                    half4 depthPrev = gPrevLinearZ[loc];
                    half3 normalPrev = octToDir(asuint(depthPrev.w));

                    v[sampleIdx] = isReprjValid(iposPrev, depth.z, depthPrev.x, depth.y, normal, normalPrev, motion.w);

                    valid = valid || v[sampleIdx];
                }

                if (valid)
                {
                    float sumw = 0;
                    float x = frac(posPrev.x);
                    float y = frac(posPrev.y);

                    // bilinear weights
                    float w[4] = { (1 - x) * (1 - y),
                                        x * (1 - y),
                                   (1 - x) * y,
                                        x * y };

                    prevDirect = half4(0, 0, 0, 0);
                    prevIndirect = half4(0, 0, 0, 0);
                    prevMoments = half4(0, 0, 0, 0);

                    // perform the actual bilinear interpolation
                    for (int sampleIdx = 0; sampleIdx < 4; sampleIdx++)
                    {
                        int2 loc = int2(posPrev)+offset[sampleIdx];
                        if (v[sampleIdx])
                        {
                            prevDirect += w[sampleIdx] * gPrevDirect[loc];
                            prevIndirect += w[sampleIdx] * gPrevIndirect[loc];
                            prevMoments += w[sampleIdx] * gPrevMoments[loc];
                            sumw += w[sampleIdx];
                        }
                    }

                    // redistribute weights in case not all taps were used
                    valid = (sumw >= 0.01);
                    prevDirect = valid ? prevDirect / sumw : half4(0, 0, 0, 0);
                    prevIndirect = valid ? prevIndirect / sumw : half4(0, 0, 0, 0);
                    prevMoments = valid ? prevMoments / sumw : half4(0, 0, 0, 0);
                }
                if (!valid) // perform cross-bilateral filter in the hope to find some suitable samples somewhere
                {
                    float cnt = 0.0;

                    // this code performs a binary descision for each tap of the cross-bilateral filter
                    const int radius = 1;
                    for (int yy = -radius; yy <= radius; yy++)
                    {
                        for (int xx = -radius; xx <= radius; xx++)
                        {
                            int2 p = iposPrev + int2(xx, yy);
                            half4 depthFilter = gPrevLinearZ[p];
                            half3 normalFilter = octToDir(asuint(depthFilter.w));

                            if (isReprjValid(iposPrev, depth.z, depthFilter.x, depth.y, normal, normalFilter, motion.w))
                            {
                                prevDirect += gPrevDirect[p];
                                prevIndirect += gPrevIndirect[p];
                                prevMoments += gPrevMoments[p];
                                cnt += 1.0;
                            }
                        }
                    }
                    if (cnt > 0)
                    {
                        valid = true;
                        prevDirect /= cnt;
                        prevIndirect /= cnt;
                        prevMoments /= cnt;
                    }

                }

                if (valid)
                {
                    // crude, fixme
                    historyLength = gHistoryLength.Load(int3(iposPrev, 0)).r;
                }
                else
                {
                    prevDirect = half4(0, 0, 0, 0);
                    prevIndirect = half4(0, 0, 0, 0);
                    prevMoments = half4(0, 0, 0, 0);
                    historyLength = 0;
                }

                return valid;
            }

            // not used currently
            float computeVarianceScale(float numSamples, float loopLength, float alpha)
            {
                const float aa = (1.0 - alpha) * (1.0 - alpha);
                return (1.0 - pow(aa, min(loopLength, numSamples))) / (1.0 - aa);
            }

            struct PS_OUT
            {
                half4 OutDirect        : SV_TARGET0;
                half4 OutIndirect      : SV_TARGET1;
                half4 OutMoments       : SV_TARGET2;
                float OutHistoryLength  : SV_TARGET3;
            };

            PS_OUT frag(v2f i) : SV_Target
            {
                half4 fragCoord = i.vertex;

                const int2 ipos = fragCoord.xy;
                half3 direct, indirect;
                loadDirectIndirect(ipos, direct, indirect);
                float historyLength;
                half4 prevDirect, prevIndirect, prevMoments;
                bool success = loadPrevData(fragCoord.xy, prevDirect, prevIndirect, prevMoments, historyLength);
                historyLength = min(32.0f, success ? historyLength + 1.0f : 1.0f);

                // this adjusts the alpha for the case where insufficient history is available.
                // It boosts the temporal accumulation to give the samples equal weights in
                // the beginning.
                const float alpha = success ? max(gAlpha,        1.0 / historyLength) : 1.0;
                const float alphaMoments = success ? max(gMomentsAlpha, 1.0 / historyLength) : 1.0;

                // compute first two moments of luminance
                half4 moments;
                moments.r = Luminance(direct);
                moments.b = Luminance(indirect);
                moments.g = moments.r * moments.r;
                moments.a = moments.b * moments.b;

                // temporal integration of the moments
                moments = lerp(prevMoments, moments, alphaMoments);

                PS_OUT psOut;

                psOut.OutMoments = moments;
                psOut.OutHistoryLength = historyLength;

                float2 variance = max(float2(0,0), moments.ga - moments.rb * moments.rb);

                //variance *= computeVarianceScale(16, 16, alpha);

                // temporal integration of direct and indirect illumination
                psOut.OutDirect = lerp(prevDirect,   half4(direct,   0), alpha);
                psOut.OutIndirect = lerp(prevIndirect, half4(indirect, 0), alpha);

                // variance is propagated through the alpha channel
                psOut.OutDirect.a = variance.r;
                psOut.OutIndirect.a = variance.g;

                return psOut;
            }
            ENDCG
        }
    }
}
