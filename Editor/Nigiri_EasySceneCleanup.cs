using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace NKLI.Nigiri.Tools
{
    public class Nigiri_EasySceneCleanup : MonoBehaviour
    {
        /// <summary>
        /// Mesh Encode scripts requires object meshes to be imported with read/write flags enabled
        ///  in order to access vertex/triangle/UV data
        /// </summary>
#if UNITY_EDITOR
        [MenuItem("Tools/Nigiri/Remove all Nigiri components from scene", false, 51)]
        private static void EasySceneCleanup()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("<Nigiri> This function is only available in edit mode");
                return;
            }

            // Progress counters
            float totalIterations = 0;

            // Remove Mesh encoders
            UnityEngine.Object[] allMeshFilters = Resources.FindObjectsOfTypeAll(typeof(Nigiri_MeshEncoder));
            int updateProgressCounter = 0;
            totalIterations = allMeshFilters.Length;
            int encodersRemoved = 0;
            foreach (Nigiri_MeshEncoder meshEncoder in allMeshFilters)
            {
                if (updateProgressCounter > 9)
                {
                    EditorUtility.DisplayProgressBar("Nigiri - Easy scene cleanup", "Removing mesh encoders", encodersRemoved / totalIterations);
                    updateProgressCounter = 0;
                }
                updateProgressCounter++;

                encodersRemoved++;
                GameObject go = meshEncoder.gameObject;
                DestroyImmediate(meshEncoder);

                // Mark gameObject as dirty
                EditorUtility.SetDirty(go);
            }
            EditorUtility.ClearProgressBar();

            Debug.Log("<Nigiri> Removed " + encodersRemoved + " mesh encoders");

            // Remove Camera component
            GameObject cameraGameObject = GameObject.FindGameObjectWithTag("MainCamera");

            if (cameraGameObject is null)
            {
                Debug.LogError("Main scene camera must be tagged as 'MainCamera'");
                return;
            }

            Camera camera = cameraGameObject.GetComponent<Camera>();

            if (!(camera is null))
            {
                Nigiri_Camera nigiriCamera = camera.GetComponent<Nigiri_Camera>();
                

                if (!(nigiriCamera is null))
                {
                    GameObject go = nigiriCamera.gameObject;

                    try
                    {
                        DestroyImmediate(nigiriCamera);
                    }
                    catch
                    {
                        Debug.LogWarning("Unable to remove Nigiri_Camera component from Camera, you must remove this manually!");
                    }

                    // Mark gameObject as dirty
                    EditorUtility.SetDirty(go);
                }
            }

            // Remove directional lighting components
            foreach (Light light in Resources.FindObjectsOfTypeAll(typeof(Light)) as Light[])
            {
                GameObject go = light.gameObject;

                if (light.type == LightType.Directional)
                {
                    Nigiri_VolumetricLight volumeLight = light.GetComponent<Nigiri_VolumetricLight>();

                    if (!(volumeLight is null))
                    {
                        try
                        {
                            DestroyImmediate(volumeLight);
                        }
                        catch
                        {
                            Debug.LogWarning("Unable to remove Nigiri_VolumetricLight component from " + light.name + ", you must remove this manually!");
                        }
                    }
                }

                // Mark gameObject as dirty
                EditorUtility.SetDirty(go);
            }

            // Destroy manager
            GameObject manager = GameObject.Find("[Nigiri Manager]");

            if (!(manager is null))
            {
                DestroyImmediate(manager);
            }

            // Mark scene as dirty
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            Debug.Log("Finished removing Nigiri components from the scene");
        }
#endif
    }
}
