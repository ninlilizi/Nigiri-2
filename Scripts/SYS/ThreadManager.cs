/// <summary>
/// NKLI     : Nigiri - Thread Manager
/// Copywrite: Abigail Sara Hocking of Newbury, 2020.
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

using static System.Linq.Enumerable;

#if UNITY_EDITOR
using Unity.Plastic.Antlr3.Runtime.Debug;
using UnityEditor;
#endif

namespace NKLI.Nigiri.SYS
{
    [ExecuteAlways]
    public class ThreadManager : MonoBehaviour
    {
#pragma warning disable UNT0013 // Remove invalid SerializeField attribute
        // Task scheduler
        [NonSerialized] private LimitedConcurrencyLevelTaskScheduler schedular;

        // Task factory
        [NonSerialized] private TaskFactory factory;
        [NonSerialized] CancellationToken factoryToken;

        // Stored Tokens and Tasks
        [NonSerialized] private ConcurrentDictionary<CancellationTokenSource, Task> tokenTaskRef;

        // For throttling the mesh encoder startups across many frames.
        [NonSerialized] private Queue<Nigiri_MeshEncoder> meshEncoderThrottledInitQueue;
        [NonSerialized] private readonly ConcurrentDictionary<Nigiri_MeshEncoder, Vector3> meshEncoderPositionRef = new ConcurrentDictionary<Nigiri_MeshEncoder, Vector3>();
        [NonSerialized] private ConcurrentQueue<Nigiri_MeshEncoder> meshEncoderManagedShutdownQueue;
        [NonSerialized] private Dictionary<Nigiri_MeshEncoder, float> meshEncoderDistanceRef;
        [NonSerialized] CancellationTokenSource meshEncoderInitQueueWorkerToken;
        [SerializeField] public int meshEncoderInitQueueLength;
        [NonSerialized] private bool meshEncoderInitQueueDirty;
        [NonSerialized] private Vector3 cameraPosition;
        [NonSerialized] GameObject cameraGameObject;
        [NonSerialized] Camera cameraComponent;

        // Statistic
        [SerializeField] public int encoderWorkersProcessing;
        [SerializeField] public int encoderWorkersQueued;
        [SerializeField] public int activeVoxelBakes;
        [SerializeField] public int activeTasks;
        [NonSerialized] private static bool isBusyLocal = true; // Global busy status indicator


        // Auto-performance scaling
        [NonSerialized] private Stopwatch updateQueueTimer;
        [NonSerialized] private float targetFrameTime;
        [NonSerialized] private int smoothedAverageCount;
        [NonSerialized] private float smoothedExecutionTime;
        [NonSerialized] private readonly int smoothedAverageLength = 32;
        public static float allowedExecutionTime;
        public int targetFrameFrate = 120;

        // Unsure if still required
        [NonSerialized] private bool shuttingDown;

        // Limits editor frames queued to one per frame executed
        [NonSerialized] private bool editorFrameQueuedThisFrame;

        // Thread profiler
        [NonSerialized] private UnityEngine.Profiling.CustomSampler ProfilerSamplerDispatcher;
        [NonSerialized] private UnityEngine.Profiling.CustomSampler ProfilerSamplerEncoderInitQueue;
        [NonSerialized] private UnityEngine.Profiling.CustomSampler ProfilerSamplerEncoderShutdownQueue;
#pragma warning restore UNT0013 // Remove invalid SerializeField attribute

        /// <summary>
        /// Invokes co-operative task creation.
        /// NOTE: Worker loops must co-operatively await using this
        /// to sleep the task 'await Task.Delay(threadPollTime, cancellationToken);'
        /// </summary>
        /// <param name="task"></param>
        /// <param name="position"></param>
        /// <returns></returns>
        public CancellationTokenSource NewTask(Action task, Vector3 position)
        {
            // New cancellation token
            CancellationTokenSource newToken = new CancellationTokenSource();

            if (!shuttingDown)
            {
                // Start task
                Task newTask = factory.StartNew(task, newToken.Token);

                // Add task position to the scheduler
                schedular.AddTaskPostion(newTask, position);

                // Cache this for later
                try
                {
                    tokenTaskRef.TryAdd(newToken, newTask);

                    // return token to calling function
                    return newToken;
                }
                catch
                {
                    return null;
                }
            }

            return null;
        }


