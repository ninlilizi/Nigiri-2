/// <summary>
/// NKLI     : Nigiri - Octree manager
/// Copywrite: Abigail Sara Hocking of Newbury, 2020.
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using System.IO;
using System.Threading.Tasks;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using UltraLiteDB;
using NKLI.Nigiri.SYS;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif




namespace NKLI.Nigiri.SVO
{
    [Serializable]
    [ExecuteAlways]
    public class OctreeManager : MonoBehaviour
    {
#pragma warning disable UNT0013 // Remove invalid SerializeField attribute
        // SVO Tree object
        [NonSerialized]
        public Tree SVO;

        // Singleton instance
        private static OctreeManager _instance;

        // Voxelization properties
        [SerializeField]
        [Range(10.0f, 4096f)]
        [Tooltip("Width of a single axis of the world-space size of the GI covered area, centered on zero")]
        public float OctreeAreaSize = 1024;
        [SerializeField]
        private float OctreeAreaSize_Cached = 1024;

        public enum VoxelSize
        {
            tiny, small, medium, large, Xlarge
        }


        [SerializeField]
        [Tooltip("Specify the size of the voxels")]
        public VoxelSize theVoxelSize = VoxelSize.medium;
        [SerializeField]
        private VoxelSize theVoxelSize_Cached = VoxelSize.medium;

        [HideInInspector]
        [SerializeField]
        [Range(2, 14)]
        [Tooltip("Max traversal depth of the SVO")]
        public uint OctreeMaxDepth = 10;

        [SerializeField]
        [Range(16, 1024)]
        public int OctreeVRAMSizeMB = 128;
        [SerializeField]
        [HideInInspector]
#pragma warning disable IDE0052 // Remove unread private members
        private int OctreeVRAMSizeMB_Cached;
#pragma warning restore IDE0052 // Remove unread private members

        [SerializeField]
        [HideInInspector]
        [Range(0.0f, 8)]
        public float EmissiveIntensity = 1.0f;

        [SerializeField]
        [HideInInspector]
        [Range(0, 1f)]
        public float shadowStrength = .99f;

        [HideInInspector]
        public float globalVoxelSize = 0.5f; // Used exclusively for full-scene encodes
        [HideInInspector]
        public float nodeSize;
        [HideInInspector]
        public float nodeResolution;

        public enum AverageOrAniso { None, Linear, Ansiotropic }

        [SerializeField]
        [Tooltip("SVO Mip Map Filtering Mode")]
        public AverageOrAniso mipFilterMode = AverageOrAniso.Ansiotropic;

        // List of Ray-tracer objects being managed
        [NonSerialized] private Dictionary<Nigiri_Camera, Raytracer> managed_Nigiri_Raytracer;
        [NonSerialized] private Dictionary<Raytracer, SSRT> managed_Nigiri_SSRT;
        [NonSerialized] private Dictionary<Nigiri_MeshEncoder, Voxelizer> managed_Nigiri_Voxelizer;

        // List of Nigiri_Volumetrics objects registered
        [NonSerialized] private Dictionary<Nigiri_Camera, NKLI_Nigiri_Volumetrics> managedNigiri_Volumetrics;

        // List of Nigiri_Camera objects registered to receive callbacks
        [NonSerialized] private readonly List<Nigiri_Camera> registeredNigiri_Camera = new List<Nigiri_Camera>();
        // List of Nigiri_MeshEncoder objects registered to receive callbacks
        [NonSerialized] private List<Nigiri_MeshEncoder> registeredNigiri_MeshEncoderUpdate;
        // List of Nigiri_MeshEncoder objects registered to receive editor only update callbacks
        [NonSerialized] private List<Nigiri_MeshEncoder> registeredNigiri_MeshEncoderEditorUpdate;

        // List of Nigiri_Camera objects registered to receive system callbacks
        [NonSerialized] private List<Nigiri_Camera> registeredNigiri_CameraSystem;

        // List of Nigiri_MeshEncoder objects registered to receive system, callbacks
        [NonSerialized] private List<Nigiri_MeshEncoder> registeredNigiri_MeshEncoderSystem;

        [NonSerialized] private bool awake;

        // Gradient for inspector GUI
        [NonSerialized] public Gradient _colorGradient;

        // Data-store access
        [NonSerialized] private string DataSceneLocation = "";
        [NonSerialized] private string DataCacheLocation = "";
        [SerializeField] private string DatabaseUUIDChecksum;
        [NonSerialized] private UltraLiteDatabase DatabaseAsset;
        [NonSerialized] public UltraLiteCollection<BsonDocument> DatabaseCollection;
        [NonSerialized] public static Dictionary<string, Byte[]>[] DataStoreDictionaries;
        // Maximum size of objects to store in memory cache. (100KB)
        private const int maxByteObjectCached = 102400;
        [NonSerialized] private bool databaseOpen;

        // Name of database file
        [NonSerialized] public static string DatabaseFileName;
        [NonSerialized] public static string MetaDatabaseFileName;

        // Bulk upsert voxel list
        [NonSerialized] private List<BsonDocument> BulkUpsertVoxelList;

        // Volumetric object
        [NonSerialized] private NKLI_Nigiri_Volumetrics volumetrics;

        // GUI Scene view status image display
        private bool sceneViewDisplayBusyStatus;
        public static bool octreeBusyStatus;

        [NonSerialized] private Stopwatch updateLoopThrottleTimer = new Stopwatch();

        // Dummy texture for sampling against in MeshEncoder
        [SerializeField] public static Texture2D MeshEncoder_DummySample_Texture;

        // For extracting HDRI emission values in MeshEncoder
        [SerializeField] public Shader MeshEncoder_Shader_EmissionExtraction;
        [NonSerialized] public Material MeshEncoder_Material_EmissionExtraction;

        // Low latency voxelizer for MeshEncoder
        [SerializeField] public ComputeShader MeshEncoder_Compute_Voxlizer;

        // This flag is used to early exit some loops on shutdown
        [NonSerialized] private static bool shuttingDown;
#pragma warning restore UNT0013 // Remove invalid SerializeField attribute

        /// <summary>
        /// Creates data storage path if required
        /// </summary>
        private void EnsureDatastoreLocationExists()
        {
            // Location
            SetDatastoreLocation();

#if UNITY_EDITOR
            // Only do this in edit mode
            if (Application.isEditor && !Application.isPlaying)
            {
                if (!Directory.Exists(DataSceneLocation))
                {
                    Directory.CreateDirectory(DataSceneLocation);
                    AssetDatabase.ImportAsset(DataSceneLocation);
                }
                if (!Directory.Exists(DataCacheLocation))
                {
                    Directory.CreateDirectory(DataCacheLocation);
                    AssetDatabase.ImportAsset(DataCacheLocation);
                }
            }
#endif
        }


        /// <summary>
        /// Loads the data-store into the memory cache
        /// </summary>
        private void LoadDatastoreIntoMemory()
        {
            // Retrieve payloads
#if UNITY_EDITOR
            if (Application.isEditor && !Application.isPlaying)
            {
                EditorUtility.DisplayProgressBar("Nigiri - Voxel system", "Loading database", 0);
            }
#endif
            try
            {
                List<BsonDocument> allEncoded = new List<BsonDocument>(DatabaseCollection.FindAll());


#if UNITY_EDITOR
                if (Application.isEditor && !Application.isPlaying)
                {
                    EditorUtility.ClearProgressBar();
                }
#endif

                // Copy to dictionary
                int totalEntries = 0;
                InitDatastoreDictionaries();


#if UNITY_EDITOR
                int updateProgressCounter = 0;
                float totalIterations = allEncoded.Count;
#endif
                foreach (BsonDocument document in allEncoded)
                {
#if UNITY_EDITOR
                    if (Application.isEditor && !Application.isPlaying)
                    {
                        if (updateProgressCounter > 24)
                        {
                            EditorUtility.DisplayProgressBar("Nigiri - Voxel system", "Loading database into cache", totalEntries / totalIterations);
                            updateProgressCounter = 0;
                        }
                        ++updateProgressCounter;
                    }
#endif

                    // Get value
                    document.TryGetValue("_id", out BsonValue value_id);
                    document.TryGetValue("dat", out BsonValue value_key);

                    // Store value
                    if (value_id != null && value_key != null)
                    {
                        // Limit size of objects cached in memory
                        if (value_key.AsBinary.Length > maxByteObjectCached)
                        {
                            SelectDatastoreDictionaryAdd(value_id.AsString, System.Text.Encoding.UTF8.GetBytes("N"));
                        }
                        else
                        {
                            SelectDatastoreDictionaryAdd(value_id.AsString, value_key.AsBinary);
                        }

                        ++totalEntries;
                    }
                }
#if UNITY_EDITOR
                if (Application.isEditor && !Application.isPlaying)
                {
                    EditorUtility.ClearProgressBar();
                }
#endif
            }
            catch (InvalidCastException)
            {
                Debug.Log("<Nigiri> [OctreeManager] Invalid cast exception on database read. Possible database corruption");
            }
        }



