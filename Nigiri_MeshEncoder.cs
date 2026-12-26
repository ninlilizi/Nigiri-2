/// <summary>
/// NKLI     : Nigiri - Mesh encoder
/// Copywrite: Abigail Sara Hocking of Newbury, 2020.
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NKLI.Nigiri;
using UnityEngine;
using NKLI.Nigiri.SYS;
using NKLI.Nigiri.SVO;
using NKLI.Nigiri.VoxelSystem;
using UltraLiteDB;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace NKLI
{
    [ExecuteInEditMode]
    public class Nigiri_MeshEncoder : MonoBehaviour
    {
#pragma warning disable UNT0013 // Remove invalid SerializeField attribute
        // Thread dispatch instance
        [NonSerialized] private ThreadManager dispatcher;

        // Voxelizer
        [NonSerialized] private Voxelizer voxelizer;

        // Allows selecting between update algorithm
        public enum UpdateStyleModes
        {
            LowCost = 0,
            ExpensiveRealtime = 1,
        };
        [SerializeField] public UpdateStyleModes UpdateStyle; // Public for user access
        [NonSerialized] private UpdateStyleModes UpdateStyle_Cache; // Public for user access

        public enum MeshTypes
        {
            MeshFilter = 0,
            SkinnedMeshRenderer = 1,
        };
        [SerializeField] public MeshTypes MeshType;

        // We only want to do this when first attached
        [SerializeField] private bool FreshComponent = true;

        // Thread specific
        [NonSerialized] private CancellationTokenSource encodeWorkerToken = new CancellationTokenSource(); // Encode worker token
        [NonSerialized] private int workerInsertionStallCounter = 0; // How many times we've stalled during read-back

        [SerializeField]
        [Tooltip("How often to poll for transform updates")]
        public int updatePollTime = 250; // How often to poll for transform updates

        [NonSerialized] private int threadStateSwitch; // State switch to control worker flow
        [NonSerialized] private bool threadTransformHasChanged; // Signifies the thread the transform has changed
        [NonSerialized] private bool threadPaused;
        [NonSerialized] private bool threadRunning;
        [NonSerialized] private bool firstInsertion = true;

        [SerializeField] public bool visualiseVoxelGrid; // Draw Gizmo
        [SerializeField] public bool visualiseVoxelMesh; // Build and render mesh from voxel data

        [SerializeField] private bool bakedAndReadyToBuild; // If this contains pre-baked data
        [SerializeField] public bool MeshIsStatic; // If this encodes static data - Public for user access
        [NonSerialized] private bool MeshIsStatic_Cache; // If this encodes static data - Public for user access


        [SerializeField]
        [Tooltip("Important voxels are colour sampled preferentially")]
        public bool voxelImportance; // Performance sampling mode - Public for user access

        [NonSerialized] private Transform localTransform; // Transform of gameObject
        [NonSerialized] private Vector3 localTransformPos; // Positional transform of gameObject
        [NonSerialized] private Quaternion localTransformRot; // Rotational transform of gameObject
        [NonSerialized] private Vector3 localTransformScale; // Scale transform of gameObject
        [NonSerialized] private Vector3 localPosition; // Transform for passing to init thread

        [NonSerialized]
        private Vector3
            localTransformPosPrev = new Vector3(32768.13f, 32768.13f, 32768.13f); // For final transform tests

        [NonSerialized]
        private Quaternion
            localTransformRotPrev =
                new Quaternion(32768.13f, 32768.13f, 32768.13f, 32768.13f); // For final transform tests

        [NonSerialized]
        private Vector3
            localTransformScalePrev = new Vector3(32768.13f, 32768.13f, 32768.13f); // For final transform tests

        [SerializeField] private Mesh localMesh; // Serialized Mesh
        [SerializeField] private MeshRenderer localRenderer;
        [SerializeField] private SkinnedMeshRenderer localSkinnedMeshRenderer;
        [NonSerialized] private int[] localTriangles;
        [NonSerialized] private Vector3[] localVertices;
        [NonSerialized] private Vector2[] localUV;
        [NonSerialized] private Vector3[] localNormals;
        [NonSerialized] private Vector3[] transformedVertices; // Vertex positions adjusted to render space
        [NonSerialized] private Bounds transformedBounds; // Object boundaries adjusted to render space
#pragma warning disable 0414
#pragma warning disable IDE0052 // Remove unread private members
        [SerializeField] private int storedVoxelCount; // Count of voxels stored by this object
#pragma warning restore IDE0052 // Remove unread private members
#pragma warning restore 0414

        // Cloned material texture & colour props
        [NonSerialized] private List<Material> localMaterials; // Cached materials from MeshRenderer
        [NonSerialized] private Texture texture_Maintex; // Standard shader diffuse texture
        [NonSerialized] private Texture texture_Normal; // Standard shader normal map
        [NonSerialized] private Texture texture_Emission; // Standard shader emission map

        [SerializeField]
        [ColorUsage(true, true)] // Enable HDR storage with Alpha
        private Color colour_Diffuse; // Standard shader diffuse colour

        [SerializeField]
        [ColorUsage(false, true)] // Enable HDR storage without Alpha
        private Color colour_Emission; // Standard shader emission colour

        [NonSerialized] private int wrapMode_MainTex;
        [NonSerialized] private int wrapMode_Normal;
        [NonSerialized] private int wrapMode_Emission;

        [NonSerialized] private bool hasMainTex;
        [NonSerialized] private bool hasNormalTex;
        [NonSerialized] private bool hasEmissionTex;
        [NonSerialized] private bool isEmissionEnabled;
        [NonSerialized] private float factorEmission;

        [SerializeField] private bool hasMeshUVs;
        [SerializeField] private bool hasMeshNormals;

        // Voxelization bound scaling
        [SerializeField] private Vector3Int voxelGridSize;
        [SerializeField] private int voxelGridMaxLength;
        [SerializeField] private float voxelSize;
        [SerializeField] private Vector3 halfVoxelSize;
        [SerializeField] private float voxelUnit;

        // Voxel wrangling
        [NonSerialized] private List<Voxel_t> voxels = new List<Voxel_t>(); // Built voxels
        [NonSerialized] private List<Voxel_clear> voxels_clear = new List<Voxel_clear>(); // Voxels for clear operation

        // Locks
        [NonSerialized] private bool awaitingWorkerDelayedDisable;
        [NonSerialized] private bool waitingForOctreeDispatcher = true;
        [NonSerialized] private bool waitingForVoxelClearCallback;

        // Low latency voxelizer


        // Debug voxel mesh view
        [NonSerialized] private bool DebugChildEnabled;
        [NonSerialized] private GameObject DebugChildGameObject;
        [NonSerialized] private MeshFilter DebugMeshFilter;

        // Data-store storage
        [SerializeField] private bool DataCacheTargetKeyExists;
        [SerializeField] public String DataCacheTargetKey; // Accessed from Database expires
        [NonSerialized] private byte[] DataLoading;
        [NonSerialized] private byte[] DataSaving;
        [NonSerialized] private bool DataNeedsLoading;

        [NonSerialized] private bool EditAndNotPlaying;

        [NonSerialized] private static bool shuttingDown; // This flag is used to early exit some loops on shutdown
        [NonSerialized] private bool initRequested; // This flag prevents multiple init requests adding to the queue
        [NonSerialized] private CancellationTokenSource initTaskCancellationTokenSource;

        // Gradient for inspector GUI
        public Gradient _colorGradient;

        // Friendly status for inspector
#pragma warning disable 0414
#pragma warning disable IDE0052 // Remove unread private members
        // 0 = Startup
        // 1 = Real-time
        // 2 = Shutting down
        // 3 = Baking (Dynamic)
        // 4 = Baking (Failed)
        // 5 = Baking (Failed - Insufficient memory)
        // 6 = Baked (Dynamic Transform)
        // 7 = Decoding
        // 8 = Baked (Restored from database)
        // 9 = Re-bake pending
        // 10 = Restarting
        // 11 = No voxels
        [SerializeField] private int friendlyStatusBake;
        // 0 = Startup
        // 1 = Real-time
        // 2 = Shutting down
        // 3 = Waiting
        // 4 = Stalled
        // 5 = Inserting
        // 6 = Cancelled (Deadlock detected)
        // 7 = Done
        // 8 = Restarting
        // 9 = No voxels
        [SerializeField] private int friendlyStatusUpload;
#pragma warning restore 0414
#pragma warning restore IDE0052 // Remove unread private members

        [NonSerialized] private bool areCallbacksRegistered;
#pragma warning restore UNT0013 // Remove invalid SerializeField attribute


        // Debug stuff
        [NonSerialized] private string debug_local_name;

        private void Reset()
        {
            OnDisable();
            OnDestroy();

            FreshComponent = true;
        }


        /// <summary>
        /// We don't want to continue initialization until we know the OctreeManager is alive
        /// </summary>
        public void OnEnable()
        {
            // Toggle off anti-deadlock
            shuttingDown = false;

            // Gradient for inspector GUI
            if (_colorGradient == null) _colorGradient = new Gradient();

            // TODO - Detect when game object is later enabled
            if (gameObject.activeInHierarchy)
            {
                // We cache this as inaccessible in thread
                localPosition = transform.position;

                if (!initRequested)
                {
                    initRequested = true;
                    initTaskCancellationTokenSource = new CancellationTokenSource();

                    Task.Run(async () =>
                    {
                        // Thread profiling support
                        UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "MeshEncoder.OnEnable()");

                        try
                        {
                            waitingForOctreeDispatcher = true;

                            // Skip the first frame to avoid collection modification exceptions when called as part of refresh
                            await Task.Delay(10);

                            // Wait till these are up
                            int antiDeadlockCounter = 0;
                            while (!OctreeManager.Exists() || !ThreadManager.Exists() || this == null) // Why do I need to wait till this very thing is not null?? What a thing, but here we are.
                            {
                                await Task.Delay(20);

                                // Anti-deadlock function
                                ++antiDeadlockCounter;
                                if (shuttingDown || antiDeadlockCounter > 250) break;
                                if (initTaskCancellationTokenSource.IsCancellationRequested) break;
                            }

                            // Fetch singleton dispatcher ref
                            dispatcher = ThreadManager.Instance();
                            waitingForOctreeDispatcher = false;

                            ThreadManager.Instance().AddMeshEncoderThrottleInitQueue(this, localPosition);
                        }
                        catch (Exception ex)
                        {
                            if (!(dispatcher == null)) dispatcher.Enqueue(() => Debug.LogError("<Nigiri> [MeshEncoder] Error occurred queuing initialization" + Environment.NewLine + ex));
                        }

                        // De-register thread profiler
                        UnityEngine.Profiling.Profiler.EndThreadProfiling();
                    }, initTaskCancellationTokenSource.Token);
                }
            }
        }


        // Start is called before the first frame update
        public void LazyEnableCallback()
        {
            // Default state
            threadStateSwitch = 0;
            threadPaused = false;
            threadRunning = false;
            threadTransformHasChanged = false;

            initRequested = false;
            DebugChildEnabled = false;

            MeshIsStatic_Cache = MeshIsStatic;
            UpdateStyle_Cache = UpdateStyle;

            debug_local_name = name;

            // Setup

#if UNITY_EDITOR
            if (!Application.isPlaying) // Register the EditorUpdate, only in the editor
            {
                OctreeManager.RegisterForEditorUpdateCallbacks(this);
            }
#endif

            if (Application.isEditor && !Application.isPlaying) EditAndNotPlaying = true;
            else EditAndNotPlaying = false;

            // Release the memory if we're static, in play mode & we have a mesh assigned
            //if (localMesh != null && !Application.isEditor && gameObject.isStatic)
            //{
            //    localMesh.UploadMeshData(true);
            //}

            // Fetch data
            if (!FetchComponentRefs())
            {
                // Do not enable if missing references
                Debug.LogError("<Nigiri> [MeshEncoder] Failed to fetch component references for " + name);
                this.enabled = false;
                return;
            }


            switch (MeshType)
            {
                case MeshTypes.MeshFilter: // MeshFilter
                    // We must also have an enabled MeshRenderer
                    MeshRenderer renderer = GetComponent<MeshRenderer>();
                    break;
                case MeshTypes.SkinnedMeshRenderer: // SkinnedMeshRenderer
                    // We must also have an enabled MeshRenderer
                    SkinnedMeshRenderer skinnedRenderer = GetComponent<SkinnedMeshRenderer>();
                    break;
            }

            // Final delay to ensure render components are alive
            Task.Run(async () =>
            {
                // Thread profiling support
                UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "MeshEncoder.lazyEnableCallback()");

                await Task.Delay(250);
                dispatcher.Enqueue(() => Final_RE_Enable());

                // De-register thread profiler
                UnityEngine.Profiling.Profiler.EndThreadProfiling();
            });
        }


        /// <summary>
        /// Final stage of encoder startup that kicks off or restarts the worker state
        /// </summary>
        /// <returns></returns>
        private void Final_RE_Enable()
        {
            // Set to indicate component is starting
            friendlyStatusBake = 0;
            friendlyStatusUpload = 0;

            // If Static flag is at any point toggled off we must respect it
            if (!MeshIsStatic) bakedAndReadyToBuild = false;

            bool skipRegeneration = false;

            // Populate material properties
            FetchMaterials();
            MainThreadGetTextureflags();

            if (UpdateStyle == UpdateStyleModes.LowCost || MeshIsStatic)
            {
                // State re-enforcement
                if (String.IsNullOrEmpty(DataCacheTargetKey) || !DataCacheTargetKeyExists) bakedAndReadyToBuild = false;

                // Reset to low-cost if we're static
                UpdateStyle = UpdateStyleModes.LowCost;

                // Do not enable if mesh is unreadable
                if (!localMesh.isReadable && !Application.isPlaying)
                {
                    Debug.LogError("<Mesh Encode> " + this.gameObject + Environment.NewLine +
                                   "Please click the menu item 'Tools/Nigiri/Re-import scene meshes with read flags enabled' to allow this script to work!");

                    enabled = false;
                    return;
                }
                else if (MeshIsStatic && bakedAndReadyToBuild)
                {
                    if (!string.IsNullOrEmpty(DataCacheTargetKey) || !DataCacheTargetKeyExists)
                    {
                        threadStateSwitch = 3;
                        DataNeedsLoading = true;
                        skipRegeneration = true;

                    }
                }

                if (!localMesh.isReadable && Application.isPlaying && !MeshIsStatic && !skipRegeneration)
                {
                    Debug.LogError("<Mesh Encode> " + this.gameObject + Environment.NewLine +
                                   "Mesh Encoder set not-static on mesh set static!");

                    this.enabled = false;
                    return;
                }
                else if (localMesh.isReadable && !skipRegeneration)
                {
                    // Quick sanity check
                    if (localTransform == null || localMesh == null || localRenderer == null) return;

                    // Do this now for sanity
                    localMesh.RecalculateBounds();
                    if (FreshComponent)
                    {
                        FreshComponent = false;
                        localTransform.hasChanged = true;

                        // By default we want this flag to mirror the gameObjects editor static flag
                        if (gameObject.isStatic && Application.isEditor) MeshIsStatic = true;
                        else updatePollTime = 10;
                    }

                    // Copy Transform to local variables
                    localTransformPos = localTransform.position;
                    localTransformRot = localTransform.rotation;
                    localTransformScale = localTransform.lossyScale;

                    bool topologyGood = true;
                    try
                    {
                        // Copy to local variables
                        localVertices = localMesh.vertices;
                        localTriangles = localMesh.triangles;
                        localNormals = localMesh.normals;
                        localUV = localMesh.uv;

                        // Sanity check these
                        if (localMesh.vertices.Length == 0)
                        {
                            Debug.LogError("<Nigiri> [MeshEncoder] No mesh vertices found for " + name);
                            topologyGood = false;
                        }
                        if (localMesh.triangles.Length == 0)
                        {
                            Debug.LogError("<Nigiri> [MeshEncoder] No mesh triangles found for " + name);
                            topologyGood = false;
                        }
                        if (localMesh.normals.Length == 0) hasMeshNormals = false;
                        else hasMeshNormals = true;

                        if (localMesh.uv.Length == 0) hasMeshUVs = false;
                        else hasMeshUVs = true;
                    }
                    catch // Bad Mesh
                    {
                        topologyGood = false;
                    }

                    if (!topologyGood)
                    {
                        Debug.LogError("<Nigiri> [MeshEncoder] Bad mesh topology for " + name);
                        enabled = false;
                        return;
                    }

                    localTransformPosPrev = new Vector3(32768.13f, 32768.13f, 32768.13f); // For final transform tests
                    localTransformRotPrev = new Quaternion(32768.13f, 32768.13f, 32768.13f, 32768.13f); // For final transform tests
                    localTransformScalePrev = new Vector3(32768.13f, 32768.13f, 32768.13f); // For final transform tests

                    // Set to start of encode process
                    if (MeshIsStatic) threadStateSwitch = 1;
                    else threadStateSwitch = 2;
                }

                if (EditAndNotPlaying && threadStateSwitch == 0) Debug.Log("init finished with thread state zero!");

                // Fetch Voxelizer
                if (!(voxelizer == null)) OctreeManager.DestroyVoxelizer(this, voxelizer);
                voxelizer = OctreeManager.CreateVoxelizer(this);
                voxelizer.SetEncoderForCallbacks(this);

                // If this is erroneously alive, we kill it, with extreme prejudice
                if (threadRunning) ShutdownWorker();

                // If the worker is not alive we create it.
                if (!threadRunning)
                {
                    Task.Run(async () =>
                    {
                        // Thread profiling support
                        UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "MeshEncoder (Worker creation)");

                        try
                        {
                            int antiDeadlockCounter = 0;
                            while (awaitingWorkerDelayedDisable)
                            {
                                await Task.Delay(50);

                                // Anti-deadlock function
                                ++antiDeadlockCounter;
                                if (shuttingDown || antiDeadlockCounter > 100) break;
                            }

                            bool workerCreationSuccess = CreateWorkerThread();

                            antiDeadlockCounter = 0;
                            while (!workerCreationSuccess)
                            {
                                await Task.Delay(100);
                                workerCreationSuccess = CreateWorkerThread();

                                // Anti-deadlock function
                                ++antiDeadlockCounter;
                                if (shuttingDown || antiDeadlockCounter > 50) break;
                            }
                        }
                        catch (Exception ex)
                        {
                            dispatcher.Enqueue(() => Debug.LogError("<Ngiri> [MeshEncoder] Error occurred creating worker" + Environment.NewLine + ex));
                        }

                        // De-register thread profiler
                        UnityEngine.Profiling.Profiler.EndThreadProfiling();
                    });
                }
            }
            else if (UpdateStyle == UpdateStyleModes.ExpensiveRealtime)
            {
                // Fetch Voxelizer
                if (!(voxelizer == null)) OctreeManager.DestroyVoxelizer(this, voxelizer);
                voxelizer = OctreeManager.CreateVoxelizer(this);
                voxelizer.SetEncoderForCallbacks(this);

                // Force an initial run
                transform.hasChanged = true;
            }
            else
            {
                bakedAndReadyToBuild = false;
                friendlyStatusBake = 1;
                friendlyStatusUpload = 1;
            }

            // Register for callbacks
            if (!areCallbacksRegistered)
            {
                OctreeManager.RegisterForSystemCallbacks(this);

                if (!MeshIsStatic)
                {
                    OctreeManager.RegisterForUpdateCallbacks(this);

                }

                areCallbacksRegistered = true;
            }
        }


        private void OnDisable()
        {
            // Anti-deadlocking
            shuttingDown = true;
            initRequested = false;
            areCallbacksRegistered = false;
            waitingForOctreeDispatcher = false;

            // Clear the voxels
            ClearVoxels();

            if (ThreadManager.Exists())
            {
                bool isPlaying = Application.isPlaying; // Call this here as function may only be called from main thread

                // We perform this in a thread to avoid blocking main thread for extended period
                Task.Run(() =>
                {
                    // Thread profiling support
                    UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri Threads", "MeshEncoder.OnDisable()");

                    try
                    {
                        // Kill the worker
                        ShutdownWorker();

                        // De-register callbacks
                        OctreeManager.DeregisterForUpdateCallbacks(this);
                        OctreeManager.DeregisterForSystemCallbacks(this);
#if UNITY_EDITOR
                        // Runs only in editor
                        if (!isPlaying)
                        {
                            OctreeManager.DeregisterForEditorUpdateCallbacks(this);
                        }
#endif
                    }
                    catch (Exception ex)
                    {
                        dispatcher.Enqueue(() => Debug.LogError("<Nigiri> [MeshEncoder] Error occurred during shutdown" + Environment.NewLine + ex));
                    }

                    // De-register thread profiler
                    UnityEngine.Profiling.Profiler.EndThreadProfiling();
                });
            }

            // Cleanup the debug child if enabled
            if (DebugChildEnabled)
            {
                DisableDebug();
            }

            // Explicitly clear some stuff
            if (!MeshIsStatic) storedVoxelCount = 0;
            if (voxels != null)
                lock (voxels)
                    voxels.Clear();
            if (voxels_clear != null) voxels_clear.Clear();
            initTaskCancellationTokenSource?.Cancel();
            DataLoading = null;
            DataSaving = null;

            // Set to indicate component is starting
            friendlyStatusBake = 2;
            friendlyStatusUpload = 2;

            // Destroy voxelizer to ensure buffers disposed.
            if (voxelizer != null) OctreeManager.DestroyVoxelizer(this, voxelizer);
        }


        private void OnDestroy()
        {
            friendlyStatusBake = 2;
            friendlyStatusUpload = 2;

            // Forget dispatcher
            dispatcher = null;

            // If the manager object is alive
            if (OctreeManager.Exists())
            {
                // Dispose voxelizer if exists
                if (voxelizer != null) OctreeManager.DestroyVoxelizer(this, voxelizer);
            }

            // Destroy voxelizer to ensure buffers disposed.
            if (voxelizer != null) OctreeManager.DestroyVoxelizer(this, voxelizer);
        }


        /// <summary>
        /// Fetches required component references for script to function
        /// </summary>
        bool FetchComponentRefs()
        {
            localTransform = transform;

            switch (MeshType)
            {
                case MeshTypes.MeshFilter:
                    localMesh = GetComponent<MeshFilter>().sharedMesh;
                    localRenderer = GetComponent<MeshRenderer>();
                    // Quick sanity check
                    if (localTransform == null || localMesh == null || localRenderer == null)
                    {
                        Debug.LogError("Mesh Encode references not found for " + name +
                                       "! Ensure object posses both MeshFilter and MeshRenderer components");
                        return false;
                    }
                    break;
                case MeshTypes.SkinnedMeshRenderer:
                    localSkinnedMeshRenderer = GetComponent<SkinnedMeshRenderer>();
                    localMesh = localSkinnedMeshRenderer.sharedMesh;
                    // Quick sanity check
                    if (localTransform == null || localMesh == null || localSkinnedMeshRenderer == null)
                    {
                        Debug.LogError("Mesh Encode references not found for " + name +
                                       "! Ensure object posses a SkinnedMeshRenderer component");
                        return false;
                    }
                    break;
            }

            return true;
        }

        bool hasMaterials = false;
        /// <summary>
        /// Copies in colour and texture maps
        /// </summary>
        void FetchMaterials()
        {
            if (hasMaterials) return;
            if (localMaterials == null) localMaterials = new List<Material>();
            else localMaterials.Clear();

            switch (MeshType)
            {
                case MeshTypes.MeshFilter: // MeshFilter
                    localRenderer.GetSharedMaterials(localMaterials);
                    break;
                case MeshTypes.SkinnedMeshRenderer: // SkinnedMeshRenderer
                    localSkinnedMeshRenderer.GetSharedMaterials(localMaterials);
                    break;
            }

            texture_Maintex = FetchTextureProp(0, "_MainTex");
            texture_Normal = FetchTextureProp(0, "_BumpMap");
            texture_Emission = FetchTextureProp(0, "_EmissionMap");

            colour_Diffuse = FetchColorProp(0, "_Color");
            isEmissionEnabled = FetchIsEmissionEnabled(0);
            if (isEmissionEnabled)
            {
                colour_Emission = FetchEmissionProp(0, "_EmissionColor");
                factorEmission = FindEmissionFactor();
            }
            hasMaterials = true;
        }

        /// <summary>
        /// Either returns texture or null if not found
        /// </summary>
        /// <param name="materialIndex"></param>
        /// <param name="textureName"></param>
        /// <returns></returns>
        Texture FetchTextureProp(int materialIndex, string textureName)
        {
            try
            {
                if (localMaterials[materialIndex].HasProperty(textureName))
                    return localMaterials[materialIndex].GetTexture(textureName);
                else
                    return null;
            }
            catch
            {
                return null;
            }

        }

        /// <summary>
        /// Returns the state of the Emission keyword
        /// </summary>
        /// <param name="materialIndex"></param>
        /// <returns></returns>
        bool FetchIsEmissionEnabled(int materialIndex)
        {

            // {
            //     return localMaterials[materialIndex].GetColor(colorName);
            // }
            if (localMaterials[materialIndex] != null)
            {
                // return localMaterials[materialIndex].HasProperty("_EmissionColor");
                bool hasEmission = localMaterials[materialIndex].IsKeywordEnabled("_EMISSION") && localMaterials[materialIndex].HasProperty("_EmissionColor");
                //    Debug.Log(localMaterials[materialIndex].name + " - Has Emission: " + hasEmission);
                return hasEmission;
            }
            else
                return false;
        }

        /// <summary>
        /// Calculation for final emission intensity
        /// </summary>
        /// <returns></returns>
        float FindEmissionFactor()
        {
            return OctreeManager.Instance().EmissiveIntensity;// * 10;
        }

        /// <summary>
        /// Either returns colour or black if not found
        /// </summary>
        /// <param name="materialIndex"></param>
        /// <param name="colorName"></param>
        /// <returns></returns>
        Color32 FetchColorProp(int materialIndex, string colorName)
        {
            try
            {

                if (localMaterials[materialIndex].HasProperty(colorName))
                {
                    return localMaterials[materialIndex].GetColor(colorName);
                }
                else
                    return Color.black;
            }
            catch
            {
                return new Color(0, 0, 0);
            }
        }


        /// <summary>
        /// Either returns colour or black if not found
        /// </summary>
        /// <param name="materialIndex"></param>
        /// <param name="colorName"></param>
        /// <returns></returns>
        Color FetchEmissionProp(int materialIndex, string colorName)
        {
            try
            {
                if (localMaterials[materialIndex].HasProperty(colorName))
                {
                    // Setup
                    RenderTexture cache = RenderTexture.active;
                    RenderTexture RT_EmissionExtraction = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat);
                    Texture2D Texture_EmissionExtraction = new Texture2D(1, 1, TextureFormat.RGBAFloat, false);
                    RT_EmissionExtraction.Create();

                    RT_EmissionExtraction.name = "<Nigiri> MeshEncoder RT_EmissionExtraction";
                    Texture_EmissionExtraction.name = "<Nigiri> MeshEncoder Texture_EmissionExtraction";

                    RT_EmissionExtraction.filterMode = FilterMode.Point;
                    RT_EmissionExtraction.wrapMode = TextureWrapMode.Clamp;
                    Texture_EmissionExtraction.filterMode = FilterMode.Point;
                    Texture_EmissionExtraction.wrapMode = TextureWrapMode.Clamp;


                    // Copy colour value to render texture
                    OctreeManager.Instance().MeshEncoder_Material_EmissionExtraction.CopyPropertiesFromMaterial(localMaterials[materialIndex]);
                    Graphics.Blit(null, RT_EmissionExtraction, OctreeManager.Instance().MeshEncoder_Material_EmissionExtraction, 0);

                    // Copy to Texture2D
                    RenderTexture.active = RT_EmissionExtraction;
                    Texture_EmissionExtraction.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = cache;


                    // Cleanup
                    RT_EmissionExtraction.Release();

                    // Return
                    return Texture_EmissionExtraction.GetPixel(0, 0);

                }
                else
                    return Color.black;
            }
            catch
            {
                return new Color(0, 0, 0);
            }
        }


        /// <summary>
        /// Sets up and contains the worker thread logic
        /// </summary>
        private bool CreateWorkerThread()
        {
            int zeroLengthVoxelErrorCounter = 0;

            // Launch this as a new task handled by the thread manager
            encodeWorkerToken = ThreadManager.Instance().NewTask(async () =>
            {
                // Thread profiling support
                UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "MeshEncoder (Worker)");

                // Loop unless cancellation is requested
                while (!encodeWorkerToken.IsCancellationRequested)
                {
                    // Loop every 1/10th of a second
                    while (threadPaused)
                    {
                        threadStateSwitch = 0;
                        await Task.Delay(250);

                        // Don't deadlock we're cancelled
                        if (encodeWorkerToken.IsCancellationRequested || shuttingDown) break;
                    }
                    if (threadStateSwitch >= 4) await Task.Yield();
                    else if ((MeshIsStatic && EditAndNotPlaying)) await Task.Delay(1000);
                    else await Task.Delay(updatePollTime);
                    if (shuttingDown) break;

                    // Wrap entire work loop in try statement to prevent errors from silently crashing the thread
                    try
                    {
                        if (dispatcher != null)
                        {
                            // Recalculate bound and vertex transforms if needed
                            if (threadTransformHasChanged)
                            {
                                // Reset state function
                                threadStateSwitch = 0;

                                // Ensure this is removed if flagged

                                // Dispatch calls to copy geom
                                dispatcher.Enqueue(() => MainThreadUpdateTransforms());
                            }


                            switch (threadStateSwitch)
                            {
                                case 1: // Comprehensive transform update tests
                                    {
                                        bool defChanged = false;

                                        // Test individual values
                                        if ((localTransformPos.x != localTransformPosPrev.x) || (localTransformPos.y != localTransformPosPrev.y) || (localTransformPos.z != localTransformPosPrev.z)) defChanged = true;
                                        if ((localTransformRot.x != localTransformRotPrev.x) || (localTransformRot.y != localTransformRotPrev.y) || (localTransformRot.z != localTransformRotPrev.z)) defChanged = true;
                                        if (localTransformScale.x != localTransformScalePrev.x || localTransformScale.y != localTransformScalePrev.y || localTransformScale.z != localTransformScalePrev.z) defChanged = true;

                                        if (defChanged)
                                        {
                                            friendlyStatusBake = 3;
                                            friendlyStatusUpload = 3;

                                            // If we have some verts
                                            if (localVertices.Length > 0)
                                            {
                                                // We clear first, this produces brief flicker but avoids ghost voxels
                                                if (voxels_clear != null)
                                                {
                                                    if (voxels_clear.Count > 0)
                                                    {
                                                        waitingForVoxelClearCallback = true;
                                                        dispatcher.Enqueue(() => voxelizer.ClearVoxelColourListFromOctree(voxels_clear, MeshIsStatic));
                                                    }
                                                }

                                                threadStateSwitch = 2;
                                            }
                                            else
                                            {
                                                threadStateSwitch = 0;
                                            }
                                        }
                                        else // Nothing to do so reset the state
                                        {
                                            threadStateSwitch = 0; // - Nin: Cause of stall
                                        }

                                        // Bomb out of switch
                                        break;
                                    }
                                case 2: // Transform vertices
                                    {
                                        // Build voxel lists
                                        try
                                        {
                                            // Ensure the voxel clear has been completed
                                            while (waitingForVoxelClearCallback)
                                            {
                                                await Task.Delay(1);

                                                // Don't deadlock if we're cancelled
                                                if (encodeWorkerToken.IsCancellationRequested) break;
                                                if (shuttingDown) break;
                                            }

                                            await Task.Yield();

                                            // Increment bake counter
                                            ++ThreadManager.Instance().activeVoxelBakes;

                                            bool success;
                                            try
                                            {
                                                WorkerThreadBuildVoxels(out success);
                                            }
                                            catch (Exception ex)
                                            {
                                                success = false;
                                                dispatcher.Enqueue(() => Debug.LogError("<Nigiri> [MeshEncoder] Error occurred while generating voxels" + Environment.NewLine + ex));
                                            }

                                            //  Decrement bake counter
                                            --ThreadManager.Instance().activeVoxelBakes;

                                            storedVoxelCount = voxels.Count;

                                            // If build is unable to complete
                                            if (!success)
                                            {
                                                if (zeroLengthVoxelErrorCounter > 5)
                                                {
                                                    friendlyStatusBake = 4;
                                                    friendlyStatusUpload = 4;
                                                    if (EditAndNotPlaying) dispatcher.Enqueue(() => Debug.LogError("Zero length voxels array returned for " + gameObject.name, gameObject));
                                                    threadStateSwitch = 0;
                                                }
                                                else
                                                {
                                                    threadStateSwitch = 0;
                                                    ++zeroLengthVoxelErrorCounter;
                                                    localTransformPosPrev = new Vector3(32769, 32769, 32769);

                                                    // Dispatch calls to copy geom and restart process
                                                    dispatcher.Enqueue(() => MainThreadUpdateTransforms());
                                                }

                                                break;
                                            }
                                            else if (Nigiri.BVHBuilder.Exists()) dispatcher.Enqueue(() => Nigiri.BVHBuilder.Instance().AddBounds(this, transformedBounds)); // BVH Experimentation hook
                                        }
                                        catch (OutOfMemoryException)
                                        {
                                            threadStateSwitch = 0;
                                            friendlyStatusBake = 5;
                                            friendlyStatusUpload = 4;
                                            dispatcher.Enqueue(MainThreadShutdownIfPlay());
                                            if (EditAndNotPlaying) dispatcher.Enqueue(() => Debug.LogError("Insufficient memory to bake " + gameObject.name));
                                            break;
                                        }
                                        catch (IndexOutOfRangeException)
                                        {
                                            // We keep retrying till we succeed
                                            break;
                                        }
                                        catch (Exception ex)
                                        {
                                            friendlyStatusBake = 4;
                                            friendlyStatusUpload = 4;
                                            if (EditAndNotPlaying) dispatcher.Enqueue(() => Debug.LogError("Unable to generate voxels for " + gameObject.name + Environment.NewLine + ex));
                                            break;
                                        }


                                        // Update texture flags on main thread
                                        dispatcher.Enqueue(() => MainThreadGetTextureflags());

                                        // Reset state function
                                        if (voxels.Count > 0)
                                        {
                                            if (MeshIsStatic && !bakedAndReadyToBuild && EditAndNotPlaying)
                                            {
                                                bakedAndReadyToBuild = true;

                                                // Serialize
                                                int SeriazliationRetryCounter = 0;
                                            WorkerThread_RetrySerializatioAsMissSizedArray:
                                                try
                                                {
                                                    DataSaving = MessagePack.MessagePackSerializer.Serialize(voxels);
                                                }
                                                catch (ArgumentException)
                                                {
                                                    ++SeriazliationRetryCounter;
                                                    if (SeriazliationRetryCounter > 5)
                                                    {
                                                        dispatcher.Enqueue(() => Debug.LogError("<Nigiri> [MeshEncoder] Failed serialization of voxels for " + name));
                                                        break;
                                                    }

                                                    goto WorkerThread_RetrySerializatioAsMissSizedArray;
                                                }

                                                // Attempt to cache to disk if required
                                                dispatcher.Enqueue(() => MainThreadSaveVoxelsToCache());
                                            }

                                            // Update cached values
                                            if (!firstInsertion)
                                            {
                                                localTransformPosPrev = localTransformPos; // - Nin: Cause of stall
                                                localTransformScalePrev = localTransformScale;
                                                localTransformRotPrev = localTransformRot;
                                            }

                                            threadStateSwitch = 4; // Move to voxel insertion

                                            friendlyStatusBake = 6;
                                        }
                                        else
                                        {
                                            friendlyStatusBake = 11; // No voxels
                                            friendlyStatusUpload = 9; // No voxels

                                            threadStateSwitch = 0;
                                        }

                                        // Bomb out of switch
                                        break;
                                    }
                                    ;
                                case 3: //
                                    {
                                        bool DataLoadingFailed = false;

                                        // Attempt to retrieve from data-store if required
                                        if (DataNeedsLoading)
                                        {
                                            DataLoading = OctreeManager.RetrieveVoxelsFromDatastore(DataCacheTargetKey, out bool success);

                                            if (DataLoading != null)
                                                if (DataLoading.Length == 0) DataLoadingFailed = true;
                                                else if (!success) DataLoadingFailed = true;
                                        }

                                        if (!DataLoadingFailed)
                                        {
                                            // If we have cached voxels we decode them into local
                                            if (DataLoading != null)
                                            {
                                                if (DataLoading.Length > 0)
                                                {
                                                    friendlyStatusBake = 7;
                                                    friendlyStatusUpload = 3;

                                                    // De-serialize
                                                    lock (voxels) voxels = MessagePack.MessagePackSerializer.Deserialize<List<Voxel_t>>(DataLoading);

                                                    // Update for status output
                                                    if (voxels != null)
                                                    {
                                                        lock (voxels) storedVoxelCount = voxels.Count;

                                                        if (Nigiri.BVHBuilder.Exists()) dispatcher.Enqueue(() => Nigiri.BVHBuilder.Instance().AddBounds(this, transformedBounds)); // BVH Experimentation hook

                                                        // Explicitly release Arrays
                                                        DataLoading = null;

                                                        // Failsafe clause to ensure reads are never immediately written back out
                                                        bakedAndReadyToBuild = true;

                                                        friendlyStatusBake = 8;
                                                    }
                                                }
                                            }

                                            // If we have some voxels, then proceed otherwise reset state function
                                            if (voxels.Count > 0)
                                            {
                                                threadStateSwitch = 4; // Move to voxel insertion
                                            }
                                            else
                                                threadStateSwitch = 0;

                                        }
                                        else //if restoring the data fails we need to rebuild
                                        {
                                            threadStateSwitch = 0;

                                            storedVoxelCount = 0;
                                            DataLoadingFailed = false;
                                            bakedAndReadyToBuild = false;
                                            friendlyStatusBake = 9;

                                            if (!MeshIsStatic)
                                            {
                                                dispatcher.Enqueue(() => MainThreadUpdateTransforms());
                                                break;
                                            }
                                            else
                                            {
                                                // But only if we're in edit mode
                                                if (EditAndNotPlaying)
                                                {
                                                    await dispatcher.EnqueueAsync(() => ManagerCallbackRestartEncoding(true));
                                                }
                                            }
                                        }

                                        // Bomb out of switch
                                        break;
                                    }
                                case 4: // Write completed voxels to octree
                                    {
                                        friendlyStatusUpload = 5;

                                        try
                                        {
                                            // Clear these as no longer required
                                            localTriangles = new int[0];
                                            localVertices = new Vector3[0];
                                            localUV = new Vector2[0];
                                            localNormals = new Vector3[0];
                                            transformedVertices = new Vector3[0];


                                            // Maintex
                                            Texture mainTex = OctreeManager.MeshEncoder_DummySample_Texture;
                                            if (hasMainTex) mainTex = texture_Maintex;
                                            // Normal
                                            Texture normal = OctreeManager.MeshEncoder_DummySample_Texture;
                                            if (hasNormalTex) normal = texture_Normal;
                                            // Emission
                                            Texture emission = OctreeManager.MeshEncoder_DummySample_Texture;
                                            if (hasEmissionTex) emission = texture_Emission;

                                            // Blindly feed it in for now
                                            dispatcher.Enqueue(() =>
                                                voxelizer.InsertVoxelColourListIntoOctree(voxels,
                                                    MeshIsStatic, voxelImportance,
                                                    hasMainTex, mainTex, wrapMode_MainTex, colour_Diffuse,
                                                    hasNormalTex, normal, wrapMode_Normal,
                                                    isEmissionEnabled, factorEmission, hasEmissionTex, emission,
                                                    wrapMode_Emission, colour_Emission, hasMeshUVs,
                                                    hasMeshNormals));

                                            workerInsertionStallCounter = 0;
                                            threadStateSwitch = 5;
                                        }
                                        catch
                                        {
                                            dispatcher.Enqueue(() => Debug.LogError("<Nigiri> Insertion failed during Octree dispatch!"));
                                        }

                                        // Bomb out of switch
                                        break;
                                    }
                                case 5: // Handles read-back request timeouts
                                    {
                                        ++workerInsertionStallCounter;
                                        if (workerInsertionStallCounter > 1000) // Wait 5 seconds for read-back to complete
                                        {
                                            workerInsertionStallCounter = 0;

                                            dispatcher.Enqueue(() => MainthreadHandleReadbackTimeout());
                                        }

                                        break;
                                    }
                                case 6: // Decode feedback from insertion and prepare for next insertion
                                    {
                                        friendlyStatusUpload = 7;
                                        threadStateSwitch = 0;

                                        if (MeshIsStatic)
                                            dispatcher.Enqueue(MainThreadShutdownIfPlay());

                                        firstInsertion = false;

                                        // Bomb out of switch
                                        break;
                                    }
                                default:
                                    break;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        dispatcher.Enqueue(() => Debug.LogError(gameObject.name + Environment.NewLine + ex));
                    }
                }

                // Reset these when we know we're terminating
                threadStateSwitch = 0;
                threadRunning = false;
                threadPaused = false;

                // De-register thread profiler
                UnityEngine.Profiling.Profiler.EndThreadProfiling();

                // This should never be reached
                //if (!encodeWorkerToken.IsCancellationRequested) dispatcher.Enqueue(() => Debug.LogError("Voxel encode worker thread has unexpectedly terminated"));
            }, localPosition);

            // If thread creation fails.
            if (encodeWorkerToken == null) return false;
            else
            {
                threadRunning = true;
                return true;
            }
        }


        /// <summary>
        /// Updates transformed bounds and voxelGridSize variables
        /// </summary>
        /// <param name="_min"></param>
        /// <param name="_max"></param>
        /// <param name="_size"></param>
        /// <param name="_voxelSize"></param>
        private void SetVoxelGridSizeAndBounds(Vector3 _min, Vector3 _max, Vector3 _size, float _voxelSize, bool isCalledFromWorker = false)
        {
            // Update stored voxelSize
            voxelSize = _voxelSize;
            halfVoxelSize = new Vector3(voxelSize * 0.5f, voxelSize * 0.5f, voxelSize * 0.5f);

            // Calculate voxel grid dimensions
            voxelGridSize.x = Mathf.CeilToInt((_size.x) / _voxelSize);
            voxelGridSize.y = Mathf.CeilToInt((_size.y) / _voxelSize);
            voxelGridSize.z = Mathf.CeilToInt((_size.z) / _voxelSize);

            // Set new bounds for debug vis
            if (isCalledFromWorker) dispatcher.Enqueue(() => Matchbounds(_min, _max));
            else
            {
                Matchbounds(_min, _max);
            };
        }
        Vector3[] sourcePoints = new Vector3[8];

        Vector3[] points = new Vector3[8];
        bool boundSet = false;
        Bounds alternateBounds;

        void Matchbounds(Vector3 _min, Vector3 _max)
        {
            transformedBounds.SetMinMax(_min, _max);
            // transformedBounds.center = alternateBounds.center;
        }
        void SetBounds()
        {
            if (boundSet) return;
            localMesh.RecalculateBounds();
            Bounds bounds = localMesh.bounds;

            // Get the unrotated points
            sourcePoints[0] = new Vector3(bounds.min.x, bounds.min.y, bounds.min.z); // Bot left near
            sourcePoints[1] = new Vector3(bounds.max.x, bounds.min.y, bounds.min.z); // Bot right near
            sourcePoints[2] = new Vector3(bounds.min.x, bounds.max.y, bounds.min.z); // Top left near
            sourcePoints[3] = new Vector3(bounds.max.x, bounds.max.y, bounds.min.z); // Top right near
            sourcePoints[4] = new Vector3(bounds.min.x, bounds.min.y, bounds.max.z); // Bot left far
            sourcePoints[5] = new Vector3(bounds.max.x, bounds.min.y, bounds.max.z); // Bot right far
            sourcePoints[6] = new Vector3(bounds.min.x, bounds.max.y, bounds.max.z); // Top left far
            sourcePoints[7] = new Vector3(bounds.max.x, bounds.max.y, bounds.max.z); // Top right far

            // for (int s = 0; s < sourcePoints.Length; s++)
            // {
            //     sourcePoints[s] = new Vector3(sourcePoints[s].x / transform.lossyScale.x,
            //                                   sourcePoints[s].y / transform.lossyScale.y,
            //                                   sourcePoints[s].z / transform.lossyScale.z);
            // }
            boundSet = true;
            alternateBounds = GeometryUtility.CalculateBounds(sourcePoints, transform.localToWorldMatrix);

        }

        private void LowLatencyMeshUpdate()
        {
            // Only if we don't still have a copy-back operation running
            if (!copyingVoxelDataToClearList)
            {
                // Copy Transform to local variables
                localTransformPos = localTransform.position;
                localTransformRot = localTransform.rotation;
                localTransformScale = localTransform.lossyScale;

                // Stage 2

                // Update materials
                FetchMaterials();

                // Get texture flags
                if (texture_Maintex != null)
                {
                    hasMainTex = true;
                    wrapMode_MainTex = (int)texture_Maintex.wrapMode;
                }

                if (texture_Normal != null)
                {
                    hasNormalTex = true;
                    wrapMode_Normal = (int)texture_Normal.wrapMode;
                }

                if (texture_Emission != null)
                {
                    hasEmissionTex = true;
                    wrapMode_Emission = (int)texture_Emission.wrapMode;
                }


                // Stage 3

                // Calculate bounds

                // Voxel size scaling factor
                voxelSize = OctreeManager.Instance().nodeSize;
                //  voxelSize *= 2.0f;
                float factor = voxelSize;
                // Snap extents to global axis
                Vector3 min = new Vector3();
                Vector3 max = new Vector3();
                //  localMesh.RecalculateBounds();

                SetBounds();
                alternateBounds = GeometryUtility.CalculateBounds(sourcePoints, transform.localToWorldMatrix);

                // min.x = Mathf.Sign(alternateBounds.min.x) * Mathf.Ceil(Mathf.Abs(alternateBounds.min.x) / voxelSize) * voxelSize;
                // min.y = Mathf.Sign(alternateBounds.min.y) * Mathf.Ceil(Mathf.Abs(alternateBounds.min.y) / voxelSize) * voxelSize;
                // min.z = Mathf.Sign(alternateBounds.min.z) * Mathf.Ceil(Mathf.Abs(alternateBounds.min.z) / voxelSize) * voxelSize;
                // max.x = Mathf.Sign(alternateBounds.max.x) * Mathf.Ceil(Mathf.Abs(alternateBounds.max.x) / voxelSize) * voxelSize;
                // max.y = Mathf.Sign(alternateBounds.max.y) * Mathf.Ceil(Mathf.Abs(alternateBounds.max.y) / voxelSize) * voxelSize;
                // max.z = Mathf.Sign(alternateBounds.max.z) * Mathf.Ceil(Mathf.Abs(alternateBounds.max.z) / voxelSize) * voxelSize;

                min.x = Mathf.Floor(alternateBounds.min.x / factor) * factor;
                min.y = Mathf.Floor(alternateBounds.min.y / factor) * factor;
                min.z = Mathf.Floor(alternateBounds.min.z / factor) * factor;
                max.x = Mathf.Ceil(alternateBounds.max.x / factor) * factor;
                max.y = Mathf.Ceil(alternateBounds.max.y / factor) * factor;
                max.z = Mathf.Ceil(alternateBounds.max.z / factor) * factor;

                // Update bounds

                // Calculate some sizes
                Vector3 size3 = new Vector3(max.x - min.x, max.y - min.y, max.z - min.z);

                float size = Math.Max((size3.x), Mathf.Max((size3.y), (size3.z))) * 2;
                SetVoxelGridSizeAndBounds(min, max, size3, voxelSize);

                float scale = Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z));
                int numberVoxels = (int)((size) / (voxelSize));


                // If we have some verts
                if (localMesh.vertices.Length > 0)
                {
                    GPUVoxelData data = GPUVoxelizer.Voxelize(
                        OctreeManager.Instance().MeshEncoder_Compute_Voxlizer, // ComputeShader (Voxelizer.compute)
                        localMesh, // a target mesh
                        numberVoxels, // resolution
                        transformedBounds, // Render bounds
                        localTransform, // object transform
                        out voxelUnit // Voxel unit for debug draw
                    );

                    data.GetData(this);
                }
            }
            else
                localTransform.hasChanged = true;
        }

        public void ProcessInsertionFeedbackDataRealtimeCallback(Voxel_g[] voxelData)
        {
            if (initRequested || waitingForOctreeDispatcher || voxelizer == null) return;

            // If we have pre-existing voxels we remove from the tree
            if (voxels_clear != null)
                if (voxels_clear.Count > 0)
                    voxelizer.ClearVoxelColourListFromOctreeRealtime(voxels_clear, MeshIsStatic);

            if (voxelData.Length > 0)
            {
                // Maintex
                Texture MainTex = OctreeManager.MeshEncoder_DummySample_Texture;
                if (hasMainTex) MainTex = texture_Maintex;
                // Normal
                Texture Normal = OctreeManager.MeshEncoder_DummySample_Texture;
                if (hasNormalTex) Normal = texture_Normal;
                // Emission
                Texture Emission = OctreeManager.MeshEncoder_DummySample_Texture;
                if (hasEmissionTex) Emission = texture_Emission;

                voxelizer.InsertVoxelColourListIntoOctreeRealtime(voxelData, false, voxelImportance,
                                        hasMainTex, MainTex, wrapMode_MainTex, colour_Diffuse,
                                        hasNormalTex, Normal, wrapMode_Normal,
                                        isEmissionEnabled, factorEmission, hasEmissionTex, Emission, wrapMode_Emission, colour_Emission,
                                        hasMeshUVs, hasMeshNormals);

                // Copy the voxels to the clear list using a thread
                CopyVoxelRealtimeDataToVoxelListsTask(voxelData);
            }

            // Update friendly count
            storedVoxelCount = voxelData.Length;

            // Update cached values
            localTransformPosPrev = localTransformPos;
            localTransformScalePrev = localTransformScale;
            localTransformRotPrev = localTransformRot;
        }


        /// <summary>
        /// Receives async read-back of payload feedback
        /// </summary>
        /// <param name="insertionCompleted"></param>
        public void ProcessInsertionFeedbackDataCallback(bool insertionCompleted)
        {
            // We only want to advance the process if waiting for feedback.
            //  This allows for dynamic objects restarting the process at any time.
            if (threadStateSwitch == 5)
            {
                if (insertionCompleted)
                {
                    threadStateSwitch = 6;
                }
                else
                {
                    threadStateSwitch = 4; // Move to voxel insertion
                }
            }
        }


        /// <summary>
        /// Copies a voxel array to the clear list in a worker thread
        /// </summary>
        [NonSerialized]
        private bool copyingVoxelDataToClearList;
        private void CopyVoxelRealtimeDataToVoxelListsTask(Voxel_g[] voxelData)
        {
            // Lock
            copyingVoxelDataToClearList = true;

            // Launch this as a new task handled by the thread manager
            Task.Run(() =>
            {
                // Thread profiling support
                UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "MeshEncoder.CopyVoxelDataToClearListTask()");

                try
                {
                    lock (voxels_clear)
                    {
                        // We want an empty list
                        voxels_clear.Clear();

                        lock (voxels)
                        {
                            voxels.Clear();

                            // Copy voxels to clear array
                            Voxel_clear voxel_c = new Voxel_clear();
                            Voxel_t voxel_t = new Voxel_t();
                            foreach (Voxel_g voxel in voxelData)
                            {
                                // Add to clear list
                                voxel_c.position = voxel.position;
                                voxels_clear.Add(voxel_c);

                                // Add to voxel list
                                voxel_t.position = (SerializableVector3)voxel.position;
                                voxel_t.uv = (SerializableVector2)voxel.uv;
                                voxel_t.normal = (SerializableVector3)voxel.normal;
                                voxels.Add(voxel_t);
                            }
                        }
                    }

                    // Unlock
                    copyingVoxelDataToClearList = false;
                }
                catch (Exception ex)
                {
                    dispatcher.Enqueue(() => Debug.LogError("<Nigiri> [MeshEncoder] Error occurred processing real-time voxels into clear list" + Environment.NewLine + ex));
                }

                // De-register thread profiler
                UnityEngine.Profiling.Profiler.EndThreadProfiling();
            });
        }


        /// <summary>
        /// Voxelize using the CPU
        /// </summary>
        /// <param name="success"></param>
        private void WorkerThreadBuildVoxels(out bool success)
        {
            // Sanity check
            if (localVertices.Length == 0)
            {
                success = false;
                return;
            }


            // Initialise this
            transformedVertices = new Vector3[localVertices.Length];

            // Transform vertices from local to global (adjust position, rot and scale)
            transformedVertices[0] = ThreadSafeTransformPoint(localVertices[0]);
            Vector3 min = transformedVertices[0];
            Vector3 max = min;

            // // Iterate through all vertices
            // // except first one
            for (int i = 1; i < localVertices.Length; i++)
            {
                transformedVertices[i] = ThreadSafeTransformPoint(localVertices[i]);
                Vector3 V = transformedVertices[i];

                // Go through X,Y and Z of the Vector3
                for (int n = 0; n < 3; n++)
                {
                    max[n] = Mathf.Max(V[n], max[n]);
                    min[n] = Mathf.Min(V[n], min[n]);
                }
            }
            voxelSize = OctreeManager.Instance().nodeSize;
            //  voxelSize *= 2.0f;

            float factor = voxelSize;


            dispatcher.Enqueue(() => SetBounds());

            // // Snap extents to global axis
            min.x = Mathf.Floor(min.x / factor) * factor;
            min.y = Mathf.Floor(min.y / factor) * factor;
            min.z = Mathf.Floor(min.z / factor) * factor;
            max.x = Mathf.Ceil(max.x / factor) * factor;
            max.y = Mathf.Ceil(max.y / factor) * factor;
            max.z = Mathf.Ceil(max.z / factor) * factor;

            // Calculate some sizes
            Vector3 size = new Vector3(max.x - min.x, max.y - min.y, max.z - min.z);

            // // Set VoxelSize and Bounds on main thread
            SetVoxelGridSizeAndBounds(min, max, size, voxelSize, true);


            // Find longest axis of voxel grid
            voxelGridMaxLength = Math.Max(voxelGridSize.x, Math.Max(voxelGridSize.y, voxelGridSize.z));

            if (voxelGridMaxLength > 1024)
            {
                localUV = new Vector2[0];
                localTriangles = new int[0];
                localVertices = new Vector3[0];
                localNormals = new Vector3[0];

                dispatcher.Enqueue(() => Debug.Log("<Nigiri> Disabling encoder on " + debug_local_name + " due to object size > 1024"));
                dispatcher.Enqueue(() => enabled = false);

                success = false;
                return;
            }

            // Voxelize target mesh with CPU Voxelizer
            if (voxels != null)
            {
                lock (voxels) voxels.Clear();
            }

            // Early exit if task is cancelled, or worker token is nulled
            if (encodeWorkerToken != null)
            {
                if (encodeWorkerToken.IsCancellationRequested)
                {
                    success = false;
                    return;
                }
            }
            else
            {
                success = false;
                return;
            }
            //Matrix4x4 localMatrix = localTransform.localToWorldMatrix;
            CPUVoxelizer.Voxelize(localUV, localNormals, localTriangles, min, max, size, transformedVertices, voxelGridMaxLength, debug_local_name, out voxels, out voxelUnit);
            success = true;

            // Early exit if task is cancelled
            if (encodeWorkerToken.IsCancellationRequested)
            {
                success = false;
                return;
            }

            // Finally we copy the voxels into the clear array
            if (voxels.Count > 0)
            {
                // We want an empty list.
                lock (voxels_clear)
                {
                    voxels_clear.Clear();

                    // Do the copy
                    lock (voxels)
                    {
                        Voxel_clear voxel_c = new Voxel_clear();
                        foreach (Voxel_t voxel in voxels)
                        {
                            voxel_c.position = voxel.position;
                            voxels_clear.Add(voxel_c);
                        }
                    }
                }
            }
        }


        /// <summary>
        /// If we're in edit mode, we cache the voxel list to disk
        /// </summary>
        /// <returns></returns>
        private void MainThreadSaveVoxelsToCache()
        {
            // Handle mass destruction
            if (this == null) return;


#if UNITY_EDITOR
            bool sceneDirty = false;
#endif
            // Assign key if NULL
            bool updateUUID = false;
            if (string.IsNullOrEmpty(DataCacheTargetKey))
            {
                updateUUID = true;
                DataCacheTargetKeyExists = true;
                DataCacheTargetKey = ObjectId.NewObjectId() + "-" + name;
#if UNITY_EDITOR
                sceneDirty = true;
#endif
            }
            else if (!DataCacheTargetKeyExists)
            {
                DataCacheTargetKeyExists = true;
#if UNITY_EDITOR
                sceneDirty = true;
#endif
            }


#if UNITY_EDITOR
            if (sceneDirty)
            {
                // Mark scene as dirty
                EditorUtility.SetDirty(this);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            }
#endif

            // Save
            OctreeManager.SaveVoxelsToDatastore(DataCacheTargetKey, DataSaving, updateUUID);

            // Cleanup when we're done
            DataSaving = null;
        }

        // Copy updated transforms using main thread
        private void MainThreadUpdateTransforms()
        {
            // Quick sanity check
            if (localTransform != null && localMesh != null && localRenderer != null)
            {
                // Update materials
                FetchMaterials();

                // Disable the update flags
                threadTransformHasChanged = false;
                localTransform.hasChanged = false;

                // Copy Transform to local variables
                localTransformPos = localTransform.position;
                localTransformRot = localTransform.rotation;
                localTransformScale = localTransform.lossyScale;

                bool topologyGood = true;
                try
                {
                    // Copy to local variables
                    localVertices = localMesh.vertices;
                    localTriangles = localMesh.triangles;
                    localUV = localMesh.uv;
                    localNormals = localMesh.normals;
                }
                catch
                {
                    topologyGood = false;
                }

                if (!topologyGood)
                {
                    enabled = false;
                    return;
                }

                // Update state switch
                threadStateSwitch = 1;
            }
        }


        /// <summary>
        /// Disables the script, but only if we're in play mode
        /// </summary>
        /// <returns></returns>
        private IEnumerator MainThreadShutdownIfPlay()
        {
            /*if (MeshIsStatic) // Don't need this if we're static
            {
                lock (voxels) voxels.Clear();
            }*/

            ShutdownWorker();
            ThreadManager.Instance().AddMeshEncoderShutdownQueue(this);

            yield return null;
        }

        public void ShutdownCallback()
        {
            // Kill the worker
            ShutdownWorker();

            // De-register update loop
            if (areCallbacksRegistered)
            {
                areCallbacksRegistered = false;
                OctreeManager.DeregisterForUpdateCallbacks(this);
            }
        }


        /// <summary>
        /// Copies all the texture wrap-modes to local variables
        /// </summary>
        /// <returns></returns>
        private void MainThreadGetTextureflags()
        {
            if (texture_Maintex == null) hasMainTex = false;
            else
            {
                hasMainTex = true;
                wrapMode_MainTex = (int)texture_Maintex.wrapMode;
            }

            if (texture_Normal == null) hasNormalTex = false;
            else
            {
                hasNormalTex = true;
                wrapMode_Normal = (int)texture_Normal.wrapMode;
            }

            if (texture_Emission == null) hasEmissionTex = false;
            else
            {
                hasEmissionTex = true;
                wrapMode_Emission = (int)texture_Emission.wrapMode;
            }
        }


        /// <summary>
        /// If read-back timeout occurs, we handle it
        /// </summary>
        private void MainthreadHandleReadbackTimeout()
        {
            voxelizer.ReadbackTimeoutHandler(this);
        }


        /// <summary>
        /// If after a read-back timeout, we determine an error occurred, we back insertion prep state
        /// </summary>
        public void MainthreadHandleReadbackTimeoutFailedCallback()
        {
            threadStateSwitch = 4; // Move to voxel insertion
        }


        /// <summary>
        /// If after a read-back timeout, we determine the request is unfinished, we reset the timeout counter
        /// </summary>
        public void MainthreadResetStallCounterCallback()
        {
            workerInsertionStallCounter = 0;
        }


        /// <summary>
        /// Thread-safe reimplementation of transform.Transformpoint()
        /// Single point version
        /// </summary>
        /// <param name="safeVertice"></param>
        /// <returns></returns>
        private Vector3 ThreadSafeTransformPoint(Vector3 safeVertice)
        {
            // Perform a transform.TransformPoint()
            return localTransformRot * Vector3.Scale(safeVertice, localTransformScale) + localTransformPos;
        }


        // This is called per frame when enabled from the Octree Manager.
        //  This extra abstraction reduces the overhead of many Update() calls.
        public void ManagedUpdate()
        {
            // Skip this if the octree is missing.
            if (waitingForOctreeDispatcher) return;


            if (!MeshIsStatic) // If dynamic check for update
            {
                switch (UpdateStyle)
                {
                    // Trigger update based on schema
                    case UpdateStyleModes.LowCost:
                        threadTransformHasChanged = localTransform.hasChanged;
                        break;
                    case UpdateStyleModes.ExpensiveRealtime:
                        if (localTransform.hasChanged)
                        {
                            LowLatencyMeshUpdate();
                            localTransform.hasChanged = false;
                        }
                        break;
                    default:
                        break;
                }
            }
        }


        /// <summary>
        /// Update loop that only runs in edit mode
        /// </summary>
