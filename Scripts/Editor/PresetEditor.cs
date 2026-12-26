/// <summary>
/// NKLI     : Nigiri - RenderPreset
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using UnityEngine;
using UnityEditor;

namespace NKLI.Nigiri
{
    /// <summary>
    /// Holds all render quality settings.
    /// </summary>
#if UNITY_EDITOR
    [CustomEditor(typeof(Preset))]

    public class PresetEditor : Nigiri_CommonEditor
    {

        Preset thisPreset;

#pragma warning disable 0414
        bool showVoxelizationSettings = false;
        bool showRenderSettings = true;
        bool showConeTraceSettings = false;
        bool showTemporalSettings = true;
        bool showReflectionSettings = false;
        bool showEnvironmentSettings = true;
        bool showOcclusionSettings = false;
        bool showShadowSettings = false;
        bool showVolumetricLighting = false;
        bool showVisualizations = false;
        bool showVoxelVisualizations = false;
        bool showGIVisualizations = false;
        bool showReflectionVisualizations = false;
        bool showShadowVisualizations = false;
        bool showVolumetricVisualizations = false;
        bool showToneappingVisualizations = false;

        bool showGIOptimizations = false;
        bool showReflectionOptimizations = false;
        bool showShadowOptimizations = false;
        bool showResourceUsage = true;
        bool showProcessingLoad = true;
        bool showDebugOutputFunctions = false;
        bool showToneMapping = false;
        bool showSMAA = false;

        float zoomFactor = 1.0f;

        Texture Header_PostProcessing;
        Texture Header_TraceSettings;
        Texture Header_DebugFunctions;
#pragma warning restore 0414

        /// Property references
        // Preset


        // Render Settings
        SerializedProperty m_renderSettings;
        //SerializedProperty m_renderSettings_renderMode;
        // SerializedProperty m_renderSettings_primaryVoxelization;
        // SerializedProperty m_renderSettings_secondaryVoxelization;
        //SerializedProperty m_renderSettings_PurePathtraceVR;
        SerializedProperty m_renderSettings_TemporalReprojection;
        // SerializedProperty m_renderSettings_TemporalDepthWeight;
        // SerializedProperty m_renderSettings_TemporalMotionWeight;
        SerializedProperty m_renderSettings_TemporalBlendWeight;
        // SerializedProperty m_renderSettings_TemporalScale;

        // Cone Trace Settings
        SerializedProperty m_renderSettings_subsamplingRatio;
        SerializedProperty m_renderSettings_rayBudgetRatio;
        SerializedProperty m_renderSettings_amountOfCones;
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

        // Reflection settings
        SerializedProperty m_traceReflections;
        SerializedProperty m_optimizeReflections;
        SerializedProperty m_rayOffset;
        SerializedProperty m_rayStep;
        SerializedProperty m_reflectionGain;
        SerializedProperty m_reflectionSteps;
        SerializedProperty m_skyReflectionIntensity;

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

        // Shadow settings
        SerializedProperty m_renderSettings_traceShadows;
        SerializedProperty m_renderSettings_rayOffsetShadows;
        SerializedProperty m_renderSettings_coneShadowAngle;
        SerializedProperty m_renderSettings_shadowDistance;
        SerializedProperty m_renderSettings_shadowFalloff;
        SerializedProperty m_renderSettings_shadowStrength;
        //SerializedProperty m_renderSettings_skipPixel;

        // Visualizations


        //SerializedProperty m_gi_optimization;
        SerializedProperty m_gi_mask;
        SerializedProperty m_gi_SP;
        SerializedProperty m_gi_Grid;
        SerializedProperty m_gi_GridEmpty;


        //SerializedProperty m_reflection_optimization;

        SerializedProperty m_reflection_mask;
        SerializedProperty m_reflection_SP;
        SerializedProperty m_reflection_Grid;
        SerializedProperty m_reflection_GridEmpty;
        //SerializedProperty m_shadow_optimization;


        SerializedProperty m_shadow_mask;
        SerializedProperty m_shadow_SP;
        SerializedProperty m_shadow_Grid;
        SerializedProperty m_shadow_GridEmpty;