        /// <summary>
        /// Static function to retrieve record from data-store
        /// </summary>
        /// <param name="key"></param>
        /// <param name ="success"></param>
        /// <returns></returns>
        public static byte[] RetrieveVoxelsFromDatastore(string key, out bool success)
        {
            return _instance.IretrieveVoxelsFromDatastore(key, out success);
        }

        /// <summary>
        /// Ensures data-store is cached into a local dictionary and returns a record
        /// </summary>
        /// <param name="key"></param>
        /// <param name ="success"></param>
        /// <returns></returns>
        private byte[] IretrieveVoxelsFromDatastore(string key, out bool success)
        {

            // Find entry
            if (SelectDatastoreDictionaryTryGet(key, out byte[] value))
            {
                // If the entry was excluded from the cache we fetch manually
                if (System.Text.Encoding.UTF8.GetString(value) == "N")
                {
                    value = IretrieveVoxelsFromDataBase(key);
                }
            }
            else
            {
                value = IretrieveVoxelsFromDataBase(key);
            }

            // Convert and return array
            if (value != null)
            {
                success = true;
                return value;
            }
            else
            {
                // If not found return zero length array
                success = false;
                return new byte[0];
            }
        }


        /// <summary>
        /// Internal function that attempts to retrieve a key from the database file
        /// </summary>
        /// <param name="key"></param>
        /// <returns></returns>
        private byte[] IretrieveVoxelsFromDataBase(string key)
        {
            // Attempt to fetch the key
            try
            {
                BsonDocument voxelDoc = DatabaseCollection.FindOne(Query.EQ("_id", key));

                // If we're successful we decode the data
                if (voxelDoc != null)
                {
                    if (voxelDoc.Count > 0)
                    {
                        if (voxelDoc.TryGetValue("dat", out BsonValue BsonValue))
                        {
                            if (BsonValue != null)
                            {
                                byte[] value = new byte[BsonValue.AsBinary.Length];
                                BsonValue.AsBinary.CopyTo(value, 0);
                                return value;
                            }
                            else
                                return new byte[0];
                        }
                        else // If we're unsuccessful we return zero length
                        {
                            return new byte[0];
                        }
                    }
                }
            }
            catch (InvalidCastException) { }

            return new byte[0];
        }



        /// <summary>
        /// Static function to save voxels to data-store
        /// </summary>
        /// <param name="key"></param>
        /// <param name="dataSaving"></param>
        /// <param name="updateUUID"></param>
        public static void SaveVoxelsToDatastore(string key, byte[] dataSaving, bool updateUUID)
        {
            _instance.IsaveVoxelsToDatastore(key, dataSaving, updateUUID);
        }


        /// <summary>
        /// Saves voxels to data-store
        /// </summary>
        /// <param name="key"></param>
        /// <param name="dataSaving"></param>
        /// /// <param name="updateUUID"></param>
        private void IsaveVoxelsToDatastore(string key, byte[] dataSaving, bool updateUUID)
        {
            if (string.IsNullOrEmpty(key))
            {
                Debug.LogError("<Nigiri> Attempting to data-store with NULL key");
            }
            else
            {
                // Build record
                var voxelEntry = new BsonDocument
                {
                    ["_id"] = key,
                    ["dat"] = dataSaving
                };

                // Add to bulk list
                BulkUpsertVoxelList.Add(voxelEntry);
                //Debug.Log("save, queue: " + BulkUpsertVoxelList.Count);

                // Delayed write-out
                DelayedWriteVoxels(updateUUID);
            }
        }


        /// <summary>
        /// Static function to open data-store
        /// </summary>
        public static void OpenDataStore()
        {
            _instance.IOpenDataStore();
        }


        /// <summary>
        /// Opens the data-store
        /// </summary>
        private void IOpenDataStore()
        {
            if (!databaseOpen)
            {
                // Location
                SetDatastoreLocation();

#if UNITY_EDITOR
                // If file doesn't exist, we create then explicitly import the asset
                if (!File.Exists(DatabaseFileName))
                {
                    DatabaseAsset = new UltraLiteDatabase(DatabaseFileName);
                    DatabaseCollection = DatabaseAsset.GetCollection("Voxels");
                    DatabaseCollection.EnsureIndex("_id", true);
                    DatabaseAsset.Dispose();

                    // Import immediately to avoid sharing violations later
                    AssetDatabase.ImportAsset(DatabaseFileName, ImportAssetOptions.ForceSynchronousImport);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                }
#endif

                // Open database
                DatabaseAsset = new UltraLiteDatabase(DatabaseFileName);
                DatabaseCollection = DatabaseAsset.GetCollection("Voxels");
                DatabaseCollection.EnsureIndex("_id", true);
                databaseOpen = true;

                // We only want to perform settings restoration in edit mode
                if (Application.isEditor && !Application.isPlaying)
                {
                    // Open settings database
                    UltraLiteDatabase metaDB = new UltraLiteDatabase(MetaDatabaseFileName);
                    UltraLiteCollection<BsonDocument> settings = metaDB.GetCollection("Settings");
                    settings.EnsureIndex("_id", true);

                    // Restore settings

                    BsonDocument uuidDoc = settings.FindOne(Query.EQ("_id", "UUID"));
                    BsonDocument voxelSizeDoc = settings.FindOne(Query.EQ("_id", "VoxelSize"));
                    BsonDocument areaSizeDoc = settings.FindOne(Query.EQ("_id", "AreaSize"));

                    // Retrieve settings and configure component to match
                    bool settingsValid = true;
                    if (voxelSizeDoc != null && areaSizeDoc != null && uuidDoc != null && DatabaseUUIDChecksum != null)
                    {
                        if (!uuidDoc.TryGetValue("val", out BsonValue uuidValue))
                        {
                            // Check the UUID matches
                            string uuid = uuidValue.AsString;
                            if (uuid != DatabaseUUIDChecksum || uuid == "")
                            {
                                Debug.Log("<Nigiri> Database/Scene Checksum invalid.");
                                settingsValid = false;
                            }
                        }

                        if (voxelSizeDoc.TryGetValue("val", out BsonValue voxelSizeValue))
                            theVoxelSize = (VoxelSize)Enum.ToObject(typeof(VoxelSize), voxelSizeValue.AsInt32);
                        else
                            settingsValid = false;

                        if (areaSizeDoc.TryGetValue("val", out BsonValue areaSizeValue))
                            OctreeAreaSize = (float)areaSizeValue.AsDouble;
                        else
                            settingsValid = false;
                    }
                    else // If the settings are missing we must rebuild
                        settingsValid = false;

                    // Close settings database
                    metaDB.Dispose();

                    // If settings retrieval fails we reset the delay counter and force a re-bake
                    if (!settingsValid)
                    {
#if UNITY_EDITOR
                        if (!Application.isPlaying)
                        {
                            Debug.Log("<Nigiri> Database invalid. Forcing re-bake");

                            Task.Run(async () =>
                            {
                                // Thread profiling support
                                UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "OctreeManager.IOpenDataStore()");

                                // Wait till the component has finished initialising
                                int antiDeadlockCounter = 0;
                                while (!awake)
                                {
                                    await Task.Delay(100);

                                    // Anti-deadlock function
                                    ++antiDeadlockCounter;
                                    if (shuttingDown || antiDeadlockCounter > 50) break;
                                }

                                rebaked = false;
                                ThreadManager.Instance().Enqueue(RebakeOctree(), true);

                                // De-register thread profiler
                                UnityEngine.Profiling.Profiler.EndThreadProfiling();
                            });
                        }
                        else
                        {
                            Debug.Log("<Nigiri> Database inconsistencies detected, voxels may not build correctly. Please allow to finish building in edit mode, then save the scene before continuing");
                        }
#else
                        Debug.LogWarning("<Nigiri> Database inconsistencies detected, voxels may not build correctly. Please ensure scene is saved after voxel build in the editor to avoid this");
#endif
                    }
                }

                LoadDatastoreIntoMemory();
            }
        }


        public void CloseDataStore()
        {
            DatabaseAsset.Dispose();
            databaseOpen = false;
        }


        /// <summary>
        /// Sets the data-store location
        /// </summary>
        private void SetDatastoreLocation()
        {
            DataSceneLocation = Application.streamingAssetsPath;
            DataCacheLocation = DataSceneLocation + "/Nigiri";
            DatabaseFileName = DataCacheLocation + "/Voxels-" + SceneManager.GetActiveScene().name + ".db";
            MetaDatabaseFileName = DataCacheLocation + "/Meta-" + SceneManager.GetActiveScene().name + ".db";
        }


