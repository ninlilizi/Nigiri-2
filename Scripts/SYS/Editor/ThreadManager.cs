/// <summary>
/// NKLI     : Nigiri - Thread manager
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace NKLI.Nigiri.SYS
{
    [CustomEditor(typeof(ThreadManager))]
    public class ThreadManager_Editor : Nigiri_CommonEditor
    {
        public static ThreadManager_Editor EditorHandle { get; private set; }

        /// Property references

        // Thread settings
        SerializedProperty m_processingQueue;
        SerializedProperty m_encoderWorkersProcessing;
        SerializedProperty m_encoderWorkersQueued;
        SerializedProperty m_activeTasks;
        SerializedProperty m_activeVoxelBakes;

#region GetSettings
        /// <summary>
        /// Load all property references from main script
        /// </summary>
        void OnEnable()
        {
            SpaceBTFont = Resources.Load("UI/SpaceBT-Bold") as Font;

            // Thread settings
            m_processingQueue = serializedObject.FindProperty("meshEncoderInitQueueLength");
            m_encoderWorkersProcessing = serializedObject.FindProperty("encoderWorkersProcessing");
            m_encoderWorkersQueued = serializedObject.FindProperty("encoderWorkersQueued");
            m_activeTasks = serializedObject.FindProperty("activeTasks");
            m_activeVoxelBakes = serializedObject.FindProperty("activeVoxelBakes");
        }

#endregion
        Font SpaceBTFont;


        void DrawStatusTexts()
        {
            // Avoid value under-runs
            if (m_activeVoxelBakes.intValue < 0) m_activeVoxelBakes.intValue = 0;

            // Draw items
            EditorGUILayout.LabelField(" Startup queue size: " + m_processingQueue.intValue);
            EditorGUILayout.LabelField(" Encode workers queued: " + m_encoderWorkersQueued.intValue);
            EditorGUILayout.LabelField(" Encode workers processing: " + m_encoderWorkersProcessing.intValue);
            EditorGUILayout.LabelField(" Active tasks: " + m_activeTasks.intValue);
            EditorGUILayout.LabelField(" Active bakes: " + m_activeVoxelBakes.intValue);
        }


#pragma warning disable IDE0052 // Remove unread private members
        ThreadManager nigiriThreadManagerScript;
#pragma warning restore IDE0052 // Remove unread private members


        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            //  Make it easier to grab for live debugging
            EditorHandle = this;
            nigiriThreadManagerScript = (ThreadManager)target;


            EditorGUILayout.BeginVertical(titleBoxStyle);

            SpaceBTHeader("Status", TextTitleStyle, 20, SpaceBTFont, new Color(255, 253, 102));
            EditorGUILayout.Separator();

            DrawStatusTexts();
            EditorGUILayout.Separator();

            // ------------------------------------------


            // Apply changes to the serializedProperty - always do this at the end of OnInspectorGUI.
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.EndVertical();
        }
    }
}
#endif