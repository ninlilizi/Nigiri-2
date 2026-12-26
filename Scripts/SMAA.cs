
/// <summary>
/// NKLI     : Nigiri - Post Processing - SMAA T2X
/// Copyright: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

// Note: This module is a framework around the differentially licensed shader as detailed below

/*
 * Copyright (c) 2015 Thomas Hourdel
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 * 
 *    1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would be
 *    appreciated but is not required.
 * 
 *    2. Altered source versions must be plainly marked as such, and must not be
 *    misrepresented as being the original software.
 * 
 *    3. This notice may not be removed or altered from any source
 *    distribution.
 */


using System;
using UnityEngine;

namespace NKLI.Nigiri
{
    [Serializable]
    public class SMAA_Settings
    {
        [SerializeField]
        public bool render = true;

        [SerializeField]
        public bool temporalBlending = true;

        [SerializeField]
        public DebugPass debugPass = DebugPass.Off;

        public enum DebugPass
        {
            /// <summary>
            /// Standard rendering, no debug pass is shown.
            /// </summary>
            Off,

            /// <summary>
            /// Shows the detected edges.
            /// </summary>
            Edges,

            /// <summary>
            /// Shows the computed blend weights.
            /// </summary>
            Weights
        }

        [SerializeField]
        public EdgeDetectionMethod DetectionMethod = EdgeDetectionMethod.Color;

        public enum EdgeDetectionMethod
        {
            /// <summary>
            /// Luma edge detection is usually more expensive than depth edge detection, but catches visible edges that
            /// depth edge detection can miss.
            /// </summary>
            Luma = 1,

            /// <summary>
            /// Color edge detection is usually the most expensive one but catches chroma-only edges.
            /// </summary>
            Color = 2,

            /// <summary>
            /// Depth edge detection is usually the fastest but it may miss some edges.
            /// </summary>
            //Depth = 3
        }
    }

    public class SMAA : ScriptableObject, IDisposable
    {
        // Read-only properties
        public static SMAA Handle { get; private set; }
        public static SMAA_Settings Handle_Settings { get; private set; }
        public long VRAM_Usage { get; private set; } // VRAM usage

        // Camera
        Camera localCam;

        // Render textures
        public RenderTexture RenderTexture_Output;
        public RenderTexture Intermediary;
        public RenderTexture Edges;
        public RenderTexture BlendWeights;
        public RenderTexture prevSMAA;

        // LUT textures
        public Texture2D AreaTex;
        public Texture2D SearchTex;

        // Shader
        private Shader Shader_SMAA;

        // Material
        private Material Material_SMAA;

        private int reprojectionIndexSMAA = 0;

        private int cachedWidth = 0;
        private int cachedHeight = 0;
        private RenderTextureFormat cachedRenderTextureFormat;

