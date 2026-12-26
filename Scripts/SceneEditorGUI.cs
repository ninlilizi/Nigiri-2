/// <summary>
/// NKLI     : Nigiri - Scene view GUI
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using UnityEditor;
using UnityEngine;

namespace NKLI.Nigiri
{
#if UNITY_EDITOR
    public class SceneEditorGUI : EditorWindow
    {
        // GUI images to display processing status
        public static Texture GUIBusyStatus;

        public static void OnSceneBusyStatus(SceneView sceneview)
        {
            Handles.BeginGUI();
            Rect headerRect = GetWindow<SceneView>().camera.pixelRect;
            GUI.DrawTexture(new Rect(headerRect.x, GetWindow<SceneView>().camera.scaledPixelHeight - 64, 64, 64), GUIBusyStatus, ScaleMode.ScaleToFit, true, 0.0F);
            Handles.EndGUI();
        }
    }
#endif
}