        // SMAA T2X
        SerializedProperty m_SMAA_Settings;
        SerializedProperty m_SMAA_Render;
        SerializedProperty m_SMAA_TemporalBlending;
        SerializedProperty m_SMAA_DebugPass;
        SerializedProperty m_SMAA_DetectionMethod;


        public void OnEnable()
        {
            thisPreset = (Preset)target;
            SpaceBTFont = Resources.Load("UI/SpaceBT-Bold") as Font;
            defaultGradient = new Gradient();
            CreateGradient(defaultGradient);

            // Sub-property references
            m_renderSettings = serializedObject.FindProperty("containedQuality");




            // Preset


            m_gi_mask = m_renderSettings.FindPropertyRelative("giMaskTexture");
            m_gi_SP = m_renderSettings.FindPropertyRelative("giEverySecondPixel");
            m_gi_Grid = m_renderSettings.FindPropertyRelative("giGrid");
            m_gi_GridEmpty = m_renderSettings.FindPropertyRelative("giGridEmptySpace");


            m_reflection_mask = m_renderSettings.FindPropertyRelative("reflectionMaskTexture");
            m_reflection_SP = m_renderSettings.FindPropertyRelative("reflectionEverySecondPixel");
            m_reflection_Grid = m_renderSettings.FindPropertyRelative("reflectionGrid");
            m_reflection_GridEmpty = m_renderSettings.FindPropertyRelative("reflectionGridEmptySpace");


            m_shadow_mask = m_renderSettings.FindPropertyRelative("shadowMaskTexture");
            m_shadow_SP = m_renderSettings.FindPropertyRelative("shadowEverySecondPixel");
            m_shadow_Grid = m_renderSettings.FindPropertyRelative("shadowGrid");
            m_shadow_GridEmpty = m_renderSettings.FindPropertyRelative("shadowGridEmptySpace");

            // Render settings
            //m_renderSettings_renderMode = m_renderSettings.FindPropertyRelative("renderMode");
            // m_renderSettings_primaryVoxelization = m_renderSettings.FindPropertyRelative("primaryVoxelization");
            // m_renderSettings_secondaryVoxelization = m_renderSettings.FindPropertyRelative("secondaryVoxelization");
            // m_renderSettings_PurePathtraceVR = m_renderSettings.FindPropertyRelative("purePathtraceVR");
            m_renderSettings_TemporalReprojection = m_renderSettings.FindPropertyRelative("temporalReprojection");

            m_renderSettings_TemporalBlendWeight = m_renderSettings.FindPropertyRelative("temporalBlend");
            // m_renderSettings_TemporalScale = m_renderSettings.FindPropertyRelative("temporalScale");

            // m_renderSettings_TemporalDepthWeight = m_renderSettings.FindPropertyRelative("temporalReprojectionDepth");
            // m_renderSettings_TemporalMotionWeight = m_renderSettings.FindPropertyRelative("temporalReprojectionMotion");

            //m_renderSettings_skipPixel = m_renderSettings.FindPropertyRelative("skipPixelRendering");


            // Cone trace settings
            m_renderSettings_rayBudgetRatio = m_renderSettings.FindPropertyRelative("rayBudgetRatio");

            m_renderSettings_subsamplingRatio = m_renderSettings.FindPropertyRelative("subsamplingRatio");
            m_renderSettings_amountOfCones = m_renderSettings.FindPropertyRelative("amountOfCones");
            m_renderSettings_coneAngle = m_renderSettings.FindPropertyRelative("coneAngle");
            m_renderSettings_rayOffsetGI = m_renderSettings.FindPropertyRelative("rayOffsetGI");
            m_renderSettings_rayStepGI = m_renderSettings.FindPropertyRelative("rayStepGI");

            m_renderSettings_rayWidth = m_renderSettings.FindPropertyRelative("coneWidth");
            m_renderSettings_rayLength = m_renderSettings.FindPropertyRelative("coneLength");

            m_renderSettings_maximumBounces = m_renderSettings.FindPropertyRelative("maximumBounces");
            m_renderSettings_coneDistance = m_renderSettings.FindPropertyRelative("coneDistance");
            m_renderSettings_GIGain = m_renderSettings.FindPropertyRelative("GIGain");
            m_renderSettings_NearLightGain = m_renderSettings.FindPropertyRelative("NearLightGain");
            m_renderSettings_depthStopOptimization = m_renderSettings.FindPropertyRelative("depthStopOptimization");

            // Reflection settings
            m_traceReflections = m_renderSettings.FindPropertyRelative("traceReflections");
            m_optimizeReflections = m_renderSettings.FindPropertyRelative("optimizeReflections");
            m_rayOffset = m_renderSettings.FindPropertyRelative("rayOffset");
            m_rayStep = m_renderSettings.FindPropertyRelative("rayStep");
            m_reflectionGain = m_renderSettings.FindPropertyRelative("reflectionGain");
            m_reflectionSteps = m_renderSettings.FindPropertyRelative("reflectionSteps");
            m_skyReflectionIntensity = m_renderSettings.FindPropertyRelative("skyReflectionIntensity");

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

            // Shadow settings
            m_renderSettings_traceShadows = m_renderSettings.FindPropertyRelative("traceShadows");
            m_renderSettings_rayOffsetShadows = m_renderSettings.FindPropertyRelative("rayOffsetShadows");
            m_renderSettings_coneShadowAngle = m_renderSettings.FindPropertyRelative("coneShadowAngle");
            m_renderSettings_shadowDistance = m_renderSettings.FindPropertyRelative("shadowDistance");
            m_renderSettings_shadowFalloff = m_renderSettings.FindPropertyRelative("shadowFalloff");
            m_renderSettings_shadowStrength = m_renderSettings.FindPropertyRelative("shadowStrength");




        }