        /// <summary>
        /// Creates the factory object and resets the stats if required
        /// </summary>
        private void Initialise()
        {
            // If factory doesn't exist we need to initialize the controller
            if (factory == null)
            {
                // Initialise scheduler if required
                if (schedular == null)
                {
                    int coreCount = SystemInfo.processorCount;
                    coreCount -= Math.Max(coreCount / 4, 2);
                    schedular = new LimitedConcurrencyLevelTaskScheduler(coreCount);
                    //Debug.Log("<Nigiri> [ThreadManager] Auto-configured to use maximum of " + coreCount + " cores");
                }

                // Create a factory
                factory = new TaskFactory(factoryToken, TaskCreationOptions.LongRunning, TaskContinuationOptions.LongRunning, schedular);

                // Instantiate the token task reference
                tokenTaskRef = new ConcurrentDictionary<CancellationTokenSource, Task>();

                // Statistic
                ZeroLoadCounters();
            }
        }


        [NonSerialized] private int GC_Avoidance_AntiDeadlockEndTask;
        [NonSerialized] private readonly ConcurrentQueue<CancellationTokenSource> endTaskRemovalQueue = new ConcurrentQueue<CancellationTokenSource>();
        /// <summary>
        /// Invokes co-operative tasks cancellation.
        /// NOTE: Worker loops must co-operative exit by using this within their
        /// function loop - 'while (!cancellationToken.IsCancellationRequested)'
        /// </summary>
        /// <param name="token"></param>
        public void EndTask(CancellationTokenSource token)
        {
            // Ask task to self-terminate
            if (token != null)
            {
                token.Cancel();

                // Queue this here for dequeue in the thread to assure correct token passed
                GC_Avoidance_AntiDeadlockEndTask = 0;
                EndTask_Enqueue_Retry:
                try
                {
                    endTaskRemovalQueue.Enqueue(token);
                }
                catch (ArgumentException)
                {
                    if (GC_Avoidance_AntiDeadlockEndTask < 100) // Anti-deadlock clause
                    {
                        ++GC_Avoidance_AntiDeadlockEndTask;
                        goto EndTask_Enqueue_Retry;
                    }
                }

                if (!shuttingDown)
                {
                    Task.Run(() =>
                    {
                        // Thread profiling support
                        UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "ThreadManager.EndTask()");

                        if (endTaskRemovalQueue.TryDequeue(out CancellationTokenSource localToken))
                        {
                            // Check it exists
                            if (localToken != null)
                            {
                                // Attempt to retrieve the task for the token from the ref dictionary
                                if (tokenTaskRef.TryGetValue(token, out Task localTask))
                                {
                                    // Remove from the scheduler position reference
                                    schedular.RemoveTaskPosition(localTask);
                                }

                                // Ensure this is removed from list
                                tokenTaskRef.TryRemove(localToken, out _);
                            }
                        }

                        // De-register thread profiler
                        UnityEngine.Profiling.Profiler.EndThreadProfiling();
                    });
                }
            }
        }


        private static ThreadManager _instance;

        public static bool Exists()
        {
            return _instance != null;
        }


        public static ThreadManager Instance()
        {
            if (!Exists())
            {
                return null;
            }
            return _instance;
        }


        /// <summary>
        /// Ensure this stays enabled
        /// </summary>
        private void Awake()
        {
            // Ensure this is enabled
            enabled = true;
        }


