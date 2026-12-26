using NKLI.Nigiri;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NKLI
{
#if UNITY_EDITOR
    [ExecuteInEditMode]
    [CustomEditor(typeof(Nigiri_Camera))]
    public class Nigiri_Editor : Nigiri_CommonEditor
    {
        public static Nigiri_Editor EditorHandle { get; private set; }
        private static bool showSecretMenu;
        private static bool showPresetSettings;
        private static bool showVoxelizationSettings;
        private static bool showRenderSettings;
        private static bool showConeTraceSettings;
        private static bool showTemporalSettings;
        private static bool showReflectionSettings;
        private static bool showEnvironmentSettings;
        private static bool showOcclusionSettings;
        private static bool showShadowSettings;
        private static bool showVolumetricLighting;
        private static bool showVisualizations;
        private static bool showVoxelVisualizations;
        private static bool showGIVisualizations;
        private static bool showReflectionVisualizations;
        private static bool showShadowVisualizations;
        private static bool showVolumetricVisualizations;
        private static bool showToneappingVisualizations;

        private static bool showGIOptimizations;
        private static bool showReflectionOptimizations;
        private static bool showShadowOptimizations;
        private static bool showResourceUsage;
        private static bool showDebugOutputFunctions;
        private static bool showToneMapping;
        private static bool showSMAA;

        // Reference to item being inspected, does away with need for statics
        private Nigiri_Camera localCamera;

        float zoomFactor = 1.0f;

        /// Property references
        // Preset
#pragma warning disable IDE0052 // Remove unread private members
        SerializedProperty m_RenderPreset;

        // Voxelization
        SerializedProperty m_ForceImmediateRefresh;

        // Render Settings
        SerializedProperty m_renderSettings;
        //SerializedProperty m_renderSettings_renderMode;
        SerializedProperty m_renderSettings_PurePathtraceVR;
        // SerializedProperty m_renderSettings_TemporalReprojection;
        // SerializedProperty m_renderSettings_TemporalDepthWeight;
        // SerializedProperty m_renderSettings_TemporalMotionWeight;
        SerializedProperty m_renderSettings_AnisoMips;

        SerializedProperty m_renderSettings_TemporalBlendWeight;
        SerializedProperty m_renderSettings_TemporalBlendWeightReflections;
        // SerializedProperty m_renderSettings_TemporalScale;

        // Cone Trace Settings
        SerializedProperty m_renderSettings_subsamplingRatio;
        SerializedProperty m_renderSettings_rayBudgetRatio;
        SerializedProperty m_renderSettings_amountOfCones;
        SerializedProperty m_renderSettings_agressiveTracing;
        SerializedProperty m_renderSettings_coneAngle;
        SerializedProperty m_renderSettings_rayOffsetGI;
        SerializedProperty m_renderSettings_rayStepGI;

        SerializedProperty m_renderSettings_rayLength;
        SerializedProperty m_renderSettings_rayWidth;
        SerializedProperty m_renderSettings_maximumBounces;
        SerializedProperty m_renderSettings_coneDistance;
        SerializedProperty m_renderSettings_GIGain;
        SerializedProperty m_renderSettings_NearLightGain;
        SerializedProperty m_renderSettings_depthStopOptimization;

        SerializedProperty m_renderSettings_SSRTCones;
        SerializedProperty m_renderSettings_SSRTSteps;
        SerializedProperty m_renderSettings_SSRTGain;
        SerializedProperty m_renderSettings_SSRTRadius;
        SerializedProperty m_renderSettings_SSRTAO;


        // Reflection settings
        SerializedProperty m_traceReflections;
        SerializedProperty m_optimizeReflections;
        SerializedProperty m_renderSettings_agressiveReflectionTracing;

        SerializedProperty m_rayOffset;
        SerializedProperty m_rayStep;
        SerializedProperty m_reflectionGain;
        SerializedProperty m_reflectionSteps;
        SerializedProperty m_reflectionShadowCones;
        SerializedProperty m_skyReflectionIntensity;
        SerializedProperty m_reflectionParallaxFactor;

        //  SerializedProperty m_renderSettings_TemporalBlendWeightReflections;


        // Environment settings
        SerializedProperty m_renderSettings_skyType;
        SerializedProperty m_renderSettings_skyCube;
        SerializedProperty m_renderSettings_matchSunColor;
        SerializedProperty m_renderSettings_matchSkyColor;
        SerializedProperty m_renderSettings_sunColor;
        SerializedProperty m_renderSettings_skyColor;
        SerializedProperty m_renderSettings_skyInjection;
        SerializedProperty m_renderSettings_sunLight;
        SerializedProperty m_renderSettings_sunLightInjection;
        SerializedProperty m_renderSettings_sphericalSunlight;

        // Occlusion settings
        SerializedProperty m_renderSettings_occlusionStrength;
        SerializedProperty m_renderSettings_directLightOcclusionStrength;

        // Shadow settings
        SerializedProperty m_renderSettings_traceShadows;
        SerializedProperty m_renderSettings_rayOffsetShadows;
        SerializedProperty m_renderSettings_coneShadowAngle;
        SerializedProperty m_renderSettings_shadowDistance;
        SerializedProperty m_renderSettings_shadowFalloff;
        SerializedProperty m_renderSettings_shadowStrength;
        //SerializedProperty m_renderSettings_skipPixel;

        // Visualizations
        SerializedProperty m_renderSettings_VisualiseRayBudget;

        SerializedProperty m_renderSettings_VisualiseGI;
        SerializedProperty m_renderSettings_visualizeDepth;
        SerializedProperty m_renderSettings_visualizeThickness;
        SerializedProperty m_renderSettings_visualizeReprojection;
        SerializedProperty m_renderSettings_visualizePosition;
        SerializedProperty m_renderSettings_visualizeReflections;
        SerializedProperty m_renderSettings_visualizeShadows;
        //SerializedProperty m_renderSettings_visualizeCachedShadows;
        SerializedProperty m_renderSettings_visualizeVolumetricLight;

        SerializedProperty m_renderSettings_NearVoxelArea;
        SerializedProperty m_renderSettings_FarVoxelArea;
        SerializedProperty m_renderSettings_ShadowResolution;
        // Voxel Visualizations
        SerializedProperty m_renderSettings_VisualizeVoxels;
        SerializedProperty m_renderSettings_VisualizeVoxelNormals;
        SerializedProperty m_renderSettings_VisualizeVoxelAlpha;
        SerializedProperty m_renderSettings_VoxelLevelToViz;
        SerializedProperty m_renderSettings_PushPullVoxelDebug;
        SerializedProperty m_renderSettings_RayDirectionToSample;

        // Debug Output Functions
        SerializedProperty m_renderSettings_saveTexture3D;
        SerializedProperty m_DoHDRScreenshot;
        SerializedProperty m_DoPNGScreenshot;


        SerializedProperty m_renderSettings_blur;
        SerializedProperty m_renderSettings_primaryBlur;
        SerializedProperty m_renderSettings_secondaryBlur;
        SerializedProperty m_renderSettings_blurKernelSize;
        SerializedProperty m_renderSettings_blurInterpolation;
        SerializedProperty m_renderSettings_blurIterations;
        SerializedProperty m_renderSettings_blurGammaCorrection;


        // Resource Usage
        SerializedProperty m_RAMUsed;
        SerializedProperty m_vRAMUsed;
        SerializedProperty m_renderCounts_renderCounts;
        SerializedProperty m_renderCounts_SVOTreeNodesAllocated;
        SerializedProperty m_renderCounts_SVOBrickNodesAllocated;
        SerializedProperty m_renderCounts_SVOBricksPooled;

        // Volumetric Lighting
        SerializedProperty m_volumetrics;
        SerializedProperty m_renderVolumetricLighting;
        SerializedProperty m_volumetrics_AddGIToEffect;
        SerializedProperty m_volumetrics_Resolution;
        SerializedProperty m_volumetrics_globalQuality;
        SerializedProperty m_volumetrics_DefaultSpotCookie;
        SerializedProperty m_volumetrics_ScatteringCoef;
        SerializedProperty m_volumetrics_ExtinctionCoef;
        SerializedProperty m_volumetrics_SkyboxExtinctionCoef;
        SerializedProperty m_volumetrics_MieG;
        SerializedProperty m_volumetrics_HeightFog;
        SerializedProperty m_volumetrics_HeightScale;
        SerializedProperty m_volumetrics_GroundLevel;
        SerializedProperty m_volumetrics_Noise;
        SerializedProperty m_volumetrics_NoiseScale;
        SerializedProperty m_volumetrics_NoiseIntensity;
        SerializedProperty m_volumetrics_NoiseIntensityOffset;
        SerializedProperty m_volumetrics_NoiseVelocity;

        // Tone mapping
        SerializedProperty m_toneMapping;
        SerializedProperty m_toneMapping_colorMode;

        SerializedProperty m_toneMapping_toneMapping;
        SerializedProperty m_toneMapping_colorTemp;
        SerializedProperty m_toneMapping_colorTint;
        SerializedProperty m_toneMapping_exposure;
        SerializedProperty m_toneMapping_saturation;
        SerializedProperty m_toneMapping_redCurve;
        SerializedProperty m_toneMapping_greenCurve;
        SerializedProperty m_toneMapping_blueCurve;
        SerializedProperty m_toneMapping_rgbCurve;
        SerializedProperty m_toneMapping_ditherMode;
        //SerializedProperty m_gi_optimization;
        // SerializedProperty m_gi_mask;
        SerializedProperty m_gi_Grid;
        SerializedProperty m_gi_GridEmpty;



        //  SerializedProperty m_reflection_mask;
        SerializedProperty m_reflection_Grid;
        SerializedProperty m_reflection_GridEmpty;
        //SerializedProperty m_shadow_optimization;


        // SerializedProperty m_shadow_mask;
        SerializedProperty m_shadow_Grid;
        SerializedProperty m_shadow_GridEmpty;

        // SMAA T2X
        SerializedProperty m_SMAA_Settings;
        SerializedProperty m_SMAA_Render;
        SerializedProperty m_SMAA_DebugPass;
        SerializedProperty m_SMAA_DetectionMethod;

        SerializedProperty _colorGradient;
#pragma warning restore IDE0052 // Remove unread private members

        [SerializeField]
        Gradient defaultGradient;


        #region GetSettings
        /// <summary>
        /// Load all property references from main script
        /// </summary>
        void OnEnable()
        {
            StateLoader();

            SpaceBTFont = Resources.Load("UI/SpaceBT-Bold") as Font;
            spamNewPreset = 0;
            defaultGradient = new Gradient();

            //Init();
            CreateGradient(defaultGradient);

            // Grab reference to item being inspected
            localCamera = target as Nigiri_Camera;

            // Header_PostProcessing = Resources.Load("UI/Nigiri-Inspector-Header-Post_Processing") as Texture;
            // if (Header_PostProcessing == null) Debug.LogError("Failed to load Inspector image");

            // Header_TraceSettings = Resources.Load("UI/Nigiri-Inspector-Header-Trace_Settings") as Texture;
            // if (Header_TraceSettings == null) Debug.LogError("Failed to load Inspector image");

            // Header_DebugFunctions = Resources.Load("UI/Nigiri-Inspector-Header-Debug_Functions") as Texture;
            // if (Header_DebugFunctions == null) Debug.LogError("Failed to load Inspector image");

            // Sub-property references
            m_renderSettings = serializedObject.FindProperty("_renderSettings");

            m_renderSettings_AnisoMips = m_renderSettings.FindPropertyRelative("anisoMip");
            m_SMAA_Settings = serializedObject.FindProperty("smaa_Settings");
            m_volumetrics = serializedObject.FindProperty("volumetrics_Settings");
            m_toneMapping = serializedObject.FindProperty("toneMapping_Settings");
            //m_voxelUpdateRate = serializedObject.FindProperty("voxelizationUpdateRate");

            _colorGradient = serializedObject.FindProperty("_colorGradient");


            // Preset
            m_RenderPreset = serializedObject.FindProperty("_renderPreset");

            // Voxelization
            m_ForceImmediateRefresh = serializedObject.FindProperty("forceImmediateRefresh");


            //  m_gi_mask = m_renderSettings.FindPropertyRelative("giMaskTexture");
            m_gi_Grid = m_renderSettings.FindPropertyRelative("giGrid");
            m_gi_GridEmpty = m_renderSettings.FindPropertyRelative("giGridEmptySpace");


            //  m_reflection_mask = m_renderSettings.FindPropertyRelative("reflectionMaskTexture");
            m_reflection_Grid = m_renderSettings.FindPropertyRelative("reflectionGrid");
            m_reflection_GridEmpty = m_renderSettings.FindPropertyRelative("reflectionGridEmptySpace");


            //  m_shadow_mask = m_renderSettings.FindPropertyRelative("shadowMaskTexture");
            m_shadow_Grid = m_renderSettings.FindPropertyRelative("shadowGrid");
            m_shadow_GridEmpty = m_renderSettings.FindPropertyRelative("shadowGridEmptySpace");

            // Render settings
            //m_renderSettings_renderMode = m_renderSettings.FindPropertyRelative("renderMode");
            m_renderSettings_PurePathtraceVR = m_renderSettings.FindPropertyRelative("purePathtraceVR");
            // m_renderSettings_TemporalReprojection = m_renderSettings.FindPropertyRelative("temporalReprojection");
            m_renderSettings_TemporalBlendWeight = m_renderSettings.FindPropertyRelative("temporalBlend");
            // m_renderSettings_TemporalScale = m_renderSettings.FindPropertyRelative("temporalScale");

            // m_renderSettings_TemporalDepthWeight = m_renderSettings.FindPropertyRelative("temporalReprojectionDepth");
            // m_renderSettings_TemporalMotionWeight = m_renderSettings.FindPropertyRelative("temporalReprojectionMotion");
            m_renderSettings_visualizeReprojection = m_renderSettings.FindPropertyRelative("debugReprojection");

            //m_renderSettings_skipPixel = m_renderSettings.FindPropertyRelative("skipPixelRendering");


            // Cone trace settings
            m_renderSettings_rayBudgetRatio = m_renderSettings.FindPropertyRelative("rayBudgetRatio");

            m_renderSettings_subsamplingRatio = m_renderSettings.FindPropertyRelative("subsamplingRatio");
            m_renderSettings_amountOfCones = m_renderSettings.FindPropertyRelative("amountOfCones");
            m_renderSettings_agressiveTracing = m_renderSettings.FindPropertyRelative("agressiveTemporalTrace");

            m_renderSettings_coneAngle = m_renderSettings.FindPropertyRelative("coneAngle");
            m_renderSettings_rayOffsetGI = m_renderSettings.FindPropertyRelative("rayOffsetGI");
            m_renderSettings_rayStepGI = m_renderSettings.FindPropertyRelative("rayStepGI");
            m_renderSettings_rayWidth = m_renderSettings.FindPropertyRelative("coneWidth");
            m_renderSettings_rayLength = m_renderSettings.FindPropertyRelative("coneLength");

            m_renderSettings_SSRTCones = m_renderSettings.FindPropertyRelative("SSRTCones");
            m_renderSettings_SSRTSteps = m_renderSettings.FindPropertyRelative("SSRTSteps");
            m_renderSettings_SSRTGain = m_renderSettings.FindPropertyRelative("SSRTGain");
            m_renderSettings_SSRTRadius = m_renderSettings.FindPropertyRelative("SSRTRadius");
            m_renderSettings_SSRTAO = m_renderSettings.FindPropertyRelative("SSRTAO");


            m_renderSettings_maximumBounces = m_renderSettings.FindPropertyRelative("maximumBounces");
            m_renderSettings_coneDistance = m_renderSettings.FindPropertyRelative("coneSamples");
            m_renderSettings_GIGain = m_renderSettings.FindPropertyRelative("GIGain");
            m_renderSettings_NearLightGain = m_renderSettings.FindPropertyRelative("NearLightGain");
            m_renderSettings_depthStopOptimization = m_renderSettings.FindPropertyRelative("depthStopOptimization");

            // Reflection settings
            m_traceReflections = m_renderSettings.FindPropertyRelative("traceReflections");
            m_optimizeReflections = m_renderSettings.FindPropertyRelative("optimizeReflections");
            m_rayOffset = m_renderSettings.FindPropertyRelative("rayOffsetReflection");
            m_rayStep = m_renderSettings.FindPropertyRelative("rayStepReflection");
            m_reflectionGain = m_renderSettings.FindPropertyRelative("reflectionGain");
            m_reflectionSteps = m_renderSettings.FindPropertyRelative("reflectionSteps");
            m_reflectionShadowCones = m_renderSettings.FindPropertyRelative("reflectionShadowCones");
            m_skyReflectionIntensity = m_renderSettings.FindPropertyRelative("skyReflectionIntensity");
            m_reflectionParallaxFactor = m_renderSettings.FindPropertyRelative("reflectionParallaxFactor");
            m_renderSettings_TemporalBlendWeightReflections = m_renderSettings.FindPropertyRelative("temporalBlendReflections");
            m_renderSettings_agressiveReflectionTracing = m_renderSettings.FindPropertyRelative("agressiveTemporalReflectionTrace");

            // Environment settings
            m_renderSettings_skyType = m_renderSettings.FindPropertyRelative("skyType");
            m_renderSettings_skyCube = m_renderSettings.FindPropertyRelative("skyCube");
            m_renderSettings_matchSunColor = m_renderSettings.FindPropertyRelative("matchSunColor");
            m_renderSettings_matchSkyColor = m_renderSettings.FindPropertyRelative("matchSkyColor");
            m_renderSettings_sunColor = m_renderSettings.FindPropertyRelative("sunColor");
            m_renderSettings_skyColor = m_renderSettings.FindPropertyRelative("skyColor");
            m_renderSettings_skyInjection = m_renderSettings.FindPropertyRelative("skyInjection");
            m_renderSettings_sunLight = m_renderSettings.FindPropertyRelative("sunLight");
            m_renderSettings_sunLightInjection = m_renderSettings.FindPropertyRelative("sunLightInjection");
            m_renderSettings_sphericalSunlight = m_renderSettings.FindPropertyRelative("sphericalSunlight");

            // Occlusion settings
            m_renderSettings_occlusionStrength = m_renderSettings.FindPropertyRelative("occlusionStrength");
            m_renderSettings_directLightOcclusionStrength = m_renderSettings.FindPropertyRelative("directLightOcclusionStrength");

            // Shadow settings
            m_renderSettings_traceShadows = m_renderSettings.FindPropertyRelative("traceShadows");
            m_renderSettings_rayOffsetShadows = m_renderSettings.FindPropertyRelative("rayOffsetShadows");
            m_renderSettings_coneShadowAngle = m_renderSettings.FindPropertyRelative("coneShadowAngle");
            m_renderSettings_shadowDistance = m_renderSettings.FindPropertyRelative("shadowDistance");
            m_renderSettings_shadowFalloff = m_renderSettings.FindPropertyRelative("shadowFalloff");
            m_renderSettings_shadowStrength = m_renderSettings.FindPropertyRelative("shadowStrength");

            // Visualizations
            m_renderSettings_VisualiseRayBudget = m_renderSettings.FindPropertyRelative("VisualiseRayBudget");
            m_renderSettings_VisualiseGI = m_renderSettings.FindPropertyRelative("VisualiseGI");
            m_renderSettings_visualizeDepth = m_renderSettings.FindPropertyRelative("visualizeDepth");
            m_renderSettings_visualizeThickness = m_renderSettings.FindPropertyRelative("visualizeThickness");
            m_renderSettings_visualizePosition = m_renderSettings.FindPropertyRelative("visualizePosition");
            m_renderSettings_visualizeReflections = m_renderSettings.FindPropertyRelative("visualizeReflections");
            m_renderSettings_visualizeShadows = m_renderSettings.FindPropertyRelative("visualizeShadows");
            //m_renderSettings_visualizeCachedShadows = m_renderSettings.FindPropertyRelative("visualizeCachedShadows");
            m_renderSettings_visualizeVolumetricLight = m_renderSettings.FindPropertyRelative("visualizeVolumetricLight");

            // Voxel Visualizations
            m_renderSettings_VisualizeVoxels = m_renderSettings.FindPropertyRelative("VisualizeVoxels");
            m_renderSettings_NearVoxelArea = m_renderSettings.FindPropertyRelative("voxelAreaSizeNear");
            m_renderSettings_FarVoxelArea = m_renderSettings.FindPropertyRelative("voxelAreaSizeFar");
            m_renderSettings_ShadowResolution = m_renderSettings.FindPropertyRelative("_shadowResolution");
            m_renderSettings_VisualizeVoxelNormals = m_renderSettings.FindPropertyRelative("VisualizeVoxelNormals");
            m_renderSettings_VisualizeVoxelAlpha = m_renderSettings.FindPropertyRelative("VisualizeVoxelAlpha");
            m_renderSettings_VoxelLevelToViz = m_renderSettings.FindPropertyRelative("VoxelLevelToViz");
            m_renderSettings_PushPullVoxelDebug = m_renderSettings.FindPropertyRelative("PushPullVoxelDebug");
            m_renderSettings_RayDirectionToSample = m_renderSettings.FindPropertyRelative("RayDirectionToSample");

            // Debug Output Functions
            m_renderSettings_saveTexture3D = m_renderSettings.FindPropertyRelative("saveTexture3D");
            m_DoHDRScreenshot = serializedObject.FindProperty("DoHDRScreenshot");
            m_DoPNGScreenshot = serializedObject.FindProperty("DoPNGScreenshot");

            // Resource Usage
            m_RAMUsed = serializedObject.FindProperty("ramUsed");
            m_vRAMUsed = serializedObject.FindProperty("vramUsed");
            m_renderCounts_renderCounts = serializedObject.FindProperty("octreeAllocation");
            m_renderCounts_SVOTreeNodesAllocated = m_renderCounts_renderCounts.FindPropertyRelative("SVOTreeNodesAllocated");
            m_renderCounts_SVOBrickNodesAllocated = m_renderCounts_renderCounts.FindPropertyRelative("SVOBrickNodesAllocated");
            m_renderCounts_SVOBricksPooled = m_renderCounts_renderCounts.FindPropertyRelative("SVOBricksPooled");

            // Volumetric lighting
            m_renderVolumetricLighting = serializedObject.FindProperty("renderVolumetricLighting");
            m_volumetrics_AddGIToEffect = m_volumetrics.FindPropertyRelative("addGIToEffect");
            m_volumetrics_Resolution = m_volumetrics.FindPropertyRelative("Resolution");
            m_volumetrics_globalQuality = m_volumetrics.FindPropertyRelative("_globalQuality");
            m_volumetrics_DefaultSpotCookie = m_volumetrics.FindPropertyRelative("DefaultSpotCookie");
            m_volumetrics_ScatteringCoef = m_volumetrics.FindPropertyRelative("ScatteringCoef");
            m_volumetrics_ExtinctionCoef = m_volumetrics.FindPropertyRelative("ExtinctionCoef");
            m_volumetrics_SkyboxExtinctionCoef = m_volumetrics.FindPropertyRelative("SkyboxExtinctionCoef");
            m_volumetrics_MieG = m_volumetrics.FindPropertyRelative("MieG");
            m_volumetrics_HeightFog = m_volumetrics.FindPropertyRelative("HeightFog");
            m_volumetrics_HeightScale = m_volumetrics.FindPropertyRelative("HeightScale");
            m_volumetrics_GroundLevel = m_volumetrics.FindPropertyRelative("GroundLevel");
            m_volumetrics_Noise = m_volumetrics.FindPropertyRelative("Noise");
            m_volumetrics_NoiseScale = m_volumetrics.FindPropertyRelative("NoiseScale");
            m_volumetrics_NoiseIntensity = m_volumetrics.FindPropertyRelative("NoiseIntensity");
            m_volumetrics_NoiseIntensityOffset = m_volumetrics.FindPropertyRelative("NoiseIntensityOffset");
            m_volumetrics_NoiseVelocity = m_volumetrics.FindPropertyRelative("NoiseVelocity");

            // Tone mapping
            m_toneMapping_toneMapping = m_toneMapping.FindPropertyRelative("_toneMapping");
            m_toneMapping_colorMode = m_toneMapping.FindPropertyRelative("_toneMappingMode");
            m_toneMapping_colorTemp = m_toneMapping.FindPropertyRelative("_colorTemp");
            m_toneMapping_colorTint = m_toneMapping.FindPropertyRelative("_colorTint");
            m_toneMapping_exposure = m_toneMapping.FindPropertyRelative("_exposure");
            m_toneMapping_saturation = m_toneMapping.FindPropertyRelative("_saturation");
            m_toneMapping_redCurve = m_toneMapping.FindPropertyRelative("_rCurve");
            m_toneMapping_greenCurve = m_toneMapping.FindPropertyRelative("_gCurve");
            m_toneMapping_blueCurve = m_toneMapping.FindPropertyRelative("_bCurve");
            m_toneMapping_rgbCurve = m_toneMapping.FindPropertyRelative("_cCurve");
            m_toneMapping_ditherMode = m_toneMapping.FindPropertyRelative("_ditherMode");

            // SMAA T2X
            m_SMAA_Render = m_SMAA_Settings.FindPropertyRelative("render");
            m_SMAA_DebugPass = m_SMAA_Settings.FindPropertyRelative("debugPass");
            m_SMAA_DetectionMethod = m_SMAA_Settings.FindPropertyRelative("DetectionMethod");

            //BlurSettings



            m_renderSettings_blur = m_renderSettings.FindPropertyRelative("blur");
            m_renderSettings_primaryBlur = m_renderSettings.FindPropertyRelative("primaryBlur");
            m_renderSettings_secondaryBlur = m_renderSettings.FindPropertyRelative("secondaryBlur");
            m_renderSettings_blurKernelSize = m_renderSettings.FindPropertyRelative("kernelSize");
            m_renderSettings_blurInterpolation = m_renderSettings.FindPropertyRelative("interpolation");
            m_renderSettings_blurIterations = m_renderSettings.FindPropertyRelative("iterations");
            m_renderSettings_blurGammaCorrection = m_renderSettings.FindPropertyRelative("gammaCorrection");

        }

        #endregion
        Editor cubemapEditor;
        int spamNewPreset;
        Font SpaceBTFont;
        Cubemap currentCubemap;

        void DrawRenderSettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.Space();
            //EditorGUILayout.PropertyField(m_renderSettings_renderMode, new GUIContent(" Render mode"));
            //Not working ATM
            //EditorGUILayout.PropertyField(m_renderSettings_secondaryVoxelization, new GUIContent(" Secondary voxelization (currently broken)"));
            // EditorGUILayout.PropertyField(m_renderSettings_PurePathtraceVR, new GUIContent(" Pure path-trace VR"));
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(m_renderSettings_subsamplingRatio, new GUIContent(" Sub-sampling ratio"));
            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        void DrawVoxelizationSettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.HelpBox("\nSmaller Voxels and Larger Octree areas will increase memory consumption. These settings will change from project to project. \n", MessageType.Info);

            EditorGUILayout.Space();
            //   EditorGUILayout.PropertyField(m_renderSettings_NearVoxelArea, new GUIContent(" Near Voxel Area"));
            //  EditorGUILayout.PropertyField(m_renderSettings_FarVoxelArea, new GUIContent(" Far Voxel Area"));
            EditorGUILayout.PropertyField(m_renderSettings_AnisoMips, new GUIContent(" Anisotropic Mip Maps"));
            EditorGUILayout.PropertyField(m_renderSettings_ShadowResolution, new GUIContent(" Shadow Resolution"));

            // Voxel Visualizations
            NigiriFoldoutHeader("Voxel Visualization", TextTitleStyle, Color.gray, ref showVoxelVisualizations);
            if (showVoxelVisualizations)
            {
                EditorGUILayout.BeginVertical(contentStyle);
                EditorGUILayout.Space();

                EditorGUILayout.PropertyField(m_renderSettings_VisualizeVoxels, new GUIContent(" Visualize voxels"));
                EditorGUILayout.PropertyField(m_renderSettings_VisualizeVoxelNormals, new GUIContent(" Visualize voxel normals"));
                EditorGUILayout.PropertyField(m_renderSettings_VisualizeVoxelAlpha, new GUIContent(" Visualize voxel alpha"));
                EditorGUILayout.PropertyField(m_renderSettings_VoxelLevelToViz, new GUIContent(" Voxel level to visualize"));
                //   EditorGUILayout.PropertyField(m_renderSettings_PushPullVoxelDebug, new GUIContent(" Pull push voxel debug"));
                //  EditorGUILayout.PropertyField(m_renderSettings_RayDirectionToSample, new GUIContent(" Ray direction to sample"));
                EditorGUILayout.Space();

                if (m_renderSettings_VisualizeVoxels.boolValue || m_renderSettings_VisualizeVoxelNormals.boolValue || m_renderSettings_VisualizeVoxelAlpha.boolValue)
                {
                    DrawPreview(localCamera.renderTextures.gi);
                }
                else
                {

                }

                EditorGUILayout.Space();
                EditorGUILayout.HelpBox("Visualize your voxels here.", MessageType.Info);
                EditorGUILayout.EndVertical();

            }
            else
            {
                nigiriScript._renderSettings.VisualizeVoxelAlpha = false;
                nigiriScript._renderSettings.VisualizeVoxelNormals = false;
                nigiriScript._renderSettings.VisualizeVoxels = false;
                //Repaint();

            }

            if (GUILayout.Button("Force Refresh"))
            {
                Nigiri.SVO.OctreeManager.RecreateOctree(false);
                //m_DoPNGScreenshot = true;
                //add everything the button would do.
            }
            //EditorGUILayout.PropertyField(m_ForceImmediateRefresh, new GUIContent(" Force immediate refresh"));

            EditorGUILayout.Space();

            EditorGUILayout.EndVertical();
        }

        void DrawEnvironmentSettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);

            EditorGUILayout.HelpBox("\nYou can assign a HDRI Cube-map for Image Based Lighting. Increase Sky Injection to add more sky color to darker areas of your image. \n", MessageType.Info);

            EditorGUILayout.Space();


            EditorGUILayout.PropertyField(m_renderSettings_sunLight, new GUIContent(" Sun light"));
            if (m_renderSettings_sunLight.objectReferenceValue != null)
            {
                EditorGUILayout.PropertyField(m_renderSettings_matchSunColor, new GUIContent(" Match scene Sun colour"));
                EditorGUILayout.PropertyField(m_renderSettings_sunColor, new GUIContent(" Sun colour"));

                EditorGUILayout.PropertyField(m_renderSettings_sunLightInjection, new GUIContent(" Sun light injection"));
                // EditorGUILayout.PropertyField(m_renderSettings_sphericalSunlight, new GUIContent(" Spherical sunlight"));

            }

            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(m_renderSettings_skyType, new GUIContent(" Sky type"));
            if (m_renderSettings_skyType.enumValueIndex == 0)
            {
                EditorGUILayout.PropertyField(m_renderSettings_skyCube, new GUIContent(" Sky cube"));
                if (m_renderSettings_skyCube.objectReferenceValue != null)
                {
                    if (cubemapEditor is null || currentCubemap != m_renderSettings_skyCube.objectReferenceValue)
                    {
                        currentCubemap = (Cubemap)m_renderSettings_skyCube.objectReferenceValue;
                        cubemapEditor = CreateEditor(m_renderSettings_skyCube.objectReferenceValue);
                    }
                    if (!(cubemapEditor is null)) cubemapEditor.OnPreviewGUI(GUILayoutUtility.GetRect(150f, 150f), contentStyle);

                }
            }
            if (m_renderSettings_skyType.enumValueIndex == 2)
            {
                EditorGUILayout.PropertyField(m_renderSettings_matchSkyColor, new GUIContent(" Match Scene Sky Colour"));
                EditorGUILayout.PropertyField(m_renderSettings_skyColor, new GUIContent(" Sky colour"));
            }
            EditorGUILayout.PropertyField(m_renderSettings_skyInjection, new GUIContent(" Sky injection"));

            //Not Implemented

            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        void DrawTemporalSettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.HelpBox("\nHeavier weighting will clear the blend of the GI, Reflections and Shadows with less movement and depth difference between frames. Update Rate increases the amount of pixels being traced each frame. Increasing this number will reduce temporal blending. \n", MessageType.Info);

            EditorGUILayout.Space();

            //    EditorGUILayout.PropertyField(m_renderSettings_TemporalReprojection, new GUIContent(" Re-projection"));
            //NigiriLabeledSlider(m_renderSettings_rayBudgetRatio, new GUIContent(" Update Rate"), "More", "Less");
            //   EditorGUILayout.PropertyField(m_renderSettings_rayBudgetRatio, new GUIContent(" Update Rate"));

            //  EditorGUILayout.PropertyField(m_renderSettings_TemporalBlendWeight, new GUIContent(" Blend Weighting"));
            //  EditorGUILayout.PropertyField(m_renderSettings_TemporalScale, new GUIContent(" Temporal Scale"));


            // EditorGUILayout.PropertyField(m_renderSettings_TemporalMotionWeight, new GUIContent(" Motion Weighting"));
            // EditorGUILayout.PropertyField(m_renderSettings_TemporalDepthWeight, new GUIContent(" Depth Weighting"));


            EditorGUILayout.PropertyField(m_renderSettings_VisualiseRayBudget, new GUIContent(" Visualize Ray Budget"));
            // EditorGUILayout.PropertyField(m_renderSettings_visualizeReprojection, new GUIContent(" Visualize Re-projection"));

            if (m_renderSettings_VisualiseRayBudget.boolValue || m_renderSettings_visualizeReprojection.boolValue)
            {
                DrawPreview(localCamera.renderTextures.gi);
            }
            else
            {

            }

            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        void DrawGISettings()
        {

            NigiriFoldoutHeader("Visualization", TextTitleStyle, Color.gray, ref showGIVisualizations);
            if (showGIVisualizations)
            {
                string name = m_renderSettings_VisualiseRayBudget.boolValue ? "Ray Budget" : "GI + AO";
                name = m_renderSettings_visualizeReprojection.boolValue ? "Re-projection" : name;

                EditorGUILayout.HelpBox(name, MessageType.Info);
                if (localCamera.raytracer != null) DrawPreview(localCamera.raytracer._GI.convergedFrames);

                EditorGUILayout.Space();
                EditorGUILayout.PropertyField(m_renderSettings_VisualiseGI, new GUIContent("  Debug Game view"));

                EditorGUILayout.Space();

            }
            else
            {
                nigiriScript._renderSettings.VisualiseGI = false;

            }

            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.HelpBox("\nMore Cones, a smaller Ray step, more Bounces and a larger Cone Distance will reduce performance. Balance your performance and quality here! \n", MessageType.Info);
            EditorGUILayout.PropertyField(m_renderSettings_TemporalBlendWeight, new GUIContent(" Blend Weighting"));
            //  EditorGUILayout.Space();

            EditorGUILayout.PropertyField(m_renderSettings_amountOfCones, new GUIContent(" Amount of cones"));


            EditorGUILayout.PropertyField(m_renderSettings_SSRTCones, new GUIContent(" SSRT Cones"));
            EditorGUILayout.PropertyField(m_renderSettings_SSRTSteps, new GUIContent(" SSRT Steps"));

            //AutoCalculated Now
            //EditorGUILayout.PropertyField(m_renderSettings_coneAngle, new GUIContent(" Cone angle"));

            EditorGUILayout.PropertyField(m_renderSettings_SSRTRadius, new GUIContent(" SS Trace Radius"));


            EditorGUILayout.PropertyField(m_renderSettings_rayOffsetGI, new GUIContent(" Ray offset GI"));
            EditorGUILayout.PropertyField(m_renderSettings_rayStepGI, new GUIContent(" Ray step GI"));
            EditorGUILayout.PropertyField(m_renderSettings_rayLength, new GUIContent(" Ray Length"));
            EditorGUILayout.PropertyField(m_renderSettings_rayWidth, new GUIContent(" Ray Width"));

            EditorGUILayout.PropertyField(m_renderSettings_maximumBounces, new GUIContent(" Maximum Bounces"));


            EditorGUILayout.PropertyField(m_renderSettings_coneDistance, new GUIContent(" Cone Samples"));
            EditorGUILayout.PropertyField(m_renderSettings_GIGain, new GUIContent(" GI gain"));
            EditorGUILayout.PropertyField(m_renderSettings_SSRTGain, new GUIContent(" SSRT Gain"));

            EditorGUILayout.PropertyField(m_renderSettings_NearLightGain, new GUIContent(" Near light gain"));

            EditorGUILayout.PropertyField(m_renderSettings_shadowDistance, new GUIContent(" Shadow Distance"));

            EditorGUILayout.PropertyField(m_renderSettings_shadowFalloff, new GUIContent(" Shadow falloff"));
            EditorGUILayout.PropertyField(m_renderSettings_shadowStrength, new GUIContent(" Shadow strength"));
            // if (!m_renderSettings_depthStopOptimization.boolValue)
            EditorGUILayout.PropertyField(m_renderSettings_occlusionStrength, new GUIContent(" Occlusion strength"));
            EditorGUILayout.PropertyField(m_renderSettings_SSRTAO, new GUIContent(" SSRT Ambient Occlusion"));




            NigiriFoldoutHeader("Optimizations", TextTitleStyle, Color.gray, ref showGIOptimizations);
            if (showGIOptimizations)
            {

                // EditorGUILayout.PropertyField(m_gi_mask, new GUIContent(" Ray Density Mask"));
                // if (m_gi_mask.objectReferenceValue != null)
                // {
                //     GUILayout.Label((Texture2D)m_gi_mask.objectReferenceValue, GUILayout.MaxWidth(64), GUILayout.MaxHeight(64));
                // }
                EditorGUILayout.PropertyField(m_gi_Grid, new GUIContent(" Grid Rendering"));
                if (m_gi_Grid.boolValue)
                {
                    EditorGUILayout.PropertyField(m_gi_GridEmpty, new GUIContent(" Grid Spacing"));
                    string optimize = "You are rendering " + ((float)(Screen.width * Screen.height / m_renderSettings_subsamplingRatio.intValue) / (m_gi_GridEmpty.intValue / 2.0f)) / (Screen.width * Screen.height) * 100.0f + "% of your pixels!";
                    EditorGUILayout.HelpBox(optimize, MessageType.Info);
                }
                else
                {
                    string optimize = "You are rendering " + 100 / m_renderSettings_subsamplingRatio.intValue + "% of your pixels!";
                    EditorGUILayout.HelpBox(optimize, MessageType.Info);
                }
                EditorGUILayout.PropertyField(m_renderSettings_agressiveTracing, new GUIContent(" Aggressive Temporal Trace"));

                EditorGUILayout.PropertyField(m_renderSettings_depthStopOptimization, new GUIContent(" Depth stop optimization"));


            }
            else
            {
            }



            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        void DrawReflectionSettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(m_traceReflections, new GUIContent(" Trace reflections"));

            if (m_traceReflections.boolValue)
            {
                NigiriFoldoutHeader("Visualization", TextTitleStyle, Color.gray, ref showReflectionVisualizations);
                if (showReflectionVisualizations)
                {
                    string name = m_renderSettings_VisualiseRayBudget.boolValue ? "Ray Budget" : "Reflections";
                    name = m_renderSettings_visualizeReprojection.boolValue ? "Re-projection" : name;

                    EditorGUILayout.HelpBox(name, MessageType.Info);
                    DrawPreview(localCamera.raytracer._Reflection.convergedFrames);
                    EditorGUILayout.Space();
                    EditorGUILayout.PropertyField(m_renderSettings_visualizeReflections, new GUIContent(" Debug Game view"));
                    EditorGUILayout.Space();

                }
                else
                {
                    nigiriScript._renderSettings.visualizeReflections = false;

                }
                EditorGUILayout.HelpBox("\nA smaller Ray step and more Reflections steps will reduce performance. Balance your Reflection performance and quality here!\n", MessageType.Info);
                EditorGUILayout.PropertyField(m_renderSettings_TemporalBlendWeightReflections, new GUIContent(" Temporal Blend"));

                // if (m_traceReflections.boolValue) EditorGUILayout.PropertyField(m_renderSettings_skipPixel, new GUIContent(" Skip a pixel"));
                EditorGUILayout.PropertyField(m_rayOffset, new GUIContent(" Trace Offset"));
                EditorGUILayout.PropertyField(m_rayStep, new GUIContent(" Trace Step"));
                EditorGUILayout.PropertyField(m_reflectionGain, new GUIContent(" Gain"));
                EditorGUILayout.PropertyField(m_reflectionSteps, new GUIContent(" Distance"));
                EditorGUILayout.PropertyField(m_reflectionShadowCones, new GUIContent(" Shadow Cones"));

                //  EditorGUILayout.PropertyField(m_skyReflectionIntensity, new GUIContent(" Sky Intensity"));
                //  EditorGUILayout.PropertyField(m_reflectionParallaxFactor, new GUIContent(" Temporal Parallax"));

                NigiriFoldoutHeader("Optimizations", TextTitleStyle, Color.gray, ref showReflectionOptimizations);
                if (showReflectionOptimizations)
                {
                    // EditorGUILayout.PropertyField(m_reflection_mask, new GUIContent(" Ray Density Mask"));
                    // if (m_reflection_mask.objectReferenceValue != null)
                    // {
                    //     GUILayout.Label((Texture2D)m_reflection_mask.objectReferenceValue, GUILayout.MaxWidth(64), GUILayout.MaxHeight(64));

                    // }
                    EditorGUILayout.PropertyField(m_reflection_Grid, new GUIContent(" Grid Rendering"));
                    if (m_reflection_Grid.boolValue)
                    {
                        EditorGUILayout.PropertyField(m_reflection_GridEmpty, new GUIContent(" Grid Spacing"));
                        string optimize = "You are rendering " + ((float)(Screen.width * Screen.height / m_renderSettings_subsamplingRatio.intValue) / (m_reflection_GridEmpty.intValue / 2.0f)) / (Screen.width * Screen.height) * 100.0f + "% of your pixels!";
                        EditorGUILayout.HelpBox(optimize, MessageType.Info);
                    }
                    else
                    {
                        string optimize = "You are rendering " + 100 / m_renderSettings_subsamplingRatio.intValue + "% of your pixels!";
                        EditorGUILayout.HelpBox(optimize, MessageType.Info);
                    }

                    EditorGUILayout.PropertyField(m_renderSettings_agressiveReflectionTracing, new GUIContent(" Aggressive Temporal Trace"));
                    EditorGUILayout.PropertyField(m_optimizeReflections, new GUIContent(" Optimize reflections"));

                }
                else
                {
                }




            }
            else
            {
                nigiriScript._renderSettings.visualizeReflections = false;

                showReflectionVisualizations = false;
            }

            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        void DrawShadowSettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);


            EditorGUILayout.Space();

            EditorGUILayout.PropertyField(m_renderSettings_traceShadows, new GUIContent(" Trace shadows"));

            if (m_renderSettings_traceShadows.boolValue)
            {
                EditorGUILayout.HelpBox("\nSmaller Cone shadow angle, larger Shadow distance and a larger Shadow Fallow will decrease performance. Balance your Shadow performance and quality here!\n", MessageType.Info);
                EditorGUILayout.PropertyField(m_renderSettings_rayOffsetShadows, new GUIContent(" Ray offset shadows"));
                EditorGUILayout.PropertyField(m_renderSettings_coneShadowAngle, new GUIContent(" Cone shadow angle"));
                EditorGUILayout.PropertyField(m_renderSettings_shadowDistance, new GUIContent(" Shadow distance"));
                EditorGUILayout.PropertyField(m_renderSettings_shadowFalloff, new GUIContent(" Shadow falloff"));
                EditorGUILayout.PropertyField(m_renderSettings_shadowStrength, new GUIContent(" Shadow strength"));

                NigiriFoldoutHeader("Optimizations", TextTitleStyle, Color.gray, ref showShadowOptimizations);
                if (showShadowOptimizations)
                {
                    // EditorGUILayout.PropertyField(m_shadow_mask, new GUIContent(" Ray Density Mask"));
                    // if (m_shadow_mask.objectReferenceValue != null)
                    // {
                    //     GUILayout.Label((Texture2D)m_shadow_mask.objectReferenceValue, GUILayout.MaxWidth(64), GUILayout.MaxHeight(64));

                    // }

                    EditorGUILayout.PropertyField(m_shadow_Grid, new GUIContent(" Grid Rendering"));
                    if (m_shadow_Grid.boolValue)
                    {
                        EditorGUILayout.PropertyField(m_shadow_GridEmpty, new GUIContent(" Grid Spacing"));
                        string optimize = "You are rendering " + ((float)(Screen.width * Screen.height / m_renderSettings_subsamplingRatio.intValue) / (m_shadow_GridEmpty.intValue / 2.0f)) / (Screen.width * Screen.height) * 100.0f + "% of your pixels!";
                        EditorGUILayout.HelpBox(optimize, MessageType.Info);
                    }
                    else
                    {
                        string optimize = "You are rendering " + 100 / m_renderSettings_subsamplingRatio.intValue + "% of your pixels!";
                        EditorGUILayout.HelpBox(optimize, MessageType.Info);
                    }
                }
                else
                {
                }

                NigiriFoldoutHeader("Visualization", TextTitleStyle, Color.gray, ref showShadowVisualizations);
                if (showShadowVisualizations)
                {
                    string name = m_renderSettings_VisualiseRayBudget.boolValue ? "Ray Budget" : "Shadows";
                    name = m_renderSettings_visualizeReprojection.boolValue ? "Re-projection" : name;

                    EditorGUILayout.HelpBox(name, MessageType.Info);
                    DrawPreview(localCamera.raytracer._Shadows.convergedFrames);
                    EditorGUILayout.Space();
                    EditorGUILayout.PropertyField(m_renderSettings_visualizeShadows, new GUIContent(" Debug Game view"));
                    //EditorGUILayout.PropertyField(m_renderSettings_visualizeCachedShadows, new GUIContent(" Visualize cached shadows"));
                    EditorGUILayout.Space();

                }
                else
                {
                    nigiriScript._renderSettings.visualizeShadows = false;

                }

            }
            else
            {
                showShadowVisualizations = false;
                nigiriScript._renderSettings.visualizeShadows = false;

            }

            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        void DrawSMAASettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.HelpBox("SMAA Anti-aliasing.", MessageType.Info);
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(m_SMAA_Render, new GUIContent("Enabled"));
            if (m_SMAA_Render.boolValue)
            {
                EditorGUILayout.PropertyField(m_SMAA_DebugPass, new GUIContent(" Debug pass"));
                EditorGUILayout.PropertyField(m_SMAA_DetectionMethod, new GUIContent(" Edge detection method"));
            }

            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        void DrawVolumetricSettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.HelpBox("Volumetric Lighting.", MessageType.Info);

            EditorGUILayout.Space();

            EditorGUILayout.PropertyField(m_renderVolumetricLighting, new GUIContent(" Enabled"));
            if (m_renderVolumetricLighting.boolValue)
            {
                EditorGUILayout.PropertyField(m_volumetrics_AddGIToEffect, new GUIContent(" Add GI to Effect"));
                EditorGUILayout.PropertyField(m_volumetrics_Resolution, new GUIContent(" Resolution"));
                EditorGUILayout.PropertyField(m_volumetrics_globalQuality, new GUIContent(" Global quality"));
                EditorGUILayout.PropertyField(m_volumetrics_DefaultSpotCookie, new GUIContent(" Default spot cookie"));
                EditorGUILayout.PropertyField(m_volumetrics_ScatteringCoef, new GUIContent(" Scattering coefficient"));
                EditorGUILayout.PropertyField(m_volumetrics_ExtinctionCoef, new GUIContent(" Extinction coefficient"));
                EditorGUILayout.PropertyField(m_volumetrics_SkyboxExtinctionCoef, new GUIContent(" Sky-box extinction coefficient"));
                EditorGUILayout.PropertyField(m_volumetrics_MieG, new GUIContent(" MieG"));
                EditorGUILayout.PropertyField(m_volumetrics_HeightFog, new GUIContent(" Height fog"));
                EditorGUILayout.PropertyField(m_volumetrics_HeightScale, new GUIContent(" Height scale"));
                EditorGUILayout.PropertyField(m_volumetrics_GroundLevel, new GUIContent(" Ground level"));
                EditorGUILayout.PropertyField(m_volumetrics_Noise, new GUIContent(" Noise"));
                EditorGUILayout.PropertyField(m_volumetrics_NoiseScale, new GUIContent(" Noise scale"));
                EditorGUILayout.PropertyField(m_volumetrics_NoiseIntensity, new GUIContent(" Noise intensity"));
                EditorGUILayout.PropertyField(m_volumetrics_NoiseIntensityOffset, new GUIContent(" Noise intensity offset"));
                EditorGUILayout.PropertyField(m_volumetrics_NoiseVelocity, new GUIContent(" Noise velocity"));

                NigiriFoldoutHeader("Visualization", TextTitleStyle, Color.gray, ref showVolumetricVisualizations);
                if (showVolumetricVisualizations)
                {
                    if (nigiriScript.volumetrics != null)
                    {
                        string name = "Volumetrics";
                        EditorGUILayout.HelpBox(name, MessageType.Info);
                        DrawPreview(nigiriScript.volumetrics.GetVolumeLightBuffer());
                        EditorGUILayout.Space();
                        EditorGUILayout.PropertyField(m_renderSettings_visualizeVolumetricLight, new GUIContent(" Debug Game view"));
                        //EditorGUILayout.PropertyField(m_renderSettings_visualizeCachedShadows, new GUIContent(" Visualize cached shadows"));
                        EditorGUILayout.Space();
                    }
                }
                else
                {
                    nigiriScript._renderSettings.visualizeVolumetricLight = false;

                }


            }
            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();


        }

        void DrawTonemappingSettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.HelpBox("Tone-map you image here.", MessageType.Info);

            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(m_toneMapping_toneMapping, new GUIContent("Enabled"));

            if (m_toneMapping_toneMapping.boolValue)
            {
                EditorGUILayout.PropertyField(m_toneMapping_colorMode, new GUIContent(" Colour Mode"));
                EditorGUILayout.PropertyField(m_toneMapping_colorTemp, new GUIContent(" Colour temp"));
                EditorGUILayout.PropertyField(m_toneMapping_colorTint, new GUIContent(" Colour tint"));
                EditorGUILayout.PropertyField(m_toneMapping_exposure, new GUIContent(" Exposure"));
                EditorGUILayout.PropertyField(m_toneMapping_saturation, new GUIContent(" Saturation"));
                EditorGUILayout.PropertyField(m_toneMapping_redCurve, new GUIContent(" Red curve"));
                EditorGUILayout.PropertyField(m_toneMapping_greenCurve, new GUIContent(" Green curve"));
                EditorGUILayout.PropertyField(m_toneMapping_blueCurve, new GUIContent(" Blue curve"));
                EditorGUILayout.PropertyField(m_toneMapping_rgbCurve, new GUIContent(" Colour curve"));
                EditorGUILayout.PropertyField(m_toneMapping_ditherMode, new GUIContent(" Dither mode"));


                NigiriFoldoutHeader("Visualization", TextTitleStyle, Color.gray, ref showToneappingVisualizations);
                if (showToneappingVisualizations)
                {
                    string name = "ToneMapping";
                    EditorGUILayout.HelpBox(name, MessageType.Info);
                    if (nigiriScript != null && localCamera != null) if (nigiriScript.toneMapping != null && localCamera.renderTextures != null) if (nigiriScript.toneMapping.RenderTexture_Output != null && localCamera.renderTextures.gi != null) DrawPreview(nigiriScript.toneMapping.RenderTexture_Output, localCamera.renderTextures.gi);
                    EditorGUILayout.Space();

                    //  DrawPreview(Nigiri.renderTextures.gi);
                    //EditorGUILayout.PropertyField(m_renderSettings_visualizeCachedShadows, new GUIContent(" Visualize cached shadows"));
                    EditorGUILayout.Space();

                    if (nigiriScript != null) nigiriScript._renderSettings.visualizeVolumetricLight = false;
                }

            }
            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        void DrawBlurSettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.HelpBox("Blurry blur blur.", MessageType.Info);

            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(m_renderSettings_blur, new GUIContent("Enabled"));

            if (m_renderSettings_blur.boolValue)
            {
                // EditorGUILayout.PropertyField(m_renderSettings_primaryBlur, new GUIContent(" BlurPreviousFrame"));
                // EditorGUILayout.PropertyField(m_renderSettings_secondaryBlur, new GUIContent(" BlurOverall"));

                //    EditorGUILayout.PropertyField(m_renderSettings_blurKernelSize, new GUIContent(" KernalSize"));
                //   EditorGUILayout.PropertyField(m_renderSettings_blurInterpolation, new GUIContent(" Interpolation"));
                EditorGUILayout.PropertyField(m_renderSettings_blurIterations, new GUIContent(" Iterations"));


            }
            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        void DrawPresetSettigns()
        {
            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.HelpBox("\nCreate Render Presets in you Project browser. And assign them here. Use the gear icon to load from or save to the current slotted Preset.\n", MessageType.Info);

            EditorGUILayout.Space();


            EditorGUILayout.ObjectField(m_RenderPreset, new GUIContent(" Render Preset"));

            EditorGUILayout.Space();

            if (m_RenderPreset.objectReferenceValue is null)
            {
                if (GUILayout.Button("Create new Preset"))
                {
                    // nigiriScript.GetQuality();
                    spamNewPreset++;

                }

            }

            if (m_RenderPreset.objectReferenceValue != null) if (GUILayout.Button("Get Quality from Preset"))
                {
                    nigiriScript.GetQuality();
                }
            if (m_RenderPreset.objectReferenceValue != null) if (GUILayout.Button("Save Quality into Preset"))
                {
                    nigiriScript.SetQuality();
                }

            EditorGUILayout.Space();

            EditorGUILayout.EndVertical();

        }

        void DrawSecretMenu()
        {
            EditorGUILayout.HelpBox("\nFound it!\n", MessageType.Warning);

            NigiriFoldoutHeader("Secret Menu", TextTitleStyle, ref showSecretMenu);


            //showPresetSettings = EditorGUILayout.Foldout(showPresetSettings, "Preset Settings");
            if (showSecretMenu)
            {
                EditorGUILayout.BeginVertical(contentStyle);
                EditorGUILayout.HelpBox("\nCustomize your editor here!\n", MessageType.Info);


                EditorGUILayout.Space();
                SerializedObject serializedGradient = new SerializedObject(this);
                SerializedProperty colorGradient = serializedGradient.FindProperty("defaultGradient");
                serializedGradient.ApplyModifiedProperties();

                EditorGUILayout.PropertyField(colorGradient, true, null);


                EditorGUILayout.PropertyField(_colorGradient, true, null);



                EditorGUILayout.Space();
            }

        }

        void SectionPostProcessing()
        {
            SpaceBTHeader("Post Processing", TextTitleStyle, 20, SpaceBTFont, nigiriScript._colorGradient.Evaluate(0.5f));
            EditorGUILayout.Separator();

            EditorGUILayout.BeginVertical(contentStyle);

            NigiriFoldoutHeader("SMAA", TextTitleStyle, ref showSMAA);

            if (showSMAA)
            {
                DrawSMAASettings();
            }

            // Volumetric lighting

            NigiriFoldoutHeader("Volumetric Lighting", TextTitleStyle, ref showVolumetricLighting);

            if (showVolumetricLighting)
            {
                DrawVolumetricSettings();
            }

            NigiriFoldoutHeader("Tone mapping", TextTitleStyle, ref showToneMapping);

            if (showToneMapping)
            {
                DrawTonemappingSettings();
            }
            EditorGUILayout.EndVertical();


        }

        void SectionDebug()
        {

            SpaceBTHeader("Debug Functions", TextTitleStyle, 20, SpaceBTFont, nigiriScript._colorGradient.Evaluate(0.75f));
            EditorGUILayout.Separator();

            // EditorGUILayout.BeginVertical(contentStyle);

            // // Visualizations
            // NigiriFoldoutHeader("Visualization", TextTitleStyle, Color.gray, ref showVisualizations);

            // if (showVisualizations)
            // {
            //     EditorGUILayout.BeginVertical(contentStyle);
            //     EditorGUILayout.Space();

            //     // EditorGUILayout.PropertyField(m_renderSettings_VisualiseRayBudget, new GUIContent(" Visualize Ray Budget"));
            //     // EditorGUILayout.PropertyField(m_renderSettings_visualizeReprojection, new GUIContent(" Visualize Re-projection"));

            //     //  EditorGUILayout.PropertyField(m_renderSettings_VisualiseGI, new GUIContent(" Visualize GI"));
            //     EditorGUILayout.PropertyField(m_renderSettings_visualizeDepth, new GUIContent(" Visualize depth"));
            //     EditorGUILayout.PropertyField(m_renderSettings_visualizeThickness, new GUIContent(" Visualize Thickness"));
            //     EditorGUILayout.PropertyField(m_renderSettings_visualizePosition, new GUIContent(" Visualize position"));
            //     // EditorGUILayout.PropertyField(m_renderSettings_visualizeReflections, new GUIContent(" Visualize reflections"));
            //     //EditorGUILayout.PropertyField(m_renderSettings_visualizeShadows, new GUIContent(" Visualize shadows"));
            //     //EditorGUILayout.PropertyField(m_renderSettings_visualizeCachedShadows, new GUIContent(" Visualize cached shadows"));

            //     EditorGUILayout.Space();

            //     if (m_renderSettings_visualizeDepth.boolValue || m_renderSettings_visualizeThickness.boolValue || m_renderSettings_visualizePosition.boolValue)
            //     {
            //         //zoomFactor = EditorGUI.Slider(EditorGUILayout.GetControlRect(GUILayout.Height(20)), zoomFactor, 1.0f, 100.0f);
            //         Rect r = EditorGUILayout.GetControlRect(GUILayout.Height(200));

            //         GUI.DrawTexture(r, localCamera.renderTextures.gi, ScaleMode.ScaleToFit, false);


            //     }
            //     else
            //     {

            //     }
            //     EditorGUILayout.Space();

            //     EditorGUILayout.HelpBox("Visualize passes here.", MessageType.Info);
            //     EditorGUILayout.EndVertical();

            // }
            // else
            // {
            //     // nigiriScript._renderSettings.VisualiseRayBudget = false;
            //     //nigiriScript._renderSettings.VisualiseGI = false;
            //     nigiriScript._renderSettings.visualizeDepth = false;
            //     nigiriScript._renderSettings.visualizeThickness = false;
            //     //  nigiriScript._renderSettings.debugReprojection = false;
            //     nigiriScript._renderSettings.visualizePosition = false;
            //     //nigiriScript._renderSettings.visualizeReflections = false;
            //     //Repaint();
            // }



            // EditorGUILayout.EndVertical();

            // EditorGUILayout.Separator();

            EditorGUILayout.BeginVertical(contentStyle);

            // Resource Usage
            NigiriFoldoutHeader("Resource usage", TextTitleStyle, Color.gray, ref showResourceUsage);

            if (showResourceUsage)
            {
                EditorGUILayout.BeginVertical(contentStyle);
                EditorGUILayout.Space();

                EditorGUILayout.PropertyField(m_RAMUsed, new GUIContent(" RAM used"));
                EditorGUILayout.PropertyField(m_vRAMUsed, new GUIContent(" VRAM used"));
                EditorGUILayout.PropertyField(m_renderCounts_SVOTreeNodesAllocated, new GUIContent(" SVO tree nodes allocated"));
                EditorGUILayout.PropertyField(m_renderCounts_SVOBrickNodesAllocated, new GUIContent(" SVO brick nodes allocated"));
                EditorGUILayout.PropertyField(m_renderCounts_SVOBricksPooled, new GUIContent(" SVO bricks pooled"));

                EditorGUILayout.Space();
                EditorGUILayout.HelpBox("Resource Usage. WIP.", MessageType.Info);
                EditorGUILayout.EndVertical();

            }
            EditorGUILayout.EndVertical();

            // Debug Output Functions

            EditorGUILayout.Separator();
            EditorGUILayout.BeginVertical(contentStyle);

            NigiriFoldoutHeader("Debug output functions", TextTitleStyle, Color.gray, ref showDebugOutputFunctions);

            if (showDebugOutputFunctions)
            {
                EditorGUILayout.BeginVertical(contentStyle);
                EditorGUILayout.Space();

                EditorGUILayout.PropertyField(m_renderSettings_saveTexture3D, new GUIContent(" Save 3D textures"));
                EditorGUILayout.PropertyField(m_DoHDRScreenshot, new GUIContent(" Do HDR screenshot"));
                EditorGUILayout.PropertyField(m_DoPNGScreenshot, new GUIContent(" Do PNG screenshot"));

                EditorGUILayout.Space();
                EditorGUILayout.HelpBox("Debug saving methods. Please note bool value will be reset after a frame so stop spamming!", MessageType.Info);
                EditorGUILayout.EndVertical();

            }

            if (GUILayout.Button("Render PNG") && nigiriScript.DoPNGScreenshot == false)
            {
                nigiriScript.DoPNGScreenshot = true;
                //m_DoPNGScreenshot = true;
                //add everything the button would do.
            }
            if (GUILayout.Button("Render EXR") && nigiriScript.DoHDRScreenshot == false)
            {
                nigiriScript.DoHDRScreenshot = true;
                //m_DoPNGScreenshot = true;
                //add everything the button would do.
            }

            if (GUILayout.Button("Render Passes") && nigiriScript.DoPassesScreenshot == false)
            {
                nigiriScript.DoPassesScreenshot = true;
                //m_DoPNGScreenshot = true;
                //add everything the button would do.
            }
            EditorGUILayout.EndVertical();


        }
        Nigiri_Camera nigiriScript;
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            //  Make it easier to grab for live debugging
            EditorHandle = this;
            nigiriScript = (Nigiri_Camera)target;

            // Header logo area -------------------------

            NigiriLogo();

            EditorGUILayout.BeginVertical(titleBoxStyle);

            DrawUILine(Color.gray);
            // ------------------------------------------

            //NigiriHeader("----V000----", TextSectionStyle, Color.gray, 20);
            if (GUILayout.Button("----V000----"))
            {
                spamNewPreset++;
            }
            if (spamNewPreset >= 3)
            {
                DrawSecretMenu();
            }
            else { CreateGradient(nigiriScript._colorGradient); }



            EditorGUILayout.HelpBox("\nThis is a very early build of Nigiri. Please be patient and report bugs and suggestions!\n", MessageType.None);

            EditorGUILayout.Separator();

            if (GUILayout.Button("! Report a BUG or Feature !"))
            {
                Application.OpenURL("https://jira.nkli.net:8443/rest/collectors/1.0/template/form/4814b8d1?os_authType=none#");
            }
            EditorGUILayout.Separator();

            // EditorGUILayout.EndVertical();

            NigiriFoldoutHeader("Preset Settings", TextTitleStyle, ref showPresetSettings);


            //showPresetSettings = EditorGUILayout.Foldout(showPresetSettings, "Preset Settings");
            if (showPresetSettings)
            {
                DrawPresetSettigns();
            }

            EditorGUILayout.Separator();

            SpaceBTHeader("Scene Settings", TextTitleStyle, 20, SpaceBTFont, nigiriScript._colorGradient.Evaluate(0));
            EditorGUILayout.Separator();

            // Render settings
            NigiriFoldoutHeader("Render Settings", TextTitleStyle, ref showRenderSettings);

            //showRenderSettings = EditorGUILayout.Foldout(showRenderSettings, "Render Settings");
            if (showRenderSettings)
            {
                DrawRenderSettings();
            }

            // Voxelization
            NigiriFoldoutHeader("Voxelization Settings", TextTitleStyle, ref showVoxelizationSettings);

            if (showVoxelizationSettings)
            {
                DrawVoxelizationSettings();
            }

            // Environment settings
            NigiriFoldoutHeader("Environment Settings", TextTitleStyle, ref showEnvironmentSettings);
            if (showEnvironmentSettings)
            {
                DrawEnvironmentSettings();
            }

            EditorGUILayout.Separator();

            SpaceBTHeader("Trace Settings", TextTitleStyle, 20, SpaceBTFont, nigiriScript._colorGradient.Evaluate(0.25f));
            EditorGUILayout.Separator();


            // Temporal Settings
            NigiriFoldoutHeader("Temporal Blend Settings", TextTitleStyle, ref showTemporalSettings);
            if (showTemporalSettings)
            {
                DrawTemporalSettings();

            }

            DrawBlurSettings();

            // Cone trace settings
            NigiriFoldoutHeader("GI Settings", TextTitleStyle, ref showConeTraceSettings);
            if (showConeTraceSettings)
            {
                DrawGISettings();

            }

            // Reflection settings
            NigiriFoldoutHeader("Reflection Settings", TextTitleStyle, ref showReflectionSettings);
            if (showReflectionSettings)
            {
                DrawReflectionSettings();
            }
            else
            {
                nigiriScript._renderSettings.visualizeReflections = false;

            }

            // Shadow settings
            // NigiriFoldoutHeader("Shadow Settings", TextTitleStyle, ref showShadowSettings);
            // if (showShadowSettings)
            // {
            //     DrawShadowSettings();

            // }

            EditorGUILayout.Separator();
            SectionPostProcessing();
            EditorGUILayout.Separator();
            SectionDebug();
            EditorGUILayout.Separator();

            if (GUILayout.Button("Show All"))
            {
                ShowAll();
            }

            if (GUILayout.Button("Hide All"))
            {
                HideAll();
            }

            //EditorUtility.SetDirty(EditorHandle);

            // Apply changes to the serializedProperty - always do this at the end of OnInspectorGUI.
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.EndVertical();

        }
        void OnDisable()
        {
            SaveState();
        }

        void SaveState()
        {
            //Debug.Log("Saving State");
            EditorPrefs.SetBool("showShadowSettings", showShadowSettings);
            EditorPrefs.SetBool("showReflectionSettings", showReflectionSettings);
            EditorPrefs.SetBool("showConeTraceSettings", showConeTraceSettings);
            EditorPrefs.SetBool("showTemporalSettings", showTemporalSettings);
            EditorPrefs.SetBool("showEnvironmentSettings", showEnvironmentSettings);
            EditorPrefs.SetBool("showVoxelizationSettings", showVoxelizationSettings);
            EditorPrefs.SetBool("showRenderSettings", showRenderSettings);
            EditorPrefs.SetBool("showDebugOutputFunctions", showDebugOutputFunctions);
            EditorPrefs.SetBool("showPresetSettings", showPresetSettings);
            EditorPrefs.SetBool("showOcclusionSettings", showOcclusionSettings);
            EditorPrefs.SetBool("showVolumetricLighting", showVolumetricLighting);
            EditorPrefs.SetBool("showVisualizations", showVisualizations);
            EditorPrefs.SetBool("showVoxelVisualizations", showVoxelVisualizations);
            EditorPrefs.SetBool("showGIVisualizations", showGIVisualizations);
            EditorPrefs.SetBool("showReflectionVisualizations", showReflectionVisualizations);
            EditorPrefs.SetBool("showShadowVisualizations", showShadowVisualizations);
            EditorPrefs.SetBool("showVolumetricVisualizations", showVolumetricVisualizations);
            EditorPrefs.SetBool("showToneappingVisualizations", showToneappingVisualizations);
            EditorPrefs.SetBool("showGIOptimizations", showGIOptimizations);
            EditorPrefs.SetBool("showReflectionOptimizations", showReflectionOptimizations);
            EditorPrefs.SetBool("showShadowOptimizations", showShadowOptimizations);
            EditorPrefs.SetBool("showResourceUsage", showResourceUsage);
            EditorPrefs.SetBool("showToneMapping", showToneMapping);
            EditorPrefs.SetBool("showSMAA", showSMAA);

        }

        void StateLoader()
        {
            //Debug.Log("Loading State");

            showShadowSettings = EditorPrefs.GetBool("showShadowSettings", false);
            showReflectionSettings = EditorPrefs.GetBool("showReflectionSettings", false);
            showConeTraceSettings = EditorPrefs.GetBool("showConeTraceSettings", false);
            showTemporalSettings = EditorPrefs.GetBool("showTemporalSettings", false);
            showEnvironmentSettings = EditorPrefs.GetBool("showEnvironmentSettings", false);
            showVoxelizationSettings = EditorPrefs.GetBool("showVoxelizationSettings", false);
            showRenderSettings = EditorPrefs.GetBool("showRenderSettings", false);
            showPresetSettings = EditorPrefs.GetBool("showPresetSettings", false);
            showDebugOutputFunctions = EditorPrefs.GetBool("showDebugOutputFunctions", false);
            showOcclusionSettings = EditorPrefs.GetBool("showOcclusionSettings", false);
            showVolumetricLighting = EditorPrefs.GetBool("showVolumetricLighting", false);
            showVisualizations = EditorPrefs.GetBool("showVisualizations", false);
            showVoxelVisualizations = EditorPrefs.GetBool("showVoxelVisualizations", false);
            showGIVisualizations = EditorPrefs.GetBool("showGIVisualizations", false);
            showReflectionVisualizations = EditorPrefs.GetBool("showReflectionVisualizations", false);
            showShadowVisualizations = EditorPrefs.GetBool("showShadowVisualizations", false);
            showVolumetricVisualizations = EditorPrefs.GetBool("showVolumetricVisualizations", false);
            showToneappingVisualizations = EditorPrefs.GetBool("showToneappingVisualizations", false);
            showGIOptimizations = EditorPrefs.GetBool("showGIOptimizations", false);
            showReflectionOptimizations = EditorPrefs.GetBool("showReflectionOptimizations", false);
            showShadowOptimizations = EditorPrefs.GetBool("showShadowOptimizations", false);
            showResourceUsage = EditorPrefs.GetBool("showResourceUsage", false);
            showToneMapping = EditorPrefs.GetBool("showToneMapping", false);
            showSMAA = EditorPrefs.GetBool("showSMAA", false);
        }


        void HideAll()
        {
            Debug.Log("Hide All Foldouts");

            showShadowSettings = false;
            showReflectionSettings = false;
            showConeTraceSettings = false;
            showTemporalSettings = false;
            showEnvironmentSettings = false;
            showVoxelizationSettings = false;
            showRenderSettings = false;
            showPresetSettings = false;
            showDebugOutputFunctions = false;
            showOcclusionSettings = false;
            showVolumetricLighting = false;
            showVisualizations = false;
            showVoxelVisualizations = false;
            showGIVisualizations = false;
            showReflectionVisualizations = false;
            showShadowVisualizations = false;
            showVolumetricVisualizations = false;
            showToneappingVisualizations = false;
            showGIOptimizations = false;
            showReflectionOptimizations = false;
            showShadowOptimizations = false;
            showResourceUsage = false;
            showToneMapping = false;
            showSMAA = false;
        }

        void ShowAll()
        {
            Debug.Log("Show All Foldouts");

            showShadowSettings = true;
            showReflectionSettings = true;
            showConeTraceSettings = true;
            showTemporalSettings = true;
            showEnvironmentSettings = true;
            showVoxelizationSettings = true;
            showRenderSettings = true;
            showPresetSettings = true;
            showDebugOutputFunctions = true;
            showOcclusionSettings = true;
            showVolumetricLighting = true;
            showVisualizations = true;
            showVoxelVisualizations = true;
            showGIVisualizations = true;
            showReflectionVisualizations = true;
            showShadowVisualizations = true;
            showVolumetricVisualizations = true;
            showToneappingVisualizations = true;
            showGIOptimizations = true;
            showReflectionOptimizations = true;
            showShadowOptimizations = true;
            showResourceUsage = true;
            showToneMapping = true;
            showSMAA = true;
        }



        public void SaveAllPasses()
        {

        }




    }
#endif
}