#pragma warning disable IDE0051 // Remove unused private members
        public void ManagedEditorUpdate()
        {
            // Handle toggling of the static flag
            if (MeshIsStatic != MeshIsStatic_Cache || UpdateStyle != UpdateStyle_Cache)
            {
                MeshIsStatic_Cache = MeshIsStatic;
                UpdateStyle_Cache = UpdateStyle;

                ManagerCallbackRestartEncoding(true);
            }

            // Debug mesh view
            if (visualiseVoxelMesh) EnableDebug();
            else DisableDebug();
        }
#pragma warning restore IDE0051 // Remove unused private members


        /// <summary>
        /// Required OctreeManager callback
        /// </summary>
        public void ManagerCallbackUpdateSVORefence()
        {
            // Dummy function. Nothing to update here.
        }


        public void ManagerCallbackRestartEncoding(bool rebake)
        {
            initRequested = false;

            // Kill the worker
            ShutdownWorker();

            // If we have pre-existing voxels we remove from the tree
            if (voxels_clear != null)
            {
                lock (voxels_clear)
                {
                    if (voxels_clear.Count > 0)
                    {
                        if (MeshIsStatic || UpdateStyle == UpdateStyleModes.LowCost)
                            voxelizer.ClearVoxelColourListFromOctree(voxels_clear, MeshIsStatic);
                        else
                            voxelizer.ClearVoxelColourListFromOctreeRealtime(voxels_clear, MeshIsStatic);
                    }
                }
            }


            // If we need to re-bake
            if (rebake)
            {
                bakedAndReadyToBuild = false;
                DataCacheTargetKeyExists = false;
                firstInsertion = true;

                // Remove target key from data-store
                if (!string.IsNullOrEmpty(DataCacheTargetKey)) OctreeManager.SelectDatastoreDictionaryRemove(DataCacheTargetKey);
            }

            // Explicitly clear some stuff
            if (voxels != null) lock (voxels) voxels.Clear();
            voxels_clear?.Clear();
            DataLoading = null;
            DataSaving = null;

            initRequested = false;
            areCallbacksRegistered = false;
            initTaskCancellationTokenSource?.Cancel();

            friendlyStatusBake = 10;
            friendlyStatusUpload = 8;

            OnEnable();
        }


        /// <summary>
        /// Callback for voxelization shader to signal it's done it's job
        /// </summary>
        public void FlagVoxelsClearedCallback()
        {
            waitingForVoxelClearCallback = false;
        }
        Material _debugMaterial;

        void EnableDebug()
        {
            if (!_debugMaterial) _debugMaterial = new Material(Shader.Find("VertexVoxel"));
            if ((!DebugChildEnabled) && voxels.Count != 0)
            {
                // Instantiate
                if (DebugChildGameObject == null)
                {
                    DebugChildGameObject = new GameObject
                    {
                        // We don't want to persist this
                        hideFlags = HideFlags.HideAndDontSave,

                        // Clear name
                        name = "VoxelMeshVis - " + localTransform.name
                    };

                    // Parent
                    DebugChildGameObject.transform.parent = localTransform;

                    // Transform
                    DebugChildGameObject.transform.localPosition = Vector3.zero;

                    // Mesh
                    DebugMeshFilter = DebugChildGameObject.AddComponent<MeshFilter>();
                }

                // build voxel cubes integrated mesh
                lock (voxels) DebugMeshFilter.sharedMesh = VoxelMesh.Build(voxels, voxelUnit);

                // Do this last to avoid race conditioning
                DebugChildEnabled = true;
            }
        }


        /// <summary>
        /// Removes voxels from octree and shuts-down the component
        /// </summary>
        private void ClearVoxels()
        {
            if (voxels_clear != null && OctreeManager.Exists())
            {
                lock (voxels_clear)
                {
                    if (voxels_clear.Count > 0) // If dynamic check for update
                    {
                        switch (UpdateStyle)
                        {
                            // Trigger update based on schema
                            case UpdateStyleModes.LowCost:
                                voxelizer.ClearVoxelColourListFromOctree(voxels_clear, MeshIsStatic);
                                break;
                            case UpdateStyleModes.ExpensiveRealtime:
                                voxelizer.ClearVoxelColourListFromOctreeRealtime(voxels_clear, MeshIsStatic);
                                break;
                        }
                    }
                }
            }
        }


        /// <summary>
        /// Shutdown the worker thread
        /// </summary>
        public void ShutdownWorker()
        {
            // Set these
            threadPaused = false;
            threadRunning = false;
            threadStateSwitch = 0;
            awaitingWorkerDelayedDisable = true;

            // Clear these
            localMaterials?.Clear();
            texture_Maintex = null;
            texture_Normal = null;
            texture_Emission = null;

            // We want to release this to prevent memory leaks
            if (voxelizer != null) dispatcher.Enqueue(() => voxelizer.Dispose());

            if (encodeWorkerToken != null)
            {
                // This gives time for worker to gracefully exit before a new one is created elsewhere.
                //  The wait is performed in a task to not block the main thread while waiting
                Task.Run(async () =>
                {
                    // Thread profiling support
                    UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "MeshEncoder.ShutdownWorker()");

                    try
                    {
                        // Kill the task
                        Task task = ThreadManager.GetTaskforToken(encodeWorkerToken);
                        if (ThreadManager.Exists()) ThreadManager.Instance().EndTask(encodeWorkerToken);

                        // Waits for task to finish
                        int antiDeadlockCounter = 0;
                        if (task != null)
                        {
                            while (task.Status != TaskStatus.RanToCompletion)
                            {
                                await Task.Delay(1);

                                // Anti-deadlock function
                                ++antiDeadlockCounter;
                                if (antiDeadlockCounter > 5000) break;
                                if (shuttingDown) break;
                            }
                        }

                        awaitingWorkerDelayedDisable = false;
                    }
                    catch (Exception ex)
                    {
                        dispatcher.Enqueue(() => Debug.LogError("<Nigiri> [MeshEncoder] Error occurred during worker shutdown" + Environment.NewLine + ex));
                    }

                    // De-register thread profiler
                    UnityEngine.Profiling.Profiler.EndThreadProfiling();
                });
            }
        }


        private void DisableDebug()
        {
            if (DebugChildEnabled)
            {
                DebugChildEnabled = false;

                Nigiri.Helpers.DestroyGameObject(ref DebugChildGameObject);
            }
        }
        Color selectedGridColor, selectedOutlineColor;
        // Color unselectedGridColor, unselectedOutlineColor;

        void DrawVoxelGrid()
        {

            if (visualiseVoxelMesh && DebugChildEnabled)
            {
                // Gizmos.color = Color.Lerp(Color.gray, Color.black, 0.75f);
                // Gizmos.DrawMesh(DebugMeshFilter.sharedMesh, Vector3.zero, Quaternion.identity, Vector3.one);
                Graphics.DrawMesh(DebugMeshFilter.sharedMesh, Vector3.zero, Quaternion.identity, _debugMaterial, 0);
            }

            if (visualiseVoxelGrid)
            {
                Gizmos.color = selectedGridColor;
                for (int x = 1; x < voxelGridSize.x + 1; x++)
                {
                    for (int y = 1; y < voxelGridSize.y + 1; y++)
                    {
                        for (int z = 1; z < voxelGridSize.z + 1; z++)
                        {
                            Vector3 voxelCenter = transformedBounds.min - (halfVoxelSize * 2.0f);

                            voxelCenter.x += (voxelSize * x);
                            voxelCenter.y += (voxelSize * y);
                            voxelCenter.z += (voxelSize * z);

                            Gizmos.DrawWireCube(voxelCenter, new Vector3(voxelSize, voxelSize, voxelSize));
                        }
                    }
                }

                Gizmos.color = selectedOutlineColor;
                Gizmos.DrawWireCube((transformedBounds.center), transformedBounds.size);
            }

        }
        private void OnDrawGizmosSelected()
        {
            selectedGridColor = Color.yellow;
            selectedOutlineColor = Color.green;
            DrawVoxelGrid();

        }

        private void OnDrawGizmos()
        {
            selectedGridColor = Color.Lerp(Color.yellow, Color.black, 0.75f);
            selectedOutlineColor = Color.Lerp(Color.green, Color.black, 0.75f);

            DrawVoxelGrid();

        }
    }
}