        /// <summary>
        /// Awake doesn't fire till too late in edit mode, so use OnEnable()
        /// </summary>
        private void OnEnable()
        {
            if (_instance == null)
            {
                _instance = this;
            }

            // Anti-deadlock
            shuttingDown = false;

#if UNITY_EDITOR
            // Avoids the closing threads dialogue for not closing if terminates too soon
            if (Application.isEditor)
            {
                EditorUtility.ClearProgressBar();
            }
#endif

            // Explicitly zero these.
            ZeroLoadCounters();

            // Initialize the LCTS thread pool
            Initialise();

            // Instantiate stopwatches
            updateQueueTimer = new Stopwatch();

            // Ensure this runs continuously in edit mode
#if UNITY_EDITOR
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.QueuePlayerLoopUpdate();
#endif
            meshEncoderManagedShutdownQueue = new ConcurrentQueue<Nigiri_MeshEncoder>();
            meshEncoderThrottledInitQueue = new Queue<Nigiri_MeshEncoder>();

            meshEncoderDistanceRef = new Dictionary<Nigiri_MeshEncoder, float>();

            // Setup worker for init queue sorting
            cameraGameObject = GameObject.FindGameObjectWithTag("MainCamera");
            cameraComponent = cameraGameObject.GetComponent<Camera>();
            cameraPosition = cameraComponent.transform.position;
            schedular.TargetPosition = cameraPosition;
            MeshEncoderThrottleInitSorterWorker();

            // Clear locks
            meshEncoderInitQueueDirty = false; // Clear  this to avoid deadlock on re-compile

#if UNITY_2020_1_OR_NEWER
            ProfilerSamplerDispatcher = UnityEngine.Profiling.CustomSampler.Create("Main-thread dispatch", true);
            ProfilerSamplerEncoderInitQueue = UnityEngine.Profiling.CustomSampler.Create("MeshEncoder Init queue", true);
            ProfilerSamplerEncoderShutdownQueue = UnityEngine.Profiling.CustomSampler.Create("MeshEncoder Shutdown queue", true);
#else
            ProfilerSamplerDispatcher = UnityEngine.Profiling.CustomSampler.Create("Main-thread dispatch");
            ProfilerSamplerEncoderInitQueue = UnityEngine.Profiling.CustomSampler.Create("MeshEncoder Init queue");
            ProfilerSamplerEncoderShutdownQueue = UnityEngine.Profiling.CustomSampler.Create("MeshEncoder Shutdown queue");
#endif
        }


        /// <summary>
        /// Runs on disable
        /// </summary>
        private void OnDisable()
        {
            // Anti-deadlock
            shuttingDown = true;

#if UNITY_EDITOR
            EditorApplication.update -= OnEditorUpdate;
#endif

            // Kill thread
            if (meshEncoderInitQueueWorkerToken != null) meshEncoderInitQueueWorkerToken.Cancel();

            // Clear locks
            meshEncoderInitQueueDirty = false; // Clear  this to avoid deadlock on re-compile

            // Clear these
            if (meshEncoderThrottledInitQueue != null) lock (meshEncoderThrottledInitQueue) meshEncoderThrottledInitQueue.Clear();
            if (meshEncoderDistanceRef != null) lock (meshEncoderDistanceRef) meshEncoderDistanceRef.Clear();
            if (meshEncoderPositionRef != null) lock (meshEncoderPositionRef) meshEncoderPositionRef.Clear();

            // End all tasks
            EndAllTasks();
        }


        /// <summary>
        /// Forces Update() loop to run continuously in edit mode
        /// </summary>
#if UNITY_EDITOR
        private void OnEditorUpdate()
        {
            if (editorFrameQueuedThisFrame)
            {
                editorFrameQueuedThisFrame = false;
                EditorApplication.QueuePlayerLoopUpdate();
            }
            else
                Update();
        }
#endif


        public void QueueEditorFrame()
        {
            editorFrameQueuedThisFrame = true;
        }


        //private bool tokenTaskRefLock = false;
        private void OnDestroy()
        {
            _instance = null;

            // Anti-deadlock
            shuttingDown = true;
        }


