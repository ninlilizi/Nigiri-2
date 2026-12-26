/// <summary>
/// NKLI     : Nigiri - Helper functions
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Collections.Generic;

namespace NKLI.Nigiri.Tools
{
    public class Nigiri_ReImportSceneMesh : MonoBehaviour
    {
        /// <summary>
        /// Mesh Encode scripts requires object meshes to be imported with read/write flags enabled
        ///  in order to access vertex/triangle/UV data
        /// </summary>
#if UNITY_EDITOR
        [MenuItem("Tools/Nigiri/Re-import scene meshes with read flags enabled", false, 10)]
        public static void EnableReadFlagsOnMeshes()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("<Nigiri> This function is only available in edit mode");
                return;
            }

            int processed = 0;
            int reimported = 0;
            int skippedReadable = 0;
            int skippedNoImporter = 0;
            int skippedNoFile = 0;

            MeshFilter[] meshes = Resources.FindObjectsOfTypeAll(typeof(MeshFilter)) as MeshFilter[];

            // Progress counters
            int updateProgressCounter = 0;
            float currentIteration = 0;
            float totalIterations = meshes.Length;

            foreach (MeshFilter mesh in meshes)
            {
                // Progress bar
                if (updateProgressCounter > 9)
                {
                    EditorUtility.DisplayProgressBar("Nigiri - Easy scene setup", "Updating mesh import settings", currentIteration / totalIterations);
                    updateProgressCounter = 0;
                }
                updateProgressCounter++;
                currentIteration++;

                // Get model import settings
                string assetPath = AssetDatabase.GetAssetPath(mesh).ToLower();
                int assetStartIndex = assetPath.LastIndexOf(".");

                if (assetStartIndex > 0)
                {
                    string assetExtension = assetPath.Substring(assetStartIndex).ToLower();

                    switch (assetExtension)
                    {
                        case ".fbx":
                        case ".obj":
                            ModelImporter assetModelImporter = AssetImporter.GetAtPath(assetPath) as ModelImporter;

                            if (assetModelImporter != null)
                            {
                                // Let's only reimport the ones that really need it
                                if (!assetModelImporter.isReadable)
                                {
                                    // Enable read/write flag
                                    assetModelImporter.isReadable = true;

                                    // Reimport
                                    AssetDatabase.ImportAsset(assetPath);

                                    reimported++;
                                }
                                else
                                    skippedReadable++;
                            }
                            else
                            {
                                skippedNoImporter++;
                            }

                            break;
                        case ".prefab":
                            // Collect file paths stored in prefab
                            string[] dependencies = AssetDatabase.GetDependencies(assetPath, true);

                            // Recurse through list, same as above
                            foreach (string depPath in dependencies)
                            {
                                int startindex = depPath.LastIndexOf(".");

                                if (startindex > 0)
                                {
                                    string ext = depPath.Substring(startindex).ToLower();

                                    if (ext == ".fbx" || ext == ".obj")
                                    {
                                        ModelImporter importer = AssetImporter.GetAtPath(depPath) as ModelImporter;

                                        if (!(importer is null))
                                        {
                                            // Let's only reimport the ones that really need it
                                            if (!importer.isReadable)
                                            {
                                                // Enable read/write flag
                                                importer.isReadable = true;

                                                // Reimport
                                                AssetDatabase.ImportAsset(depPath);

                                                reimported++;
                                            }
                                            else
                                                skippedReadable++;
                                        }
                                        else
                                        {
                                            skippedNoImporter++;
                                        }
                                    }
                                }
                            }

                            break;
                    }
                }

                processed++;
            }

            // Close progress bar
            EditorUtility.ClearProgressBar();

            // Ensure everything is re-imported
            AssetDatabase.Refresh();

            // Quick job report
            Debug.Log("Reimport processes completed" + Environment.NewLine + "Meshes processed: " + processed + Environment.NewLine + "Successfully updated: " + reimported + Environment.NewLine + "Skipped (Already readable): " + skippedReadable + Environment.NewLine + "Skipped (Bad Importer): " + skippedNoImporter + Environment.NewLine + "Skipped (No File): " + skippedNoFile);
        }
#endif
    }
}