        Gradient defaultGradient;
        Font SpaceBTFont;

        public override void OnInspectorGUI()
        {

            base.OnInspectorGUI();
            //  Make it easier to grab for live debugging

            // Header logo area -------------------------

            NigiriLogo();

            EditorGUILayout.BeginVertical(titleBoxStyle);

            DrawUILine(Color.gray);


            EditorGUILayout.HelpBox("\nThis is a very early build of Nigiri. Please be patient and report bugs and suggestions!\n", MessageType.None);

            SpaceBTHeader("Preset Settings", TextTitleStyle, 20, SpaceBTFont, defaultGradient.Evaluate(0));
            EditorGUILayout.Separator();



            // Render settings
            NigiriFoldoutHeader("Render Settings", TextTitleStyle, ref showRenderSettings);

            //showRenderSettings = EditorGUILayout.Foldout(showRenderSettings, "Render Settings");
            if (showRenderSettings)
            {
                DrawRenderSettings();
            }




            EditorGUILayout.Separator();

            SpaceBTHeader("Scene Settings", TextTitleStyle, 20, SpaceBTFont, defaultGradient.Evaluate(0));
            EditorGUILayout.Separator();

            // Render settings


            // Environment settings
            NigiriFoldoutHeader("Environment Settings", TextTitleStyle, ref showEnvironmentSettings);
            if (showEnvironmentSettings)
            {
                DrawEnvironmentSettings();
            }

            EditorGUILayout.Separator();

            SpaceBTHeader("Trace Settings", TextTitleStyle, 20, SpaceBTFont, defaultGradient.Evaluate(0.25f));
            EditorGUILayout.Separator();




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
                // nigiriScript._renderSettings.visualizeReflections = false;

            }

            // // Shadow settings
            // NigiriFoldoutHeader("Shadow Settings", TextTitleStyle, ref showShadowSettings);
            // if (showShadowSettings)
            // {
            //     DrawShadowSettings();

            // }


            // EditorGUILayout.Separator();


            // Apply changes to the serializedProperty - always do this at the end of OnInspectorGUI.
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.EndVertical();

        }

        Cubemap currentCubemap;
        Editor cubemapEditor;

