/// <summary>
/// NKLI     : Nigiri - Helper functions
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using NKLI.Nigiri.SVO;
using NKLI.Nigiri.SYS;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace NKLI.Nigiri.Tools
{
    public class Nigiri_EasySceneSetup : MonoBehaviour
    {
        /// <summary>
        /// Mesh Encode scripts requires object meshes to be imported with read/write flags enabled
        ///  in order to access vertex/triangle/UV data
        /// </summary>
#if UNITY_EDITOR
        [MenuItem("Tools/Nigiri/Easy scene setup", false, 11)]
        private static void EasySceneSetup()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("<Nigiri> This function is only available in edit mode");
                return;
            }

            // First ensure meshes have correct flags
            Nigiri_ReImportSceneMesh.EnableReadFlagsOnMeshes();

            // Progress counters
            int updateProgressCounter = 0;
            float currentIteration = 0;
            float totalIterations = 0;


            // Create Management object if doesn't exist
            GameObject manager = GameObject.Find("[Nigiri Manager]");

            if (manager is null)
            {
                manager = new GameObject();
                manager.name = "[Nigiri Manager]";
            }

            // Populate management object
            OctreeManager octreeManager = manager.GetComponent<OctreeManager>();

            if (octreeManager is null)
            {
                octreeManager = manager.AddComponent<OctreeManager>();
            }

            ThreadManager threadManager = manager.GetComponent<ThreadManager>();

            if (threadManager is null)
            {
                threadManager = manager.AddComponent<ThreadManager>();
            }

            // Setup directional lighting
            UnityEngine.Object[] allLights = Resources.FindObjectsOfTypeAll(typeof(Light));
            updateProgressCounter = 0;
            currentIteration = 0;
            totalIterations = allLights.Length;
            bool directionalLightFound = false;
            foreach (Light light in allLights as Light[])
            {
                if (updateProgressCounter > 9)
                {
                    EditorUtility.DisplayProgressBar("Nigiri - Easy scene setup", "Searching lights", currentIteration / totalIterations);
                    updateProgressCounter = 0;
                }
                updateProgressCounter++;
                currentIteration++;

                if (light.type == LightType.Directional)
                {
                    directionalLightFound = true;
                    Nigiri_VolumetricLight volumeLight = light.gameObject.GetComponent<Nigiri_VolumetricLight>();

                    if (volumeLight is null)
                    {
                        light.gameObject.AddComponent<Nigiri_VolumetricLight>();

                        // Mark gameObject as dirty
                        EditorUtility.SetDirty(light.gameObject);
                    }
                }
            }
            EditorUtility.ClearProgressBar();

            if (!directionalLightFound)
            {
                Debug.LogError("<Nigiri> Scene must have a main direction light added");
                return;
            }

            // Setup camera
            GameObject cameraGameObject = GameObject.FindGameObjectWithTag("MainCamera");

            if (cameraGameObject is null)
            {
                Debug.LogError("Main scene camera must be tagged as 'MainCamera'");
                return;
            }

            Camera camera = cameraGameObject.GetComponent<Camera>();

            if (camera is null)
            {
                camera = cameraGameObject.AddComponent<Camera>();
            }

            camera.renderingPath = RenderingPath.DeferredShading;
            camera.allowHDR = true;
            camera.allowMSAA = false;

            Nigiri_Camera nigiriCamera = cameraGameObject.GetComponent<Nigiri_Camera>();

            if (nigiriCamera is null)
            {
                nigiriCamera = cameraGameObject.AddComponent<Nigiri_Camera>();

                // Mark gameObject as dirty
                EditorUtility.SetDirty(cameraGameObject);
            }

            // Setup mesh encoders
            Bounds GIAreaBounds = new Bounds();

            UnityEngine.Object[] allMeshFilters = Resources.FindObjectsOfTypeAll(typeof(MeshFilter));
            updateProgressCounter = 0;
            currentIteration = 0;
            totalIterations = allMeshFilters.Length;
            int addedMeshCount = 0;
            int noRendererCount = 0;
            int totalParsedCount = 0;
            foreach (MeshFilter mesh in Resources.FindObjectsOfTypeAll(typeof(MeshFilter)) as MeshFilter[])
            {
                if (updateProgressCounter > 9)
                {
                    EditorUtility.DisplayProgressBar("Nigiri - Easy scene setup", "Adding mesh encoders", currentIteration / totalIterations);
                    updateProgressCounter = 0;
                }
                updateProgressCounter++;
                currentIteration++;

                // Skip if the MeshFilter lacks a mesh assignment
                if (!(mesh.sharedMesh is null) && mesh.sharedMesh.vertices.Length > 0)
                {
                    // Default
                    bool addEncoder = false;

                    totalParsedCount++;

                    // Calculate transformed bounds of mesh
                    Bounds bounds = SetBounds(mesh);

                    GIAreaBounds.SetMinMax(
                            new Vector3(Mathf.Min(GIAreaBounds.min.x, bounds.min.x), Mathf.Min(GIAreaBounds.min.y, bounds.min.y), Mathf.Min(GIAreaBounds.min.z, bounds.min.z)),
                            new Vector3(Mathf.Max(GIAreaBounds.max.x, bounds.max.x), Mathf.Max(GIAreaBounds.max.y, bounds.max.y), Mathf.Max(GIAreaBounds.max.z, bounds.max.z)));


                    // Try to find a LOD group
                    LODGroup lodGroup = mesh.gameObject.GetComponentInParent<LODGroup>();

                    if (!(lodGroup is null))
                    {
                        // Get Renderer attached to LOD0
                        LOD[] lods = lodGroup.GetLODs();
                        Renderer lod0Renderer = lods[0].renderers[0];

                        // Test if matches current object
                        if (mesh.GetComponent<Renderer>() == lod0Renderer) addEncoder = true;
                    }
                    else
                    {
                        addEncoder = true;
                    }

                    // We also want to fetch the renderer
                    MeshRenderer renderer = mesh.GetComponent<MeshRenderer>();

                    // Test if the object is both active and also contains a renderer
                    if (addEncoder && mesh.gameObject.activeInHierarchy && renderer != null)
                    {
                        // Only if the renderer is enabled
                        if (renderer.enabled)
                        {
                            Nigiri_MeshEncoder meshEncoder = mesh.gameObject.GetComponent<Nigiri_MeshEncoder>();

                            if (meshEncoder is null)
                            {
                                meshEncoder = mesh.gameObject.AddComponent<Nigiri_MeshEncoder>();

                                // Mark gameObject as dirty
                                EditorUtility.SetDirty(mesh.gameObject);

                                addedMeshCount++;
                            }
                        }
                    }
                    else if (renderer is null)
                    {
                        noRendererCount++;
                    }
                }
            }
            EditorUtility.ClearProgressBar();

            // Setup skinned mesh renderers
            UnityEngine.Object[] allSkinnedMeshFilters = Resources.FindObjectsOfTypeAll(typeof(SkinnedMeshRenderer));
            updateProgressCounter = 0;
            currentIteration = 0;
            totalIterations = allSkinnedMeshFilters.Length;
            foreach (SkinnedMeshRenderer mesh in Resources.FindObjectsOfTypeAll(typeof(SkinnedMeshRenderer)) as SkinnedMeshRenderer[])
            {
                // Calculate transformed bounds of mesh
                Bounds bounds = SetBounds(mesh);

                GIAreaBounds.SetMinMax(
                    new Vector3(Mathf.Min(GIAreaBounds.min.x, bounds.min.x), Mathf.Min(GIAreaBounds.min.y, bounds.min.y), Mathf.Min(GIAreaBounds.min.z, bounds.min.z)),
                    new Vector3(Mathf.Max(GIAreaBounds.max.x, bounds.max.x), Mathf.Max(GIAreaBounds.max.y, bounds.max.y), Mathf.Max(GIAreaBounds.max.z, bounds.max.z)));

                if (updateProgressCounter > 9)
                {
                    EditorUtility.DisplayProgressBar("Nigiri - Easy scene setup", "Adding mesh encoders", currentIteration / totalIterations);
                    updateProgressCounter = 0;
                }
                updateProgressCounter++;
                currentIteration++;

                // Skip if the MeshFilter lacks a mesh assignment
                if (!(mesh.sharedMesh is null) && mesh.sharedMesh.vertices.Length > 0)
                {
                    totalParsedCount++;

                    // Test if the object is both active and also contains a renderer
                    if (mesh.gameObject.activeInHierarchy)
                    {
                        // Only if the renderer is enabled
                        if (mesh.enabled)
                        {
                            Nigiri_MeshEncoder meshEncoder = mesh.gameObject.GetComponent<Nigiri_MeshEncoder>();

                            if (meshEncoder is null)
                            {
                                meshEncoder = mesh.gameObject.AddComponent<Nigiri_MeshEncoder>();
                                meshEncoder.MeshType = Nigiri_MeshEncoder.MeshTypes.SkinnedMeshRenderer;
                                meshEncoder.UpdateStyle = Nigiri_MeshEncoder.UpdateStyleModes.ExpensiveRealtime;
                                meshEncoder.OnEnable();

                                // Mark gameObject as dirty
                                EditorUtility.SetDirty(mesh.gameObject);

                                addedMeshCount++;
                            }
                        }
                    }
                }
            }
            EditorUtility.ClearProgressBar();

            // Calculate final GI area size
            Vector3 center = new Vector3(Mathf.Abs(GIAreaBounds.center.x), Mathf.Abs(GIAreaBounds.center.y), Mathf.Abs(GIAreaBounds.center.z));
            float size = Mathf.Max(center.x + GIAreaBounds.extents.x, Mathf.Max(center.y + GIAreaBounds.extents.y, center.z + GIAreaBounds.extents.z));
            octreeManager.SetGIAreaSize(size * 2);

            // Mark scene as dirty
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            // Debug output text
            Debug.Log("<Nigiri> Added mesh encoder component to " + addedMeshCount + " game objects" + 
                Environment.NewLine + totalParsedCount + " total game objects parsed" +
                Environment.NewLine + "Skipped " + addedMeshCount + " game objects as missing MeshRenderer component");

            Debug.Log("Completed easy scene setup. It may take some time for newly added mesh encoders to finish baking");
        }


        private static Bounds SetBounds(MeshFilter meshFilter)
        {
            meshFilter.sharedMesh.RecalculateBounds();
            Bounds bounds = meshFilter.sharedMesh.bounds;

            Vector3[] sourcePoints = new Vector3[8];

            // Get the unrotated points
            sourcePoints[0] = new Vector3(bounds.min.x, bounds.min.y, bounds.min.z); // Bot left near
            sourcePoints[1] = new Vector3(bounds.max.x, bounds.min.y, bounds.min.z); // Bot right near
            sourcePoints[2] = new Vector3(bounds.min.x, bounds.max.y, bounds.min.z); // Top left near
            sourcePoints[3] = new Vector3(bounds.max.x, bounds.max.y, bounds.min.z); // Top right near
            sourcePoints[4] = new Vector3(bounds.min.x, bounds.min.y, bounds.max.z); // Bot left far
            sourcePoints[5] = new Vector3(bounds.max.x, bounds.min.y, bounds.max.z); // Bot right far
            sourcePoints[6] = new Vector3(bounds.min.x, bounds.max.y, bounds.max.z); // Top left far
            sourcePoints[7] = new Vector3(bounds.max.x, bounds.max.y, bounds.max.z); // Top right far

            return GeometryUtility.CalculateBounds(sourcePoints, meshFilter.gameObject.GetComponent<Transform>().localToWorldMatrix);
        }

        private static Bounds SetBounds(SkinnedMeshRenderer meshSkin)
        {
            meshSkin.sharedMesh.RecalculateBounds();
            Bounds bounds = meshSkin.sharedMesh.bounds;

            Vector3[] sourcePoints = new Vector3[8];

            // Get the unrotated points
            sourcePoints[0] = new Vector3(bounds.min.x, bounds.min.y, bounds.min.z); // Bot left near
            sourcePoints[1] = new Vector3(bounds.max.x, bounds.min.y, bounds.min.z); // Bot right near
            sourcePoints[2] = new Vector3(bounds.min.x, bounds.max.y, bounds.min.z); // Top left near
            sourcePoints[3] = new Vector3(bounds.max.x, bounds.max.y, bounds.min.z); // Top right near
            sourcePoints[4] = new Vector3(bounds.min.x, bounds.min.y, bounds.max.z); // Bot left far
            sourcePoints[5] = new Vector3(bounds.max.x, bounds.min.y, bounds.max.z); // Bot right far
            sourcePoints[6] = new Vector3(bounds.min.x, bounds.max.y, bounds.max.z); // Top left far
            sourcePoints[7] = new Vector3(bounds.max.x, bounds.max.y, bounds.max.z); // Top right far

            return GeometryUtility.CalculateBounds(sourcePoints, meshSkin.gameObject.GetComponent<Transform>().localToWorldMatrix);
        }

#endif
    }
}
