/// <summary>
/// NKLI     : Nigiri - RenderQualiy
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using UnityEngine;

namespace NKLI.Nigiri
{
    /// <summary>
    /// Holds all render quality settings.
    /// </summary>
    //[CreateAssetMenu(fileName = "QualitySetting", menuName = "NIGIRI/Quality Setting", order = 1)]
    [Serializable]
    public class RenderQuality
    {

        [Tooltip("Voxelize using Primary Camera")]

        public bool frameBufferVoxelization = true;


        [Tooltip("DEBUG ONLY : Saves a 3DTexture of current Voxels (SLOW)")]

        public bool saveTexture3D = false;

        [Tooltip("Anisotropic Mip Maps")]

        public bool anisoMip = false;
        [Tooltip("DEBUG ONLY : KEEP ON!!")]

        public bool temporalReprojection = true;

        [Tooltip("Blend Weighting")]

        [Range(0, 1)]

        public float temporalBlend = 0.5f;

        [Tooltip("Temporal Scale")]

        [Range(0, 1)]

        public float temporalScale = 0.5f;



        [Tooltip("Depth Weighting for Temporal Acummulated samples")]

        [Range(0, 100)]

        public float temporalReprojectionDepth = 10;



        [Tooltip("Motion Weighting for Temporal Acummulated samples")]

        [Range(0, 100)]

        public float temporalReprojectionMotion = 10;


        [Tooltip("Debug Reprojection View")]

        public bool debugReprojection = false;




        //public bool purePathtraceVR = true;


        //public bool FoveatedRendering = false;



        public bool skipPixelRendering = false;




        //Link to mipmapper.
        //public bool processMipmaps = true;

        public enum pathOrCone { coneTracing, pathTracing, hybridPathAndCone }
        public enum rayAmount { low, medium, high, maximum }
        public enum offSet { close, standard, far }
        public enum rayStep { accurate, standard, fast, fastest }


        public pathOrCone renderMode = pathOrCone.coneTracing;

        //[Header("Cone Trace Settings")]
        // -------------------------------------------------------------------


        [Tooltip("Subsample the Trace Results Textures")]

        [Range(1, 16)]
        public int subsamplingRatio = 2;


        [Tooltip("Temporal Ray Budget")]

        // [Range(1, 5)]
        public rayAmount rayBudgetRatio = rayAmount.medium;


        [Tooltip("Amount of Cones per Pixel")]
        [Range(1, 64)]

        //   public rayAmount amountOfCones = rayAmount.medium;
        public int amountOfCones = 8;


        [Range(0.01F, 1)]
        public float coneAngle = 0.5f;


        [Tooltip("GI Offset from surface (Default = 0.1)")]

        //   [Range(0.001f, 2f)]
        //  public float rayOffsetGI = 0.1f;
        public offSet rayOffsetGI = offSet.standard;


        [Tooltip("GI Step Increments. Increase so sacrifice accuracy for performance. (Default = 1)")]

        public rayStep rayStepGI = rayStep.standard;


        [Tooltip("Use Bent Normal to influence Voxel Trace. Smoother, but Can Introduce Artifacts.")]

        //   [Range(0.001f, 2f)]
        //  public float rayOffsetGI = 0.1f;
        public bool voxelBentNormal = false;


        [Tooltip("GI Bounces")]

        [Range(1, 4)]
        public int maximumBounces = 1;


        [Tooltip("Cone Length")]

        [Range(0.1f, 2)]
        public float coneLength = 1;

        [Tooltip("Cone Width")]

        [Range(0.5f, 5.0f)]
        public float coneWidth = 5;

        [Range(1, 32)]
        [Tooltip("Samples Along Cone")]

        public int coneSamples = 5;


        [Range(0.1f, 5)]
        [Tooltip("GI Contribution to Scene")]

        public float GIGain = 1;


        [Range(0.0f, 4)]
        public float NearLightGain = 1f;



        [Range(1, 6)]
        [Tooltip("SSRT Cones")]

        public int SSRTCones = 4;

        [Range(1, 16)]
        [Tooltip("SSRT Steps")]

        public int SSRTSteps = 8;

        [Range(0.0f, 10.0f)]
        public float SSRTGain = 1f;

        [Tooltip("Effective sampling radius in world space. Affects Cone Tracing World Normal..Screen Space AO and GI can only have influence within that radius. ")]
        [Range(1, 25)]
        public float SSRTRadius = 3f;