        void DrawEnvironmentSettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);

            EditorGUILayout.HelpBox("\nYou can assign a HDRI Cubemap for Image Based Lighting. Increase Sky Injection to add more sky color to darker areas of your image. \n", MessageType.Info);

            EditorGUILayout.Space();


            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.PropertyField(m_renderSettings_sunLight, new GUIContent(" Sun light"));
            EditorGUI.EndDisabledGroup();

            if (m_renderSettings_sunLight.objectReferenceValue != null)
            {
                EditorGUILayout.PropertyField(m_renderSettings_matchSunColor, new GUIContent(" Match scene Sun colour"));
                EditorGUILayout.PropertyField(m_renderSettings_sunColor, new GUIContent(" Sun colour"));
            }

            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(m_renderSettings_skyType, new GUIContent(" Sky type"));
            if (m_renderSettings_skyType.enumValueIndex == 0)
            {
                EditorGUILayout.PropertyField(m_renderSettings_skyCube, new GUIContent(" Sky cube"));
                if (m_renderSettings_skyCube.objectReferenceValue != null)
                {
                    if (cubemapEditor == null || currentCubemap != m_renderSettings_skyCube.objectReferenceValue)
                    {
                        currentCubemap = (Cubemap)m_renderSettings_skyCube.objectReferenceValue;
                        cubemapEditor = CreateEditor(m_renderSettings_skyCube.objectReferenceValue);
                    }
                    if (cubemapEditor != null) cubemapEditor.OnPreviewGUI(GUILayoutUtility.GetRect(150f, 150f), contentStyle);

                }
            }
            if (m_renderSettings_skyType.enumValueIndex == 2)
            {
                EditorGUILayout.PropertyField(m_renderSettings_matchSkyColor, new GUIContent(" Match Scene Sky Colour"));
                EditorGUILayout.PropertyField(m_renderSettings_skyColor, new GUIContent(" Sky colour"));
            }
            EditorGUILayout.PropertyField(m_renderSettings_skyInjection, new GUIContent(" Sky injection"));

            //Not Implemented
            EditorGUILayout.PropertyField(m_renderSettings_sunLightInjection, new GUIContent(" Sun light injection"));
            //EditorGUILayout.PropertyField(m_renderSettings_sphericalSunlight, new GUIContent(" Spherical sunlight"));

            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        void DrawRenderSettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.Space();
            //EditorGUILayout.PropertyField(m_renderSettings_renderMode, new GUIContent(" Render mode"));
            // EditorGUILayout.PropertyField(m_renderSettings_primaryVoxelization, new GUIContent(" Primary voxelization"));
            //Not working atm
            //EditorGUILayout.PropertyField(m_renderSettings_secondaryVoxelization, new GUIContent(" Secondary voxelization (currently broken)"));
            //   EditorGUILayout.PropertyField(m_renderSettings_PurePathtraceVR, new GUIContent(" Pure pathtrace VR"));
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(m_renderSettings_subsamplingRatio, new GUIContent(" Subsampling ratio"));
            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        void DrawGISettings()
        {
            EditorGUILayout.BeginVertical(contentStyle);
            EditorGUILayout.HelpBox("\nMore Cones, a smaller Ray step, more Bounces and a larger Cone Distance will reduce performance. Balance your perfomance and quality here! \n", MessageType.Info);

            EditorGUILayout.Space();

            EditorGUILayout.PropertyField(m_renderSettings_amountOfCones, new GUIContent(" Amount of cones"));

            //AutoCalculated Now
            //EditorGUILayout.PropertyField(m_renderSettings_coneAngle, new GUIContent(" Cone angle"));
            EditorGUILayout.PropertyField(m_renderSettings_rayOffsetGI, new GUIContent(" Ray offset GI"));
            EditorGUILayout.PropertyField(m_renderSettings_rayStepGI, new GUIContent(" Ray step GI"));
            EditorGUILayout.PropertyField(m_renderSettings_rayLength, new GUIContent(" Ray Length"));
            EditorGUILayout.PropertyField(m_renderSettings_rayWidth, new GUIContent(" Ray Width"));
            EditorGUILayout.PropertyField(m_renderSettings_maximumBounces, new GUIContent(" Maximum bounces"));
            EditorGUILayout.PropertyField(m_renderSettings_coneDistance, new GUIContent(" Cone Distance"));
            EditorGUILayout.PropertyField(m_renderSettings_GIGain, new GUIContent(" GI gain"));
            EditorGUILayout.PropertyField(m_renderSettings_NearLightGain, new GUIContent(" Near light gain"));

            EditorGUILayout.PropertyField(m_renderSettings_shadowDistance, new GUIContent(" Shadow Distance"));

            EditorGUILayout.PropertyField(m_renderSettings_shadowFalloff, new GUIContent(" Shadow falloff"));
            EditorGUILayout.PropertyField(m_renderSettings_shadowStrength, new GUIContent(" Shadow strength"));

            EditorGUILayout.PropertyField(m_renderSettings_depthStopOptimization, new GUIContent(" Depth stop optimization"));
            if (!m_renderSettings_depthStopOptimization.boolValue)
                EditorGUILayout.PropertyField(m_renderSettings_occlusionStrength, new GUIContent(" Occlusion strength"));



            NigiriFoldoutHeader("Optimizations", TextTitleStyle, Color.gray, ref showGIOptimizations);
            if (showGIOptimizations)
            {

                EditorGUILayout.PropertyField(m_gi_mask, new GUIContent(" Ray Density Mask"));
                if (m_gi_mask.objectReferenceValue != null)
                {
                    GUILayout.Label((Texture2D)m_gi_mask.objectReferenceValue, GUILayout.MaxWidth(64), GUILayout.MaxHeight(64));
                }
                EditorGUILayout.PropertyField(m_gi_SP, new GUIContent(" Second Pixel Checkerboard"));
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
                EditorGUILayout.HelpBox("\nA smaller Ray step and more Reflections steps will reduce performance. Balance your Reflection perfomance and quality here!\n", MessageType.Info);
                EditorGUILayout.PropertyField(m_optimizeReflections, new GUIContent(" Optimize reflections"));
                // if (m_traceReflections.boolValue) EditorGUILayout.PropertyField(m_renderSettings_skipPixel, new GUIContent(" Skip a pixel"));
                EditorGUILayout.PropertyField(m_rayOffset, new GUIContent(" Trace Offset"));
                EditorGUILayout.PropertyField(m_rayStep, new GUIContent(" Trace Step"));
                EditorGUILayout.PropertyField(m_reflectionGain, new GUIContent(" Gain"));
                EditorGUILayout.PropertyField(m_reflectionSteps, new GUIContent(" Distance"));
                //      EditorGUILayout.PropertyField(m_skyReflectionIntensity, new GUIContent(" Sky Intensity"));

                NigiriFoldoutHeader("Optimizations", TextTitleStyle, Color.gray, ref showReflectionOptimizations);
                if (showReflectionOptimizations)
                {
                    EditorGUILayout.PropertyField(m_reflection_mask, new GUIContent(" Ray Density Mask"));
                    if (m_reflection_mask.objectReferenceValue != null)
                    {
                        GUILayout.Label((Texture2D)m_reflection_mask.objectReferenceValue, GUILayout.MaxWidth(64), GUILayout.MaxHeight(64));

                    }
                    EditorGUILayout.PropertyField(m_reflection_SP, new GUIContent(" Second Pixel Checkerboard"));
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
                }
                else
                {
                }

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
                EditorGUILayout.HelpBox("\nSmaller Cone shadow angle, larger Shadow distance and a larger Shadow Fallow will decrease performance. Balance your Shadow perfomance and quality here!\n", MessageType.Info);
                EditorGUILayout.PropertyField(m_renderSettings_rayOffsetShadows, new GUIContent(" Ray offset shadows"));
                EditorGUILayout.PropertyField(m_renderSettings_coneShadowAngle, new GUIContent(" Cone shadow angle"));
                EditorGUILayout.PropertyField(m_renderSettings_shadowDistance, new GUIContent(" Shadow distance"));
                EditorGUILayout.PropertyField(m_renderSettings_shadowFalloff, new GUIContent(" Shadow falloff"));
                EditorGUILayout.PropertyField(m_renderSettings_shadowStrength, new GUIContent(" Shadow strength"));

                NigiriFoldoutHeader("Optimizations", TextTitleStyle, Color.gray, ref showShadowOptimizations);
                if (showShadowOptimizations)
                {
                    EditorGUILayout.PropertyField(m_shadow_mask, new GUIContent(" Ray Density Mask"));
                    if (m_shadow_mask.objectReferenceValue != null)
                    {
                        GUILayout.Label((Texture2D)m_shadow_mask.objectReferenceValue, GUILayout.MaxWidth(64), GUILayout.MaxHeight(64));

                    }

                    EditorGUILayout.PropertyField(m_shadow_SP, new GUIContent(" Second Pixel Checkerboard"));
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



            }

            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }


    }
#endif
}