        /// <summary>
        /// Ends all tasks
        /// </summary>
        public void EndAllTasks()
        {
            // Ask all the tasks nicely to end themselves
            if (tokenTaskRef != null)
            {
                int updateProgressCounter = 0;
                float currentIteration = 0;
                float totalIterations = tokenTaskRef.Count;

                lock (tokenTaskRef)
                {
                    foreach (var token in tokenTaskRef)
                    {
#if UNITY_EDITOR
                        if (Application.isEditor && !Application.isPlaying)
                        {
                            if (updateProgressCounter > 24)
                            {
                                EditorUtility.DisplayProgressBar("Nigiri", "Shutting down threads", currentIteration / totalIterations);
                                updateProgressCounter = 0;
                            }
                            updateProgressCounter++;
                            currentIteration++;
                        }
#endif

                        // Cancel any tasks not already explicitly cleaned up by their owners
                        try
                        {
                            token.Key?.Cancel();
                        }
                        catch { }
                    }
                }
#if UNITY_EDITOR
                if (Application.isEditor)
                {
                    EditorUtility.ClearProgressBar();
                }
#endif

                // Clear the reference cache
                tokenTaskRef.Clear();
                ZeroLoadCounters();
            }

            meshEncoderInitQueueWorkerRunning = false;
        }


        /// <summary>
        /// Static function to return the task for the given token
        /// </summary>
        /// <param name="token"></param>
        /// <returns></returns>
        public static Task GetTaskforToken(CancellationTokenSource token)
        {
            return ThreadManager._instance.IGetTaskforToken(token);
        }


        /// <summary>
        /// Internal function to return task for the given token
        /// </summary>
        /// <param name="token"></param>
        /// <returns></returns>
        public Task IGetTaskforToken(CancellationTokenSource token)
        {
            if (token != null)
            {
                tokenTaskRef.TryGetValue(token, out Task task);
                return task;
            }
            else
            {
                return null;
            }
        }


#region MeshEncoder throttled functions


        /// <summary>
        /// Returns true while building octree or voxels
        /// </summary>
        public static bool IsBusy()
        {
            return isBusyLocal;
        }

        /// <summary>
        /// Adds a MeshEncoder to the init queue
        /// </summary>
        /// <param name="encoder"></param>
        /// <param name="position"></param>
        public void AddMeshEncoderThrottleInitQueue(Nigiri_MeshEncoder encoder, Vector3 position)
        {
            // Adds to positional dictionary
            if (meshEncoderPositionRef.TryAdd(encoder, position)) // Returns false if key already exist, we can ignore that
            {
                // Mark dirty
                meshEncoderInitQueueDirty = true;
#if UNITY_EDITOR
                editorFrameQueuedThisFrame = true;
#endif
            }

        }


        /// <summary>
        /// Worker thread responsible for sorting the init queue into distance from camera
        /// </summary>
        [NonSerialized] private bool meshEncoderInitQueueWorkerRunning;
        private void MeshEncoderThrottleInitSorterWorker()
        {
            meshEncoderInitQueueWorkerToken = new CancellationTokenSource();
            Task.Run(async () =>
            {
                // Thread profiling support
                UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "ThreadManager MeshEncoder init sorter");

                while (!meshEncoderInitQueueWorkerToken.IsCancellationRequested)
                {
                    // Anti-deadlock
                    if (shuttingDown)
                    {
                        meshEncoderInitQueueDirty = false;
                        break;
                    }

                    try
                    {
                        // Don't want this to spin
                        await Task.Delay(5);

                        if (meshEncoderInitQueueDirty)
                        {
                            // Clear queue first, because reasons, important ones
                            meshEncoderThrottledInitQueue.Clear();

                            // Ensure any main-thread execution has finished
                            //await Task.Delay(Math.Min(Mathf.CeilToInt(smoothedExecutionTime), 1000));


                            // Calculate distances
                            lock (meshEncoderPositionRef)
                            {
                                foreach (KeyValuePair<Nigiri_MeshEncoder, Vector3> row in meshEncoderPositionRef)
                                {
                                    meshEncoderDistanceRef.Add(row.Key, Vector3.Distance(row.Value, cameraPosition));

                                    if (meshEncoderInitQueueWorkerToken.IsCancellationRequested || shuttingDown)
                                    {
                                        meshEncoderInitQueueDirty = false;
                                        break;
                                    }
                                }
                            }

                            // Sorts dictionary into queue
                            foreach (KeyValuePair<Nigiri_MeshEncoder, float> row in meshEncoderDistanceRef.OrderBy(key => key.Value))
                            {
                                meshEncoderThrottledInitQueue.Enqueue(row.Key);

                                if (meshEncoderInitQueueWorkerToken.IsCancellationRequested || shuttingDown)
                                {
                                    meshEncoderInitQueueDirty = false;
                                    break;
                                }
                            }

                            // Clear as we're done with it
                            meshEncoderDistanceRef.Clear();

                            // Toggle off lock
                            meshEncoderInitQueueDirty = false;

                            // Sort the encoder worker tasks
                            //schedular.SortTasks(cameraPosition);
                        }
                    }
                    catch (Exception ex)
                    {
                        meshEncoderInitQueueDirty = false;
                        Enqueue(() => Debug.LogError("<Nigiri> [ThreadManager] Error occurred in init sorting thread" + Environment.NewLine + ex));
                    }
                }

                // Toggle off locks
                meshEncoderInitQueueDirty = false;

                // De-register thread profiler
                UnityEngine.Profiling.Profiler.EndThreadProfiling();
            }, meshEncoderInitQueueWorkerToken.Token);

