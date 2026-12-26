/// <summary>
/// NKLI     : Nigiri - SVO Voxelization
/// Copywrite: Abigail Sara Hocking of Newbury, 2020.
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using NKLI.Nigiri.SYS;
using NKLI.Nigiri.VoxelSystem;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace NKLI.Nigiri.SVO
{
    /// <summary>
    /// SVO Voxelization
    /// </summary>
    public class Voxelizer : ScriptableObject, IDisposable
    {
        // Read-only properties
        private Tree SVO_Tree;
        private float Shadow_Strength;
        private float GI_Area_Size;
        private Vector2 GI_Area_Extents;

        // Max depth of SVO
        private int max_depth;

        // Compute
        [SerializeField]
        private ComputeShader Shader_InsertVoxelColourList;
        [SerializeField]
        private ComputeShader Shader_InsertVoxelColourListRealtime;
        [SerializeField]
        private ComputeShader Shader_SVOTaskProcessor;
        [SerializeField]
        private ComputeShader Shader_SVOMipProcessor;

        // For handling async read-back of payload insertion feedback
        private ComputeBuffer listInsertBuffer;
        private ComputeBuffer listInsertStatus;
        private Nigiri_MeshEncoder encoderCallback;
        Queue<AsyncGPUReadbackRequest> insertionRequest;


        /// <summary>
        /// Constructor
        /// </summary>
        public void Init(Tree SVO, float shadowStrength, float giAreaSize, uint _maxDepth, float _nodeSize, float _nodeResolution)
        {
            // Sanity check input
            if (SVO is null)
            {
                // Provide explanation
                Debug.LogError("[Nigiri] <NKLI.Nigiri.SVO.Voxelizer> SVO == null PTR");

                // Throw exception
                throw new Exception("[Nigiri] <NKLI.Nigiri.SVO.Voxelizer> Null PTRs detected");
            }


            // Load voxel insertion shader
            Shader_InsertVoxelColourList = Resources.Load("SVO/NKLI_Nigiri_SVOInsertVoxelColourList") as ComputeShader;
            if (Shader_InsertVoxelColourList is null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_SVOInsertVoxelColourList'");

            // Load real-time voxel insertion shader
            Shader_InsertVoxelColourListRealtime = Resources.Load("SVO/NKLI_Nigiri_SVOInsertVoxelColourListRealtime") as ComputeShader;
            if (Shader_InsertVoxelColourListRealtime is null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_SVOInsertVoxelColourListRealtime'");

            // Load task processor shader
            Shader_SVOTaskProcessor = Resources.Load("SVO/NKLI_Nigiri_SVOTaskProcessor") as ComputeShader;
            if (Shader_SVOTaskProcessor is null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_SVOTaskProcessor'");

            // Load task processor shader
            Shader_SVOMipProcessor = Resources.Load("SVO/NKLI_Nigiri_SVOMipProcessor") as ComputeShader;
            if (Shader_SVOMipProcessor is null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_SVOMipProcessor'");

            // Instantiate the read-back queue
            insertionRequest = new Queue<AsyncGPUReadbackRequest>();

            // Set octree parameters
            UpdateSVOParams(SVO, shadowStrength, giAreaSize, _maxDepth, _nodeSize, _nodeResolution);

            // Set globals
            SetGlobalsToGPU();
        }


        /// <summary>
        /// Sets octree spatial parameters
        /// </summary>
        /// <param name="SVO"></param>
        /// <param name="emissiveIntensity"></param>
        /// <param name="shadowStrength"></param>
        /// <param name="giAreaSize"></param>
        void UpdateSVOParams(Tree SVO, float shadowStrength, float giAreaSize, uint _maxDepth, float _nodeSize, float _nodeResolution)
        {
            // Binds to SVO
            SVO_Tree = SVO;

            nodeSize = _nodeSize;
            nodeResolution = _nodeResolution;

            // Sets values
            //renderSettings = _renderSettings;
            Shadow_Strength = shadowStrength;
            GI_Area_Size = giAreaSize;

            max_depth = (int)_maxDepth;

            /// Calculate GI area extends
            // AABB Min/Max x,y,z
            float halfArea = giAreaSize / 2;
            GI_Area_Extents = new Vector2(-halfArea, halfArea);
        }

        /// <summary>
        /// Sets all global resources and values to GPU
        /// </summary>
        void SetGlobalsToGPU()
        {
            // Set textures
            Shader_InsertVoxelColourListRealtime.SetTexture(3, "_nigiri_SVO_Brick_ColourRW", SVO_Tree.renderTextures.node_Brick_Colour_Texture);
            Shader_InsertVoxelColourListRealtime.SetTexture(3, "_nigiri_SVO_Brick_NormalRW", SVO_Tree.renderTextures.node_Brick_Normal_Texture);
            Shader_InsertVoxelColourList.SetTexture(3, "_nigiri_SVO_Brick_ColourRW", SVO_Tree.renderTextures.node_Brick_Colour_Texture);
            Shader_InsertVoxelColourList.SetTexture(3, "_nigiri_SVO_Brick_NormalRW", SVO_Tree.renderTextures.node_Brick_Normal_Texture);
            Shader_SVOMipProcessor.SetTexture(0, "_nigiri_SVO_Brick_ColourRW", SVO_Tree.renderTextures.node_Brick_Colour_Texture);
            Shader_SVOMipProcessor.SetTexture(0, "_nigiri_SVO_Brick_NormalRW", SVO_Tree.renderTextures.node_Brick_Normal_Texture);

            Shader_SVOTaskProcessor.SetTexture(0, "_nigiri_SVO_Brick_NodeRefRW", SVO_Tree.renderTextures.node_Brick_NodeRef_Texture);


            // Set global floats
            Shader.SetGlobalFloat("_nigiri_SVO_MaxNodes", SVO_Tree.Buffer_SVO_Count);
            Shader.SetGlobalFloat("_nigiri_giAreaSize", GI_Area_Size);
            Shader.SetGlobalVector("_nigiri_giAreaExtents", GI_Area_Extents);
            Shader.SetGlobalInt("_nigiri_MaxDepth", max_depth);
            Shader.SetGlobalFloat("_nigiri_MipStartDepth", SVO_Tree.MipStartDepth);
            Shader.SetGlobalFloat("_nigiri_MaxMipTTL", 6);
            Shader.SetGlobalFloat("nodeSize", nodeSize);
        }

        private int uploaded_voxel_count;
        /// <summary>
        /// Sends voxel list to GPU
        /// </summary>
        /// <param name="voxel_t"></param>
        public void SetVoxelsToGPU(List<Voxel_t> voxel_t)
        {
            lock (voxel_t)
            {
                if (voxel_t.Count == 0)
                {
                    Debug.Log("Zero length voxel list submitted to shader");
                    return;
                }

                uploaded_voxel_count = voxel_t.Count;

                try
                {
                    // Voxels
                    listInsertBuffer?.Release();
                    listInsertBuffer = new ComputeBuffer(uploaded_voxel_count, Marshal.SizeOf(typeof(VoxelSystem.Voxel_t)), ComputeBufferType.Counter);
                    listInsertBuffer.SetData(voxel_t);

                    // Read-back status
                    listInsertStatus?.Release();
                    listInsertStatus = new ComputeBuffer(1, sizeof(uint), ComputeBufferType.Counter);
                }
                catch (ArgumentException) // We rebuild the data if sending to shader fails
                {
                    Debug.LogError("Buffer/List size mismatch during octree insertion" + Environment.NewLine);

                    listInsertBuffer?.Release();
                    return;
                }
            }
        }


        public float nodeSize;
        public float nodeResolution;


        /// <summary>
        /// Returns true node splits are required
        /// </summary>
        /// <returns></returns>
        public void InsertVoxelColourListIntoOctree(List<Voxel_t> voxels, bool staticVoxels, bool voxelImportance,
            bool hasMainTex, Texture mainTex, int mainTexSampler, Color colourDiffuse,
            bool hasNormalTex, Texture normal, int normalSampler,
            bool isEmissionEnabled, float emissionIntensity, bool hasEmissionTex, Texture mmission, int emissionSampler, Color colourEmission,
            bool hasMeshUVs, bool hasMeshNormals)
        {
            // If we're here, make sure the queue is empty!
            insertionRequest.Clear();

            if (listInsertBuffer == null || !listInsertBuffer.IsValid()) SetVoxelsToGPU(voxels);

            // setup
            int threadCount = Math.Max(Mathf.CeilToInt((float)uploaded_voxel_count / 32), 1);

            SetVoxelizationParamsToShader(Shader_InsertVoxelColourList, staticVoxels, voxelImportance, hasMainTex,
                mainTex, mainTexSampler, colourDiffuse, hasNormalTex,
                normal, normalSampler, isEmissionEnabled, emissionIntensity, hasEmissionTex, mmission,
                emissionSampler, colourEmission, hasMeshUVs, hasMeshNormals);

            try
            {
                // Set voxel count
                Shader_InsertVoxelColourList.SetInt("_nigiri_VoxelListLength", uploaded_voxel_count);

                // Set buffers
                Shader_InsertVoxelColourList.SetBuffer(0, "_nigiri_SVO_NodeColours", listInsertBuffer);
                Shader_InsertVoxelColourList.SetBuffer(2, "_nigiri_SVO_NodeColours", listInsertBuffer);
                Shader_InsertVoxelColourList.SetBuffer(2, "_nigiri_SVO_InsertionStatus", listInsertStatus);

                // Perform insertion
                Shader_InsertVoxelColourList.Dispatch(0, threadCount, 1, 1);

                // Collapse buffer
                listInsertBuffer.SetCounterValue(0);
                listInsertStatus.SetCounterValue(0);
                listInsertStatus.SetData(new int[1]);
                Shader_InsertVoxelColourList.Dispatch(2, threadCount, 1, 1);

                // Queue up async read-back of feedback data
                insertionRequest.Enqueue(AsyncGPUReadback.Request(listInsertStatus, OnCompletedListReadback));

                // Process split and mip-maps
                ProcessTaskQueue();
                ProcessMips();
            }
            catch (Exception ex)
            {
                if (Application.isPlaying)
                    Debug.LogError("<Nigiri> [Voxelizer] Error occurred during insertion dispatch" + Environment.NewLine + "ThreadCount: " + threadCount + ", voxel count: " + uploaded_voxel_count + ", valid: " + listInsertBuffer.IsValid() + Environment.NewLine + ex);
            }

#if UNITY_EDITOR
            // We want to render a frame after insertion to provide real-time feedback in the editor
            if (!Application.isPlaying)
            {
                ThreadManager.Instance().QueueEditorFrame();
            }
#endif
        }


        /// <summary>
        /// Returns true node splits are required
        /// </summary>
        /// <returns></returns>
        public void InsertVoxelColourListIntoOctreeRealtime(VoxelSystem.Voxel_g[] voxel_g, bool staticVoxels, bool voxelImportance,
            bool hasMainTex, Texture _MainTex, int _MainTexSampler, Color ColourDiffuse,
            bool hasNormalTex, Texture _Normal, int _NormalSampler,
            bool isEmissionEnabled, float emissionIntensity, bool hasEmissionTex, Texture _Emission, int _EmissionSampler, Color ColourEmission,
            bool hasMeshUVs, bool hasMeshNormals)
        {
            // Bomb out if we don't have a voxel list, this prevents a potential exception while removing components
            if (voxel_g is null) return;
            lock (voxel_g)
            {
                // setup
                int voxelCount = voxel_g.Length;
                int threadCount = Math.Max(Mathf.CeilToInt((float)voxelCount / 32), 8);

                SetVoxelizationParamsToShader(Shader_InsertVoxelColourListRealtime, staticVoxels, voxelImportance,
                    hasMainTex, _MainTex, _MainTexSampler, ColourDiffuse, hasNormalTex,
                    _Normal, _NormalSampler, isEmissionEnabled, emissionIntensity, hasEmissionTex, _Emission,
                    _EmissionSampler, ColourEmission, hasMeshUVs, hasMeshNormals);

                // Avoid unnecessary runs if voxel list is empty
                if (voxelCount == 0) return;

                Shader_InsertVoxelColourListRealtime.SetInt("_nigiri_VoxelListLength", voxelCount);

                try
                {
                    listInsertBuffer?.Release();
                    listInsertBuffer = new ComputeBuffer(voxelCount, Marshal.SizeOf(typeof(VoxelSystem.Voxel_g)));
                    listInsertBuffer.SetData(voxel_g);
                }
                catch (ArgumentException) // If shader fails we skip the insertion this frame. We'll have new data next frame to try again
                {
                    Debug.Log("Buffer/List size mismatch");

                    listInsertBuffer?.Release();
                    return;
                }

                Shader_InsertVoxelColourListRealtime.SetBuffer(0, "_nigiri_SVO_NodeColours", listInsertBuffer);

                Shader_InsertVoxelColourListRealtime.Dispatch(0, threadCount, 1, 1);
            }

            // Process split and mip-maps
            ProcessTaskQueue();
            ProcessMips();
        }


        private void SetVoxelizationParamsToShader(ComputeShader shader, bool staticVoxels, bool voxelImportance,
            bool hasMainTex, Texture _MainTex, int _MainTexSampler, Color ColourDiffuse,
            bool hasNormalTex, Texture _Normal, int _NormalSampler,
            bool isEmissionEnabled, float emissionIntensity, bool hasEmissionTex, Texture _Emission, int _EmissionSampler, Color ColourEmission, bool hasMeshUVs, bool hasMeshNormals)
        {
            if (SVO_Tree == null) SVO_Tree = OctreeManager.Instance().SVO;

            // Assignments shared by both pathways
            Shader.SetGlobalInt("_nigiri_mipFilterMode", (int)OctreeManager.Instance().mipFilterMode);
            Shader.SetGlobalFloat("_emissiveIntensity", emissionIntensity);
            Shader.SetGlobalFloat("_shadowStrength", Shadow_Strength);

            // Set textures
            if (SVO_Tree.renderTextures.node_Brick_Colour_Texture != null) shader.SetTexture(0, "_nigiri_SVO_Brick_ColourRW", SVO_Tree.renderTextures.node_Brick_Colour_Texture);
            if (SVO_Tree.renderTextures.node_Brick_Normal_Texture != null) shader.SetTexture(0, "_nigiri_SVO_Brick_NormalRW", SVO_Tree.renderTextures.node_Brick_Normal_Texture);

            // Set bools
            shader.SetBool("_nigiri_SVO_MeshEncode_isEmissionEnabled", isEmissionEnabled);
            shader.SetBool("_nigiri_SVO_MeshEncode_hasMeshUVs", hasMeshUVs);
            shader.SetBool("_nigiri_SVO_MeshEncode_hasMeshNormals", hasMeshNormals);

            // Set ints
            shader.SetInt("_voxelImportance", voxelImportance ? 1 : 0);
            shader.SetInt("_voxelStatic", staticVoxels ? 1 : 0);

            // Send colour mixes   // TODO: Most like a more efficient way to perform this type conversion
            shader.SetVector("_nigiri_SVO_MeshEncode_ColourDiffuse", new Vector4(ColourDiffuse.r, ColourDiffuse.g, ColourDiffuse.b, ColourDiffuse.a));
            shader.SetVector("_nigiri_SVO_MeshEncode_ColourEmission", new Vector4(ColourEmission.r, ColourEmission.g, ColourEmission.b, ColourEmission.a));

            // Send sample texture flags
            shader.SetBool("_nigiri_SVO_MeshEncode_hasMainTex", hasMainTex);
            shader.SetBool("_nigiri_SVO_MeshEncode_hasNormalTex", hasNormalTex);
            shader.SetBool("_nigiri_SVO_MeshEncode_hasEmissionTex", hasEmissionTex);

            // Sent sample textures
            if (_MainTex != null) shader.SetTexture(0, "_nigiri_SVO_MeshEncode_MainTex", _MainTex);
            else shader.SetBool("_nigiri_SVO_MeshEncode_hasMainTex", false);


            if (_Normal != null) shader.SetTexture(0, "_nigiri_SVO_MeshEncode_Normal", _Normal);
            else shader.SetBool("_nigiri_SVO_MeshEncode_hasNormalTex", false);



            if (_Emission != null) shader.SetTexture(0, "_nigiri_SVO_MeshEncode_Emission", _Emission);
            else shader.SetBool("_nigiri_SVO_MeshEncode_hasEmissionTex", false);
            // Send samplers
            shader.SetInt("_nigiri_SVO_MeshEncode_MainTexSampler", _MainTexSampler);
            shader.SetInt("_nigiri_SVO_MeshEncode_NormalSampler", _NormalSampler);
            shader.SetInt("_nigiri_SVO_MeshEncode_EmissionSampler", _EmissionSampler);
        }


        public void ClearVoxelColourListFromOctree(List<VoxelSystem.Voxel_clear> voxel_c, bool isStatic)
        {
            lock (voxel_c)
            {
                // Setup
                int voxelCountClear = voxel_c.Count;
                int threadCountClear = Math.Max(Mathf.CeilToInt((float)voxelCountClear / 8), 8);

                if (SVO_Tree == null)
                    SVO_Tree = OctreeManager.Instance().SVO; // Sub-optimal but avoids exceptions on resets

                // If dynamic with a clear history we clear before insert
                if (voxelCountClear != 0)
                {
                    Shader_InsertVoxelColourList.SetInt("_nigiri_VoxelClearListLength", voxel_c.Count);
                    Shader_InsertVoxelColourList.SetInt("_nigiri_ClearStaticVoxels", isStatic ? 1 : 0);

                    ComputeBuffer listClearBuffer =
                        new ComputeBuffer(voxelCountClear, Marshal.SizeOf(typeof(VoxelSystem.Voxel_clear)));
                    listClearBuffer.SetData(voxel_c);

                    Shader_InsertVoxelColourList.SetBuffer(3, "_nigiri_SVO_NodeClear", listClearBuffer);
                    Shader_InsertVoxelColourList.Dispatch(3, threadCountClear, 1, 1);

                    listClearBuffer.Release();
                    voxel_c.Clear();
                }
            }

            // Process mip-maps
            ProcessMips();

            // Callback
            encoderCallback.FlagVoxelsClearedCallback();
        }


        public void ClearVoxelColourListFromOctreeRealtime(List<VoxelSystem.Voxel_clear> voxel_c, bool isStatic)
        {
            // Setup
            int voxelCountClear = voxel_c.Count;
            int threadCountClear = Math.Max(Mathf.CeilToInt((float)voxelCountClear / 8), 8);

            // If the Octree is being created these resources may not exist
            try
            {
                // If dynamic with a clear history we clear before insert
                if (voxelCountClear != 0)
                {
                    Shader_InsertVoxelColourListRealtime.SetInt("_nigiri_VoxelClearListLength", voxel_c.Count);
                    Shader_InsertVoxelColourList.SetInt("_nigiri_ClearStaticVoxels", isStatic ? 1 : 0);

                    ComputeBuffer listClearBuffer = new ComputeBuffer(voxelCountClear, Marshal.SizeOf(typeof(VoxelSystem.Voxel_clear)));
                    listClearBuffer.SetData(voxel_c);

                    Shader_InsertVoxelColourListRealtime.SetBuffer(3, "_nigiri_SVO_NodeClear", listClearBuffer);
                    Shader_InsertVoxelColourListRealtime.Dispatch(3, threadCountClear, 1, 1);

                    listClearBuffer.Release();
                    voxel_c.Clear();
                }
            }
            catch { }

            // Process mip-maps
            ProcessMips();
        }


        /// <summary>
        /// Callback to handle completed GPU read-back
        /// </summary>
        /// <param name="request"></param>
        void OnCompletedListReadback(AsyncGPUReadbackRequest request)
        {
            // Pop this off the queue if it's still here. It shouldn't be, but let's be sure
            if (insertionRequest.Count != 0) insertionRequest.Dequeue();

            if (request.hasError)
            {
                Debug.Log("GPU read-back error detected.");
                return;
            }

            if (request.GetData<uint>().Length != 0)
            {

                // Copy response into list
                List<uint> feedbackVoxelStatus = new List<uint>(request.GetData<uint>());

                // If we have no voxels left to insert we release the buffers
                if (feedbackVoxelStatus[0] == 0)
                {
                    listInsertBuffer?.Release();
                    listInsertStatus?.Release();

                    // Pass data back to mesh encoder and trigger next phase
                    encoderCallback.ProcessInsertionFeedbackDataCallback(true);
                }
                else
                {
                    // Pass data back to mesh encoder and trigger next phase
                    encoderCallback.ProcessInsertionFeedbackDataCallback(false);
                }
            }
            else // Handle zero length returns
            {
                encoderCallback.ProcessInsertionFeedbackDataCallback(false);
            }
        }


        /// <summary>
        /// Called when the GPU read-back does not signal completion after a timeout
        /// </summary>
        /// <param name="encoder"></param>
        /// <returns></returns>
        public void ReadbackTimeoutHandler(Nigiri_MeshEncoder encoder)
        {
            // Peek the queue
            if (insertionRequest.Count != 0)
            {
                AsyncGPUReadbackRequest request = insertionRequest.Peek();


                if (!request.done) // Handles not completed
                {
                    encoder.MainthreadResetStallCounterCallback();
                }
                else if (request.hasError) // Handles error state
                {
                    insertionRequest.Dequeue();
                    encoder.MainthreadHandleReadbackTimeoutFailedCallback();
                }
                else // Handles complete
                {
                    encoder.MainthreadResetStallCounterCallback();
                    OnCompletedListReadback(insertionRequest.Dequeue());
                }
            }
            else // If queue is empty, we fail
            {
                encoder.MainthreadHandleReadbackTimeoutFailedCallback();
            }
        }


        /// <summary>
        /// Compact merges executes the task queue
        /// </summary>
        /// <returns></returns>
        public void ProcessTaskQueue()
        {
            // Action queue
            Shader_SVOTaskProcessor.Dispatch(0, 1, 1, 1);

            // Zero counter
            if (SVO_Tree != null) SVO_Tree.Buffer_Queue_Task.SetCounterValue(0);
        }

        public void ProcessMips()
        {
            Shader_SVOMipProcessor.Dispatch(0, 256, 1, 1);

            // Zero counter
            if (SVO_Tree != null) SVO_Tree.Buffer_Queue_Mip.SetCounterValue(0);
        }


        /// <summary>
        /// Clears entirety of both brick arrays
        /// </summary>
        public void ClearBrickArrays()
        {
            Shader_InsertVoxelColourList.Dispatch(4, 384, 384, 1);
        }


        /// <summary>
        /// Copy encoder reference to local variable
        /// </summary>
        /// <param name="enc"></param>
        public void SetEncoderForCallbacks(Nigiri_MeshEncoder enc)
        {
            encoderCallback = enc;
        }


        /// <summary>
        /// Required OctreeManager callback
        /// </summary>
        /// <param name="tree"></param>
        public void ManagerCallbackUpdateSVORefence()
        {
            // Set octree parameters
            UpdateSVOParams(
                OctreeManager.ReturnTree(),
                OctreeManager.Instance().shadowStrength,
                OctreeManager.Instance().OctreeAreaSize,
                OctreeManager.Instance().OctreeMaxDepth,
                OctreeManager.Instance().nodeSize,
                OctreeManager.Instance().nodeResolution);

            // Reset all the resources and values to GPU
            SetGlobalsToGPU();
        }

        #region IDisposable + Unity Scripted Destruction support

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                // Final cleanup code goes here
                listInsertBuffer?.Dispose();
                listInsertStatus?.Dispose();
                insertionRequest?.Clear();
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
        #endregion
    }

}


