/// <summary>
/// NKLI     : Nigiri - SVO Raytracer
/// Copywrite: Abigail Sara Hocking of Newbury, 2020.
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Random = UnityEngine.Random;
using NKLI.Nigiri.Denoiser;
using UnityEngine.XR;

namespace NKLI.Nigiri.SVO
{
    public class Raytracer : ScriptableObject, IDisposable
    {
        // Read-only properties
        public bool Initialied { get; private set; }
        public Tree SVO_Tree { get; private set; }
        public float GI_Area_Size { get; private set; }

        private Light directionalLight;

        private Camera attachedCamera;

        //PRIVATE FIELDS
        private Camera scene_view_camera;
        private Vector3 last_camera_position;
        private Quaternion last_camera_rotation;
        private Matrix4x4 worldspace_frustum_corners;

        [SerializeField]
        private ComputeShader Shader_DiffuseTrace;
        private ComputeShader Shader_ShadowTrace;
        [SerializeField]
        private ComputeShader Shader_SpecularTrace;

        [SerializeField]
        private ComputeShader Shader_DepthDebugTrace;
        [SerializeField]
        private ComputeShader Shader_Blend;
        [SerializeField]
        private ComputeShader Shader_Slice;
        private ComputeShader Shader_denoise_energyCalc;

        public Material upScaleMaterial;
        public Texture2D blueNoise;
        private int groups_x, groups_x_subd;
        private int groups_y, groups_y_subd;
        private int path_tracing_kernel;
        private int path_blending_kernel;

        // Deep profiling performance samplers
        private UnityEngine.Profiling.CustomSampler ProfilerSamplerShadowTraceCPU;
        private UnityEngine.Profiling.CustomSampler ProfilerSamplerShadowTraceGPU;
        private UnityEngine.Profiling.CustomSampler ProfilerSamplerDiffuseTraceCPU;
        private UnityEngine.Profiling.CustomSampler ProfilerSamplerDiffuseTraceGPU;
        private UnityEngine.Profiling.CustomSampler ProfilerSamplerSpecularTraceCPU;
        private UnityEngine.Profiling.CustomSampler ProfilerSamplerSpecularTraceGPU;


        [Serializable]
        public struct BlendRenderTexture
        {
            public RenderTexture newFrame;
            public RenderTexture convergedFrames;
            public RenderTexture convergedFramesBlurred;
            public RenderTexture convergedFramesBlurred2;


            RenderTexture CheckTextures(RenderTexture checkThis, Camera scene_view_camera, RenderQuality _quality = null)
            {
                int subd = 1;
                if (_quality != null) { subd = _quality.subsamplingRatio; };
                if (!checkThis || checkThis.width != scene_view_camera.pixelWidth / subd || checkThis.height != scene_view_camera.pixelHeight / subd)
                {
                    if (checkThis != null) checkThis.Release();

                    checkThis = new RenderTexture((int)(scene_view_camera.pixelWidth / subd), (int)(scene_view_camera.pixelHeight / subd), 0,
                RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);

                    if (scene_view_camera.stereoEnabled)
                        checkThis.vrUsage = VRTextureUsage.TwoEyes;

                    checkThis.enableRandomWrite = true;
                    checkThis.Create();
                    checkThis.filterMode = FilterMode.Point;

                }
                return checkThis;
            }
            public void CheckTextures(Camera scene_view_camera, RenderQuality _quality)
            {
                this.newFrame = CheckTextures(this.newFrame, scene_view_camera, _quality);
                this.convergedFrames = CheckTextures(this.convergedFrames, scene_view_camera, _quality);
                this.convergedFramesBlurred = CheckTextures(this.convergedFramesBlurred, scene_view_camera);
                this.convergedFramesBlurred2 = CheckTextures(this.convergedFramesBlurred2, scene_view_camera);

            }
            public void ReleaseAndClear()
            {
                if (this.newFrame != null) this.newFrame.Release();
                if (this.convergedFrames != null) this.convergedFrames.Release();
                if (this.convergedFramesBlurred != null) this.convergedFramesBlurred.Release();
                if (this.convergedFramesBlurred2 != null) this.convergedFramesBlurred2.Release();

            }

        }

        public BlendRenderTexture _GI;
        public BlendRenderTexture _Reflection;
        public BlendRenderTexture _Shadows;
        private RenderTexture _BackfaceDepth;


        public RenderTexture _Shadow3DTexture;
        public RenderTexture[] _Shadow3DTextureArray;
        public RenderTexture _Shadow3DTextureFar;