        [Tooltip("First Hit Early Optimization")]

        public bool depthStopOptimization = true;

        [Tooltip("Only Trace Edges and Position Difference")]

        public bool agressiveTemporalTrace = false;



        public enum skyMode { HDRI, skyGradient, skyColor }
        //[Header("Environment Settings")]
        // -------------------------------------------------------------------


        [Tooltip("Choose your Sky Mode")]

        public skyMode skyType = skyMode.skyColor;


        [Tooltip("Custom Skybox for IBL injection into Trace Results")]

        public Cubemap skyCube;


        [Tooltip("Match Sun color from assigned Directional Light")]

        public bool matchSunColor = true;


        [Tooltip("Match Sky color from Unity Lighting Settings")]

        public bool matchSkyColor = true;
        //[ColorUsageAttribute(true, true)]


        [Tooltip("Sun color")]

        public Color sunColor;
        //[ColorUsageAttribute(true, true)]


        [Tooltip("Sky color")]

        public Color skyColor;


        [Range(0, 1)]
        [Tooltip("Sky color injection into Trace Results")]

        public float skyInjection = 0.25f;


        [Tooltip("Scene Directional Light")]

        public Light sunLight;


        [Range(0, 8)]

        public float sunLightInjection = 0.0f;


        // public bool sphericalSunlight = false;



        //[Header("Reflection Settings")]
        // -------------------------------------------------------------------


        [Tooltip("Adds Reflection Tracing")]

        public bool traceReflections = false;

        [Tooltip("Blend Weighting Reflections")]

        [Range(0, 1)]

        public float temporalBlendReflections = 0.5f;


        [Tooltip("Early Hit Optimization.")]

        public bool optimizeReflections = true;
        //public int downsample = 2;

        [Tooltip("Reflection Offset from surface")]

        public offSet rayOffsetReflection = offSet.standard;


        [Tooltip("Reflection Step Increments. Increase to sacrifice accuracy for performance.")]

        public rayStep rayStepReflection = rayStep.standard;


        [Range(0.01f, 4)]
        [Tooltip("Reflection Contribution to Scene")]

        public float reflectionGain = 1;


        [Range(1, 256)]
        [Tooltip("Max distance of Reflection rays")]

        public int reflectionSteps = 32;

        [Range(1, 4)]
        [Tooltip("Max cones for ShadowTrace")]

        public int reflectionShadowCones = 2;

        [Range(0, 1)]
        [Tooltip("Inject Sky into Reflection results")]

        public float skyReflectionIntensity;


        [Range(0, 10)]
        [Tooltip("Temporal Blend Parallax Offset")]

        public float reflectionParallaxFactor = 5;

        [Tooltip("Only Trace Edges and Position Difference")]

        public bool agressiveTemporalReflectionTrace = false;

        //[Header("Occlusion Settings")]
        // -------------------------------------------------------------------

        [Range(0f, 4)]
        [Tooltip("Voxel Ambient Occlusion Influence")]

        public float occlusionStrength = 0.9f;

        [Range(0f, 8)]
        [Tooltip("SSRT Ambient Occlusion")]

        public float SSRTAO = 0.9f;




        //[Header("Shadows")]
        // -------------------------------------------------------------------

        [Tooltip("Adds Shadow Tracing")]

        public bool traceShadows = false;


        [Tooltip("Shadows Offset from surface")]

        public offSet rayOffsetShadows = offSet.standard;


        [Tooltip("Increase for softer shadows. Decrease for accuracy and harder shadows")]

        public rayStep coneShadowAngle = rayStep.standard;

        [SerializeField]
        [HideInInspector]
        [Range(1, 32)]
        [Tooltip("Max distance of Shadow rays.")]

        public int shadowDistance = 16;

        [SerializeField]
        [HideInInspector]
        [Range(0.0f, 1)]
        [Tooltip("Adds falloff to shadows for softer contribution")]

        public float shadowFalloff = 1;


        [SerializeField]
        [HideInInspector]
        [Range(0.0f, 4)]
        [Tooltip("Adds falloff to shadows for softer contribution")]

        public float shadowFalloffMIP = 4;

        [SerializeField]
        [HideInInspector]
        [Range(0.01f, 0.99f)]
        [Tooltip("Strength of Shadow Trace influence to Scene.")]

        public float shadowStrength = 1;


