
using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using NKLI.Nigiri.SVO;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UltraLiteDB;


namespace NKLI.Nigiri.Tools
{
    public class Nigiri_PurgeExpiredFromVoxelDatastore : MonoBehaviour
    {
#if UNITY_EDITOR
        /// <summary>
        /// Mesh Encode scripts requires object meshes to be imported with read/write flags enabled
        ///  in order to access vertice/tri/uv data
        /// </summary>
        [MenuItem("Tools/Nigiri/Optimize voxel datastore", false, 30)]
        public static void PurgeExpiredFromVoxelDatastore()
        {
            // We need this
            if (!OctreeManager.Exists())
            {
                Debug.LogError("<Nigiri> Unable to proceed as no OctreeManager in scene!");
                return;
            }

            if (Application.isPlaying)
            {
                Debug.LogError("<Nigiri> This function is only available in edit mode");
                return;
            }

            string outputStatusText = "<Nigiri> Optimizating database" + Environment.NewLine;

            // Progress counters
            int updateProgressCounter = 0;
            float currentIteration = 0;
            float totalIterations = 0;


            // Build encoder key list
            UnityEngine.Object[] allMeshEncoders = Resources.FindObjectsOfTypeAll(typeof(Nigiri_MeshEncoder));
            updateProgressCounter = 0;
            currentIteration = 0;
            totalIterations = allMeshEncoders.Length;
            List<String> encoderKeys = new List<string>();
            foreach (Nigiri_MeshEncoder meshEncoder in allMeshEncoders as Nigiri_MeshEncoder[])
            {
                if (updateProgressCounter > 9)
                {
                    EditorUtility.DisplayProgressBar("Nigiri - Optimizing database", "Collecting mesh encoders", currentIteration / totalIterations);
                    updateProgressCounter = 0;
                    
                }
                updateProgressCounter++;
                currentIteration++;

                encoderKeys.Add(meshEncoder.DataCacheTargetKey);
            }
            EditorUtility.ClearProgressBar();

            outputStatusText += encoderKeys.Count + " keys found in scene" + Environment.NewLine;


            // Retrieve voxel payloads
            EditorUtility.DisplayProgressBar("Nigiri - Optimizing database", "Finding documents", 0.5f);
            List<BsonDocument> allEncoded = new List<BsonDocument>(OctreeManager.Instance().DatabaseCollection.FindAll());
            EditorUtility.ClearProgressBar();

            outputStatusText += allEncoded.Count + " records loaded from datastore" + Environment.NewLine;


            // Compare and purge
            int marked = 0;
            updateProgressCounter = 0;
            currentIteration = 0;
            totalIterations = allEncoded.Count;
            foreach (BsonDocument document in allEncoded)
            {
                if (updateProgressCounter > 9)
                {
                    EditorUtility.DisplayProgressBar("Nigiri - Optimizing database", "Removing from database", currentIteration / totalIterations);
                    updateProgressCounter = 0;
                }
                updateProgressCounter++;
                currentIteration++;

                // Get value
                document.TryGetValue("_id", out BsonValue value);

                // Test if exists in scene and delete
                if (!encoderKeys.Contains(value))
                {
                    marked++;
                    OctreeManager.Instance().DatabaseCollection.Delete(Query.EQ("_id", value));
                }
            }
            EditorUtility.ClearProgressBar();

            outputStatusText += marked + " entries removed from datastore" + Environment.NewLine;


            // Refetch all remaining enties
            EditorUtility.DisplayProgressBar("Nigiri - Optimizing database", "Finding documents", 0.5f);
            allEncoded = new List<BsonDocument>(OctreeManager.Instance().DatabaseCollection.FindAll());
            EditorUtility.ClearProgressBar();

            // Close and delete database
            OctreeManager.Instance().CloseDataStore();
            string DataSceneLocation = Application.streamingAssetsPath;
            string DataCacheLocation = DataSceneLocation + "/Nigiri";
            string DatabaseFileName = DataCacheLocation + "/Voxels-" + SceneManager.GetActiveScene().name + ".db";
            File.Delete(DatabaseFileName);

            // Create and open new database
            OctreeManager.OpenDataStore();
            OctreeManager.Instance().DatabaseCollection.EnsureIndex("_id", true);

            int repackedCount = 0;
            updateProgressCounter = 0;
            currentIteration = 0;
            totalIterations = allEncoded.Count;
            foreach (BsonDocument document in allEncoded)
            {
                if (updateProgressCounter > 9)
                {
                    EditorUtility.DisplayProgressBar("Nigiri - Optimizing database", "Writing data", currentIteration / totalIterations);
                    updateProgressCounter = 0;
                }
                updateProgressCounter++;
                currentIteration++;

                // Get values
                document.TryGetValue("_id", out BsonValue value_id);
                document.TryGetValue("dat", out BsonValue value_key);

                // Build record
                var voxelEntry = new BsonDocument();
                voxelEntry["_id"] = value_id.AsString;
                voxelEntry["dat"] = value_key.AsBinary;

                // Store record
                OctreeManager.Instance().DatabaseCollection.Upsert(voxelEntry);

                repackedCount++;
            }
            EditorUtility.ClearProgressBar();

            // Close
            OctreeManager.Instance().CloseDataStore();

            // Done
            outputStatusText += "Repacked " + repackedCount + " entries into datastore";
            Debug.Log(outputStatusText);

            // Clear memory cache
            OctreeManager.Instance().ClearsDatastoreDictionaries();
            OctreeManager.OpenDataStore();
        }
#endif
    }
}
