using UnityEditor;
using UnityEngine;
using NKLI.Nigiri;

namespace NKLI.Nigiri.SVO
{
#if UNITY_EDITOR
    [CustomEditor(typeof(OctreeManager))]
    public class OctreeManager_Editor : Nigiri_CommonEditor
    {
        public static OctreeManager_Editor EditorHandle { get; private set; }

        /// Property references

        // Voxelization
        SerializedProperty m_OctreeAreaSize;
        SerializedProperty m_theVoxelSize;
        SerializedProperty m_OctreeVRAMSizeMB;
        SerializedProperty m_mipFilterMode;
        SerializedProperty m_emissiveIntensity;

        SerializedProperty _colorGradient;

        [SerializeField]
        Gradient defaultGradient;

        private OctreeManager localManager;


        #region GetSettings
        /// <summary>
        /// Load all property references from main script
        /// </summary>
        void OnEnable()
        {
            SpaceBTFont = Resources.Load("UI/SpaceBT-Bold") as Font;
            defaultGradient = new Gradient();

            // Grab reference to item being inspected
            localManager = target as OctreeManager;

            //Init();
            CreateGradient(defaultGradient);

            _colorGradient = serializedObject.FindProperty("_colorGradient");

            // Voxelization
            m_OctreeAreaSize = serializedObject.FindProperty("OctreeAreaSize");
            m_theVoxelSize = serializedObject.FindProperty("theVoxelSize");
            m_OctreeVRAMSizeMB = serializedObject.FindProperty("OctreeVRAMSizeMB");
            m_mipFilterMode = serializedObject.FindProperty("mipFilterMode");
            m_emissiveIntensity = serializedObject.FindProperty("EmissiveIntensity");
        }

    #endregion
        Font SpaceBTFont;


        void DrawVoxelizationSettings()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.PropertyField(m_OctreeAreaSize, new GUIContent(" Area size"));
                EditorGUILayout.PropertyField(m_theVoxelSize, new GUIContent(" Voxel size"));
                EditorGUILayout.PropertyField(m_OctreeVRAMSizeMB, new GUIContent(" Octree memory size (MB)"));
            }
            else
            {
                EditorGUILayout.LabelField(" Some options hidden due to being in play mode");
            }
            EditorGUILayout.PropertyField(m_mipFilterMode, new GUIContent(" Mipmap filtering mode"));
            EditorGUILayout.PropertyField(m_emissiveIntensity, new GUIContent(" Emissive intensity"));
        }

        OctreeManager nigiriThreadManagerScript;

        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            //  Make it easier to grab for live debugging
            EditorHandle = this;
            nigiriThreadManagerScript = (OctreeManager)target;

            // Header logo area -------------------------

            NigiriLogo();

            EditorGUILayout.BeginVertical(titleBoxStyle);


            SpaceBTHeader("Voxelization settings", TextTitleStyle, 20, SpaceBTFont, nigiriThreadManagerScript._colorGradient.Evaluate(0));
            EditorGUILayout.Separator();

            DrawVoxelizationSettings();
            EditorGUILayout.Separator();

            DrawUILine(Color.gray);

            if (!Application.isPlaying)
            {
                if (GUILayout.Button("Rebake entire scene"))
                {
                    localManager.IRecreateOctree(true, true);
                }
                EditorGUILayout.Separator();
            }
            // ------------------------------------------


            // Apply changes to the serializedProperty - always do this at the end of OnInspectorGUI.
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.EndVertical();

        }
    }
#endif
}