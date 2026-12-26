/// <summary>
/// NKLI     : Nigiri - SVO
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace NKLI.Nigiri.SVO
{
    /// <summary>
    /// Builds static sparse voxel octree from Morton ordered buffer
    /// </summary>
    #region Sparse voxel builder
    public class Tree : ScriptableObject, IDisposable
    {
        // Read-only properties
        public long RAM_Usage { get; private set; } // RAM usage
        public long VRAM_Usage { get; private set; } // VRAM usage
        public int Buffer_SVO_Count { get; private set; } // Max possible nodes
        public int Buffer_SVO_ByteLength { get; private set; } // Byte length of buffer
        public uint MaxDepth { get; private set; } // Default starting depth TTL of the tree
        public uint MipStartDepth { get; private set; } // Starting depth of mip-maps in tree
        public int TaskQueueMaxLength { get; private set; } // Max length of the task queue
        public int MipQueueMaxLength { get; private set; } // Max length of the mip queue
        public int TaskQueueSparseCount { get; private set; } // Number of processed nodes
        public double Runtime_Thread_Task { get; private set; } // Execution time of node task worker thread

        public uint Usage_Allocated_Tree_Nodes { get; private set; } // Number of allocated tree nodes
        public uint Usage_Allocated_Far_Nodes { get; private set; } // Number of allocated tree nodes
        public uint Usage_Allocated_Brick_Nodes { get; private set; } // Number of allocated tree nodes
        public uint Usage_Allocated_Pooled_Bricks { get; private set; } // Number of pooled bricks

        public long Usage_Allocated_Tree_Nodes_Bytes { get; private set; } // Number of allocated tree nodes
        public long Usage_Allocated_Far_Nodes_Bytes { get; private set; } // Number of allocated tree nodes
        public long Usage_Allocated_Brick_Nodes_Bytes { get; private set; } // Number of allocated tree nodes

        public uint Usage_Max_Brick_Nodes { get; private set; } // Max brick nodes

        public string FriendlyUsage_Tree_Nodes { get; private set; } // Friendly usage string
        public string FriendlyUsage_Far_Nodes { get; private set; } // Friendly usage string
        public string FriendlyUsage_Brick_Nodes { get; private set; } // Friendly usage string
        public string FriendlyUsage_DeallocatedPooledBricks { get; private set; } // Friendly usage string

        // Static handle for full scene encoding development
        public static Tree StaticTree { get; private set; }

        // Shader for explicitly zeroing newly created buffers
        [SerializeField] private ComputeShader Shader_ClearBuffer;

        // counter buffer copied from GPU
        private byte[] queue_Counter;
        // Worker thread to pre-processes counter read-back
        private Thread thread_CounterProcessor;
        // Does the preprocessor have work to do?
        private bool thread_CounterProcessor_HasWork = false;

        private int occupancyBitmap_resolution; // Grid resolution of occupancy bitmap

        // Scriptable objects
        public VolumeTextures renderTextures;

        // Buffers
        public ComputeBuffer Buffer_SVO;
        public ComputeBuffer Buffer_SVO_PTR;
        public ComputeBuffer Buffer_Counters_Internal;
        public ComputeBuffer Buffer_Queue_Task;
        public ComputeBuffer Buffer_Queue_Mip;
        public ComputeBuffer Buffer_BreadCrumb;
        public ComputeBuffer Buffer_DeAllocationPool;
        public ComputeBuffer Buffer_OccupancyBitmap;

        // Read-back queue
        public Queue<AsyncGPUReadbackRequest> gPU_Requests_Buffer_Counters = new Queue<AsyncGPUReadbackRequest>();

        // CommandBuffer
        private CommandBuffer CB_Nigiri_SVO;

        // static constants
        private static readonly int initial_TaskQueueMaxLength = 8192;
        private static readonly int initial_MipQueueMaxLength = 16384;

        // Attached camera
        private Camera attachedCamera;


        // Constructor
        public void Build(uint maxDepth, int maxNodes)
        {
            // Zero ram counters
            VRAM_Usage = 0;
            RAM_Usage = 0;

            // Set properties
            MaxDepth = maxDepth;
            MipStartDepth = maxDepth - 6;
            Usage_Max_Brick_Nodes = (128 * 128 * 128);

            // Rounds task queue length to nearest multiple of 8
            //  to match dispatch thread group size
            TaskQueueMaxLength =
                    Math.Max(Convert.ToInt32(Math.Round(
                         (initial_TaskQueueMaxLength / (double)8),
                         MidpointRounding.AwayFromZero
                     ) * 8), 8);

            // Rounds mip queue length to nearest multiple of 8
            //  to match dispatch thread group size
            MipQueueMaxLength =
                    Math.Max(Convert.ToInt32(Math.Round(
                         (initial_MipQueueMaxLength / (double)8),
                         MidpointRounding.AwayFromZero
                     ) * 8), 8);

            // Zero this
            Usage_Allocated_Tree_Nodes_Bytes = 0;

            // Output buffer to contain final SVO
            const int SVO_Stride = 2;
            Buffer_SVO?.Release();
            Buffer_SVO = new ComputeBuffer(maxNodes, sizeof(uint) * SVO_Stride, ComputeBufferType.Counter);
            Buffer_SVO_ByteLength = maxNodes * sizeof(uint) * SVO_Stride;
            Buffer_SVO_Count = maxNodes;
            Usage_Allocated_Tree_Nodes_Bytes += Convert.ToInt64(maxNodes) * sizeof(uint) * SVO_Stride;
            VRAM_Usage += maxNodes * sizeof(uint) * SVO_Stride * 8;
#if UNITY_2019_1_OR_NEWER
            Buffer_SVO.name = "<Nigiri> SVO";
#endif

            Buffer_SVO_PTR?.Release();
            Buffer_SVO_PTR = new ComputeBuffer(maxNodes, sizeof(uint), ComputeBufferType.Counter);
            Usage_Allocated_Tree_Nodes_Bytes += Convert.ToInt64(maxNodes) * sizeof(uint);
            VRAM_Usage += maxNodes * sizeof(uint) * 8;
#if UNITY_2019_1_OR_NEWER
            Buffer_SVO_PTR.name = "<Nigiri> SVO PTR";
#endif

            // Internal position counter buffer
            const uint Counters_Internal_Count = 12;
            Buffer_Counters_Internal?.Release();
            Buffer_Counters_Internal = new ComputeBuffer((int)Counters_Internal_Count, sizeof(uint), ComputeBufferType.Raw);
            VRAM_Usage += Counters_Internal_Count * sizeof(uint) * 8;
#if UNITY_2019_1_OR_NEWER
            Buffer_Counters_Internal.name = "<Nigiri> SVO Counters";
#endif

            // Task queue buffer
            Buffer_Queue_Task?.Release();
            Buffer_Queue_Task = new ComputeBuffer(Convert.ToInt32(TaskQueueMaxLength), sizeof(uint) * 2, ComputeBufferType.Counter);
            VRAM_Usage += Convert.ToInt64(TaskQueueMaxLength) * sizeof(uint) * 2 * 8;
#if UNITY_2019_1_OR_NEWER
            Buffer_Queue_Task.name = "<Nigiri> SVO Task queue";
#endif

            // Mip queue buffer
            Buffer_Queue_Mip?.Release();
            Buffer_Queue_Mip = new ComputeBuffer(Convert.ToInt32(TaskQueueMaxLength), sizeof(uint) * 3, ComputeBufferType.Counter);
            VRAM_Usage += Convert.ToInt64(TaskQueueMaxLength) * sizeof(uint) * 3 * 8;
#if UNITY_2019_1_OR_NEWER
            Buffer_Queue_Mip.name = "<Nigiri> SVO Mip queue";
#endif

            // Shuffle reference space skipping buffer
            const int breadCrumbCount = 16777215;
            Buffer_BreadCrumb?.Release();
            Buffer_BreadCrumb = new ComputeBuffer(breadCrumbCount, sizeof(uint), ComputeBufferType.Default);
            VRAM_Usage += breadCrumbCount * sizeof(uint) * 8;
#if UNITY_2019_1_OR_NEWER
            Buffer_BreadCrumb.name = "<Nigiri> SVO Breadcrumb";
#endif

            // Deallocation pool buffer
            Buffer_DeAllocationPool?.Release();
            Buffer_DeAllocationPool = new ComputeBuffer((int)Usage_Max_Brick_Nodes, sizeof(uint), ComputeBufferType.Default);
            VRAM_Usage += Convert.ToInt64(Usage_Max_Brick_Nodes) * sizeof(uint) * 8;
#if UNITY_2019_1_OR_NEWER
            Buffer_DeAllocationPool.name = "<Nigiri> SVO DeAllocationPool";
#endif

            // Occupancy bitmap buffer
            occupancyBitmap_resolution = Math.Min((int)(OctreeManager.Instance().OctreeAreaSize / OctreeManager.Instance().nodeSize), 1024);
            int bitmapSize = (occupancyBitmap_resolution * occupancyBitmap_resolution * occupancyBitmap_resolution) / 32;
            Buffer_OccupancyBitmap?.Release();
            Buffer_OccupancyBitmap = new ComputeBuffer(bitmapSize, sizeof(uint), ComputeBufferType.Default);
            VRAM_Usage += bitmapSize * sizeof(uint) * 8;
#if UNITY_2019_1_OR_NEWER
            Buffer_DeAllocationPool.name = "<Nigiri> SVO Occupancy bitmap";
#endif

            // CPU read-back storage for the counters
            queue_Counter = new byte[Counters_Internal_Count * 4];
            RAM_Usage += queue_Counter.LongLength * 8;

            // Set internal position counter buffer 
            // [0] SVO buffer write position
            // [1] Far PTR buffer write position
            // [2] SVO Brick write position
            // [3] Max task queue items
            // [4] Task queue write position
            // [5] UNUSED
            // [6] UNUSED
            // [7] UNUSED
            // [8] Max Bricks
            // [9] length of brick deallocation pool
            // [10] Max mip queue items
            // [11] UNUSED
            uint[] Counters_Internal = new uint[Counters_Internal_Count];
            Counters_Internal[0] = 1;
            Counters_Internal[1] = 0;
            Counters_Internal[2] = 0;
            Counters_Internal[3] = (uint) TaskQueueMaxLength - 1024;
            Counters_Internal[4] = 0;
            Counters_Internal[5] = 0; // - 1024 to protect against overruns
            Counters_Internal[6] = 0;
            Counters_Internal[7] = 0;
            Counters_Internal[8] = Usage_Max_Brick_Nodes - 1;
            Counters_Internal[9] = 0;
            Counters_Internal[10] = (uint)MipQueueMaxLength - 1024;
            Counters_Internal[11] = 0;
            Buffer_Counters_Internal.SetData(Counters_Internal);


            // Send root node to GPU
            SVONode rootNode = new SVONode(0, 0);
            rootNode.SetTTL(maxDepth);
            List<SVONode> nodeList = new List<SVONode>(1)
            {
                rootNode, // Root node
            };
            Buffer_SVO.SetData(nodeList, 0, 0, 1);


            // Load buffer zeroing shader
            Shader_ClearBuffer = Resources.Load("SVO/NKLI_Nigiri_SVOClearBuffer") as ComputeShader;
            if (Shader_ClearBuffer == null) throw new Exception("[Nigiri] failed to load compute shader 'Shader_ClearBuffer'");

            // Zero DeAllocation pool buffer
            Shader_ClearBuffer.SetBuffer(0, "_buffer_DeAllocatonPool", Buffer_DeAllocationPool);
            Shader_ClearBuffer.SetInt("_BufferLength", Buffer_DeAllocationPool.count);
            Shader_ClearBuffer.Dispatch(0, Mathf.CeilToInt((float)Buffer_DeAllocationPool.count / 128.0f), 1, 1);

            // Zero BreadCrumb buffer
            Shader_ClearBuffer.SetBuffer(2, "_buffer_BreadCrumb", Buffer_BreadCrumb);
            Shader_ClearBuffer.Dispatch(2, breadCrumbCount / 512, 1, 1);

            // Instantiate render textures
            if (renderTextures != null) renderTextures.Dispose();
            renderTextures = CreateInstance<VolumeTextures>();
            renderTextures.CreateVolumeTextures();
            VRAM_Usage += renderTextures.VRAM_Usage;

            // Zero render textures
            Shader_ClearBuffer.SetTexture(1, "_volume_RInt", renderTextures.node_Brick_NodeRef_Texture);
            Shader_ClearBuffer.SetInt("_VolumeRes", renderTextures.node_Brick_Resolution);
            Shader_ClearBuffer.Dispatch(1, Mathf.CeilToInt((float)renderTextures.node_Brick_Resolution / 16), Mathf.CeilToInt((float)renderTextures.node_Brick_Resolution / 16), 1);

            // Set globals
            SetGlobalsToGPU();

            // Start worker thread
            ThreadedCounterProcessor();
        }

        /// <summary>
        /// Sets all global resources and values to GPU
        /// </summary>
        void SetGlobalsToGPU()
        {
            // Set global buffers
            Shader.SetGlobalBuffer("_nigiri_SVO", Buffer_SVO);
            Shader.SetGlobalBuffer("_nigiri_SVO_RO", Buffer_SVO);
            Shader.SetGlobalBuffer("_nigiri_SVO_PTR", Buffer_SVO_PTR);
            Shader.SetGlobalBuffer("_nigiri_SVO_PTR_RO", Buffer_SVO_PTR);
            Shader.SetGlobalBuffer("_nigiri_SVO_Counters_Internal", Buffer_Counters_Internal);
            Shader.SetGlobalBuffer("_nigiri_SVO_Counters_Internal_RO", Buffer_Counters_Internal);
            Shader.SetGlobalBuffer("_nigiri_SVO_TaskQueue", Buffer_Queue_Task);
            Shader.SetGlobalBuffer("_nigiri_SVO_MipQueue", Buffer_Queue_Mip);
            Shader.SetGlobalBuffer("_nigiri_SVO_Breadcrumb", Buffer_BreadCrumb);
            Shader.SetGlobalBuffer("_nigiri_SVO_Breadcrumb_RO", Buffer_BreadCrumb);
            Shader.SetGlobalBuffer("_nigiri_DeAllocationPool", Buffer_DeAllocationPool);
            Shader.SetGlobalBuffer("_nigiri_SVO_OccupancyBitmap", Buffer_OccupancyBitmap);
            Shader.SetGlobalBuffer("_nigiri_SVO_OccupancyBitmap_RO", Buffer_OccupancyBitmap);

            // Set global textures
            Shader.SetGlobalTexture("_nigiri_SVO_Brick_Colour", renderTextures.node_Brick_Colour_Texture);
            Shader.SetGlobalTexture("_nigiri_SVO_Brick_ColourRW", renderTextures.node_Brick_Colour_Texture);
            Shader.SetGlobalTexture("_nigiri_SVO_Brick_Normal", renderTextures.node_Brick_Normal_Texture);
            Shader.SetGlobalTexture("_nigiri_SVO_Brick_NormalRW", renderTextures.node_Brick_Normal_Texture);
            Shader.SetGlobalTexture("_nigiri_SVO_Brick_NodeRef", renderTextures.node_Brick_NodeRef_Texture);
            Shader.SetGlobalTexture("_nigiri_SVO_Brick_NodeRefRW", renderTextures.node_Brick_NodeRef_Texture);

            // Set floats
            Shader.SetGlobalFloat("_nigiri_SVO_bitmapResolution", occupancyBitmap_resolution);
            Shader.SetGlobalFloat("_nigiri_SVO_bitmapHalfResolution", occupancyBitmap_resolution * 0.5f);
            Shader.SetGlobalFloat("_nigiri_SVO_bitmapNodeSize", OctreeManager.Instance().OctreeAreaSize / occupancyBitmap_resolution);
        }


        public void RequestCounterReadback()
        {
            AsyncGPUReadback.Request(Buffer_Counters_Internal, HandleCounterReadback);
        }

        /// <summary>
        /// Handles completed async read-back of mip-map queue buffer
        /// </summary>
        /// <param name="obj"></param>
        private void HandleCounterReadback(AsyncGPUReadbackRequest obj)
        {
            // Check for successful read-back
            if (obj.hasError) Debug.Log("SVO counter read-back error");
            else if (obj.done)
            {
                // Sanity check to avoid race-condition with performance auto-scaling
                if (obj.GetData<byte>().Length == queue_Counter.Length)
                {
                    obj.GetData<byte>().CopyTo(queue_Counter);

                    // Tell the thread there's work to do
                    thread_CounterProcessor_HasWork = true;
                }
            }
        }

        /// <summary>
        /// Worker thread - Pre-processes the node mip-map queue for later dispatch
        /// </summary>
        CancellationTokenSource threadedCounterProcessorToken = new CancellationTokenSource();
        private void ThreadedCounterProcessor()
        {
            byte[] readByte = new byte[4];

            Task.Run(async() =>
            {
                // Thread profiling support
                UnityEngine.Profiling.Profiler.BeginThreadProfiling("Nigiri", "Tree (Octree counter read-back)");
                Thread.CurrentThread.Name = "Nigiri.Tree.CounterProcessor";

                // Permanent worker
                while (!threadedCounterProcessorToken.IsCancellationRequested)
                {
                    await Task.Delay(10);

                    // Master thread control to respect SuspendWorkers()
                    if (thread_CounterProcessor_HasWork)
                    {
                        try
                        {
                            // Tree nodes
                            Buffer.BlockCopy(queue_Counter, 0, readByte, 0, 4);
                            Usage_Allocated_Tree_Nodes = BitConverter.ToUInt32(readByte, 0);
                            FriendlyUsage_Tree_Nodes = Usage_Allocated_Tree_Nodes + "/" + Buffer_SVO_Count + "  -  " + Nigiri.Helpers.FormatPercentage((double)Usage_Allocated_Tree_Nodes / Buffer_SVO_Count) + "/" + Nigiri.Helpers.FormatSize(Usage_Allocated_Tree_Nodes_Bytes);

                            // Bricks
                            Buffer.BlockCopy(queue_Counter, 8, readByte, 0, 4);
                            Usage_Allocated_Brick_Nodes = BitConverter.ToUInt32(readByte, 0);
                            FriendlyUsage_Brick_Nodes = Usage_Allocated_Brick_Nodes + "/" + Usage_Max_Brick_Nodes + "  -  " + Nigiri.Helpers.FormatPercentage((double)Usage_Allocated_Brick_Nodes / Usage_Max_Brick_Nodes) + "/" + Nigiri.Helpers.FormatSize(renderTextures.Usage_Brick_Textures / 8);

                            // Deallocations
                            Buffer.BlockCopy(queue_Counter, 36, readByte, 0, 4);
                            Usage_Allocated_Pooled_Bricks = BitConverter.ToUInt32(readByte, 0);
                            FriendlyUsage_DeallocatedPooledBricks = Usage_Allocated_Pooled_Bricks + "/" + Usage_Max_Brick_Nodes;

                            // Clear array for next round
                            Array.Clear(readByte, 0, 4);
                        }
                        catch (Exception ex)
                        {
                            SYS.ThreadManager.Instance().Enqueue(() => Debug.LogWarning("<Nigiri> [Tree] Exception occurred in the counter read-back thread!" + Environment.NewLine + ex));
                        }
                    }

                    // Suspend the thread till we have more work
                    thread_CounterProcessor_HasWork = false;
                }

                // De-register thread profiler
                UnityEngine.Profiling.Profiler.EndThreadProfiling();
            }, threadedCounterProcessorToken.Token);


        }

        /// <summary>
        /// Resize compute buffer
        /// </summary>
        /// <param name="target"></param>
        /// <param name="stride"></param>
        /// <param name="newCount"></param>
        private void ResizeComputeBuffer(ref ComputeBuffer target, int stride, int newCount)
        {
            // Update VRAM usage
            VRAM_Usage -= Convert.ToInt64(target.count) * stride * 8;
            VRAM_Usage += Convert.ToInt64(newCount) * stride * 8;

            // Resize buffer
            target.Release();
            target = new ComputeBuffer(newCount, stride, ComputeBufferType.Default);
        }

        /// <summary>
        /// Resize array
        /// </summary>
        /// <param name="target"></param>
        /// <param name="newLength"></param>
        private byte[] ResizeByteArray(byte[] target, int newLength)
        {
            // Update RAM usage
            RAM_Usage -= target.LongLength * 8;
            RAM_Usage += Convert.ToInt64(newLength) * 8;

            // Resize Array
            return new byte[newLength];
        }

        /// <summary>
        /// Synchronous 'async' read-back for unit testing
        /// </summary>
        /// <param name="targetBuffer"></param>
        /// <returns></returns>
        public Queue<AsyncGPUReadbackRequest> SyncGPUReadback(ComputeBuffer targetBuffer)
        {
            // Create queue
            Queue<AsyncGPUReadbackRequest> targetQueue = new Queue<AsyncGPUReadbackRequest>();

            // Queue request
            targetQueue.Enqueue(AsyncGPUReadback.Request(targetBuffer));

            // Access request
            AsyncGPUReadbackRequest targetRequest = targetQueue.Peek();

            // Wait till complete
            targetRequest.WaitForCompletion();

            // Return queue containing finished request
            return targetQueue;
        }

        /// <summary>
        /// Releases all buffers
        /// </summary>
        public void ReleaseBuffers()
        {
            Buffer_Counters_Internal?.Dispose();
            Buffer_SVO?.Dispose();
            Buffer_SVO_PTR?.Dispose();
            Buffer_BreadCrumb?.Dispose();
            Buffer_DeAllocationPool?.Dispose();
            Buffer_Queue_Task?.Dispose();
            Buffer_Queue_Mip?.Dispose();
            Buffer_OccupancyBitmap?.Dispose();
        }

#region IDisposable + Unity Scripted Destruction support
        private bool disposedValue = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // Stop worker thread
                    threadedCounterProcessorToken?.Cancel();

                    // Attempt to dispose any existing buffers
                    ReleaseBuffers();

                    // Destroy render textures
                    Nigiri.Helpers.DestroyScriptableObject(ref renderTextures);

                    // Remove command buffer from camera
                    if (attachedCamera != null) attachedCamera.RemoveCommandBuffer(CameraEvent.AfterEverything, CB_Nigiri_SVO); // Must remain comparison against null for Unity 2018 support
                }

                disposedValue = true;
            }
        }

        // This code added to correctly implement the disposable pattern.
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in Dispose(bool disposing) above.
            Dispose(true);
        }

        public void OnDestroy()
        {
            Dispose();
        }

        ~Tree()
        {
            Dispose();
        }
#endregion
    }
#endregion
}