        float _prevDeltaTimeGI;
        float _prevDeltaTimeR;
        float _prevDeltaTimeS;
        float _prevDeltaTimeAO;
        public SSRT ssrt;
        public void Create(Camera _camera, Light _directionalLight, RenderQuality quality)
        {
            try
            {
                // SSRT = FindObjectOfType<SSRT>();
                // Load encode shader
                Shader_DiffuseTrace = Resources.Load("SVORaytracer/NKLI_Nigiri_DiffuseTrace") as ComputeShader;
                if (Shader_DiffuseTrace == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_DiffuseTrace'");

                Shader_DepthDebugTrace = Resources.Load("SVORaytracer/NKLI_Nigiri_DepthTrace") as ComputeShader;
                if (Shader_DepthDebugTrace == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_DepthTrace'");

                Shader_SpecularTrace = Resources.Load("SVORaytracer/NKLI_Nigiri_SpecularTrace") as ComputeShader;
                if (Shader_SpecularTrace == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_SpecularTrace'");


                Shader_ShadowTrace = Resources.Load("SVORaytracer/NKLI_Nigiri_ShadowTrace3DTexture") as ComputeShader;
                if (Shader_ShadowTrace == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_ShadowTrace3D'");


                upScaleMaterial = new Material(Shader.Find("Hidden/UpScaler"));

                Shader_Blend = Resources.Load("SVORaytracer/NKLI_Nigiri_SVOBlend") as ComputeShader;
                if (Shader_Blend == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_SVOBlend'");


                Shader_Slice = Resources.Load("SVORaytracer/NKLI_Nigiri_CopyVolumeSlice") as ComputeShader;
                if (Shader_Slice == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_CopyVolumeSlice'");
                //  BlendMaterial = new Material(Shader.Find("Hidden/Combine"));


                //DOES NOT WORK AS WELL AS FRAGMENT
                // Shader_Reproject = Resources.Load("NKLI_Nigiri_Reprojection") as ComputeShader;
                // if (Shader_Reproject == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_NKLI_Nigiri_Reproject'");

                // Shader_Reproject = Shader.Find("Hidden/Reprojector_2");
                // if (Shader_Reproject == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_NKLI_Nigiri_Reproject'");

                // if (reprojectMaterial == null) reprojectMaterial = new Material(Shader_Reproject);

                // Binds to SVO
                SVO_Tree = OctreeManager.CreateTree();

                if (_camera != null)
                {
                    attachedCamera = _camera;
                }

                directionalLight = _directionalLight;

                // Sets values
                GI_Area_Size = OctreeManager.Instance().OctreeAreaSize;
                nodeSize = OctreeManager.Instance().nodeSize;
                nodeResolution = OctreeManager.Instance().nodeResolution;

                //Path tracing;
                path_tracing_kernel = Shader_DiffuseTrace.FindKernel("PathTrace");
                //Gi and Reflection Blend;

                path_blending_kernel = Shader_Blend.FindKernel("Blend");

                ssrt = OctreeManager.CreateSSRT(this, attachedCamera);

                Setup(attachedCamera, quality);

#if UNITY_2020_1_OR_NEWER
                ProfilerSamplerDiffuseTraceCPU = UnityEngine.Profiling.CustomSampler.Create("[CPU] Diffuse trace", true);
                ProfilerSamplerDiffuseTraceGPU = UnityEngine.Profiling.CustomSampler.Create("[GPU] Diffuse trace", true);
                ProfilerSamplerShadowTraceCPU = UnityEngine.Profiling.CustomSampler.Create("[CPU] Shadow trace", true);
                ProfilerSamplerShadowTraceGPU = UnityEngine.Profiling.CustomSampler.Create("[GPU] Shadow trace", true);
                ProfilerSamplerSpecularTraceCPU = UnityEngine.Profiling.CustomSampler.Create("[CPU] Specular trace", true);
                ProfilerSamplerSpecularTraceGPU = UnityEngine.Profiling.CustomSampler.Create("[GPU] Specular trace", true);
#else
                ProfilerSamplerDiffuseTraceCPU = UnityEngine.Profiling.CustomSampler.Create("[CPU] Diffuse trace");
                ProfilerSamplerDiffuseTraceGPU = UnityEngine.Profiling.CustomSampler.Create("[GPU] Diffuse trace");
                ProfilerSamplerShadowTraceCPU = UnityEngine.Profiling.CustomSampler.Create("[CPU] Shadow trace");
                ProfilerSamplerShadowTraceGPU = UnityEngine.Profiling.CustomSampler.Create("[GPU] Shadow trace");
                ProfilerSamplerSpecularTraceCPU = UnityEngine.Profiling.CustomSampler.Create("[CPU] Specular trace");
                ProfilerSamplerSpecularTraceGPU = UnityEngine.Profiling.CustomSampler.Create("[GPU] Specular trace");
#endif

                Initialied = true;
            }
            catch (Exception ex)
            {
                Debug.LogError("NKLI.Nigiri.SVO.Raytracer failed to initialize" + Environment.NewLine + ex.Message + Environment.NewLine + ex.StackTrace);
                Initialied = false;
            }
        }

        //World space node size;
        public float nodeSize;
        public float nodeResolution;

        public UnityEngine.UI.Text debugText;

        public Nigiri.RenderQuality _quality;
        Matrix4x4 viewProjectionMatrix;

        public void SetMatrixes()
        {
            // var worldToCameraMatrix = scene_view_camera.worldToCameraMatrix;
            // Shader_DiffuseTrace.SetMatrix("_CameraToWorldMatrix", worldToCameraMatrix.inverse);
            // var projectionMatrix = GL.GetGPUProjectionMatrix(scene_view_camera.projectionMatrix, false);

            // Shader_DiffuseTrace.SetMatrix("_CameraToWorldL", scene_view_camera.cameraToWorldMatrix);
            // Shader_DiffuseTrace.SetMatrix("_CameraInverseProjectionL", scene_view_camera.projectionMatrix.inverse);
            // Shader_SpecularTrace.SetMatrix("_CameraToWorldL", scene_view_camera.cameraToWorldMatrix);
            // Shader_SpecularTrace.SetMatrix("_CameraInverseProjectionL", scene_view_camera.projectionMatrix.inverse);
            // Shader_DepthDebugTrace.SetMatrix("_CameraToWorldL", scene_view_camera.cameraToWorldMatrix);
            // Shader_DepthDebugTrace.SetMatrix("_CameraInverseProjectionL", scene_view_camera.projectionMatrix.inverse);
            // Shader_DiffuseTrace.SetMatrix("_CameraInverseProjectionL", viewProjectionMatrix.inverse);
            // Shader_ShadowTrace.SetMatrix("_CameraInverseProjectionL", viewProjectionMatrix.inverse);
            // Shader_SpecularTrace.SetMatrix("_CameraInverseProjectionL", viewProjectionMatrix.inverse);
            // Shader_DepthDebugTrace.SetMatrix("_CameraInverseProjectionL", viewProjectionMatrix.inverse);
            // viewProjectionMatrix = projectionMatrix * worldToCameraMatrix;
            // Shader_DiffuseTrace.SetMatrix("_CameraToWorldL", projectionMatrix.inverse);
            // Shader_ShadowTrace.SetMatrix("_CameraToWorldL", projectionMatrix.inverse);
            // Shader_SpecularTrace.SetMatrix("_CameraToWorldL", projectionMatrix.inverse);
            // Shader_DepthDebugTrace.SetMatrix("_CameraToWorldL", projectionMatrix.inverse);

            //  ssrtMaterial.SetMatrix("_LastFrameViewProjectionMatrix", lastFrameViewProjectionMatrix);
            //  ssrtMaterial.SetMatrix("_LastFrameInverseViewProjectionMatrix", lastFrameInverseViewProjectionMatrix);
        }
        public void SetBentNormal(RenderTexture rt)
        {
            Shader_DiffuseTrace.SetTexture(0, "_BentNormalWorld", rt);
            Shader_SpecularTrace.SetTexture(0, "_BentNormalWorld", rt);
            Shader_DepthDebugTrace.SetTexture(0, "_BentNormalWorld", rt);
            Shader_Blend.SetTexture(0, "_BentNormalWorld", rt);

        }

        public void SetPreviousTexture(RenderTexture rt)
        {
            Graphics.Blit(rt, _GI.convergedFrames);

        }

        void SetMatrixPrevious(ComputeShader shaderToSet)
        {
            shaderToSet.SetMatrix("CameraToWorldPrev", cameraToWorld);
            shaderToSet.SetMatrix("ProjectionPrevInverse", cameraInverseProjection);

        }


        Vector3 voxelSpaceOrigin;
        Vector3 voxelSpaceOriginFar;
        Vector3 previousVoxelSpaceOrigin;
        Vector3 voxelSpaceOriginDelta;

        void SetGlobals()
        {

            nearShadowDistance = _Shadow3DTexture.width * ((nodeSize) * ((int)_quality._shadowResolution)) / 2.0f;
            farShadowDistance = _Shadow3DTextureFar.width * ((nodeSize) * ((int)_quality._shadowResolution)) / 2.0f;
            farShadowDistance *= 2.0f;

            Shader.SetGlobalFloat("nodeSize", nodeSize);
            Shader.SetGlobalFloat("nodeDiameter", Mathf.Sqrt(3 * nodeSize));

            Shader.SetGlobalFloat("_shadowDistanceNear", nearShadowDistance);
            Shader.SetGlobalFloat("_shadowDistanceFar", farShadowDistance);


            Shader.SetGlobalTexture("_ShadowTexture", _Shadow3DTexture);
            Shader.SetGlobalTexture("_ShadowTextureFar", _Shadow3DTextureFar);

            for (int i = 1; i <= 6; i++)
            {
                Shader.SetGlobalTexture("_ShadowTexture" + i, _Shadow3DTextureArray[i - 1]);

            }

            float interval =
    // nodeSize;

    (128 * nodeSize) / 8.0f;
            //     Mathf.Round(((128.0f * nodeSize) / 8.0f) / nodeSize) * nodeSize;                                             //The interval at which the voxel volume will be "locked" in world-space
            float intervalFar = 1;
            // _quality.voxelAreaSizeFar / 8.0f;                                             //The interval at which the voxel volume will be "locked" in world-space
            Vector3 origin;
            origin = attachedCamera.transform.position;

            //Lock the voxel volume origin based on the interval
            voxelSpaceOrigin = new Vector3(Mathf.Round(origin.x / interval) * interval, Mathf.Round(origin.y / interval) * interval, Mathf.Round(origin.z / interval) * interval);
            voxelSpaceOrigin += Vector3.one * nodeSize / 2.0f;
            voxelSpaceOriginFar = new Vector3(Mathf.Round(origin.x / intervalFar) * intervalFar, Mathf.Round(origin.y / intervalFar) * intervalFar, Mathf.Round(origin.z / intervalFar) * intervalFar);

            //Calculate how much the voxel origin has moved since last voxelization pass. Used for scrolling voxel data in shaders to avoid ghosting when the voxel volume moves in the world
            voxelSpaceOriginDelta = voxelSpaceOrigin - previousVoxelSpaceOrigin;
            Shader.SetGlobalVector("VoxelSpaceOrigin", voxelSpaceOrigin);
            Shader.SetGlobalVector("VoxelSpaceOriginDelta", voxelSpaceOriginDelta);
            Shader.SetGlobalVector("VoxelSpaceOriginFar", voxelSpaceOriginFar);
            previousVoxelSpaceOrigin = voxelSpaceOrigin;

        }
        void SetGlobalsEndFrame() { }

        Matrix4x4 cameraToWorld;

        Matrix4x4 leftToWorld;
        Matrix4x4 rightToWorld;

        Matrix4x4 cameraInverseProjection;
        Matrix4x4 leftEye;
        Matrix4x4 rightEye;

        void GenerateMatrixes()
        {
            if (scene_view_camera.stereoEnabled)
            {
                leftToWorld = scene_view_camera.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse;
                rightToWorld = scene_view_camera.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse;

                leftEye = scene_view_camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left).inverse;
                rightEye = scene_view_camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right).inverse;


            }
            else
            {
                cameraToWorld = scene_view_camera.cameraToWorldMatrix;
                cameraInverseProjection = scene_view_camera.projectionMatrix.inverse;

            }
        }

        void SetVariables(ComputeShader shaderToSet)
        {

        }

        void SetMatrix(ComputeShader shaderToSet)
        {
            // Causes occasional null-ref error
            if (scene_view_camera == null)
                return;

            if (SVO_Tree == null) SVO_Tree = OctreeManager.Instance().SVO; // Sub-optimal but avoids exceptions on resets




            shaderToSet.SetVector("camera_normal", scene_view_camera.transform.forward);
            shaderToSet.SetVector("camera_position", scene_view_camera.transform.position);

            shaderToSet.SetVector("VoxelSpaceOriginDelta", voxelSpaceOriginDelta);
            shaderToSet.SetVector("VoxelSpaceOriginFar", voxelSpaceOriginFar);
            shaderToSet.SetVector("VoxelSpaceOrigin", voxelSpaceOrigin);



            if (scene_view_camera.stereoEnabled)
            {

                shaderToSet.SetMatrix("_CameraToWorldL", leftToWorld);
                shaderToSet.SetMatrix("_CameraToWorldR", rightToWorld);

                shaderToSet.SetMatrix("_CameraInverseProjectionL", leftEye);
                shaderToSet.SetMatrix("_CameraInverseProjectionR", rightEye);
                shaderToSet.SetInt("stereoRender", 1);
                Shader_Blend.SetInt("stereoRender", 1);
            }
            else
            {
                Shader_Blend.SetInt("stereoRender", 0);
                Shader_Blend.SetMatrix("_CameraToWorldL", cameraToWorld);
                Shader_Blend.SetMatrix("_CameraInverseProjectionL", cameraInverseProjection);
                shaderToSet.SetInt("stereoRender", 0);
                shaderToSet.SetMatrix("_CameraToWorldL", cameraToWorld);
                shaderToSet.SetMatrix("_CameraInverseProjectionL", cameraInverseProjection);
                shaderToSet.SetMatrix("ProjectionMatrixInverse", cameraInverseProjection);
                shaderToSet.SetMatrix("CameraToWorld", cameraToWorld);

            }


        }
        string[] textureNames = new string[6];
        string[] textureNamesW = new string[6];
        void SetTextureNames()
        {

            for (int i = 1; i <= 6; i++)
            {
                textureNames[i - 1] = "_ShadowTexture" + i;
                textureNamesW[i - 1] = "_ShadowTexture" + i + "W";


            }


        }

        public void ApplyRenderSettings(ComputeShader shaderToSet, Nigiri.RenderQuality.gridMode grid, int gridsize)
        {


            shaderToSet.SetInt("_gridMode", (int)grid);
            shaderToSet.SetInt("_GridSize", gridsize);

            shaderToSet.SetFloat("nodeSize", nodeSize);
            shaderToSet.SetFloat("nodeResolution", nodeResolution);
            shaderToSet.SetFloat("nodeDiameter", Mathf.Sqrt(3 * nodeSize));

            shaderToSet.SetInt("VoxelBentNormal", _quality.voxelBentNormal ? 1 : 0);


            shaderToSet.SetInt("_ShadowTextureWidth", _Shadow3DTexture.width);
            shaderToSet.SetInt("_ShadowTextureFarWidth", _Shadow3DTextureFar.width);

            shaderToSet.SetFloat("_shadowDistanceNear", nearShadowDistance);

            shaderToSet.SetFloat("_shadowDistanceFar", farShadowDistance);

            shaderToSet.SetInt("amountOfCones", (int)_quality.amountOfCones);
            shaderToSet.SetInt("aniso", _quality.anisoMip ? 1 : 0);

            if (!tempTexture) tempTexture = new Texture2D(2, 2);
            shaderToSet.SetTexture(0, "_RayMask", tempTexture);

            shaderToSet.SetVector("sunColor", _quality.sunColor);
            shaderToSet.SetVector("skyColor", _quality.skyColor);
            shaderToSet.SetFloat("_skyInjection", _quality.skyInjection);
            shaderToSet.SetInt("_skyMode", (int)_quality.skyType);
            shaderToSet.SetFloat("_coneAngle", _quality.coneAngle);
            // shaderToSet.SetInt("_isFoveated", _quality.FoveatedRendering ? 1 : 0);
            shaderToSet.SetInt("_isPathtracer", (int)_quality.renderMode);
            shaderToSet.SetInt("_subsamplingRatio", (int)_quality.subsamplingRatio);


            shaderToSet.SetInt("_visualiseGI", _quality.VisualiseGI ? 1 : 0);
            shaderToSet.SetInt("_visualizeReflections", _quality.visualizeReflections ? 1 : 0);
            shaderToSet.SetInt("_visualizeVoxels", _quality.VisualizeVoxels ? 1 : 0);
            shaderToSet.SetInt("_visualizeWpos", _quality.visualizePosition ? 1 : 0);
            shaderToSet.SetInt("_visualizeVoxelNormals", _quality.VisualizeVoxelNormals ? 1 : 0);
            shaderToSet.SetInt("_visualizeVoxelAlpha", _quality.VisualizeVoxelAlpha ? 1 : 0);
            shaderToSet.SetFloat("_visualizePositionOffset", _quality.PushPullVoxelDebug);
            shaderToSet.SetInt("_visualizeShadows", _quality.visualizeShadows ? 1 : 0);
            shaderToSet.SetFloat("_traceShadows", _quality.traceShadows ? 1 : 0);
            shaderToSet.SetFloat("_visualizeCachedShadows", _quality.visualizeCachedShadows ? 1 : 0);


            Shader_Blend.SetInt("_visualiseGI", _quality.VisualiseGI ? 1 : 0);
            Shader_Blend.SetInt("_visualizeShadows", _quality.visualizeShadows ? 1 : 0);
            Shader_Blend.SetInt("_visualizeReflections", _quality.visualizeReflections ? 1 : 0);
            Shader_Blend.SetInt("_visualizeVoxels", _quality.VisualizeVoxels ? 1 : 0);
            Shader_Blend.SetInt("_visualizeWpos", _quality.visualizePosition ? 1 : 0);
            Shader_Blend.SetInt("_visualizeVoxelNormals", _quality.VisualizeVoxelNormals ? 1 : 0);
            Shader_Blend.SetInt("_visualizeVoxelAlpha", _quality.VisualizeVoxelAlpha ? 1 : 0);

            shaderToSet.SetFloat("_traceShadows", _quality.traceShadows ? 1 : 0);
            shaderToSet.SetFloat("TemporalBlend", 1.0f - _quality.temporalBlend);

            shaderToSet.SetFloat("maximumIterations", _quality.coneSamples);
            shaderToSet.SetFloat("_coneWidth", _quality.coneWidth);
            shaderToSet.SetFloat("_coneLength", _quality.coneLength);

            shaderToSet.SetInt("_maximumBounces", _quality.maximumBounces);

            shaderToSet.SetInt("depthStopOptimization", _quality.depthStopOptimization ? 1 : 0);
            shaderToSet.SetFloat("indirectLightingStrength", _quality.indirectLightingStrength);

            if (_quality.sunLight != null) shaderToSet.SetVector("sunLight", Vector3.Normalize(_quality.sunLight.transform.forward));
            else shaderToSet.SetVector("sunLight", new Vector3(80, 0, 0));

            shaderToSet.SetFloat("sunLightInjection", _quality.sunLightInjection);

            shaderToSet.SetFloat("rayStepReflection", (float)_quality.rayStepReflection);
            shaderToSet.SetFloat("rayOffsetReflection", (float)_quality.rayOffsetReflection);
            shaderToSet.SetFloat("rayStepGI", (float)_quality.rayStepGI);

            shaderToSet.SetFloat("rayOffsetGI", (float)_quality.rayOffsetGI);
            shaderToSet.SetFloat("BalanceGain", _quality.reflectionGain * 10);
            shaderToSet.SetFloat("maximumIterationsReflection", (float)_quality.reflectionSteps);

            shaderToSet.SetInt("DoReflections", _quality.traceReflections ? 1 : 0);
            shaderToSet.SetInt("_visualizeDepth", _quality.visualizeDepth ? 1 : 0);
            Shader_Blend.SetInt("_visualizeDepth", _quality.visualizeDepth ? 1 : 0);
            shaderToSet.SetInt("depthStopOptimizationReflection", _quality.optimizeReflections ? 1 : 0);
            shaderToSet.SetFloat("skyReflectionIntensity", _quality.skyReflectionIntensity);

            shaderToSet.SetFloat("GIGain", _quality.GIGain);
            shaderToSet.SetFloat("NearLightGain", _quality.NearLightGain);
            shaderToSet.SetFloat("OcclusionStrength", _quality.occlusionStrength);

            shaderToSet.SetInt("_rayBudgetRatio", (int)_quality.rayBudgetRatio + 1);

            shaderToSet.SetInt("_visualiseRayBudget", _quality.VisualiseRayBudget ? 1 : 0);
            Shader_Blend.SetInt("_visualiseRayBudget", _quality.VisualiseRayBudget ? 1 : 0);
            shaderToSet.SetInt("_NoiseFrame", _currentFrame);
            //_currentFrame++;
            shaderToSet.SetFloat("_giAreaSize", GI_Area_Size);
            shaderToSet.SetInt("_VoxelLevelToViz", _quality.VoxelLevelToViz);

            shaderToSet.SetTexture(0, "_ShadowTexture", _Shadow3DTexture);
            shaderToSet.SetTexture(0, "_ShadowTextureFar", _Shadow3DTextureFar);


            for (int i = 0; i < 6; i++)
            {
                shaderToSet.SetTexture(0, textureNames[i], _Shadow3DTextureArray[i]);

            }

        }


        void SetBuffer(ComputeShader shaderToSet)
        {

            shaderToSet.SetBuffer(0, "_nigiri_SVO", SVO_Tree.Buffer_SVO);
            //shaderToSet.SetBuffer(0, "_nigiri_SVO_Neighbours", SVO_Tree.Buffer_Neighbours);
            shaderToSet.SetTexture(0, "_nigiri_SVO_Brick_NodeRefRW", SVO_Tree.renderTextures.node_Brick_NodeRef_Texture);
        }
        RenderTexture Copy3DSliceToRenderTexture(RenderTexture source, int layer, int voxelSize)
        {
            RenderTexture render = new RenderTexture(voxelSize, voxelSize, 0, RenderTextureFormat.ARGB32);
            render.dimension = UnityEngine.Rendering.TextureDimension.Tex2D;
            render.enableRandomWrite = true;
            render.wrapMode = TextureWrapMode.Clamp;
            render.Create();

            Shader_Slice.SetTexture(0, "Input", source);
            Shader_Slice.SetInt("slice", layer);
            Shader_Slice.SetTexture(0, "Result", render);
            Shader_Slice.Dispatch(0, voxelSize, voxelSize, 1);

            return render;
        }

        Texture2D ConvertFromRenderTexture(RenderTexture rt, int voxelSize)
        {
            Texture2D output = new Texture2D(voxelSize, voxelSize);
            RenderTexture.active = rt;
            output.ReadPixels(new Rect(0, 0, voxelSize, voxelSize), 0, 0);
            output.Apply();
            return output;
        }


        void Save(RenderTexture textureToSave, String name, int voxelSize)
        {
#if UNITY_EDITOR
            Texture3D export = new Texture3D(voxelSize, voxelSize, voxelSize, TextureFormat.ARGB32, false);

            RenderTexture[] layers = new RenderTexture[voxelSize];
            for (int i = 0; i < voxelSize; i++)
                layers[i] = Copy3DSliceToRenderTexture(textureToSave, i, voxelSize);

            Texture2D[] finalSlices = new Texture2D[voxelSize];
            for (int i = 0; i < voxelSize; i++)
                finalSlices[i] = ConvertFromRenderTexture(layers[i], voxelSize);

            Texture3D output = new Texture3D(voxelSize, voxelSize, voxelSize, TextureFormat.ARGB32, true);
            output.filterMode = FilterMode.Trilinear;
            Color[] outputPixels = output.GetPixels();

            for (int k = 0; k < voxelSize; k++)
            {
                Color[] layerPixels = finalSlices[k].GetPixels();
                for (int i = 0; i < voxelSize; i++)
                    for (int j = 0; j < voxelSize; j++)
                    {
                        outputPixels[i + j * voxelSize + k * voxelSize * voxelSize] = layerPixels[i + j * voxelSize];
                    }
            }

            output.SetPixels(outputPixels);
            output.Apply();

            UnityEditor.AssetDatabase.CreateAsset(output, "Assets/" + name + ".asset");
#endif
        }


        void SetFrameInfo(ComputeShader shaderToSet, RenderTexture converged)
        {

            shaderToSet.SetFloat("_currentSample", _currentFrame);

            shaderToSet.SetTexture(path_tracing_kernel, "output", converged);

            shaderToSet.SetTextureFromGlobal(0, "_CameraDepthTexture", "_CameraDepthTexture");
            Shader_Blend.SetTextureFromGlobal(0, "_CameraDepthTexture", "_CameraDepthTexture");

            if (_BackfaceDepth != null)
            {
                shaderToSet.SetTexture(0, "_BackFaceDepthTex", _BackfaceDepth);
            }
            else
            {
                if (!tempTexture) tempTexture = new Texture2D(2, 2);
                shaderToSet.SetTexture(0, "_BackFaceDepthTex", tempTexture);
            }

            shaderToSet.SetFloat("Width", (float)_GI.newFrame.width);
            shaderToSet.SetFloat("Height", (float)_GI.newFrame.height);
            shaderToSet.SetTextureFromGlobal(0, "_CameraGBufferTexture0", "_CameraGBufferTexture0");
            shaderToSet.SetTextureFromGlobal(0, "_CameraGBufferTexture1", "_CameraGBufferTexture1");
            shaderToSet.SetTextureFromGlobal(0, "_CameraGBufferTexture2", "_CameraGBufferTexture2");
            shaderToSet.SetTextureFromGlobal(0, "_CameraGBufferTexture3", "_CameraGBufferTexture3");
            shaderToSet.SetTextureFromGlobal(0, "_CameraMotionVectorsTexture", "_CameraMotionVectorsTexture");

            shaderToSet.SetTexture(0, "_ReflectionTexture", _Reflection.newFrame);
            shaderToSet.SetTexture(0, "_GiTexture", _GI.newFrame);
            shaderToSet.SetTextureFromGlobal(0, "_BlueNoise", "NoiseTexture");

            shaderToSet.SetInt("_BlueNoiseWidth", 16);

            if (_quality.skyCube)
            {
                tempSkybox = null;
                shaderToSet.SetTexture(0, "_SkyBox", _quality.skyCube);

            }
            else
            {
                if (!tempSkybox) tempSkybox = new Cubemap(2, TextureFormat.RGBA32, false);
                shaderToSet.SetTexture(0, "_SkyBox", tempSkybox);
            }


        }


        public float movementSensitivity = .25f;
        private uint _currentSample = 0;
        public int _currentFrame = 0;

        //Samples per pixel to merge
        private uint sampleFrames = 5001;

        //Frames to sample with fast movement
        private uint fastSampleFrames = 100;

        RenderTexture newColorHistory, newMotionDepth;

        //Frames to sample
        private uint actualSampleFrames;
        bool hasMoved = false;
        Cubemap tempSkybox;
        Texture2D tempTexture;


        //REDO
        public RenderTexture Trace2(RenderTexture source, RenderTexture destination, Lights lights, Denoiser.SVGF denoiser)
        {
            //Check Textures
            //Trace New Frame and Reproject
            //Blend Frame with Old
            //Upscale Trace if Needed
            //Blend With Scene
            //Store Frame Info for Reprojection
            return destination;
        }
        float nearShadowDistance;
        float farShadowDistance;
        public void UpdateShadows(Lights lights)
        {



            for (int i = 0; i < 6; i++)
            {
                Shader_ShadowTrace.SetTexture(0, textureNamesW[i], _Shadow3DTextureArray[i]);

            }

            if (_currentSample % 10 == 0)
            {
#if UNITY_EDITOR
                ProfilerSamplerShadowTraceCPU.Begin();
#endif
                SetMatrix(Shader_ShadowTrace);
                SetBuffer(Shader_ShadowTrace);
                Shader_ShadowTrace.SetTextureFromGlobal(0, "_BlueNoise", "NoiseTexture");
                ApplyRenderSettings(Shader_ShadowTrace, _quality.giGrid, 0);
                Shader_ShadowTrace.SetTexture(0, "_ShadowTextureW", _Shadow3DTexture);
                Shader_ShadowTrace.SetTexture(0, "_ShadowTexture", _Shadow3DTexture);
                Shader_ShadowTrace.SetFloat("_shadowAreaDistance", nearShadowDistance);
                Shader_ShadowTrace.SetInt("_TraceCenter", 1);

                Shader_ShadowTrace.SetInt("_BlueNoiseWidth", 16);
#if UNITY_EDITOR
                ProfilerSamplerShadowTraceCPU.End();
#endif

                lights.InitLights(Shader_ShadowTrace, _quality);

#if UNITY_EDITOR
                ProfilerSamplerShadowTraceGPU.Begin();
#endif
                Shader_ShadowTrace.Dispatch(path_tracing_kernel, _Shadow3DTexture.width / 8, _Shadow3DTexture.width / 8, _Shadow3DTexture.width / 8);
#if UNITY_EDITOR
                ProfilerSamplerShadowTraceGPU.End();
#endif

                _Shadow3DTexture.GenerateMips();
            }

            if (_currentSample % 45 == 0)
            {
#if UNITY_EDITOR
                ProfilerSamplerShadowTraceCPU.Begin();
#endif
                // SetMatrix(Shader_ShadowTrace);
                SetBuffer(Shader_ShadowTrace);
                // Shader_ShadowTrace.SetTextureFromGlobal(0, "_BlueNoise", "NoiseTexture");
                // ApplyRenderSettings(Shader_ShadowTrace, _quality.giGrid, 0);
                Shader_ShadowTrace.SetTexture(0, "_ShadowTextureW", _Shadow3DTextureFar);
                Shader_ShadowTrace.SetTexture(0, "_ShadowTexture", _Shadow3DTextureFar);

                Shader_ShadowTrace.SetFloat("_shadowAreaDistance", farShadowDistance);
                Shader_ShadowTrace.SetInt("_TraceCenter", 0);

                // Shader_ShadowTrace.SetInt("_BlueNoiseWidth", 16);
#if UNITY_EDITOR
                ProfilerSamplerShadowTraceCPU.End();
#endif

                lights.InitLights(Shader_ShadowTrace, _quality);

#if UNITY_EDITOR
                ProfilerSamplerShadowTraceGPU.Begin();
#endif
                Shader_ShadowTrace.Dispatch(path_tracing_kernel, _Shadow3DTextureFar.width / 8, _Shadow3DTextureFar.width / 8, _Shadow3DTextureFar.width / 8);
#if UNITY_EDITOR
                ProfilerSamplerShadowTraceGPU.End();
#endif

                _Shadow3DTextureFar.GenerateMips();

            }
            for (int i = 0; i < 6; i++)
            {
                if (_currentSample % (i + 1) == 0) _Shadow3DTextureArray[i].GenerateMips();
            }


            // if (_currentSample % 10 == 0)
            // {

            // }
            //}

        }
        void CreateShadowTextures()
        {
            if (_Shadow3DTexture == null)
            {
                int size3d = 128;
                _Shadow3DTexture = new RenderTexture(size3d, size3d, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                _Shadow3DTexture.enableRandomWrite = true;
                _Shadow3DTexture.dimension = UnityEngine.Rendering.TextureDimension.Tex3D;
                _Shadow3DTexture.volumeDepth = size3d;
                _Shadow3DTexture.useMipMap = true;
                _Shadow3DTexture.mipMapBias = 2.0f;
                _Shadow3DTexture.wrapMode = TextureWrapMode.Clamp;
                _Shadow3DTexture.autoGenerateMips = false;
                _Shadow3DTexture.Create();
                Debug.Log("Created 3D Texture");
            }

            if (_Shadow3DTextureFar == null)
            {
                int size3d = 256;
                _Shadow3DTextureFar = new RenderTexture(size3d, size3d, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                _Shadow3DTextureFar.enableRandomWrite = true;
                _Shadow3DTextureFar.dimension = UnityEngine.Rendering.TextureDimension.Tex3D;
                _Shadow3DTextureFar.volumeDepth = size3d;
                _Shadow3DTextureFar.useMipMap = true;
                _Shadow3DTexture.mipMapBias = 2.0f;

                _Shadow3DTextureFar.wrapMode = TextureWrapMode.Clamp;
                _Shadow3DTextureFar.autoGenerateMips = false;
                _Shadow3DTextureFar.Create();
                Debug.Log("Created 3D TextureFar");
            }
            if (_Shadow3DTextureArray == null)
            {
                _Shadow3DTextureArray = new RenderTexture[6];
                for (int i = 0; i < _Shadow3DTextureArray.Length; i++)
                {
                    int size3d = 128;
                    _Shadow3DTextureArray[i] = new RenderTexture(size3d, size3d, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                    _Shadow3DTextureArray[i].enableRandomWrite = true;
                    _Shadow3DTextureArray[i].dimension = UnityEngine.Rendering.TextureDimension.Tex3D;
                    _Shadow3DTextureArray[i].volumeDepth = size3d;
                    _Shadow3DTextureArray[i].useMipMap = true;
                    _Shadow3DTexture.mipMapBias = 2.0f;

                    _Shadow3DTextureArray[i].wrapMode = TextureWrapMode.Clamp;
                    _Shadow3DTextureArray[i].autoGenerateMips = false;
                    _Shadow3DTextureArray[i].Create();
                }
                Debug.Log("Created 3D Texture Array");
                SetTextureNames();

            }
        }
        public RenderTexture Trace(RenderTexture source, RenderTexture destination, Lights lights)
        {
            Vector3 thisFramePosition = attachedCamera.transform.position;
            if (source == null) return destination;
            if (Initialied)
            {
                //Check and Create Blendable Texture Groups
                _GI.CheckTextures(scene_view_camera, _quality);
                _Reflection.CheckTextures(scene_view_camera, _quality);

                SetThreadGroups();

                GenerateMatrixes();
                ssrt.UpdateMatrix(cameraToWorld, cameraInverseProjection, viewProjectionMatrix);
                upScaleMaterial.SetMatrix("ProjectionMatrixInverse", attachedCamera.projectionMatrix.inverse);

                if (_quality.saveTexture3D)
                {
                    Save(SVO_Tree.renderTextures.node_Brick_Colour_Texture, "node_Brick_Colour_Texture", 128);

                    Save(SVO_Tree.renderTextures.node_Brick_Normal_Texture, "node_Brick_Normal_Texture", 128);
                    _quality.saveTexture3D = false;
                }

                CreateShadowTextures();
                SetGlobals();

                UpdateShadows(lights);
                // GenerateMatrixes();

                {
                    DepthTrace(lights);

                    if (_quality.VisualizeVoxels || _quality.VisualizeVoxelAlpha || _quality.VisualizeVoxelNormals)
                    {
                        ResetBuffer();

                        Graphics.Blit(_Reflection.newFrame, destination);
                        return destination;
                    }
                    if (_quality.visualizeThickness)
                    {
                        ResetBuffer();

                        Graphics.Blit(_GI.newFrame, destination);

                        return destination;
                    }
                }






                // Shader_DiffuseTrace.SetMatrix("ProjectionMatrixInverse", attachedCamera.projectionMatrix.inverse);
                // Shader_DiffuseTrace.SetMatrix("CameraToWorld", attachedCamera.cameraToWorldMatrix);

                UpdateSSRTVariables();

                ssrt.Execute();

                GITrace(source, lights);


                ReflectionTrace(lights);

                BlendTrace(source, destination);

                if (debugText) debugText.text = "Samples : " + _currentSample;

                ResetBuffer();

                last_camera_position = attachedCamera.transform.position;
                last_camera_rotation = attachedCamera.transform.rotation;
                // Material_reprojection.SetMatrix("CameraToWorldPrev", attachedCamera.cameraToWorldMatrix);
                // Material_reprojection.SetMatrix("ProjectionPrevInverse", attachedCamera.projectionMatrix.inverse);
                //     Graphics.Blit(source, destination);


                prevViewProjectionMatrix = viewProjectionMatrix;
                ssrt.UpdateMatrixEndFrame(cameraToWorld, cameraInverseProjection, viewProjectionMatrix);

                SetMatrixPrevious(Shader_DiffuseTrace);
                SetMatrixPrevious(Shader_SpecularTrace);

                return destination;
            }
            return source;
        }

        private void SetThreadGroups()
        {
            groups_x = Mathf.CeilToInt((scene_view_camera.pixelRect.width) / 8.0f);
            groups_y = Mathf.CeilToInt((scene_view_camera.pixelRect.height) / 8.0f);


            groups_x_subd = Mathf.CeilToInt((scene_view_camera.pixelRect.width) / 8.0f);
            groups_y_subd = Mathf.CeilToInt((scene_view_camera.pixelRect.height) / 8.0f);
        }

        private void BlendTrace(RenderTexture source, RenderTexture destination)
        {


            //-------------------------------
            Shader_Blend.SetTexture(path_blending_kernel, "_SceneColor", source);
            // Shader_Blend.SetFloat("_giAreaSize", GI_Area_Size);

            // //SSRT
            // // if (SSRT != null) SSRT.SetGITexture(_GI.newFrame, this);
            if (scene_view_camera.stereoEnabled)
            {

                Shader_Blend.SetTextureFromGlobal(0, "_CameraGBufferTexture0", "_CameraGBufferTexture0");
                Shader_Blend.SetTextureFromGlobal(0, "_CameraGBufferTexture1", "_CameraGBufferTexture1");
                Shader_Blend.SetTextureFromGlobal(0, "_CameraGBufferTexture2", "_CameraGBufferTexture2");
                Shader_Blend.SetTextureFromGlobal(0, "_CameraGBufferTexture3", "_CameraGBufferTexture3");
                Shader_Blend.SetTextureFromGlobal(0, "_CameraReflectionsTexture", "_CameraReflectionsTexture");

                Shader_Blend.SetTexture(path_blending_kernel, "inputT", _GI.newFrame);
                Shader_Blend.SetTexture(path_blending_kernel, "output", destination);


                Shader_Blend.Dispatch(path_blending_kernel, groups_x, groups_y, 1);
            }
            else
            {

                Shader_Blend.SetTextureFromGlobal(0, "_CameraGBufferTexture0", "_CameraGBufferTexture0");
                Shader_Blend.SetTextureFromGlobal(0, "_CameraGBufferTexture1", "_CameraGBufferTexture1");
                Shader_Blend.SetTextureFromGlobal(0, "_CameraGBufferTexture2", "_CameraGBufferTexture2");
                Shader_Blend.SetTextureFromGlobal(0, "_CameraGBufferTexture3", "_CameraGBufferTexture3");
                Shader_Blend.SetTexture(path_blending_kernel, "output", destination);

                Shader_Blend.SetTexture(path_blending_kernel, "_ReflectionTexture", _Reflection.convergedFramesBlurred);
                Shader_Blend.SetTexture(path_blending_kernel, "_ShadowTexture", _Shadow3DTexture);
                Shader_Blend.SetTexture(path_blending_kernel, "_GiTexture", _GI.convergedFramesBlurred);
                // Shader_Blend.SetTexture(path_blending_kernel, "_ShadowTexture", _Shadows.convergedFramesBlurred);

                //  Shader_Blend.SetInt("_hasShadows", _quality.traceShadows ? 1 : 0);
                Shader_Blend.Dispatch(path_blending_kernel, groups_x, groups_y, 1);

            }
        }

        private void ReflectionTrace(Lights lights)
        {
#if UNITY_EDITOR
            ProfilerSamplerSpecularTraceCPU.Begin();
#endif
            SetMatrix(Shader_SpecularTrace);
            SetBuffer(Shader_SpecularTrace);


            ApplyRenderSettings(Shader_SpecularTrace, _quality.reflectionGrid, _quality.reflectionGridEmptySpace);

            SetFrameInfo(Shader_SpecularTrace, _Reflection.convergedFrames);
            lights.InitLights(Shader_SpecularTrace, _quality);

            //   SetViewMatrix();
            // Shader_SpecularTrace.SetMatrix("ProjectionMatrixInverse", attachedCamera.projectionMatrix.inverse);
            // Shader_SpecularTrace.SetMatrix("CameraToWorld", attachedCamera.cameraToWorldMatrix);
            Shader_SpecularTrace.SetFloat("TemporalBlend", 1.0f - _quality.temporalBlendReflections);
            Shader_SpecularTrace.SetInt("_ShadowCones", _quality.reflectionShadowCones);
            Shader_SpecularTrace.SetInt("_AgressiveTemporalTrace", _quality.agressiveTemporalReflectionTrace ? 1 : 0);
#if UNITY_EDITOR
            ProfilerSamplerSpecularTraceCPU.End();
#endif

#if UNITY_EDITOR
            ProfilerSamplerSpecularTraceGPU.Begin();
#endif
            Shader_SpecularTrace.Dispatch(path_tracing_kernel, groups_x_subd, groups_y_subd, 1);
#if UNITY_EDITOR
            ProfilerSamplerSpecularTraceGPU.End();
#endif

            {

                Graphics.Blit(_Reflection.newFrame, _Reflection.convergedFramesBlurred);
                // Graphics.Blit(_Reflection.convergedFramesBlurred2, _Reflection.convergedFramesBlurred, upScaleMaterial, 1);
                // Graphics.Blit(_Reflection.convergedFramesBlurred, _Reflection.convergedFramesBlurred2, upScaleMaterial, 2);
                // Graphics.Blit(_Reflection.convergedFramesBlurred2, _Reflection.convergedFramesBlurred, upScaleMaterial, 0);
                //  Graphics.Blit(_Reflection.convergedFramesBlurred2, _Reflection.convergedFramesBlurred, upScaleMaterial, 0);

                Graphics.Blit(_Reflection.newFrame, _Reflection.convergedFrames);

                //  Graphics.Blit(_Reflection.convergedFrames, _Reflection.convergedFramesBlurred, upScaleMaterial, 0);
                // Graphics.Blit(_Reflection.convergedFrames, _Reflection.convergedFramesBlurred);
                // Graphics.Blit(_Reflection.convergedFramesBlurred, _Reflection.convergedFramesBlurred2, upScaleMaterial);
                // Graphics.Blit(_Reflection.convergedFramesBlurred2, _Reflection.convergedFramesBlurred);
                // Graphics.Blit(_Reflection.convergedFramesBlurred, _Reflection.convergedFrames);


            }
        }
        void UpScaleTex(RenderTexture source)
        {
            RenderTexture currentDepth = RenderTexture.GetTemporary(_GI.newFrame.width, _GI.newFrame.height, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
            currentDepth.filterMode = FilterMode.Point;

            RenderTexture currentNormal = RenderTexture.GetTemporary(_GI.newFrame.width, _GI.newFrame.height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            currentNormal.filterMode = FilterMode.Point;

            Graphics.Blit(_GI.newFrame, currentDepth, upScaleMaterial, 3);
            upScaleMaterial.SetTexture("CurrentDepth", currentDepth);
            Graphics.Blit(_GI.newFrame, currentNormal, upScaleMaterial, 4);
            upScaleMaterial.SetTexture("CurrentNormal", currentNormal);


            if (_quality.blur)
            {
                Graphics.Blit(_GI.newFrame, _GI.convergedFramesBlurred2);
                Graphics.Blit(_GI.convergedFramesBlurred2, _GI.convergedFramesBlurred, upScaleMaterial, 1);
                Graphics.Blit(_GI.convergedFramesBlurred, _GI.convergedFramesBlurred2, upScaleMaterial, 2);
                Graphics.Blit(_GI.convergedFramesBlurred2, _GI.convergedFramesBlurred, upScaleMaterial, 0);

                Graphics.Blit(_GI.newFrame, _GI.convergedFrames);

            }
            else
            {
                // Graphics.Blit(_GI.newFrame, _GI.convergedFramesBlurred);
                Graphics.Blit(_GI.newFrame, _GI.convergedFramesBlurred, upScaleMaterial, 0);
                Graphics.Blit(_GI.newFrame, _GI.convergedFrames);


            }
            RenderTexture.ReleaseTemporary(currentDepth);
            RenderTexture.ReleaseTemporary(currentNormal);
        }
        private void GITrace(RenderTexture source, Lights lights)
        {
#if UNITY_EDITOR
            ProfilerSamplerDiffuseTraceCPU.Begin();
#endif
            SetMatrix(Shader_DiffuseTrace);
            SetBuffer(Shader_DiffuseTrace);
            ApplyRenderSettings(Shader_DiffuseTrace, _quality.giGrid, _quality.giGridEmptySpace);

            //Previous Frame Save;

            SetFrameInfo(Shader_DiffuseTrace, _GI.convergedFrames);
#if UNITY_EDITOR
            ProfilerSamplerDiffuseTraceCPU.End();
#endif

            lights.InitLights(Shader_DiffuseTrace, _quality);


            Shader_DiffuseTrace.SetInt("_AgressiveTemporalTrace", _quality.agressiveTemporalTrace ? 1 : 0);

#if UNITY_EDITOR
            ProfilerSamplerDiffuseTraceGPU.Begin();
#endif
            Shader_DiffuseTrace.Dispatch(path_tracing_kernel, groups_x_subd, groups_y_subd, 1);
#if UNITY_EDITOR
            ProfilerSamplerDiffuseTraceGPU.End();
#endif

            upScaleMaterial.SetInt("SubSampling", _quality.subsamplingRatio);
            upScaleMaterial.SetVector("_ScreenSize", new Vector4(_GI.convergedFramesBlurred.width, _GI.convergedFramesBlurred.height, 0, 0));
            upScaleMaterial.SetFloat("_BlurRadius", _quality.iterations);
            UpScaleTex(source);


        }

        private void DepthTrace(Lights lights)
        {
            int mode = 4;
            if (_quality.VisualizeVoxels) mode = 0;
            if (_quality.VisualizeVoxelAlpha) mode = 1;
            if (_quality.VisualizeVoxelNormals) mode = 2;
            if (mode > 3) return;
            SetMatrix(Shader_DepthDebugTrace);
            SetBuffer(Shader_DepthDebugTrace);
            //  lights.InitLights(Shader_DepthDebugTrace, _quality);

            //  Shader_DepthDebugTrace.Dispatch(path_tracing_kernel, groups_x, groups_x, 1);


            ApplyRenderSettings(Shader_DepthDebugTrace, _quality.giGrid, 0);

            SetFrameInfo(Shader_DepthDebugTrace, _GI.convergedFrames);
            if (_quality.VisualizeVoxels || _quality.VisualizeVoxelAlpha || _quality.VisualizeVoxelNormals)
            {
                lights.InitLights(Shader_DepthDebugTrace, _quality);
            }
            Shader_DepthDebugTrace.SetInt("_debugMode", mode);

            Shader_DepthDebugTrace.Dispatch(path_tracing_kernel, groups_x_subd, groups_y_subd, 1);
        }

        private void UpdateSSRTVariables()
        {
            if (_quality.VisualiseGI)
            {
                ssrt.debugMode = SSRT.DebugMode.GI;
                ssrt.lightOnly = true;
            }
            else
            {
                ssrt.debugMode = SSRT.DebugMode.Combined;
                ssrt.lightOnly = false;

            }

            ssrt.temporalResponse = (1.0f - _quality.temporalBlend);
            ssrt.power = _quality.SSRTAO / 8.0f;
            ssrt.stepCount = _quality.SSRTSteps;
            ssrt.rotationCount = _quality.SSRTCones;
            ssrt.GIBoost = _quality.SSRTGain;
            ssrt.GIBoostSecondary = _quality.GIGain;
            ssrt.radius = _quality.SSRTRadius;
        }

        public void Setup(Camera cam, RenderQuality quality)
        {
            cam.depthTextureMode |= DepthTextureMode.MotionVectors | DepthTextureMode.Depth;

            scene_view_camera = cam;



        }
        void SetViewMatrix()
        {

            Shader_SpecularTrace.SetMatrix("_CameraInverseProjectionPrevL", leftEye);
            Shader_SpecularTrace.SetMatrix("_CameraInverseProjectionPrevR", rightEye);
            Shader_SpecularTrace.SetMatrix("PrevViewProjectionMatrix", prevViewProjectionMatrix);
            Shader_SpecularTrace.SetMatrix("ViewProjectionMatrix", viewProjectionMatrix);
            Shader_SpecularTrace.SetMatrix("ProjectionMatrixInverse", cameraInverseProjection);
            Shader_SpecularTrace.SetMatrix("CameraToWorld", cameraToWorld);


        }

        private void ResetBuffer()
        {
            //if (_colorHistory != null) RenderTexture.ReleaseTemporary(_colorHistory);
            RenderTexture.ReleaseTemporary(newColorHistory);

            //if (_GI.convergedFrames != null) RenderTexture.ReleaseTemporary(newColorHistory);
            // _GI.convergedFrames = newColorHistory;

            //_colorHistory = newColorHistory;
            _currentFrame++;
            if (_BackfaceDepth != null) RenderTexture.ReleaseTemporary(_BackfaceDepth);

        }
        private Matrix4x4 prevViewProjectionMatrix;
        //  private Matrix4x4 viewProjectionMatrix;

        Camera _backFaceCamera;
        // int backfaceDepthDownsample = 1;
        public void RenderCustomDepth(Camera cam, RenderQuality quality)
        {
            if (!quality.visualizeThickness) return;
            // int downsampleBackFaceDepth = backfaceDepthDownsample + 1;
            int width = cam.pixelWidth / quality.subsamplingRatio;
            int height = cam.pixelHeight / quality.subsamplingRatio;
            _BackfaceDepth = RenderTexture.GetTemporary(width, height);

            if (_backFaceCamera == null)
            {
                GameObject cameraGameObject = new GameObject("BackFaceDepthCamera");
                cameraGameObject.hideFlags = HideFlags.HideAndDontSave;
                _backFaceCamera = cameraGameObject.AddComponent<Camera>();
                cameraGameObject.transform.parent = scene_view_camera.transform;

                _backFaceCamera.CopyFrom(scene_view_camera);
                _backFaceCamera.renderingPath = RenderingPath.Forward;
                _backFaceCamera.farClipPlane = (float)GI_Area_Size / 2;
                _backFaceCamera.enabled = false;
                _backFaceCamera.SetReplacementShader(Shader.Find("Hidden/SimpleBackfaceDepth"), null);
                _backFaceCamera.backgroundColor = new Color(1.0f, 1.0f, 1.0f, 1.0f);
                _backFaceCamera.clearFlags = CameraClearFlags.SolidColor;
                _backFaceCamera.depthTextureMode = DepthTextureMode.None;
                //_backFaceCamera.cullingMask = LayerMask.GetMask( "Everything");
            }
            _backFaceCamera.targetTexture = _BackfaceDepth;
            _backFaceCamera.Render();
        }

        /// <summary>
        /// Required OctreeManager callback
        /// </summary>
        /// <param name="tree"></param>
        public void ManagerCallbackUpdateSVORefence()
        {
            // Update reference
            SVO_Tree = OctreeManager.ReturnTree();

            // Reset these to match new manager values
            GI_Area_Size = OctreeManager.Instance().OctreeAreaSize;
            nodeSize = OctreeManager.Instance().nodeSize;
            nodeResolution = OctreeManager.Instance().nodeResolution;
        }

        #region IDisposable + Unity Scriped Destruction support
        private bool disposedValue = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    _GI.ReleaseAndClear();
                    _Reflection.ReleaseAndClear();
                    // if (_Shadow3DTexture != null) _Shadow3DTexture.Release();
                    // if (_Shadow3DTextureFar != null) _Shadow3DTextureFar.Release();
                    // if (_Shadow3DTextureArray != null)
                    // {
                    //     for (int i = 0; i < 6; i++)
                    //     {
                    //         if (_Shadow3DTextureArray[i] != null) _Shadow3DTextureArray[i].Release();
                    //     }
                    // }
                    // if (_GI.convergedFrames) _GI.convergedFrames.Release();
                    // if (_Reflection.convergedFrames) _Reflection.convergedFrames.Release();
                    OctreeManager.DestroySSRT(this, ssrt);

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

        ~Raytracer()
        {
            Dispose();
        }
        #endregion

    }
}