            meshEncoderInitQueueWorkerRunning = true;
        }


        /// <summary>
        /// Adds a MeshEncoder to the shutdown queue
        /// </summary>
        /// <param name="encoder"></param>
        public void AddMeshEncoderShutdownQueue(Nigiri_MeshEncoder encoder)
        {
            meshEncoderManagedShutdownQueue.Enqueue(encoder);
        }


        public void ResetInitQueue()
        {
            // Clear these
            if (meshEncoderThrottledInitQueue != null) meshEncoderThrottledInitQueue.Clear();
            if (meshEncoderDistanceRef != null) meshEncoderDistanceRef.Clear();
            if (meshEncoderPositionRef != null) meshEncoderPositionRef.Clear();
        }

#endregion


#region Main thread dispatch
        /// --- Main Thread Dispatch
        ///

        private static readonly Queue<Action> _executionQueue = new Queue<Action>();
        private static readonly Queue<Action> _executionPriorityQueue = new Queue<Action>();


        /// <summary>
        /// Processes queues, throttles to use a maximum of 2ms CPU time per frame
        /// </summary>
        [NonSerialized] private Nigiri_MeshEncoder GC_Avoidance_Update_meshEncoder;
        [NonSerialized] private int GC_Avoidance_Update_maxPerFrame;
        [NonSerialized] private int GC_Avoidance_Update_RemovelQueueDeadlockCounter;
        [NonSerialized] private float GC_Avoidance_Update_QueueExecutionTime;
        [NonSerialized] private readonly Queue<Nigiri_MeshEncoder> queueEncoderRemovalQueue = new Queue<Nigiri_MeshEncoder>();
        public void Update()
        {
            // Start timer
            updateQueueTimer.Start();


            // Calculate allowed runtime based on previous frame-time
#if UNITY_EDITOR
            if (Application.isPlaying)
            {
                targetFrameTime = targetFrameTime = 1000.0f / Mathf.Max(targetFrameFrate, 20.0f);
                allowedExecutionTime = Mathf.Max(targetFrameTime - (Time.deltaTime * 1000.0f), 1.0f);
            }
            else
            {
                targetFrameTime = 1000.0f / 30.0f; // Half rate in edit mode, accelerates builds
                allowedExecutionTime = Mathf.Max(targetFrameTime - (Time.deltaTime * 1000.0f), 4.0f);
            }
#else
            targetFrameTime = 1000.0f / Mathf.Max((float)targetFrameFrate, 10.0f);
            allowedExecutionTime = Mathf.Max(targetFrameTime - (Time.deltaTime * 1000.0f), 1.0f);
#endif

            // Calculate moving average value for actual allowed execution time this frame
            ++smoothedAverageCount;
            if (smoothedAverageCount > smoothedAverageLength)
            {
                smoothedExecutionTime += (allowedExecutionTime - smoothedExecutionTime) / (smoothedAverageLength + 1);
            }
            else
            {
                smoothedExecutionTime += allowedExecutionTime;
                if (smoothedAverageCount == smoothedAverageLength)
                {
                    smoothedExecutionTime /= smoothedAverageCount;
                }
            }


            // Execute main thread dispatcher queue
            ProfilerSamplerDispatcher.Begin();
            lock (_executionPriorityQueue) // Priority dispatch queue
            {
                for (int i = 0; i < _executionPriorityQueue.Count; ++i)
                {
                    try { _executionPriorityQueue.Dequeue().Invoke(); }
                    catch { }
                }
            }
            lock (_executionQueue) // Throttled dispatch queue
            {
                for (int i = 0; i < _executionQueue.Count; ++i)
                {
                    // Throttle
                    if (updateQueueTimer.ElapsedMilliseconds >= smoothedExecutionTime) break;

                    try { _executionQueue.Dequeue().Invoke(); }
                    catch { }
                }
            }
            ProfilerSamplerDispatcher.End();


            // Only run if the queue is clean
            ProfilerSamplerEncoderInitQueue.Begin();
            if (!meshEncoderInitQueueDirty)
            {
                // Execute throttled init queue
                if (meshEncoderManagedShutdownQueue.Count > 0) GC_Avoidance_Update_QueueExecutionTime = smoothedExecutionTime * 0.75f;
                else GC_Avoidance_Update_QueueExecutionTime = smoothedExecutionTime;

                lock (meshEncoderThrottledInitQueue)
                {
#if UNITY_EDITOR
                    if (Application.isPlaying) GC_Avoidance_Update_maxPerFrame = 25;
                    else GC_Avoidance_Update_maxPerFrame = 100;

                    for (int i = 0; i < Math.Min(meshEncoderThrottledInitQueue.Count, GC_Avoidance_Update_maxPerFrame); ++i) // Use For not While, While generates garbage
#else
                    for (int i = 0; i < Math.Min(meshEncoderThrottledInitQueue.Count, 25); ++i) // Use For not While, While generates garbage
#endif
                    {
                        // Throttle
                        if (updateQueueTimer.ElapsedMilliseconds >= GC_Avoidance_Update_QueueExecutionTime || meshEncoderInitQueueDirty) break;

                        // Pop queue
                        GC_Avoidance_Update_meshEncoder = meshEncoderThrottledInitQueue.Dequeue();

                        if (GC_Avoidance_Update_meshEncoder != null)
                        {
                            // We queue and dequeue in the thread to assure value not overwritten by next iteration
                            GC_Avoidance_Update_RemovelQueueDeadlockCounter = 0;
                            queueEncoderRemovalQueue_Update:
                            try
                            {
                                queueEncoderRemovalQueue.Enqueue(GC_Avoidance_Update_meshEncoder);
                            }
                            catch (ArgumentException) // We re-try if the queue produces a length mismatch related exception
                            {
                                ++GC_Avoidance_Update_RemovelQueueDeadlockCounter;
                                if (GC_Avoidance_Update_RemovelQueueDeadlockCounter < 10)
                                {
                                    goto queueEncoderRemovalQueue_Update;
                                }
                            }

                            // Remove from dictionary, potentially long-running operation, so assign to task
                            Task.Run(async () =>
                            {
                                // Thread profiling support
                                UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "ThreadManager.Update()");

                                // Cache from queue
                                Nigiri_MeshEncoder encoder = queueEncoderRemovalQueue.Dequeue();

                                if (encoder != null)
                                {
                                    int antiDeadlockCounter = 0;
                                    System.Random rnd = new System.Random();
                                    while (!meshEncoderPositionRef.TryRemove(encoder, out _))
                                    {
                                        await Task.Delay(rnd.Next(1, 10));

                                        ++antiDeadlockCounter;
                                        if (antiDeadlockCounter > 100 || shuttingDown) break;
                                    }
                                }

                                // De-register thread profiler
                                UnityEngine.Profiling.Profiler.EndThreadProfiling();
                            });

                            // Call init
                            GC_Avoidance_Update_meshEncoder.LazyEnableCallback();
                        }
                    }
                }
                meshEncoderInitQueueLength = meshEncoderThrottledInitQueue.Count;
            }
            ProfilerSamplerEncoderInitQueue.End();


            // Execute managed shutdown queue
            ProfilerSamplerEncoderShutdownQueue.Begin();
            lock (meshEncoderManagedShutdownQueue)
            {
                for (int i = 0; i < meshEncoderManagedShutdownQueue.Count; ++i) // Use For not While, While generates garbage
                {
                    // Throttle
                    if (updateQueueTimer.ElapsedMilliseconds >= smoothedExecutionTime) break;

                    meshEncoderManagedShutdownQueue.TryDequeue(out GC_Avoidance_Update_meshEncoder);
                    if (meshEncoderManagedShutdownQueue == null) break;

                    // Call init
                    GC_Avoidance_Update_meshEncoder.ShutdownCallback();
                }
            }
            ProfilerSamplerEncoderShutdownQueue.End();


            // Reset timer
            updateQueueTimer.Stop();
            updateQueueTimer.Reset();

            // Update camera transform and resort queue if changed
            if (cameraComponent.transform.hasChanged)
            {
                // We only want to re-sort the queue if camera has moved more than 5 meters in any direction
                if (Mathf.Abs(cameraPosition.x - cameraComponent.transform.position.x) > 5 ||
                    Mathf.Abs(cameraPosition.y - cameraComponent.transform.position.y) > 5 ||
                    Mathf.Abs(cameraPosition.z - cameraComponent.transform.position.z) > 5)
                {
                    schedular.TargetPosition = cameraComponent.transform.position;
                    cameraPosition = cameraComponent.transform.position;
                    meshEncoderInitQueueDirty = true;
                }

                cameraComponent.transform.hasChanged = false;
            }


            // Clamp this
            activeVoxelBakes = Math.Max(0, activeVoxelBakes);

            // Update load counter
            schedular.GetTaskCount(out encoderWorkersProcessing, out encoderWorkersQueued);

            if (encoderWorkersQueued != 0 || meshEncoderInitQueueLength != 0 || activeVoxelBakes != 0) isBusyLocal = true;
            else isBusyLocal = false;
        }


        /// <summary>
        /// Zeros the load counters
        /// </summary>
        public void ZeroLoadCounters()
        {
            encoderWorkersProcessing = 0;
            encoderWorkersQueued = 0;
            activeTasks = 0;
            activeVoxelBakes = 0;
        }


        /// <summary>
        /// Locks the queue and adds the IEnumerator to the queue
        /// </summary>
        /// <param name="action">IEnumerator function that will be executed from the main thread.</param>
        /// <param name="priority">priority flag queues for immediate execution, otherwise is throttled
        public void Enqueue(IEnumerator action, bool priority = false)
        {
            if (priority)
            {
                lock (_executionPriorityQueue)
                {
                    _executionPriorityQueue.Enqueue(() => { StartCoroutine(action); });
                }
            }
            else
            {
                lock (_executionQueue)
                {
                    _executionQueue.Enqueue(() => { StartCoroutine(action); });
                }
            }

        }

        /// <summary>
        /// Locks the queue and adds the Action to the queue
        /// </summary>
        /// <param name="action">function that will be executed from the main thread.</param>
        public void Enqueue(Action action)
        {
            Enqueue(ActionWrapper(action));
        }

        /// <summary>
        /// Locks the queue and adds the Action to the queue, returning a Task which is completed when the action completes
        /// </summary>
        /// <param name="action">function that will be executed from the main thread.</param>
        /// <returns>A Task that can be awaited until the action completes</returns>
        public Task EnqueueAsync(Action action)
        {
            var tcs = new TaskCompletionSource<bool>();

            void WrappedAction()
            {
                try
                {
                    action();
                    tcs.TrySetResult(true);
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            }

            Enqueue(ActionWrapper(WrappedAction));
            return tcs.Task;
        }

        IEnumerator ActionWrapper(Action a)
        {
            a();
            yield return null;
        }
#endregion
    }
}