        /// <summary>
        /// Adds entry to memory cache after selecting a dictionary
        /// </summary>
        /// <param name="key"></param>
        /// <param name="value"></param>
        private void SelectDatastoreDictionaryAdd(string key, byte[] value)
        {
            if (key.Length > 24)
            {
                if (!DataStoreDictionaries[FindDatastoreDictionaryIndexFromKey(key)].ContainsKey(key))
                {
                    DataStoreDictionaries[FindDatastoreDictionaryIndexFromKey(key)].Add(key, value);
                }
            }
        }


        /// <summary>
        /// Tests if key exists in memory cache
        /// </summary>
        /// <param name="key"></param>
        /// <returns></returns>
        private bool SelectDatastoreDictionaryContains(string key)
        {
            if (key.Length > 24) return DataStoreDictionaries[FindDatastoreDictionaryIndexFromKey(key)].ContainsKey(key);
            else return false;
        }


        /// <summary>
        /// Attempts to retrieve key from memory cache
        /// </summary>
        /// <param name="key"></param>
        /// <param name="value"></param>
        /// <returns></returns>
        private bool SelectDatastoreDictionaryTryGet(string key, out byte[] value)
        {
            if (DataStoreDictionaries != null && key.Length > 24) return DataStoreDictionaries[FindDatastoreDictionaryIndexFromKey(key)].TryGetValue(key, out value);
            else
            {
                value = new byte[0];
                return false;
            }
        }


        /// <summary>
        /// Static function to remove a key from the data-store
        /// </summary>
        /// <param name="key"></param>
        public static void SelectDatastoreDictionaryRemove(string key)
        {
            _instance.ISelectDatastoreDictionaryRemove(key);
        }


        /// <summary>
        /// Removes key from memory cache
        /// </summary>
        /// <param name="key"></param>
        /// <returns></returns>
        private void ISelectDatastoreDictionaryRemove(string key)
        {
            if (key.Length > 24) DataStoreDictionaries[FindDatastoreDictionaryIndexFromKey(key)].Remove(key);
        }



        /// <summary>
        /// Converts 2 character hex code into a decimal array index value
        /// </summary>
        /// <param name="key"></param>
        /// <returns></returns>
        private int FindDatastoreDictionaryIndexFromKey(string key)
        {
            return int.Parse(key.Substring(21, 3), System.Globalization.NumberStyles.HexNumber);
        }


        /// <summary>
        /// Setting of area size
        /// </summary>
        /// <param name="size"></param>
        public void SetGIAreaSize(float size)
        {
            OctreeAreaSize = size;
            OctreeAreaSize_Cached = OctreeAreaSize;

            IRecreateOctree(false, false);

            // Open settings database
            UltraLiteDatabase metaDB = new UltraLiteDatabase(MetaDatabaseFileName);
            UltraLiteCollection<BsonDocument> settings = metaDB.GetCollection("Settings");

            // Write out new setting
            BsonDocument areaSizeDoc = new BsonDocument
            {
                ["_id"] = "AreaSize",
                ["val"] = (double)OctreeAreaSize
            };
            settings.Upsert(areaSizeDoc);

            // Close database
            metaDB.Dispose();

            DatabaseUUIDChecksum = Guid.NewGuid().ToString();
            WriteUUID();

#if UNITY_EDITOR
            // Mark scene as dirty
            EditorUtility.SetDirty(this);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
#endif
        }


