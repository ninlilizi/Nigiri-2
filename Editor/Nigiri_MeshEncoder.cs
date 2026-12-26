using System;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using NKLI.Nigiri;


namespace NKLI
{
#if UNITY_EDITOR
    [ExecuteInEditMode]
    [CustomEditor(typeof(Nigiri_MeshEncoder)), CanEditMultipleObjects]
    public class Nigiri_MeshEncoder_Editor : Nigiri_CommonEditor
    {
        public static Nigiri_MeshEncoder_Editor EditorHandle { get; private set; }

        /// Property references
        SerializedProperty m_meshIsStatic;
        SerializedProperty m_voxelImportance;
        SerializedProperty m_updatePollTime;
        SerializedProperty m_updateStyle;

        // Visualization references
        SerializedProperty e_visualizeVoxelMesh;
        SerializedProperty e_visualizeVoxelGrid;

        // Status
        SerializedProperty m_statusEncoder;
        SerializedProperty m_statusUpload;
        SerializedProperty m_storedVoxelCount;

        SerializedProperty _colorGradient;

        [SerializeField]
        Gradient defaultGradient;

        private Nigiri_MeshEncoder localEncoder;

    #region GetSettings
        /// <summary>
        /// Load all property references from main script
        /// </summary>
        void OnEnable()
        {
            SpaceBTFont = Resources.Load("UI/SpaceBT-Bold") as Font;
            defaultGradient = new Gradient();

            //Init();
            CreateGradient(defaultGradient);

            // Grab reference to item being inspected
            localEncoder = target as Nigiri_MeshEncoder;

            _colorGradient = serializedObject.FindProperty("_colorGradient");

            // Settings
            m_meshIsStatic = serializedObject.FindProperty("MeshIsStatic");
            m_updateStyle = serializedObject.FindProperty("UpdateStyle");
            m_updatePollTime = serializedObject.FindProperty("updatePollTime");
            m_voxelImportance = serializedObject.FindProperty("voxelImportance");

            // Visualization
            e_visualizeVoxelMesh = serializedObject.FindProperty("visualiseVoxelMesh");
            e_visualizeVoxelGrid = serializedObject.FindProperty("visualiseVoxelGrid");

            // Status
            m_statusEncoder = serializedObject.FindProperty("friendlyStatusBake");
            m_statusUpload = serializedObject.FindProperty("friendlyStatusUpload");
            m_storedVoxelCount = serializedObject.FindProperty("storedVoxelCount");
        }

    #endregion
        Font SpaceBTFont;

        void DrawEncodeSettings()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.PropertyField(m_meshIsStatic, new GUIContent(" Static object"));
                EditorGUILayout.PropertyField(m_voxelImportance, new GUIContent(" Sample importance"));
            }

