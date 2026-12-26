/// <summary>
/// NKLI     : Nigiri - Denoiser
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using UnityEngine;
using UnityEngine.UI;

namespace NKLI.Nigiri.Denoiser
{
    //[RequireComponent(typeof(VelocityBuffer))]
    public class SVGF : ScriptableObject, IDisposable
    {
        // Read-only properties
        public Vector2Int RTDimensions { get; private set; }
        public long VRAM_Usage { get; private set; } // VRAM usage

        // Shaders
        [SerializeField]
        private Shader Shader_Reproject;
        [SerializeField]
        private Shader Shader_Moment;
        [SerializeField]
        private Shader Shader_aTrous;
        [SerializeField]
        private Shader Shader_Blit_Depth;

        // Materials
        // Material Material_BuildgBuffer;
        private Material Material_Reproject;
        private Material Material_Moment;
        private Material Material_aTrous;
        private Material Material_Blit_Depth;

        // Render textures
        RenderTexture RenderTexture_DummyOutput;
        // Reprojection inputs
        //RenderTexture gDirect; - Should be supplid by calling function
        //RenderTexture gIndirect; - Should be supplid by calling function
        public RenderTexture gPrevDirect;
        public RenderTexture gPrevIndirect;
        public RenderTexture gPrevMoments;
        public RenderTexture gHistoryLength;
        public RenderTexture gPrevLinearZ;
        // Reprojection outputs
        public RenderTexture OutDirectAlbedo;
        public RenderTexture OutIndirectAlbedo;
        public RenderTexture OutMoments;
        public RenderTexture OutHistoryLength;
        // Intermediary
        public RenderTexture IntermediaryDiffuse;
        public RenderTexture IntermediaryReflection;

        // MRT output buffers
        private RenderBuffer[] _rb_reproject;
        private RenderBuffer[] _rb_moment;
        private RenderBuffer[] _rb_atrous;

        // Denoising tuneables
        public float gAlpha = 0.0625f;
        public float gMomentsAlpha = 0.0625f;
        public float gPhiColor = 6.0f;
        public float gPhiNormal = 12.0f;
        public int gStepSize = 3;


        /// <summary>
        /// //////////////////////////////
        /// </summary>


        private static RenderBuffer[] mrt = new RenderBuffer[2];

        public Shader reprojectionShader;
        private Material reprojectionMaterial;
        private Matrix4x4[] reprojectionMatrix;
        private RenderTexture[] reprojectionBuffer;
        private int reprojectionIndex = 0;

        public enum Neighborhood
        {
            MinMax3x3,
            MinMax3x3Rounded,
            MinMax4TapVarying,
        };

        public Neighborhood neighborhood = Neighborhood.MinMax4TapVarying;
        public bool unjitterColorSamples = true;
        public bool unjitterNeighborhood = true;
        public bool unjitterReprojection = true;
        public bool useYCoCg = false;
        public bool useClipping = true;
        public bool useDilation = true;
        public bool useMotionBlur = true;
        public bool useOptimizations = true;

        [Range(0f, 1f)] public float feedbackMin = 0.88f;
        [Range(0f, 1f)] public float feedbackMax = 0.97f;

        public float motionBlurStrength = 1f;
        public bool motionBlurIgnoreFF = false;

        private Camera attachedCamera;

        ///
        /////////////////////////////////
        VelocityBuffer velocityBuffer;
        FrustumJitter frustrumJitter;