        /// <summary>
        /// If parameters changes we must rebuild the octree
        /// </summary>
        [NonSerialized] private int DelayedValidationIteration;
        [NonSerialized] private bool DelayedValidationRunning;
        private void OnValidate()
        {
            // This test prevents a redundant recreation during startup
            if (Exists())
            {
                // Delay recreation by one second to allow rapid changes in inspector
                if (gameObject.activeInHierarchy && enabled)
                {
                    // Reset the timeout
                    DelayedValidationIteration = 0;

                    if (!DelayedValidationRunning)
                    {
                        DelayedValidationRunning = true;

                        Task.Run(async () =>
                        {
                            // Thread profiling support
                            UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "OctreeManager.OnValidate()");

                            while (DelayedValidationIteration < 10)
                            {
                                ++DelayedValidationIteration;
                                await Task.Delay(100);

                                if (shuttingDown) break;
                            }

                            ThreadManager.Instance().Enqueue(DelayedValidation(), true);

                            // De-register thread profiler
                            UnityEngine.Profiling.Profiler.EndThreadProfiling();
                        });
                    }
                }
            }
        }


        private IEnumerator DelayedValidation()
        {
            if (OctreeAreaSize_Cached != OctreeAreaSize || theVoxelSize_Cached != theVoxelSize)
            {
                // Update check values
                OctreeAreaSize_Cached = OctreeAreaSize;
                theVoxelSize_Cached = theVoxelSize;

                Task.Run(async () =>
                {
                    // Thread profiling support
                    UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "OctreeManager.DelayedValidation()");

                    // Wait till the component has finished initialising
                    int antiDeadlockCounter = 0;
                    while (!awake)
                    {
                        await Task.Delay(100);

                        // Anti-deadlock
                        ++antiDeadlockCounter;
                        if (shuttingDown || antiDeadlockCounter > 50) break;
                    }

                    rebaked = false;
                    ThreadManager.Instance().Enqueue(RebakeOctree(), true);

                    // De-register thread profiler
                    UnityEngine.Profiling.Profiler.EndThreadProfiling();
                });

#if UNITY_EDITOR
                // Mark scene as dirty
                EditorUtility.SetDirty(this);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
#endif
            }
            else IRecreateOctree(false, true);

            DelayedValidationRunning = false;

            yield return null;
        }


        [NonSerialized]
        private bool rebaked;
        private IEnumerator RebakeOctree()
        {
            if (!rebaked)
            {
                // Open settings database
                UltraLiteDatabase metaDB = new UltraLiteDatabase(MetaDatabaseFileName);
                UltraLiteCollection<BsonDocument> settings = metaDB.GetCollection("Settings");

                // Write out new settings
                BsonDocument voxelSizeDoc = new BsonDocument
                {
                    ["_id"] = "VoxelSize",
                    ["val"] = (int)theVoxelSize
                };
                settings.Upsert(voxelSizeDoc);

                BsonDocument areaSizeDoc = new BsonDocument
                {
                    ["_id"] = "AreaSize",
                    ["val"] = (double)OctreeAreaSize
                };
                settings.Upsert(areaSizeDoc);

                // Close database
                metaDB.Dispose();

                DatabaseUUIDChecksum = Guid.NewGuid().ToString();
                WriteUUID();

                rebaked = true;
                IRecreateOctree(true, true);
            }

            yield return null;
        }


        /// <summary>
        /// Writes new UUID to meta database
        /// </summary>
        private void WriteUUID()
        {
            // Open settings database
            UltraLiteDatabase metaDB = new UltraLiteDatabase(MetaDatabaseFileName);
            UltraLiteCollection<BsonDocument> settings = metaDB.GetCollection("Settings");

            // Write out new settings

            BsonDocument uuidDoc = new BsonDocument
            {
                ["_id"] = "UUID",
                ["val"] = DatabaseUUIDChecksum
            };
            settings.Upsert(uuidDoc);

            // Close database
            metaDB.Dispose();

#if UNITY_EDITOR
            // Mark scene as dirty
            EditorUtility.SetDirty(this);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
#endif
        }


        /// <summary>
        /// Delays bulk voxel write till 1 second after requests have come in.
        /// </summary>
        [NonSerialized] private bool updateUUIDRequested;
        [NonSerialized] private int DelayedWriteVoxelsIteration;
        [NonSerialized] private bool DelayedWriteVoxelsRunning;
        //private int
        private void DelayedWriteVoxels(bool updateUUID)
        {
            if (updateUUID) updateUUIDRequested = true;

            // Reset this first so any calls reset the timer
            DelayedWriteVoxelsIteration = 0;

            // We only want one instance of this
            if (!DelayedWriteVoxelsRunning)
            {
                // Lock
                DelayedWriteVoxelsRunning = true;

                // Delays till 2.5 seconds after last voxel submitted
                Task.Run(async () =>
                {
                    // Thread profiling support
                    UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "OctreeManager.DelayedWriteVoxels()");

                    // Wait one second
                    while (!shuttingDown && DelayedWriteVoxelsIteration < 10)
                    {
                        DelayedWriteVoxelsIteration++;
                        await Task.Delay(250);
                    }

                    ThreadManager.Instance().Enqueue(MainThreadBulkWriteVoxels(), true);

                    // De-register thread profiler
                    UnityEngine.Profiling.Profiler.EndThreadProfiling();
                });
            }
        }


        /// <summary>
        /// Performs bulk voxel write
        /// </summary>
        /// <returns></returns>
        private IEnumerator MainThreadBulkWriteVoxels()
        {
            int updateProgressCounter = 0;
            float currentIteration = 0;
            float totalIterations = BulkUpsertVoxelList.Count;
            lock (BulkUpsertVoxelList)
            {
                foreach (BsonDocument entry in BulkUpsertVoxelList)
                {
#if UNITY_EDITOR
                    if (updateProgressCounter > 24)
                    {
                        EditorUtility.DisplayProgressBar("Nigiri - Voxel system", "Writing to database", currentIteration / totalIterations);
                        updateProgressCounter = 0;
                    }
                    updateProgressCounter++;
                    currentIteration++;
#endif

                    DatabaseCollection.Upsert(entry);
                }
            }
#if UNITY_EDITOR
            EditorUtility.ClearProgressBar();
#endif

            // Iterate the list to update the memory cache
#if UNITY_EDITOR
            updateProgressCounter = 0;
            currentIteration = 0;
            totalIterations = BulkUpsertVoxelList.Count;
#endif
            if (totalIterations > 0)
            {
                lock (BulkUpsertVoxelList)
                {
                    foreach (BsonDocument entry in BulkUpsertVoxelList)
                    {
#if UNITY_EDITOR
                        if (updateProgressCounter > 24)
                        {
                            EditorUtility.DisplayProgressBar("Nigiri - Voxel system", "Updating cache", currentIteration / totalIterations);
                            updateProgressCounter = 0;
                        }
                        updateProgressCounter++;
                        currentIteration++;
#endif

                        entry.TryGetValue("_id", out BsonValue key);
                        entry.TryGetValue("dat", out BsonValue value);

                        // Add to cache, first removing if key already exists
                        InitDatastoreDictionaries();
                        if (key != null)
                        {
                            if (SelectDatastoreDictionaryContains(key))
                            {
                                ISelectDatastoreDictionaryRemove(key);
                            }

                            // Limit size of objects cached in memory
                            if (value != null)
                            {
                                if (value.AsBinary.Length > maxByteObjectCached)
                                {
                                    SelectDatastoreDictionaryAdd(key, System.Text.Encoding.UTF8.GetBytes("N"));
                                }
                                else
                                {
                                    SelectDatastoreDictionaryAdd(key, value.AsBinary);
                                }
                            }
                        }
                    }
                }
#if UNITY_EDITOR
                EditorUtility.ClearProgressBar();
#endif
            }

            // Clear the list
            BulkUpsertVoxelList.Clear();

            // Replace the UUID
            DatabaseUUIDChecksum = Guid.NewGuid().ToString();

            // Time delayed writing out to meta db. Reduce IO's while writing
            if (updateUUIDRequested)
            {
                updateUUIDRequested = false;
                WriteUUID();
            }

            // Toggle off the lock
            DelayedWriteVoxelsRunning = false;

            // Return from dispatch call
            yield return null;
        }




        /// <summary>
        /// Function to create a new volumetrics instance
        /// </summary>
        /// <param name="nCam"></param>
        /// <param name="cam"></param>
        /// <param name="settings"></param>
        /// <returns></returns>
        public static NKLI_Nigiri_Volumetrics CreateVolumetrics(Nigiri_Camera nCam, Camera cam, Volumetrics_Settings settings)
        {
            return _instance.ICreateVolumetrics(nCam, cam, settings);
        }


        /// <summary>
        /// Internal function to create a new volumetric instance
        /// </summary>
        /// <param name="nCam"></param>
        /// <param name="cam"></param>
        /// <param name="settings"></param>
        /// <returns></returns>
        private NKLI_Nigiri_Volumetrics ICreateVolumetrics(Nigiri_Camera nCam, Camera cam, Volumetrics_Settings settings)
        {
            if (managedNigiri_Volumetrics != null)
            {
                if (managedNigiri_Volumetrics.TryGetValue(nCam, out NKLI_Nigiri_Volumetrics testVolumetrics))
                {
                    return testVolumetrics;
                }
            }
            else
                managedNigiri_Volumetrics = new Dictionary<Nigiri_Camera, NKLI_Nigiri_Volumetrics>();

            // Instantiate
            volumetrics = ScriptableObject.CreateInstance<NKLI_Nigiri_Volumetrics>();
            volumetrics.Create(cam, cam.pixelWidth, cam.pixelHeight, settings);

            // Add to dictionary
            managedNigiri_Volumetrics.Add(nCam, volumetrics);

            // Return
            return volumetrics;
        }


        /// <summary>
        /// Function to destroy volumetrics instance
        /// </summary>
        public static void DestroyVolumetrics(Nigiri_Camera nCam, NKLI_Nigiri_Volumetrics nVol)
        {
            if (_instance != null) _instance.IDestroyVolumetrics(nCam, nVol);
        }


        /// <summary>
        /// Internal function to destroy volumetrics instance
        /// </summary>
        private void IDestroyVolumetrics(Nigiri_Camera nCam, NKLI_Nigiri_Volumetrics nVol)
        {
            // Dispose voxelizer if exists
            if (nCam != null && managedNigiri_Volumetrics != null)
            {
                // Remove from dictionary
                if (managedNigiri_Volumetrics.ContainsKey(nCam))
                    managedNigiri_Volumetrics.Remove(nCam);

                // Destroy
                if (nVol != null) Nigiri.Helpers.DestroyScriptableObject(ref nVol);
            }
        }


        /// <summary>
        /// Destroys all managed volumetrics objects
        /// </summary>
        private void DestroyAllVolumetrics()
        {
            if (managedNigiri_Volumetrics != null)
            {
                // Inform all registered ray-tracers of recreated octree
#if UNITY_EDITOR
                int updateProgressCounter = 0;
                float currentIteration = 0;
                float totalIterations = managed_Nigiri_Voxelizer.Count;
#endif
                lock (managedNigiri_Volumetrics)
                {
                    foreach (NKLI_Nigiri_Volumetrics target in managedNigiri_Volumetrics.Values)
                    {
#if UNITY_EDITOR
                        if (Application.isEditor && !Application.isPlaying)
                        {
                            if (updateProgressCounter > 24)
                            {
                                EditorUtility.DisplayProgressBar("Nigiri - Voxel system", "Shutting down voxelizers", currentIteration / totalIterations);
                                updateProgressCounter = 0;
                            }
                            updateProgressCounter++;
                            currentIteration++;
                        }
#endif

                        if (target != null)
                        {
                            // Perform optimum destruction method
                            if (Application.isEditor) DestroyImmediate(target);
                            else Destroy(target);
                        }
                    }
                }
#if UNITY_EDITOR
                if (Application.isEditor && !Application.isPlaying)
                {
                    EditorUtility.ClearProgressBar();
                }
#endif

                // Clear the reference cache
                managedNigiri_Volumetrics.Clear();
            }
        }


        /// <summary>
        /// Create managed tree object and return reference
        /// </summary>
        /// <returns></returns>
        public static Tree CreateTree()
        {
            return _instance.ICreateTree();
        }


        /// <summary>
        /// Create managed tree object and return reference
        /// </summary>
        /// <returns></returns>
        private Tree ICreateTree()
        {
            if (SVO == null)
            {
                // Configure
                UpdateOctreeVoxelParams();

                // Calculate number of nodes to allocate
                // Divide by ratio of nodes to other buffers (SVO == 8B, PTR = 4B, Breadcrumb = 4B) (16 / 8 is the result)
                uint sizeBytes = (uint)((OctreeVRAMSizeMB * 1024 * 1024) / 3) * 2;

                SVO = ScriptableObject.CreateInstance<Tree>();
                SVO.Build(OctreeMaxDepth, (int)(sizeBytes / 8)); // (Divide total byte size by the size of a node in bytes)
            }

            return SVO;
        }


        /// <summary>
        /// Create managed voxelizer object and return reference
        /// </summary>
        /// <returns></returns>
        public static Voxelizer CreateVoxelizer(Nigiri_MeshEncoder nEnc)
        {
            return _instance.ICreateVoxelizer(nEnc);
        }


        /// <summary>
        /// Create managed voxelizer object and return reference
        /// </summary>
        /// <returns></returns>
        private Voxelizer ICreateVoxelizer(Nigiri_MeshEncoder nEnc)
        {
            // If the camera already has a ray-tracer assigned we just return it
            if (managed_Nigiri_Voxelizer != null)
            {
                if (managed_Nigiri_Voxelizer.TryGetValue(nEnc, out Voxelizer testVoxelizer))
                {
                    return testVoxelizer;
                }
            }
            else
                managed_Nigiri_Voxelizer = new Dictionary<Nigiri_MeshEncoder, Voxelizer>();

            // Instantiate
            Voxelizer voxelizer = ScriptableObject.CreateInstance<Voxelizer>();
            voxelizer.Init(CreateTree(), shadowStrength, OctreeAreaSize, OctreeMaxDepth, nodeSize, nodeResolution);

            // Add to dictionary
            managed_Nigiri_Voxelizer.Add(nEnc, voxelizer);

            // Return
            return voxelizer;
        }


        /// <summary>
        /// Create managed ray-tracer object and ensures a single instance per camera
        /// </summary>
        /// <param name="nCam"></param>
        /// <param name="_camera"></param>
        /// <param name="_directionalLight"></param>
        /// <returns></returns>
        public static Raytracer CreateRaytracer(Nigiri_Camera nCam, Camera _camera, Light _directionalLight)
        {
            return _instance.ICreateRaytracer(nCam, _camera, _directionalLight);
        }


        /// <summary>
        /// Create managed ray-tracer object and ensures a single instance per camera
        /// </summary>
        /// <param name="nCam"></param>
        /// <param name="_camera"></param>
        /// <param name="_directionalLight"></param>
        /// <returns></returns>
        private Raytracer ICreateRaytracer(Nigiri_Camera nCam, Camera _camera, Light _directionalLight)
        {
            // If the camera already has a ray-tracer assigned we just return it
            if (managed_Nigiri_Raytracer.TryGetValue(nCam, out Raytracer testRt))
            {
                return testRt;
            }

            // Instantiate
            Raytracer rt = ScriptableObject.CreateInstance<Raytracer>();
            rt.Create(_camera, _directionalLight, nCam._renderSettings);

            // Add to dictionary
            managed_Nigiri_Raytracer.Add(nCam, rt);

            // Return
            return rt;
        }


        /// <summary>
        /// Creates managed SSRT object and ensures single instance per ray-tracer
        /// </summary>
        /// <param name="nRT"></param>
        /// <param name="nCam"></param>
        /// <returns></returns>
        public static SSRT CreateSSRT(Raytracer nRT, Camera nCam)
        {
            return _instance.ICreateSSRT(nRT, nCam);
        }


        /// <summary>
        /// Internal function to create SSRT object and ensure single instance per ray-tracer
        /// </summary>
        /// <param name="nRT"></param>
        /// <param name="nCam"></param>
        /// <returns></returns>
        private SSRT ICreateSSRT(Raytracer nRT, Camera nCam)
        {
            // If the camera already has a ray-tracer assigned we just return it
            if (managed_Nigiri_SSRT.TryGetValue(nRT, out SSRT testSSRT))
            {
                return testSSRT;
            }

            // Instantiate
            SSRT ssrt = ScriptableObject.CreateInstance<SSRT>();
            ssrt.Create(nCam, nRT);

            // Add to dictionary
            managed_Nigiri_SSRT.Add(nRT, ssrt);

            // Return
            return ssrt;
        }


        /// <summary>
        /// Updates SVO parameters, returns if complete rebuild is required
        /// </summary>
        private void UpdateOctreeVoxelParams()
        {
            // Cache parameters
            OctreeVRAMSizeMB_Cached = OctreeVRAMSizeMB;
            OctreeAreaSize_Cached = OctreeAreaSize;

            // Calculate world space voxel size
            globalVoxelSize = 1f;
            switch (theVoxelSize)
            {
                // case voxelSize.minute:
                //     realWorldVoxelSize = 0.125f;
                //     break;
                case VoxelSize.tiny:
                    globalVoxelSize = 0.1f;
                    break;
                case VoxelSize.small:
                    globalVoxelSize = 0.25f;
                    break;

                case VoxelSize.medium:
                    globalVoxelSize = 0.5f;
                    break;

                case VoxelSize.large:
                    globalVoxelSize = 1f;
                    break;
                case VoxelSize.Xlarge:
                    globalVoxelSize = 2f;
                    break;
                default:
                    break;
            }

            // Calculate max octree depth
            OctreeMaxDepth = (uint)(Mathf.Log((OctreeAreaSize / globalVoxelSize)) / Mathf.Log(2.0f));

            nodeSize = (float)(OctreeAreaSize / Mathf.Pow(2, OctreeMaxDepth));
            nodeResolution = Mathf.Pow(2, OctreeMaxDepth) / OctreeAreaSize;
        }


        /// <summary>
        /// Forces immediate destruction and recreation of octree
        /// </summary>
        public static void RecreateOctree(bool rebake)
        {
            _instance.IRecreateOctree(rebake, true);
        }


        /// <summary>
        /// Forces immediate destruction and recreation of octree
        /// </summary>
        public void IRecreateOctree(bool rebake, bool fullUpdate)
        {
            // If we have a tree we must first destroy it
            if (SVO != null) DestroyTree();

            // Recreate
            CreateTree();


            if (fullUpdate)
            {
                // Clear the queues
                ThreadManager.Instance().ResetInitQueue();// -- Breaks automatic re-bake on scene start

                // End all running tasks
                ThreadManager.Instance().EndAllTasks();

                // Zero these
                ThreadManager.Instance().ZeroLoadCounters();

                // Inform all registered cameras of recreated octree
                foreach (Nigiri_Camera target in registeredNigiri_CameraSystem)
                {
                    target.ManagerCallbackUpdateSVORefence();
                }

                registeredNigiri_MeshEncoderSystem.Clear();
                registeredNigiri_MeshEncoderUpdate.Clear();
                registeredNigiri_MeshEncoderEditorUpdate.Clear();
                UnityEngine.Object[] allMeshEncoders = Resources.FindObjectsOfTypeAll(typeof(Nigiri_MeshEncoder));

#if UNITY_EDITOR
                int updateProgressCounter = 0;
                float currentIteration = 0;
                float totalIterations = allMeshEncoders.Length;
#endif
                foreach (Nigiri_MeshEncoder target in allMeshEncoders)
                {
                    if (Application.isEditor && !Application.isPlaying)
                    {
#if UNITY_EDITOR
                        if (updateProgressCounter > 24)
                        {
                            EditorUtility.DisplayProgressBar("Nigiri - Voxel system", "Updating mesh encoders", currentIteration / totalIterations);
                            updateProgressCounter = 0;
                        }
                        updateProgressCounter++;
                        currentIteration++;
#endif
                    }

                    if (target != null)
                    {
                        if (target.enabled) target.ManagerCallbackRestartEncoding(rebake);
                    }
                }

#if UNITY_EDITOR
                if (Application.isEditor && !Application.isPlaying)
                {
                    EditorUtility.ClearProgressBar();
                }
#endif

                // Inform all registered ray-tracers of recreated octree
                if (managed_Nigiri_Raytracer != null)
                {
                    if (managed_Nigiri_Raytracer.Count > 0)
                    {
                        foreach (Raytracer target in managed_Nigiri_Raytracer.Values)
                        {
                            target.ManagerCallbackUpdateSVORefence();
                        }
                    }
                }

                // Inform all registered voxelizers of recreated octree
#if UNITY_EDITOR
                updateProgressCounter = 0;
                currentIteration = 0;
                totalIterations = managed_Nigiri_Voxelizer.Count;
#endif
                if (managed_Nigiri_Voxelizer != null)
                {
                    if (managed_Nigiri_Voxelizer.Count > 0)
                    {
                        lock (managed_Nigiri_Voxelizer)
                        {
                            foreach (Voxelizer target in managed_Nigiri_Voxelizer.Values)
                            {
#if UNITY_EDITOR
                                if (Application.isEditor && !Application.isPlaying)
                                {
                                    if (updateProgressCounter > 24)
                                    {
                                        EditorUtility.DisplayProgressBar("Nigiri - Voxel system", "Updating voxelizers", currentIteration / totalIterations);
                                        updateProgressCounter = 0;
                                    }
                                    updateProgressCounter++;
                                    currentIteration++;
                                }
#endif

                                target.ManagerCallbackUpdateSVORefence();
                            }
                        }
                    }
                }
#if UNITY_EDITOR
                if (Application.isEditor && !Application.isPlaying)
                {
                    EditorUtility.ClearProgressBar();
                }

                // If we're re-baking we'll optimize the database
                if (rebake)
                {
                    Tools.Nigiri_PurgeExpiredFromVoxelDatastore.PurgeExpiredFromVoxelDatastore();
                }
#endif

                // Reload database into cache
                ClearsDatastoreDictionaries();
                LoadDatastoreIntoMemory();
            }
        }


        // Just return the tree
        public static Tree ReturnTree()
        {
            return _instance.SVO;
        }


        /// <summary>
        /// Destroy managed tree object
        /// </summary>
        public static void DestroyTree()
        {
            if (_instance != null)
            {
                _instance.IDestroyTree();
            }
        }


        /// <summary>
        /// Destroy managed tree object
        /// </summary>
        private void IDestroyTree()
        {
            if (SVO != null)
            {
                // Destroy SVO
                SVO.Dispose();
                Nigiri.Helpers.DestroyScriptableObject(ref SVO);
            }
        }


        /// <summary>
        /// Destroy managed voxelizer object
        /// </summary>
        public static void DestroyVoxelizer(Nigiri_MeshEncoder nEnc, Voxelizer nVox)
        {
            if (_instance != null) _instance.IDestroyVoxelizer(nEnc, nVox);
        }


        /// <summary>
        /// Destroy managed voxelizer object
        /// </summary>
        private void IDestroyVoxelizer(Nigiri_MeshEncoder nEnc, Voxelizer nVox)
        {
            // Dispose voxelizer if exists
            if (nEnc != null)
            {
                // Remove from dictionary
                if (managed_Nigiri_Voxelizer.ContainsKey(nEnc))
                    managed_Nigiri_Voxelizer.Remove(nEnc);

                // Destroy
                nVox.Dispose();
                Nigiri.Helpers.DestroyScriptableObject(ref nVox);
            }
        }


        /// <summary>
        /// Destroy a managed ray-tracer object
        /// </summary>
        /// <param name="nCam"></param>
        /// <param name="rt"></param>
        public static void DestroyRaytracer(Nigiri_Camera nCam, Raytracer rt)
        {
            if (_instance != null && nCam != null && rt != null) _instance.IDestroyRaytracer(nCam, rt);
        }


        /// <summary>
        /// Destroy a managed ray-tracer object
        /// </summary>
        /// <param name="nCam"></param>
        /// <param name="rt"></param>
        private void IDestroyRaytracer(Nigiri_Camera nCam, Raytracer rt)
        {
            // Dispose ray-tracer if exists
            if (rt != null)
            {
                // Remove from dictionary
                if (managed_Nigiri_Raytracer.ContainsKey(nCam))
                    managed_Nigiri_Raytracer.Remove(nCam);

                // Destroy
                Nigiri.Helpers.DestroyScriptableObject(ref rt);
            }
        }


        /// <summary>
        /// Destroys an SSRT instance
        /// </summary>
        /// <param name="nRT"></param>
        /// <param name="ssrt"></param>
        public static void DestroySSRT(Raytracer nRT, SSRT ssrt)
        {
            if (_instance != null && nRT != null && ssrt != null) _instance.IDestroySSRT(nRT, ssrt);
        }


        /// <summary>
        /// Internal function to destroy SSRT instance
        /// </summary>
        /// <param name="nRT"></param>
        /// <param name="ssrt"></param>
        private void IDestroySSRT(Raytracer nRT, SSRT ssrt)
        {
            // Dispose ray-tracer if exists
            if (ssrt != null)
            {
                // Remove from dictionary
                if (managed_Nigiri_SSRT.ContainsKey(nRT))
                    managed_Nigiri_SSRT.Remove(nRT);

                // Destroy
                ssrt.Disable();
                Nigiri.Helpers.DestroyScriptableObject(ref ssrt);
            }
        }


        /// <summary>
        /// Destroy all managed ray-tracer objects
        /// </summary>
        private void DestroyAllRaytracer()
        {
            if (managed_Nigiri_Raytracer != null)
            {
                // Inform all registered ray-tracers of recreated octree
                lock (managed_Nigiri_Raytracer)
                {
                    foreach (Raytracer target in managed_Nigiri_Raytracer.Values)
                    {
                        if (target != null)
                        {
                            // Perform optimum destruction method
                            if (Application.isEditor) target.Dispose();
                            else Destroy(target);
                        }
                    }
                }

                // Clear the reference cache
                managed_Nigiri_Raytracer.Clear();
            }
        }


        /// <summary>
        /// Destroy all managed SSRT objects
        /// </summary>
        private void DestroyAllSSRT()
        {
            if (managed_Nigiri_SSRT != null)
            {
                // Inform all registered ray-tracers of recreated octree
                lock (managed_Nigiri_SSRT)
                {
                    foreach (SSRT target in managed_Nigiri_SSRT.Values)
                    {
                        if (target != null)
                        {
                            // Perform optimum destruction method
                            if (Application.isEditor) target.Dispose();
                            else Destroy(target);
                        }
                    }
                }

                // Clear the reference cache
                managed_Nigiri_SSRT.Clear();
            }
        }


        /// <summary>
        /// Destroy all managed ray-tracer objects
        /// </summary>
        private void DestroyAllVoxelizer()
        {
            if (managed_Nigiri_Voxelizer != null)
            {
                // Inform all registered ray-tracers of recreated octree
#if UNITY_EDITOR
                int updateProgressCounter = 0;
                float currentIteration = 0;
                float totalIterations = managed_Nigiri_Voxelizer.Count;
#endif
                lock (managed_Nigiri_Voxelizer)
                {
                    foreach (Voxelizer target in managed_Nigiri_Voxelizer.Values)
                    {
#if UNITY_EDITOR
                        if (Application.isEditor && !Application.isPlaying)
                        {
                            if (updateProgressCounter > 24)
                            {
                                EditorUtility.DisplayProgressBar("Nigiri - Voxel system", "Shutting down voxelizers", currentIteration / totalIterations);
                                updateProgressCounter = 0;
                            }
                            updateProgressCounter++;
                            currentIteration++;
                        }
#endif

                        if (target != null)
                        {
                            // Perform optimum destruction method
                            target.Dispose();
                            if (Application.isPlaying) Destroy(target);
                            else DestroyImmediate(target);
                        }
                    }
                }
#if UNITY_EDITOR
                if (Application.isEditor && !Application.isPlaying)
                {
                    EditorUtility.ClearProgressBar();
                }
#endif

                // Clear the reference cache
                managed_Nigiri_Voxelizer.Clear();
            }
        }


        /// <summary>
        /// Generic type function for callback registration
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="target"></param>
        public static void RegisterForSystemCallbacks<T>(T target)
        {
#pragma warning disable IDE0059 // Unnecessary assignment of a value
            switch (target) // C# 7.0 switch on type avoids garbage generation
            {
                case Nigiri_Camera camera:
                    {
                        _instance.registeredNigiri_Camera.Add(target as Nigiri_Camera);
                        _instance.registeredNigiri_CameraSystem.Add(target as Nigiri_Camera);
                        break;
                    }
                case Nigiri_MeshEncoder encoder:
                    {
                        // Avoids a race-condition where the encoder may startup before this
                        if (_instance.registeredNigiri_MeshEncoderUpdate == null) _instance.OnEnable();
                        _instance.registeredNigiri_MeshEncoderSystem.Add(target as Nigiri_MeshEncoder);
                        break;
                    }
                default:
                    {
                        throw new Exception("[OctreeManger] <RegisterForCallbacks> Invalid type '" + target.GetType().ToString() + "' specified");
                    }
            }
#pragma warning restore IDE0059 // Unnecessary assignment of a value
        }

        /// <summary>
        /// Registration of update callbacks
        /// </summary>
        /// <param name="target"></param>
        public static void RegisterForUpdateCallbacks(Nigiri_MeshEncoder target)
        {
            // Avoids a race-condition where the encoder may startup before this
            if (_instance.registeredNigiri_MeshEncoderUpdate == null) _instance.OnEnable();

            // Add to list
            _instance.registeredNigiri_MeshEncoderUpdate.Add(target);

            // Counter
            ThreadManager.Instance().activeTasks = _instance.registeredNigiri_MeshEncoderUpdate.Count;
        }