        [Header("Should be Here")]
        public float indirectLightingStrength = 1.0f;
        public enum visualizeMode { none, visualizeVoxels, visualizeVoxelNormals, VisualizeVoxelAlpha, visualizeDepth, visualizePosition, visualizeGI, visualizeReflections }

        //public visualizeMode visualizationMode = visualizeMode.none;
        //private bool VisualiseCache = false;
        //[Header("Voxel Viz")]

        [SerializeField]
        [HideInInspector]
        [Tooltip("Debug view Voxels")]

        public bool VisualizeVoxels = false;

        [SerializeField]
        [HideInInspector]
        [Tooltip("Debug view Voxel Normal")]

        public bool VisualizeVoxelNormals = false;
        [SerializeField]
        [HideInInspector]
        [Tooltip("Debug view Voxel Alpha")]

        public bool VisualizeVoxelAlpha = false;

        [Range(0, 5)]
        [SerializeField]
        [HideInInspector]
        [Tooltip("Debug Voxel Mip Level")]

        public int VoxelLevelToViz = 0;

        [Range(-2, 2)]
        [SerializeField]
        [HideInInspector]
        [Tooltip("Push or pull the voxels being sampled forward or backwards (Default = 0)")]

        public float PushPullVoxelDebug = 0;

        [SerializeField]
        [HideInInspector]
        [Tooltip("Debug Ray Direction for Anisotropic Voxel Mode")]

        public Vector3 RayDirectionToSample;

        //[Header("Viz")]

        [SerializeField]
        [HideInInspector]
        [Tooltip("Debug view Combined Ray Budget")]

        public bool VisualiseRayBudget = false;

        [SerializeField]
        [HideInInspector]
        public bool VisualiseGI = false;

        [SerializeField]
        [HideInInspector]
        [Tooltip("Debug view Depth")]

        public bool visualizeDepth = false;

        [SerializeField]
        [HideInInspector]
        [Tooltip("Debug view Thickness")]

        public bool visualizeThickness = false;

        [SerializeField]
        [HideInInspector]
        [Tooltip("Debug view World Space Position")]

        public bool visualizePosition = false;

        [SerializeField]
        [HideInInspector]
        [Tooltip("Debug view Reflections")]

        public bool visualizeReflections = false;

        [SerializeField]
        [HideInInspector]
        [Tooltip("Debug view Shadows")]

        public bool visualizeShadows = false;

        [SerializeField]
        [HideInInspector]
        public bool visualizeCachedShadows = false;


        [Tooltip("Debug view Volumetric Lighting")]

        public bool visualizeVolumetricLight = false;


        [Tooltip("Specify a Black & White Texture as a Ray Mask")]

        public Texture2D giMaskTexture;



        public enum gridMode { none, secondPixelCheckerboard, grid, depthGrid, depthGridMatrix }
        [Tooltip("Split Tracing into Grid")]

        public gridMode giGrid;

        [Range(1, 5)]
        [Tooltip("Specify Grid Spacing")]

        public int giGridEmptySpace = 2;


        [Tooltip("Specify a Black & White Texture as a Ray Mask")]

        public Texture2D reflectionMaskTexture;



        [Tooltip("Split Tracing into Grid")]

        public gridMode reflectionGrid;

        [Tooltip("Specify Grid Spacing")]


        [Range(1, 5)]
        public int reflectionGridEmptySpace = 2;



        [Tooltip("Specify a Black & White Texture as a Ray Mask")]

        public Texture2D shadowMaskTexture;




        [Tooltip("Split Tracing into Grid")]

        public gridMode shadowGrid;

        [Tooltip("Specify Grid Spacing")]

        [Range(1, 5)]
        public int shadowGridEmptySpace = 2;


        //Blur Settings

        public bool blur = true;
        public BlurKernelSize kernelSize = BlurKernelSize.Small;
        [Range(0f, 1f)]
        public float interpolation = 0.1f;


        [Range(1, 8)]
        public int iterations = 1;


        [Range(8, 128)]

        public float voxelAreaSizeNear = 32;
        [Range(16, 256)]

        public float voxelAreaSizeFar = 128;

        public enum shadowResolution
        {
            low = 4,
            medium = 3,

            high = 2,
            ultra = 1

        }
        public shadowResolution _shadowResolution = shadowResolution.medium;




    }
    public enum BlurKernelSize
    {
        Small,
        Medium,
        Big
    }
}