        /// <summary>
        /// Call this after instantiation to initialize the object
        /// </summary>
        /// <param name="width"></param>
        /// <param name="height"></param>
        public void Create(Camera cam, SMAA_Settings SMAA_Settings)
        {
            // Assign local properties
            Handle = this;
            Handle_Settings = SMAA_Settings;

            localCam = cam;

            // We need motion vectors
            cam.depthTextureMode |= DepthTextureMode.MotionVectors | DepthTextureMode.DepthNormals | DepthTextureMode.Depth;

            // Load shader
            Shader_SMAA = Shader.Find("Hidden/NKLI_Nigiri_Post_SMAA");
            if (Shader_SMAA is null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_Post_SMAA'");

            // Material
            Material_SMAA = new Material(Shader_SMAA);

            // Load LUT textures
            AreaTex = (Texture2D)Resources.Load("Textures/SMAA_AreaTex");
            SearchTex = (Texture2D)Resources.Load("Textures/SMAA_SearchTex");

            if (AreaTex is null) Debug.LogError("[Nigiri] failed to load SMAA_AreaTex");
            if (SearchTex is null) Debug.LogError("[Nigiri] failed to load SMAA_SearchTex");

            // Set Textures
            Material_SMAA.SetTexture("_AreaTex", AreaTex);
            Material_SMAA.SetTexture("_SearchTex", SearchTex);

            // Reset values
            cachedWidth = 0;
            cachedHeight = 0;
            cachedRenderTextureFormat = RenderTextureFormat.RInt;
        }

        void CreateRenderTexture(ref RenderTexture source, RenderTextureFormat rtFormat)
        {
            if (source != null)
            {
                VRAM_Usage -= (long)source.width * source.height * bitValue(source);
                source.Release();
            }

            source = new RenderTexture(cachedWidth, cachedHeight, 0, rtFormat, RenderTextureReadWrite.Linear);
            VRAM_Usage += (long)source.width * source.height * bitValue(source);

            source.filterMode = FilterMode.Point;
            source.wrapMode = TextureWrapMode.Clamp;
        }

        public void PerformEdgeDetection(RenderTexture source)
        {
            int passEdgeDetection = 0;
            switch (Handle_Settings.DetectionMethod)
            {
                case SMAA_Settings.EdgeDetectionMethod.Luma:
                    passEdgeDetection = 1;
                    break;
                case SMAA_Settings.EdgeDetectionMethod.Color:
                    passEdgeDetection = 2;
                    break;
                    //case NKLI_Nigiri_Post_SMASST2X_Settings.EdgeDetectionMethod.Depth:
                    //    passEdgeDetection = 3;
                    //    break;
            }

            Material_SMAA.SetVector("_Metrics", new Vector4(1f / cachedWidth, 1f / cachedHeight, cachedWidth, cachedHeight));
            Material_SMAA.SetVector("_Params1", new Vector4(0.01f, 0.01f, 16, 8)); // (Threshold, DepthThreshold, MaxSearchSteps, MaxSearchStepsDiag)
            Material_SMAA.SetVector("_Params2", new Vector2(100, 2)); // (CornerRounding, LocalContrastAdaptationFactor)

            // Prediction
            Material_SMAA.SetVector("_Params3", new Vector3(0.001f, 1.0f, 1.0f)); // (Threshold, Scale, Strength)

            // Edge Detection
            Graphics.Blit(null, Edges, Material_SMAA, 0);
            Graphics.Blit(source, Edges, Material_SMAA, passEdgeDetection);

            // Blend Weights
            Graphics.Blit(null, BlendWeights, Material_SMAA, 0);
            Graphics.Blit(Edges, BlendWeights, Material_SMAA, 4);

            Material_SMAA.SetTexture("_BlendTex", BlendWeights);
        }

        public void Render(RenderTexture source)
        {
            if (cachedWidth != source.width || cachedHeight != source.height)// || cachedRenderTextureFormat != source.format)
            {
                cachedWidth = source.width;
                cachedHeight = source.height;
                cachedRenderTextureFormat = RenderTextureFormat.ARGBHalf;
                //cachedRenderTextureFormat = source.format;

                CreateRenderTexture(ref RenderTexture_Output, cachedRenderTextureFormat);
                CreateRenderTexture(ref Intermediary, cachedRenderTextureFormat);
                CreateRenderTexture(ref Edges, RenderTextureFormat.RGHalf);
                CreateRenderTexture(ref BlendWeights, RenderTextureFormat.RGHalf);
                CreateRenderTexture(ref prevSMAA, cachedRenderTextureFormat);

                RenderTexture_Output.name = "<Nigiri> SMAA Output";
                Intermediary.name = "<Nigiri> SMAA Intermediary";
                Edges.name = "<Nigiri> SMAA Edges";
                BlendWeights.name = "<Nigiri> SMAA BlendWeights";
                prevSMAA.name = "<Nigiri> SMAA prevSMAA";

                // Temporal component
                Material_SMAA.SetTexture("_prevSMAA", prevSMAA);
            }


            // Edge detection
            PerformEdgeDetection(source);

            /*if (Handle_Settings.temporalBlending)
            //{
                // Resolve Neighbours
                Graphics.Blit(source, Intermediary, Material_SMAA, 5);

                // Set matrix offsets for temporal
                switch (reprojectionIndexSMAA)
                {
                    case 0:
                        Material_SMAA.SetVector("_subSampleIndices", new Vector4(1, 1, 1, 0));
                        break;
                    case 1:
                        Material_SMAA.SetVector("_subSampleIndices", new Vector4(2, 2, 2, 0));
                        break;
                }


                // Resolve Temporal
                Graphics.Blit(Intermediary, RenderTexture_Output, Material_SMAA, 6);
                Graphics.Blit(RenderTexture_Output, prevSMAA);

                // Sub-pixel jitter
                reprojectionIndexSMAA = (reprojectionIndexSMAA + 1) % 2;
            }
            else
            {*/
                // Resolve Neighbours
                Graphics.Blit(source, RenderTexture_Output, Material_SMAA, 5);
            //}


            if (Handle_Settings.debugPass != SMAA_Settings.DebugPass.Off)
            {
                if (Handle_Settings.debugPass == SMAA_Settings.DebugPass.Edges)
                    Graphics.Blit(Edges, RenderTexture_Output);
                else
                    Graphics.Blit(BlendWeights, RenderTexture_Output);

            }


        }

        int bitValue(RenderTexture x)
        {

            int bit = 0;
            switch (x.format)
            {
                case RenderTextureFormat.ARGBHalf:
                    bit = 16 * 4;
                    break;
                case RenderTextureFormat.RFloat:
                    bit = 32;
                    break;
                case RenderTextureFormat.RHalf:
                    bit = 16;
                    break;
                case RenderTextureFormat.ARGB32:
                    bit = 8 * 4;
                    break;
                case RenderTextureFormat.RGHalf:
                    bit = 16 * 2;
                    break;
                case RenderTextureFormat.R8:
                    bit = 8;
                    break;
                default:
                    break;
            }
            if (bit == 0)
                Debug.Log(bit + " " + x.name + " bit Value is 0, resolve");
            return bit;
        }

        #region IDisposable + Unity Scripted Destruction support
        private bool disposedValue = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // Render texture
                    Helpers.DisposeTextureRef(ref RenderTexture_Output, false);
                    Helpers.DisposeTextureRef(ref Intermediary, false);
                    Helpers.DisposeTextureRef(ref Edges, false);
                    Helpers.DisposeTextureRef(ref BlendWeights, false);
                    Helpers.DisposeTextureRef(ref prevSMAA, false);
                }

                disposedValue = true;
            }
        }

        // This code added to correctly implement the disposable pattern.
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in Dispose(bool disposing) above.
            Dispose(true);
        }

        public void OnDestroy()
        {
            Dispose();
        }

        ~SMAA()
        {
            Dispose();
        }
        #endregion
    }
}