#if UNITY_EDITOR
        /// <summary>
        /// Registration of editor only update callbacks
        /// </summary>
        /// <param name="target"></param>
        public static void RegisterForEditorUpdateCallbacks(Nigiri_MeshEncoder target)
        {
            // Avoids a race-condition where the encoder may startup before this
            if (_instance.registeredNigiri_MeshEncoderEditorUpdate == null) _instance.OnEnable();

            // Add to list
            _instance.registeredNigiri_MeshEncoderEditorUpdate.Add(target);
        }
#endif


        /// <summary>
        /// Generic type function for callback de-registration
        /// </summary>
        /// <param name="target"></param>
        [NonSerialized] private static ConcurrentQueue<Nigiri_MeshEncoder> DeregisterForUpdateCallbacks_MeshEncoderQueue = new ConcurrentQueue<Nigiri_MeshEncoder>();
        public static void DeregisterForUpdateCallbacks<T>(T target)
        {
            switch (target) // C# 7.0 switch on type avoids garbage generation
            {
                case Nigiri_Camera camera:
                    {
                        _instance.registeredNigiri_Camera.Remove(target as Nigiri_Camera);
                        break;
                    }
                case Nigiri_MeshEncoder encoder:
                    {
                        if (_instance != null)
                        {
                            if (_instance.registeredNigiri_MeshEncoderUpdate != null)
                            {
                                // We queue these to not loose references between here and in the thread
                                DeregisterForUpdateCallbacks_MeshEncoderQueue.Enqueue(target as Nigiri_MeshEncoder);

                                // We run this in a task, as with many encoders the dictionary searches can take a long time
                                Task.Run(() =>
                                {
                                    // Thread profiling support
                                    UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "OctreeManader.DeregisterForUpdateCallbacks()");

                                    if (DeregisterForUpdateCallbacks_MeshEncoderQueue.TryDequeue(out Nigiri_MeshEncoder encoderTarget))
                                    {
                                        if (shuttingDown || encoderTarget == null) return;
                                        else
                                        {
                                            if (_instance.registeredNigiri_MeshEncoderUpdate.Contains(encoderTarget))
                                            {
                                                if (shuttingDown) return;
                                                else _instance.registeredNigiri_MeshEncoderUpdate.Remove(encoderTarget);
                                            }
                                        }

                                        // Counter
                                        ThreadManager.Instance().activeTasks = _instance.registeredNigiri_MeshEncoderUpdate.Count;
                                    }

                                    // De-register thread profiler
                                    UnityEngine.Profiling.Profiler.EndThreadProfiling();
                                });
                            }
                        }
                        break;
                    }
                default:
                    {
                        throw new Exception("[OctreeManger] <DeregisterForCallbacks> Invalid type '" + target.GetType() + "' specified");
                    }
            }
        }


