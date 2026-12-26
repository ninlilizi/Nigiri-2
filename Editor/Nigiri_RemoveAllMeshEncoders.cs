/// <summary>
/// NKLI     : Nigiri - Helper functions
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using UnityEngine;
using NKLI.Nigiri.SYS;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
using UnityEditor;
#endif

namespace NKLI.Nigiri.Tools
{
    public class Nigiri_RemoveAllMeshencoders : MonoBehaviour
    {
        /// <summary>
        /// Destroys all mesh encoder components in current scene
        ///  in order to access vertex/triangle/UV data
        /// </summary>
#if UNITY_EDITOR
        [MenuItem("Tools/Nigiri/Remove all mesh encoder components", false, 50)]
        public static void RemoveAllMeshencoders()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("<Nigiri> This function is only available in edit mode");
                return;
            }

            // Remove Mesh encoders
            Object[] allEncoders = Resources.FindObjectsOfTypeAll(typeof(Nigiri_MeshEncoder));
            int updateProgressCounter = 0;
            int encodersRemoved = 0;
            float totalEncoders = allEncoders.Length;
            foreach (Nigiri_MeshEncoder meshEncoder in Resources.FindObjectsOfTypeAll(typeof(Nigiri_MeshEncoder)) as Nigiri_MeshEncoder[])
            {
                if (updateProgressCounter > 9)
                {
                    EditorUtility.DisplayProgressBar("Nigiri", "Removing mesh encoders", encodersRemoved / totalEncoders);
                    updateProgressCounter = 0;
                }
                updateProgressCounter++;
                totalEncoders++;

                encodersRemoved++;
                GameObject go = meshEncoder.gameObject;
                meshEncoder.ShutdownWorker();
                try
                {
                    DestroyImmediate(meshEncoder, false);
                }
                catch {}

                // Mark gameObject as dirty
                EditorUtility.SetDirty(go);
                
            }
            EditorUtility.ClearProgressBar();

            // Mark scene as dirty
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            Debug.Log("<Nigiri> Removed " + encodersRemoved + " mesh encoders");

            // Reset counter
            if (ThreadManager.Exists()) ThreadManager.Instance().activeVoxelBakes = 0;

            // Optimize database
            Nigiri_PurgeExpiredFromVoxelDatastore.PurgeExpiredFromVoxelDatastore();
        }
#endif
    }
}