            if (!m_meshIsStatic.boolValue)
            {
                if (!Application.isPlaying)
                {
                    EditorGUILayout.PropertyField(m_updateStyle, new GUIContent(" Update style"));
                }
                else
                {
                    if (m_meshIsStatic.boolValue)
                    {
                        if (m_updateStyle.enumValueIndex == 0)
                            EditorGUILayout.LabelField(" Settings unavailable in play mode (Static)");
                    }
                    else
                    {
                        if (m_updateStyle.enumValueIndex == 0)
                            EditorGUILayout.LabelField(" Settings unavailable in play mode (Low Cost)");
                        if (m_updateStyle.enumValueIndex == 1)
                            EditorGUILayout.LabelField(" Settings unavailable in play mode (Expensive Real-time)");
                    }
                }

                if (m_updateStyle.enumValueIndex == 0)
                    EditorGUILayout.PropertyField(m_updatePollTime, new GUIContent(" Update polling interval (ms)"));
            }
            else
            {
                EditorGUILayout.Separator();
                if (GUILayout.Button("Re-bake voxels / Update transform"))
                {
                    localEncoder.ManagerCallbackRestartEncoding(true);
                }
            }
        }

        void DrawVisuazliationOptions()
        {
            EditorGUILayout.PropertyField(e_visualizeVoxelMesh, new GUIContent(" Draw voxel volumes"));
            EditorGUILayout.PropertyField(e_visualizeVoxelGrid, new GUIContent(" Draw voxel grid"));
        }

        void DrawStatusTexts()
        {
            EditorGUILayout.LabelField(" Stored voxels: " + String.Format("{0:n0}", m_storedVoxelCount.intValue));

            EditorGUILayout.Separator();

            // Friendly bake status
            switch (m_statusEncoder.intValue)
            {
                case 0:
                    EditorGUILayout.LabelField(" Voxel payload: Startup");
                    break;
                case 1:
                    EditorGUILayout.LabelField(" Voxel payload: Real-time");
                    break;
                case 2:
                    EditorGUILayout.LabelField(" Voxel payload: Shutting down");
                    break;
                case 3:
                    EditorGUILayout.LabelField(" Voxel payload: Baking (Dynamic)");
                    break;
                case 4:
                    EditorGUILayout.LabelField(" Voxel payload: Baking (Failed)");
                    break;
                case 5:
                    EditorGUILayout.LabelField(" Voxel payload: Baking (Failed - Insufficient memory)");
                    break;
                case 6:
                    EditorGUILayout.LabelField(" Voxel payload: Baked (Dynamic Transform)");
                    break;
                case 7:
                    EditorGUILayout.LabelField(" Voxel payload: Decoding");
                    break;
                case 8:
                    EditorGUILayout.LabelField(" Voxel payload: Baked (Restored from database)");
                    break;
                case 9:
                    EditorGUILayout.LabelField(" Voxel payload: Re-bake pending");
                    break;
                case 10:
                    EditorGUILayout.LabelField(" Voxel payload: Restarting");
                    break;
                case 11:
                    EditorGUILayout.LabelField(" Voxel payload: No voxels");
                    break;
            }

            // Friendly upload status
            switch (m_statusUpload.intValue)
            {
                case 0:
                    EditorGUILayout.LabelField(" Voxel insertion: Startup");
                    break;
                case 1:
                    EditorGUILayout.LabelField(" Voxel insertion: Real-time");
                    break;
                case 2:
                    EditorGUILayout.LabelField(" Voxel insertion: Shutting down");
                    break;
                case 3:
                    EditorGUILayout.LabelField(" Voxel insertion: Waiting");
                    break;
                case 4:
                    EditorGUILayout.LabelField(" Voxel insertion: Stalled");
                    break;
                case 5:
                    EditorGUILayout.LabelField(" Voxel insertion: Inserting");
                    break;
                case 6:
                    EditorGUILayout.LabelField(" Voxel insertion: Cancelled (Deadlock detected)");
                    break;
                case 7:
                    EditorGUILayout.LabelField(" Voxel insertion: Done");
                    break;
                case 8:
                    EditorGUILayout.LabelField(" Voxel insertion: Restarting");
                    break;
                case 9:
                    EditorGUILayout.LabelField(" Voxel insertion: No voxels");
                    break;
            }
        }

        Nigiri_MeshEncoder nigiriEncoderScript;

        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            //  Make it easier to grab for live debugging
            EditorHandle = this;
            nigiriEncoderScript = (Nigiri_MeshEncoder)target;

            // Header logo area -------------------------

            NigiriLogo();

            EditorGUILayout.BeginVertical(titleBoxStyle);


            SpaceBTHeader("Encoder Settings", TextTitleStyle, 20, SpaceBTFont, nigiriEncoderScript._colorGradient.Evaluate(0));
            EditorGUILayout.Separator();

            DrawEncodeSettings();
            EditorGUILayout.Separator();

            DrawUILine(Color.gray);
            // ------------------------------------------

            SpaceBTHeader("Visualization Options", TextTitleStyle, 20, SpaceBTFont, nigiriEncoderScript._colorGradient.Evaluate(0.5f));
            EditorGUILayout.Separator();

            DrawVisuazliationOptions();
            EditorGUILayout.Separator();

            DrawUILine(Color.gray);
            // ------------------------------------------

            SpaceBTHeader("Status", TextTitleStyle, 20, SpaceBTFont, nigiriEncoderScript._colorGradient.Evaluate(0.75f));
            EditorGUILayout.Separator();

            DrawStatusTexts();
            EditorGUILayout.Separator();

            DrawUILine(Color.gray);
            // ------------------------------------------


            // Apply changes to the serializedProperty - always do this at the end of OnInspectorGUI.
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.EndVertical();

        }
    }
#endif
}