#if UNITY_EDITOR
        [NonSerialized] private static ConcurrentQueue<Nigiri_MeshEncoder> DeregisterForEditorUpdateCallbacks_MeshEncoderQueue = new ConcurrentQueue<Nigiri_MeshEncoder>();
        /// <summary>
        /// Function for editor update de-registration
        /// </summary>
        /// <param name="target"></param>
        public static void DeregisterForEditorUpdateCallbacks(Nigiri_MeshEncoder target)
        {
            if (_instance != null)
            {
                if (_instance.registeredNigiri_MeshEncoderEditorUpdate != null)
                {
                    // We queue these to not loose references between here and in the thread
                    DeregisterForEditorUpdateCallbacks_MeshEncoderQueue.Enqueue(target);

                    // We run this in a task, as with many encoders the dictionary searches can take a long time
                    Task.Run(() =>
                    {
                        // Thread profiling support
                        UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "OctreeManader.DeregisterForEditorUpdateCallbacks()");

                        if (DeregisterForEditorUpdateCallbacks_MeshEncoderQueue.TryDequeue(out Nigiri_MeshEncoder encoderTarget))
                        {
                            if (shuttingDown) return;
                            else
                            {
                                if (_instance.registeredNigiri_MeshEncoderEditorUpdate.Contains(encoderTarget))
                                {
                                    if (shuttingDown) return;
                                    else _instance.registeredNigiri_MeshEncoderEditorUpdate.Remove(encoderTarget);
                                }
                            }
                        }

                        // De-register thread profiler
                        UnityEngine.Profiling.Profiler.EndThreadProfiling();
                    });
                }
            }
        }