        /// <summary>
        /// Call this after instantiation to initialize the object
        /// </summary>
        /// <param name="cam"></param>
        /// <param name="width"></param>
        /// <param name="height"></param>
        public void Create(Camera cam, int width, int height)
        {
            // Sanity check input
            if (width == 0 || height == 0)
            {
                // Provide explanation
                Debug.LogError("[Nigiri] <NKLI.Nigiri.DeNoiser> Width and height must be non-zero");

                // Throw exception
                throw new Exception("[Nigiri] <NKLI.Nigiri.SVO.Voxelizer> Width and height must be non-zero");
            }

            // Load shader responsible for reprojection
            Shader_Reproject = Shader.Find("Hidden/NKLI_Nigiri_DeNoise_SVGF_Reprojection");
            if (Shader_Reproject == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_DeNoise_SVGF_Reprojection'");

            // Load shader responsible for reprojection
            Shader_Moment = Shader.Find("Hidden/NKLI_Nigiri_DeNoise_SVGF_Reprojection");
            if (Shader_Moment == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_DeNoise_SVGF_Reprojection'");

            // Load shader responsible for reprojection
            Shader_aTrous = Shader.Find("Hidden/NKLI_Nigiri_DeNoise_SVGF_aTrous");
            if (Shader_aTrous == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_DeNoise_SVGF_aTrous'");

            // Load shader responsible for blitting the depth texture for the next frame
            Shader_Blit_Depth = Shader.Find("Hidden/NKLI_Nigiri_DeNoise_Blit_CameraDepthTexture");
            if (Shader_Blit_Depth == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_DeNoise_Blit_CameraDepthTexture'");

            // Load reprojection shader
            reprojectionShader = Shader.Find("Hidden/NKLI_Nigiri_Denoise_TemporalReprojection");
            if (reprojectionShader == null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_Denoise_TemporalReprojection'");


            //Material_BuildgBuffer = new Material(Shader_BuildgBuffer);
            Material_Reproject = new Material(Shader_Reproject);
            Material_Moment = new Material(Shader_Moment);
            Material_aTrous = new Material(Shader_aTrous);
            Material_Blit_Depth = new Material(Shader_Blit_Depth);
            reprojectionMaterial = new Material(reprojectionShader);

            
            CreateRenderTextures(width, height);

            // We need motion vectors
            cam.depthTextureMode = DepthTextureMode.MotionVectors | DepthTextureMode.DepthNormals | DepthTextureMode.Depth;

            // Add velocity buffer managing component to camera
            velocityBuffer = cam.gameObject.GetComponent<VelocityBuffer>();
            if (velocityBuffer == null) velocityBuffer = cam.gameObject.AddComponent<VelocityBuffer>();
            velocityBuffer.hideFlags = HideFlags.DontSave;

            // Add frustrum jitter managing component to camera
            frustrumJitter = cam.gameObject.GetComponent<FrustumJitter>();
            if (frustrumJitter == null) frustrumJitter = cam.gameObject.AddComponent<FrustumJitter>();
            frustrumJitter.hideFlags = HideFlags.DontSave;

            attachedCamera = cam;

        }


        /// <summary>
        /// Recreates all RenderTextures
        /// </summary>
        /// <param name="width"></param>
        /// <param name="height"></param>
        void CreateRenderTextures(int width, int height)
        {
            if (RenderTexture_DummyOutput != null) RenderTexture_DummyOutput.Release();
            if (gPrevDirect != null) gPrevDirect.Release();
            if (gPrevIndirect != null) gPrevIndirect.Release();
            if (gPrevMoments != null) gPrevMoments.Release();
            if (gHistoryLength != null) gHistoryLength.Release();
            if (gPrevLinearZ != null) gPrevLinearZ.Release();
            if (OutDirectAlbedo != null) OutDirectAlbedo.Release();
            if (OutIndirectAlbedo != null) OutIndirectAlbedo.Release();
            if (OutMoments != null) OutMoments.Release();
            if (IntermediaryDiffuse != null) IntermediaryDiffuse.Release();
            if (OutHistoryLength != null) OutHistoryLength.Release();
            if (IntermediaryDiffuse != null) IntermediaryDiffuse.Release();
            if (IntermediaryReflection != null) IntermediaryReflection.Release();
            if (OutMoments != null) OutMoments.Release();
            VRAM_Usage = 0;

            // dummy output texture
            RenderTexture_DummyOutput = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf);
            // Reprojection inputs
            gPrevDirect = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            gPrevIndirect = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            gPrevMoments = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            gHistoryLength = new RenderTexture(width, height, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear);
            gPrevLinearZ = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            // Reprojection outputs
            OutDirectAlbedo = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            OutIndirectAlbedo = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            OutMoments = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            OutHistoryLength = new RenderTexture(width, height, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear);
            // Intermediary
            IntermediaryDiffuse = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            IntermediaryReflection = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);

            // Reprojection
            reprojectionBuffer = new RenderTexture[2];
            if (reprojectionBuffer[0] != null) reprojectionBuffer[0].Release();
            if (reprojectionBuffer[1] != null) reprojectionBuffer[1].Release();
            reprojectionBuffer[0] = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                filterMode = FilterMode.Bilinear
            };
            reprojectionBuffer[1] = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                filterMode = FilterMode.Bilinear
            };

            // Inputs
            SetRenderTextureParams(ref gPrevDirect);
            SetRenderTextureParams(ref gPrevIndirect);
            SetRenderTextureParams(ref gPrevMoments);
            SetRenderTextureParams(ref gHistoryLength);
            SetRenderTextureParams(ref gPrevLinearZ);
            // Outputs
            SetRenderTextureParams(ref OutDirectAlbedo);
            SetRenderTextureParams(ref OutIndirectAlbedo);
            SetRenderTextureParams(ref OutMoments);
            SetRenderTextureParams(ref OutHistoryLength);
            // Intermediary
            SetRenderTextureParams(ref IntermediaryDiffuse);
            SetRenderTextureParams(ref IntermediaryReflection);

            // VRAM Usage counter
            VRAM_Usage += width * height * 4 * 7 * 8;

            // Render texture dimensions
            RTDimensions = new Vector2Int(width, height);

            // Build MRT buffer for reprojection
            _rb_reproject = new RenderBuffer[4];
            _rb_reproject[0] = OutDirectAlbedo.colorBuffer;
            _rb_reproject[1] = OutIndirectAlbedo.colorBuffer;
            _rb_reproject[2] = OutMoments.colorBuffer;
            _rb_reproject[3] = OutHistoryLength.colorBuffer;

            // Build MRT buffer for moment filter
            _rb_moment = new RenderBuffer[2];
            _rb_moment[0] = OutDirectAlbedo.colorBuffer;
            _rb_moment[1] = OutIndirectAlbedo.colorBuffer;
        }

        /// <summary>
        /// Set render texture to point and clamp
        /// </summary>
        /// <param name="rt"></param>
        void SetRenderTextureParams(ref RenderTexture rt)
        {
            // This needs be Bilinear at a minimum for SMAA
            rt.filterMode = FilterMode.Bilinear;
            rt.wrapMode = TextureWrapMode.Clamp;

            VRAM_Usage += (long)rt.width * rt.height * bitValue(rt);
        }

        /// <summary>
        /// Update denoising parmeters
        /// </summary>
        /// <param name="_gAlpha"></param>
        /// <param name="_gMomentsAlpha"></param>
        /// <param name="_gPhiColor"></param>
        /// <param name="_gPhiNormal"></param>
        public void UpdateParams(float _gAlpha, float _gMomentsAlpha, float _gPhiColor, float _gPhiNormal, int _gStepSize)
        {
            gAlpha = _gAlpha;
            gMomentsAlpha = _gMomentsAlpha;
            gPhiColor = _gPhiColor;
            gPhiNormal = _gPhiNormal;
            gStepSize = _gStepSize;
        }


        public void Execute(Camera cam, ref RenderTexture diffuseTex, ref RenderTexture reflectionTex)
        {
            // Recreate RenderTextures if size mismatched
            if (reflectionTex.width != IntermediaryReflection.width || reflectionTex.height != IntermediaryReflection.height) CreateRenderTextures(reflectionTex.width, reflectionTex.height);

            // Reprojection
            ComputeReprojection(cam, diffuseTex, reflectionTex, out RenderTexture gDiffuse_project, out RenderTexture gReflection_project); // TODO - discern correct inputs for direct and indirect

            // Moment filter
            computeVarianceEstimate(gDiffuse_project, gReflection_project, out RenderTexture gDiffuse_moment, out RenderTexture gReflection_moment);

            // atrous filter
            ComputeAtrousDecomposition(gDiffuse_moment, gReflection_moment, out RenderTexture gDiffuse_atrous, out RenderTexture gReflection_atrous, 9);

            PerformTemporalResolv(cam, gDiffuse_atrous, diffuseTex);
            PerformTemporalResolv(cam, gReflection_atrous, reflectionTex);

            Graphics.Blit(gDiffuse_atrous, gPrevDirect);
            Graphics.Blit(gReflection_atrous, gPrevIndirect);

        }

        /// <summary>
        /// Executes reprojection pass
        /// </summary>
        /// <param name="cam"></param>
        /// <param name="gDirect"></param>
        /// <param name="gIndirect"></param>
        public void ComputeReprojection(Camera cam, RenderTexture gDirect, RenderTexture gIndirect, out RenderTexture output_gDirect, out RenderTexture output_gIndirect)
        {
            // Textures
            Material_Reproject.SetTexture("gDirect", gDirect);
            Material_Reproject.SetTexture("gIndirect", gIndirect);
            Material_Reproject.SetTexture("gPrevDirect", gPrevDirect);
            Material_Reproject.SetTexture("gPrevIndirect", gPrevIndirect);
            Material_Reproject.SetTexture("gPrevMoments", gPrevMoments);
            Material_Reproject.SetTexture("gPrevLinearZ", gPrevLinearZ);
            Material_Reproject.SetTexture("gHistoryLength", gHistoryLength);

            // Values
            Material_Reproject.SetFloat("gAlpha", gAlpha); // TODO - Figure out the correct input value
            Material_Reproject.SetFloat("gMomentsAlpha", gAlpha); // TODO - Figure out the correct input value

            // Execute shader
            Graphics.SetRenderTarget(_rb_reproject, RenderTexture_DummyOutput.depthBuffer);
            Graphics.Blit(null, Material_Reproject);

            // Blit prev inputs ready for next frame
            Graphics.Blit(OutDirectAlbedo, gPrevDirect);
            Graphics.Blit(OutIndirectAlbedo, gPrevIndirect);
            Graphics.Blit(OutMoments, gPrevMoments);
            Graphics.Blit(null, gPrevLinearZ, Material_Blit_Depth);
            Graphics.Blit(OutHistoryLength, gHistoryLength);

            // Clear when we're done
            Graphics.ClearRandomWriteTargets();

            // Blit to provide unreferenced input for next process
            Graphics.Blit(OutDirectAlbedo, IntermediaryDiffuse);
            Graphics.Blit(OutIndirectAlbedo, IntermediaryReflection);

            // Assign outputs
            output_gDirect = IntermediaryDiffuse;
            output_gIndirect = IntermediaryReflection;
        }

        public void computeVarianceEstimate(RenderTexture gDirect, RenderTexture gIndirect, out RenderTexture output_gDirect, out RenderTexture output_gIndirect)
        {
            // Textures
            Material_Moment.SetTexture("gDirect", gDirect);
            Material_Moment.SetTexture("gIndirect", gIndirect);
            Material_Moment.SetTexture("gMoments", OutMoments);
            Material_Moment.SetTexture("gHistoryLength", gHistoryLength);

            // Values
            Material_Moment.SetFloat("gPhiColor", gPhiColor); // TODO - Figure out the correct input value
            Material_Moment.SetFloat("gPhiNormal", gPhiNormal); // TODO - Figure out the correct input value

            // Execute shader
            Graphics.SetRenderTarget(_rb_moment, RenderTexture_DummyOutput.depthBuffer);
            Graphics.Blit(null, Material_Moment);

            // Blit prev inputs ready for next frame

            // Clear when we're done
            Graphics.ClearRandomWriteTargets();

            // Blit to provide unreferenced input for next process
            Graphics.Blit(OutDirectAlbedo, IntermediaryDiffuse);
            Graphics.Blit(OutIndirectAlbedo, IntermediaryReflection);

            // Assign outputs
            output_gDirect = IntermediaryDiffuse;
            output_gIndirect = IntermediaryReflection;
        }

        public void ComputeAtrousDecomposition(RenderTexture gDirect, RenderTexture gIndirect, out RenderTexture output_gDirect, out RenderTexture output_gIndirect, int iterations)
        {
            // - depth normals
            Material_aTrous.SetTexture("gHistoryLength", gHistoryLength);
            // Values
            Material_aTrous.SetInt("gStepSize", gStepSize);
            Material_aTrous.SetFloat("gPhiColor", gPhiColor);
            Material_aTrous.SetFloat("gPhiNormal", gPhiNormal);

            // Prepare to iterate
            Graphics.Blit(gDirect, IntermediaryDiffuse);
            Graphics.Blit(gIndirect, IntermediaryReflection);

            // Iterate
            int bufferFlip = 0;
            for (int i = 0; i < iterations; i++)
            {
                // Build MRT buffer and assignments
                switch (bufferFlip)
                {
                    case 0:
                        // Textures
                        Material_aTrous.SetTexture("gDirect", IntermediaryDiffuse);
                        Material_aTrous.SetTexture("gIndirect", IntermediaryReflection);
                        // MRT targets
                        _rb_atrous = new RenderBuffer[2];
                        _rb_atrous[0] = OutDirectAlbedo.colorBuffer;
                        _rb_atrous[1] = OutIndirectAlbedo.colorBuffer;
                        break;
                    case 1:
                        // Textures
                        Material_aTrous.SetTexture("gDirect", OutDirectAlbedo);
                        Material_aTrous.SetTexture("gIndirect", OutIndirectAlbedo);
                        // MRT targets
                        _rb_atrous = new RenderBuffer[2];
                        _rb_atrous[0] = IntermediaryDiffuse.colorBuffer;
                        _rb_atrous[1] = IntermediaryReflection.colorBuffer;
                        break;
                }

                // Execute shader
                Graphics.SetRenderTarget(_rb_atrous, RenderTexture_DummyOutput.depthBuffer);
                Graphics.Blit(null, Material_aTrous);

                // Flip
                bufferFlip = (bufferFlip + 1) % (1);
            }

            // Blit prev inputs ready for next frame
            switch (bufferFlip)
            {
                case 0:
                    //Graphics.Blit(OutDirectAlbedo, gPrevDirect);
                    //Graphics.Blit(OutIndirectAlbedo, gPrevIndirect);
                    output_gDirect = OutDirectAlbedo;
                    output_gIndirect = OutIndirectAlbedo;
                    break;
                case 1:
                    //Graphics.Blit(IntermediaryDiffuse, gPrevDirect);
                    //Graphics.Blit(IntermediaryReflection, gPrevIndirect);
                    output_gDirect = IntermediaryDiffuse;
                    output_gIndirect = IntermediaryReflection;
                    break;
                default:
                    // We shouldn't ever reach here
                    output_gDirect = gDirect;
                    output_gIndirect = gIndirect;
                    break;
            }

            // Clear when we're done
            Graphics.ClearRandomWriteTargets();
        }


        /// <summary>
        /// Internal function for temporal reprojection
        /// </summary>
        public void FullScreenQuad()
        {
            GL.PushMatrix();
            GL.LoadOrtho();

            GL.Begin(GL.QUADS);
            GL.MultiTexCoord2(0, 0.0f, 0.0f);
            GL.Vertex3(0.0f, 0.0f, 0.0f); // BL

            GL.MultiTexCoord2(0, 1.0f, 0.0f);
            GL.Vertex3(1.0f, 0.0f, 0.0f); // BR

            GL.MultiTexCoord2(0, 1.0f, 1.0f);
            GL.Vertex3(1.0f, 1.0f, 0.0f); // TR

            GL.MultiTexCoord2(0, 0.0f, 1.0f);
            GL.Vertex3(0.0f, 1.0f, 0.0f); // TL

            GL.End();
            GL.PopMatrix();
        }


        void PerformTemporalResolv(Camera _camera, RenderTexture source, RenderTexture destination)
        {
            if (_camera.orthographic || _camera.depthTextureMode == DepthTextureMode.None || reprojectionMaterial == null)
            {
                Graphics.Blit(source, destination);
                if (_camera.depthTextureMode == DepthTextureMode.None)
                    _camera.depthTextureMode |= DepthTextureMode.Depth;
                return;
            }

            if (reprojectionMatrix == null || reprojectionMatrix.Length != 2)
                reprojectionMatrix = new Matrix4x4[2];
            if (reprojectionBuffer == null || reprojectionBuffer.Length != 2)
                reprojectionBuffer = new RenderTexture[2];

            int bufferW = source.width;
            int bufferH = source.height;

            Shader.DisableKeyword("MINMAX_3X3");
            Shader.DisableKeyword("MINMAX_3X3_ROUNDED");
            Shader.EnableKeyword("MINMAX_4TAP_VARYING");

            Shader.EnableKeyword("UNJITTER_COLORSAMPLES");
            Shader.EnableKeyword("UNJITTER_NEIGHBORHOOD");
            Shader.EnableKeyword("UNJITTER_REPROJECTION");


            Shader.DisableKeyword("USE_YCOCG");
            Shader.EnableKeyword("USE_CLIPPING");
            Shader.EnableKeyword("USE_DILATION");

            Shader.DisableKeyword("USE_MOTION_BLUR");
            Shader.DisableKeyword("USE_MOTION_BLUR_NEIGHBORMAX");
            Shader.EnableKeyword("USE_OPTIMIZATIONS");


            Matrix4x4 cameraP = _camera.GetPerspectiveProjection();
            Matrix4x4 cameraVP = cameraP * _camera.worldToCameraMatrix;

            float oneExtentY = Mathf.Tan(0.5f * Mathf.Deg2Rad * _camera.fieldOfView);
            float oneExtentX = oneExtentY * _camera.aspect;

            if (reprojectionIndex == -1)// bootstrap
            {
                reprojectionIndex = 0;
                reprojectionMatrix[reprojectionIndex] = cameraVP;
                Graphics.Blit(source, reprojectionBuffer[reprojectionIndex]);
            }

            int indexRead = reprojectionIndex;
            int indexWrite = (reprojectionIndex + 1) % 2;

            reprojectionMaterial.SetTexture("_VelocityBuffer", velocityBuffer.velocityBuffer);
            reprojectionMaterial.SetTexture("_VelocityNeighborMax", velocityBuffer.velocityNeighborMax);
            reprojectionMaterial.SetVector("_Corner", new Vector4(oneExtentX, oneExtentY, 0f, 0f));
            reprojectionMaterial.SetVector("_Jitter", frustrumJitter.activeSample);
            reprojectionMaterial.SetMatrix("_PrevVP", reprojectionMatrix[indexRead]);
            reprojectionMaterial.SetTexture("_MainTex", source);
            reprojectionMaterial.SetTexture("_PrevTex", reprojectionBuffer[indexRead]);
            reprojectionMaterial.SetFloat("_FeedbackMin", feedbackMin);
            reprojectionMaterial.SetFloat("_FeedbackMax", feedbackMax);
            reprojectionMaterial.SetFloat("_MotionScale", motionBlurStrength * (motionBlurIgnoreFF ? Mathf.Min(1f, 1f / velocityBuffer.timeScale) : 1f));

            // reproject frame n-1 into output + history buffer
            {
                mrt[0] = reprojectionBuffer[indexWrite].colorBuffer;
                mrt[1] = destination.colorBuffer;

                Graphics.SetRenderTarget(mrt, source.depthBuffer);
                reprojectionMaterial.SetPass(0);

                FullScreenQuad();

                reprojectionMatrix[indexWrite] = cameraVP;
                reprojectionIndex = indexWrite;
            }


        }

        int bitValue(RenderTexture x)
        {

            int bit = 0;
            switch (x.format)
            {
                case RenderTextureFormat.ARGBHalf:
                    bit = 16 * 4;
                    break;
                case RenderTextureFormat.RFloat:
                    bit = 32;
                    break;
                case RenderTextureFormat.RHalf:
                    bit = 16;
                    break;
                case RenderTextureFormat.ARGB32:
                    bit = 8 * 4;
                    break;
                case RenderTextureFormat.RGHalf:
                    bit = 16 * 2;
                    break;
                case RenderTextureFormat.R8:
                    bit = 8;
                    break;
                default:
                    break;
            }
            if (bit == 0)
                Debug.Log(bit + " " + x.name + " bit Value is 0, resolve");
            return bit;
        }


        #region IDisposable + Unity Scriped Destruction support
        private bool disposedValue = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // Destroy render textures
                    Helpers.DisposeTextureRef(ref RenderTexture_DummyOutput, false);
                    // Reprojection inputs
                    Helpers.DisposeTextureRef(ref gPrevDirect, false);
                    Helpers.DisposeTextureRef(ref gPrevIndirect, false);
                    Helpers.DisposeTextureRef(ref gPrevMoments, false);
                    Helpers.DisposeTextureRef(ref gHistoryLength, false);
                    Helpers.DisposeTextureRef(ref gPrevLinearZ, false);
                    // Reprojection outputs
                    Helpers.DisposeTextureRef(ref OutDirectAlbedo, false);
                    Helpers.DisposeTextureRef(ref OutIndirectAlbedo, false);
                    Helpers.DisposeTextureRef(ref OutMoments, false);
                    Helpers.DisposeTextureRef(ref OutHistoryLength, false);
                    // Intermediary
                    Helpers.DisposeTextureRef(ref IntermediaryDiffuse, false);
                    Helpers.DisposeTextureRef(ref IntermediaryReflection, false);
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

        ~SVGF()
        {
            Dispose();
        }
        #endregion

    }
}