#endif


        /// <summary>
        /// Generic type function for callback de-registration
        /// </summary>
        /// <param name="target"></param>
        [NonSerialized] private static ConcurrentQueue<Nigiri_MeshEncoder> DeregisterForSystemCallbacks_MeshEncoderQueue = new ConcurrentQueue<Nigiri_MeshEncoder>();
        public static void DeregisterForSystemCallbacks<T>(T target)
        {
            switch (target) // C# 7.0 switch on type avoids garbage generation
            {
                case Nigiri_Camera camera:
                    {
                        _instance.registeredNigiri_CameraSystem.Remove(target as Nigiri_Camera);
                        break;
                    }
                case Nigiri_MeshEncoder encoder:
                    {
                        if (_instance != null)
                        {
                            // Remove
                            if (_instance.registeredNigiri_MeshEncoderSystem != null)
                            {
                                // We queue these to not loose references between here and in the thread
                                DeregisterForSystemCallbacks_MeshEncoderQueue.Enqueue(target as Nigiri_MeshEncoder);

                                // We run this in a task, as with many encoders the dictionary searches can take a long time
                                Task.Run(() =>
                                {
                                    // Thread profiling support
                                    UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "OctreeManader.DeregisterForSystemCallbacks()");

                                    if (DeregisterForSystemCallbacks_MeshEncoderQueue.TryDequeue(out Nigiri_MeshEncoder encoderTarget))
                                    {
                                        if (shuttingDown) return;
                                        else
                                        {
                                            _instance.registeredNigiri_MeshEncoderSystem.Remove(encoderTarget);

                                        }
                                    }

                                    // De-register thread profiler
                                    UnityEngine.Profiling.Profiler.EndThreadProfiling();
                                });
                            }
                        }
                        break;
                    }
                default:
                    {
                        throw new Exception("[OctreeManger] <DeregisterForCallbacks> Invalid type '" + target.GetType() + "' specified");
                    }
            }
        }


        /// <summary>
        /// Polls all registered and active MeshEncoders for transform updates
        /// </summary>
        [NonSerialized] private int managedUpdatePosition;
        [NonSerialized] private int managedEditorUpdatePosition;
        private void Update()
        {
            // We use a for loop over foreach to avoid garbage generation.
            //  The total managed update load is spread over 8 frames to reduce cost in large scenes
            try
            {
                updateLoopThrottleTimer.Start();

                lock (registeredNigiri_MeshEncoderUpdate)
                {
                    int count = registeredNigiri_MeshEncoderUpdate.Count;
                    for (int i = 0; i < count; ++i)
                    {
                        // Do this first to avoid exception
                        if (managedUpdatePosition >= count) managedUpdatePosition = 0;

                        // Only if the reference is value
                        if (registeredNigiri_MeshEncoderUpdate[managedUpdatePosition] != null)
                        {
                            // Trigger ManagedUpdate()
                            if (registeredNigiri_MeshEncoderUpdate[managedUpdatePosition].enabled) registeredNigiri_MeshEncoderUpdate[managedUpdatePosition].ManagedUpdate();
                        }
                        else // If invalid reference we remove from the list
                        {
                            registeredNigiri_MeshEncoderUpdate.RemoveAt(managedUpdatePosition);
                        }

                        // Increment counter
                        ++managedUpdatePosition;

                        // Throttle
#if UNITY_EDITOR
                        if (updateLoopThrottleTimer.ElapsedMilliseconds > (ThreadManager.allowedExecutionTime * 0.25f)) break;
#else
                    if (updateLoopThrottleTimer.ElapsedMilliseconds > ThreadManager.allowedExecutionTime * 0.5f) break;
#endif
                    }
                }

                // Process the EditorUpdate calls, but only in edit mode, in the editor
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    updateLoopThrottleTimer.Restart();

                    lock (registeredNigiri_MeshEncoderEditorUpdate)
                    {
                        int count = registeredNigiri_MeshEncoderEditorUpdate.Count;
                        for (int i = 0; i < count; ++i)
                        {
                            // Do this first to avoid exception
                            if (managedEditorUpdatePosition >= count) managedEditorUpdatePosition = 0;

                            // Only if the reference is value
                            if (registeredNigiri_MeshEncoderEditorUpdate[managedEditorUpdatePosition] != null)
                            {
                                // Trigger ManagedUpdate()
                                if (registeredNigiri_MeshEncoderEditorUpdate[managedEditorUpdatePosition].enabled) registeredNigiri_MeshEncoderEditorUpdate[managedEditorUpdatePosition].ManagedEditorUpdate();
                            }
                            else // If invalid reference we remove from the list
                            {
                                registeredNigiri_MeshEncoderEditorUpdate.RemoveAt(managedEditorUpdatePosition);
                            }

                            // Increment counter
                            ++managedEditorUpdatePosition;

                            // Throttle
                            if (updateLoopThrottleTimer.ElapsedMilliseconds > (ThreadManager.allowedExecutionTime * 0.5f)) break;
                        }
                    }
                }
#endif

                updateLoopThrottleTimer.Stop();
                updateLoopThrottleTimer.Reset();
            }
            catch (Exception ex)
            {
                Debug.LogError("<Nigiri> [OctreeManager] Error occurred while processing managed Update functions" + Environment.NewLine + ex);
            }
        }


        /// <summary>
        /// Executes end of frame
        /// </summary>
        private void LazyUpdate()
        {
            // Only if we have a tree
            if (SVO != null)
            {
                // Update statistical counters
                SVO.RequestCounterReadback();
            }
        }


        public static bool Exists()
        {
            return _instance != null;
        }


        public static OctreeManager Instance()
        {
            if (!Exists())
            {
                throw new Exception("Nigiri could not find the SVO. Please ensure you have added the Nigiri Manager Prefab to your scene and that it contains the NKLI_Nigiri_SVO script");
            }
            return _instance;
        }


        /// <summary>
        /// Initialises all data-store dictionaries
        /// </summary>
        private void InitDatastoreDictionaries()
        {
            // We clear if they already exist
            ClearsDatastoreDictionaries();

            // First init the array
            if (DataStoreDictionaries == null) DataStoreDictionaries = new Dictionary<string, byte[]>[4096];

            // Then init it's members
            for (int i = 0; i < 4096; i++)
            {
                if (DataStoreDictionaries[i] == null) DataStoreDictionaries[i] = new Dictionary<string, byte[]>();
            }
        }


        /// <summary>
        /// Clears all date-store dictionaries
        /// </summary>
        public void ClearsDatastoreDictionaries()
        {
            if (DataStoreDictionaries != null)
            {
                for (int i = 0; i < 4096; i++)
                {
                    if (DataStoreDictionaries[i] != null) DataStoreDictionaries[i].Clear();
                }
            }
        }


        /// <summary>
        /// Marks all date-store dictionaries for GC
        /// </summary>
        private void DeallocateDatastoreDictionaries()
        {
            for (int i = 0; i < 4096; i++)
            {
                DataStoreDictionaries[i] = null;
            }
        }


        private void Awake()
        {
            // Ensure this is enabled
            enabled = true;
        }


        /// <summary>
        /// Init stuff
        /// </summary>
        private void OnEnable()
        {
            if (_instance == null)
            {
                _instance = this;
            }

            // Anti-deadlock
            shuttingDown = false;

            // Explicitly null to ensure no pre-compile reference remains. Avoids Error
            SVO = null;

            // Create the octree
            CreateTree();

            // Init the batch voxel list
            BulkUpsertVoxelList = new List<BsonDocument>();

            // Ensure the data-store location exists
            EnsureDatastoreLocationExists();

            // Open the data-store
            OpenDataStore();

            // Gradient for inspector GUI
            if (_colorGradient == null) _colorGradient = new Gradient();

            // New management lists
            if (managed_Nigiri_Raytracer == null) managed_Nigiri_Raytracer = new Dictionary<Nigiri_Camera, Raytracer>();
            else managed_Nigiri_Raytracer.Clear();
            if (managed_Nigiri_SSRT == null) managed_Nigiri_SSRT = new Dictionary<Raytracer, SSRT>();
            else managed_Nigiri_SSRT.Clear();
            if (managed_Nigiri_Voxelizer == null) managed_Nigiri_Voxelizer = new Dictionary<Nigiri_MeshEncoder, Voxelizer>();
            else managed_Nigiri_Voxelizer.Clear();

            // New callback lists
            lock (registeredNigiri_Camera) registeredNigiri_Camera.Clear();
            if (registeredNigiri_MeshEncoderSystem == null) registeredNigiri_MeshEncoderSystem = new List<Nigiri_MeshEncoder>();
            else registeredNigiri_MeshEncoderSystem.Clear();
            if (registeredNigiri_MeshEncoderUpdate == null) registeredNigiri_MeshEncoderUpdate = new List<Nigiri_MeshEncoder>();
            else registeredNigiri_MeshEncoderUpdate.Clear();
            if (registeredNigiri_MeshEncoderEditorUpdate == null) registeredNigiri_MeshEncoderEditorUpdate = new List<Nigiri_MeshEncoder>();
            else registeredNigiri_MeshEncoderEditorUpdate.Clear();
            if (registeredNigiri_CameraSystem == null) registeredNigiri_CameraSystem = new List<Nigiri_Camera>();
            else registeredNigiri_CameraSystem.Clear();


            awake = true;

            updateLoopThrottleTimer = new Stopwatch();


            // Load dummy texture used my MeshEncoder for sampling against
            MeshEncoder_DummySample_Texture = Resources.Load<Texture2D>("MeshEncode/NKLI_Nigiri_MeshEncode_DummySample");
            if (MeshEncoder_DummySample_Texture == null)
            {
                throw new Exception(
                    "[Nigiri] Mesh encoder failed to load dummy sample texture 'NKLI_Nigiri_MeshEncode_DummySample'");
            }

            // Load shader used in MeshEncoder for sampling HDRI emission
            // Emission extraction
            MeshEncoder_Shader_EmissionExtraction = Shader.Find("Hidden/NKLI_Nigiri_MeshEncode_EmissionExtraction");
            if (MeshEncoder_Shader_EmissionExtraction == null)
                Debug.LogError("Unable to load shader 'Hidden/NKLI_Nigiri_MeshEncode_EmissionExtraction'");
            MeshEncoder_Material_EmissionExtraction = new Material(MeshEncoder_Shader_EmissionExtraction);

            // Load shader used in MeshEncoder for low-latency voxelization
            MeshEncoder_Compute_Voxlizer = Resources.Load("Voxelizer/Voxelizer") as ComputeShader;
            if (MeshEncoder_Compute_Voxlizer == null) throw new Exception("[Nigiri] failed to load compute shader 'Voxelizer'");


            // Runs continuously in the editor
#if UNITY_EDITOR
            SceneEditorGUI.GUIBusyStatus = Resources.Load("UI/Nigiri-Busy") as Texture;

            EditorApplication.update += Update;
            EditorApplication.update += LazyUpdate;
            EditorApplication.update += EditorUpdate;
            EditorApplication.QueuePlayerLoopUpdate();
#else

            // Lazy update loop that only runs twice per second
            InvokeRepeating("LazyUpdate", 0.5f, 0.5f);
#endif
        }


#if UNITY_EDITOR
        /// <summary>
        /// Runs each frame in editor
        /// </summary>
        private void EditorUpdate()
        {
            if (ThreadManager.Exists())
            {
                if (ThreadManager.IsBusy())
                {
                    if (!sceneViewDisplayBusyStatus)
                    {
                        octreeBusyStatus = true;
                        sceneViewDisplayBusyStatus = true;
#if UNITY_2019_1_OR_NEWER
                        SceneView.duringSceneGui += SceneEditorGUI.OnSceneBusyStatus;
#else
                        SceneView.onSceneGUIDelegate += SceneEditorGUI.OnSceneBusyStatus;
#endif
                    }
                }
                else
                {
                    if (sceneViewDisplayBusyStatus)
                    {
                        octreeBusyStatus = false;
                        sceneViewDisplayBusyStatus = false;
#if UNITY_2019_1_OR_NEWER
                        SceneView.duringSceneGui -= SceneEditorGUI.OnSceneBusyStatus;
#else
                        SceneView.onSceneGUIDelegate -= SceneEditorGUI.OnSceneBusyStatus;
#endif
                    }
                }
            }
        }
#endif


        private void OnDisable()
        {
            // This flag is used by callback de-registration functions to abort fast if we're in a shutdown situation
            shuttingDown = true;

            // Remove edit mode hook
#if UNITY_EDITOR
            EditorApplication.update -= Update;
            EditorApplication.update -= LazyUpdate;
            EditorApplication.update -= EditorUpdate;
#endif

            // Close the data-store
            CloseDataStore();

            // Release memory
            ClearsDatastoreDictionaries();
            DeallocateDatastoreDictionaries();

            // Destroy octree
            DestroyTree();
        }


        private void OnDestroy()
        {
            shuttingDown = true;

            _instance = null;

            DestroyAllRaytracer();
            DestroyAllSSRT();
            DestroyAllVoxelizer();
            DestroyAllVolumetrics();

            DestroyTree();

            if (registeredNigiri_Camera != null) lock (registeredNigiri_Camera) registeredNigiri_Camera.Clear();
            if (registeredNigiri_CameraSystem != null) lock (registeredNigiri_CameraSystem) registeredNigiri_CameraSystem.Clear();
            if (registeredNigiri_MeshEncoderSystem != null) lock (registeredNigiri_MeshEncoderSystem) registeredNigiri_MeshEncoderSystem.Clear();
            if (registeredNigiri_MeshEncoderUpdate != null) lock (registeredNigiri_MeshEncoderUpdate) registeredNigiri_MeshEncoderUpdate.Clear();
            if (registeredNigiri_MeshEncoderEditorUpdate != null) lock (registeredNigiri_MeshEncoderEditorUpdate) registeredNigiri_MeshEncoderEditorUpdate.Clear();
        }
    }
}
