/// <summary>
/// NKLI     : Nigiri
/// Copyright: Abigail Sara Hocking of Newbury, 2021.
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using NKLI.Nigiri;
using NKLI.Nigiri.SVO;
using NKLI.Nigiri.SYS;
using RenderTextures = NKLI.Nigiri.RenderTextures;
using Helpers = NKLI.Nigiri.Helpers;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace NKLI
{
    [ExecuteInEditMode]
    [RequireComponent(typeof(Camera))]
    public class Nigiri_Camera : MonoBehaviour, IDisposable
    {
        //public RenderTexture fBufferStuff;

        //public float phiColor;
        //public float phiNormal;
        //public int step;

        //[Header("Preset Settings")]
        // -----------------------------------------------------------------------
#pragma warning disable UNT0013 // Remove invalid SerializeField attribute
        [SerializeField] public Preset _renderPreset;

        [ContextMenu("Load RenderQuality from Preset")]
        public void GetQuality()
        {
            if (!_renderPreset)
            {
                Debug.Log("Please assign a Render Preset before loading.");
                return;
            }

            _renderSettings = _renderPreset.containedQuality;
        }

        [ContextMenu("Save RenderQuality to Preset")]
        public void SetQuality()
        {
            if (!_renderPreset)
            {
                Debug.Log("Please assign a Render Preset before saving.");
                return;
            }
            _renderPreset.SetQualtity(_renderSettings);
        }
        // -----------------------------------------------------------------------

        public RenderQuality _renderSettings;

        //[Header("Color Settings")]


        //[Header("Volumetric Lighting")]

        [SerializeField] public bool renderVolumetricLighting;

        // Performance counters
        [Serializable]
        public struct FrameRate
        {
            public double Average;
            public double Last;

            [HideInInspector]
            public double PreciseAverage;
            [HideInInspector]
            public double PreciseLast;
            [HideInInspector]
            public int frameCount;
            [HideInInspector]
            public float dt;
        }
        public float updateRateSeconds = 4.0F;


        // Render counters
        [Serializable]
        public struct RenderCounts
        {
            public string SVOTreeNodesAllocated;
            public string SVOBrickNodesAllocated;
            public string SVOBricksPooled;
        }


        //[Header("Performance Counters")]
        //public FrameRate frameRate;

        [SerializeField] public RenderCounts octreeAllocation;
        ///END Performance counters

        //[Header("Debug Settings")]

        [SerializeField] public string ramUsed;

        [SerializeField] public string vramUsed;

        [SerializeField] public bool DoHDRScreenshot = false;

        [SerializeField] public bool DoPNGScreenshot = false;

        [SerializeField] public bool DoPassesScreenshot = false;

        [NonSerialized] bool resourcesInitialized = false;


        private Texture2D[] blueNoise;

        public Texture2D blueNoise512;


        //[Header("Render Textures")]

        // Scriptable objects
        public RenderTextures renderTextures;
        public Nigiri.SVO.Tree SVO;

        // Functional objects
        public Raytracer raytracer;
        public Lights lights;

        [NonSerialized] public NKLI_Nigiri_Volumetrics volumetrics;
        public Volumetrics_Settings volumetrics_Settings;

        [NonSerialized] public NKLI_Nigiri_ToneMapping toneMapping;
        public ToneMapping_Settings toneMapping_Settings;

        [NonSerialized] public SMAA smaa;
        public SMAA_Settings smaa_Settings = new SMAA_Settings();


        public Gradient _colorGradient;

        [NonSerialized] private Vector2Int textureResolution = new Vector2Int(0, 0);

        [NonSerialized] private int frameSwitch;

        Camera localCam;

        // Image resolution tracking
        [NonSerialized] private int cachedWidth;
        [NonSerialized] private int cachedHeight;

        // SVGF
        //Nigiri.Denoiser.SVGF denoiser;

        // GUI images to display processing status
        private Texture UXNigiriBusySymbol;
        private ComputeShader UXBlitBusySymbol;

        public static Nigiri_Camera Handle { get; private set; }
#pragma warning restore UNT0013 // Remove invalid SerializeField attribute

        void Awake()
        {
            Debug.Log("<Nigiri> Global Illumination System: (Development release!)");
        }


        /// <summary>
        /// Lazy Update() that only runs twice per second
        /// </summary>
        /// <returns></returns>
        void LazyUpdate()
        {
            //denoiser.gPhiColor = phiColor;
            //denoiser.gPhiNormal = phiNormal;
            //denoiser.gStepSize = step;

            // Write other counter data
            if (!(SVO is null))
            {
                octreeAllocation.SVOTreeNodesAllocated = SVO.FriendlyUsage_Tree_Nodes;
                octreeAllocation.SVOBrickNodesAllocated = SVO.FriendlyUsage_Brick_Nodes;
                octreeAllocation.SVOBricksPooled = SVO.FriendlyUsage_DeallocatedPooledBricks;
            }


            if (_renderSettings.matchSunColor) if (!(_renderSettings.sunLight is null)) _renderSettings.sunColor = _renderSettings.sunLight.color;
            if (_renderSettings.matchSkyColor)
            {
                switch (RenderSettings.ambientMode)
                {
                    case UnityEngine.Rendering.AmbientMode.Skybox:
                        if (RenderSettings.skybox.HasProperty("_SkyTint"))
                            _renderSettings.skyColor = RenderSettings.skybox.GetColor("_SkyTint");
                        else if (RenderSettings.skybox.HasProperty("_Tint"))
                            _renderSettings.skyColor = RenderSettings.skybox.GetColor("_Tint");
                        break;
                    case UnityEngine.Rendering.AmbientMode.Trilight:
                        _renderSettings.skyColor = RenderSettings.ambientEquatorColor;
                        break;
                    case UnityEngine.Rendering.AmbientMode.Flat:
                        _renderSettings.skyColor = RenderSettings.ambientSkyColor;
                        break;
                }
            }

            // This line goes at the end of update or OnRender
            ramUsed = "RAM Usage: " + ramUsage.ToString("F2") + " M";
            vramUsed = "VRAM Usage: " + vramUsage.ToString("F2") + " M";
        }




        /// <summary>
        /// We don't want to continue initialization until we know the OctreeManager is alive
        /// </summary>
        [NonSerialized]
        private bool waitingForOctree = true;
        private void OnEnable()
        {
            if (_colorGradient is null) _colorGradient = new Gradient();
            localCam = GetComponent<Camera>();
            localCam.renderingPath = RenderingPath.DeferredShading;
            Handle = this;
            if (toneMapping_Settings is null) toneMapping_Settings = new ToneMapping_Settings();
            if (volumetrics_Settings is null) volumetrics_Settings = new Volumetrics_Settings();
            if (_renderSettings is null) _renderSettings = new RenderQuality();

            if (localCam.actualRenderingPath == RenderingPath.Forward)
                localCam.depthTextureMode = DepthTextureMode.Depth;

            // Wait till Managers are up.
            waitingForOctree = true;
            Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(100); // Sometimes this breaks after a compile. This avoids it.

                    int antiDeadlock = 0;
                    while (!OctreeManager.Exists() && !ThreadManager.Exists())
                    {
                        await Task.Delay(100);

                        ++antiDeadlock;
                        if (antiDeadlock > 50) break;
                    }

                    ThreadManager.Instance().Enqueue(LazyEnable(), true);
                }
                catch (Exception ex)
                {
                    await Task.Delay(1000);
                    ThreadManager.Instance().Enqueue(() => Debug.LogError("<Nigiri> [Camera] Error occurred waiting for managers, (OctreeManager:" + OctreeManager.Exists() + ", ThreadManager:" + ThreadManager.Exists() + ")" + Environment.NewLine + ex));
                }
            });
        }


        void OnDisable()
        {
            lights?.Dispose();
            lights = null;

            // Remove hook
#if UNITY_EDITOR
            EditorApplication.update -= LazyUpdate;
            Dispose();
#endif
        }


        /// <summary>
        /// Actual initialization happens here
        /// </summary>
        private IEnumerator LazyEnable()
        {
            waitingForOctree = false;

            if (!localCam) localCam = GetComponent<Camera>();

            localCam.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.DepthNormals | DepthTextureMode.MotionVectors;


            // If the reference to the scenes directional light is missing we search for it.
            if (_renderSettings.sunLight is null)
            {
                Debug.Log("<Nigiri> Component doesn't have a sun assigned, attempting to locate a directional light");

                // Setup directional lighting
                bool directionalLightFound = false;
                foreach (Light light in Resources.FindObjectsOfTypeAll(typeof(Light)) as Light[])
                {
                    if (light.type == LightType.Directional)
                    {
                        _renderSettings.sunLight = light;
                        directionalLightFound = true;

                        Nigiri_VolumetricLight volumeLight = light.gameObject.GetComponent<Nigiri_VolumetricLight>();

                        if (volumeLight is null)
                        {
                            light.gameObject.AddComponent<Nigiri_VolumetricLight>();
                        }
                    }
                }

                if (!directionalLightFound)
                {
                    Debug.LogError("<Nigiri> Scene must have a main direction light added");
                    yield return null;
                }
            }

            // Ensure objects instantiated
            Setup();

            //Get blue noise textures
            blueNoise = new Texture2D[64];
            for (int i = 0; i < 64; i++)
            {
                string fileName = "HDR_RGBA_" + i.ToString();
                Texture2D blueNoiseTexture = Resources.Load("Textures/Blue Noise/16_16/" + fileName) as Texture2D;

                if (blueNoiseTexture is null)
                {
                    Debug.LogWarning("Unable to find noise texture \"Assets/Nigiri/Resources/Textures/Blue Noise/16_16/" + fileName + "\" for Nigiri!");
                }

                blueNoise[i] = blueNoiseTexture;

                blueNoise[i].filterMode = FilterMode.Point;
                blueNoise[i].wrapMode = TextureWrapMode.Clamp;
            }

            // Setup Busy symbol
            UXNigiriBusySymbol = Resources.Load("UI/Nigiri-Busy") as Texture;
            if (UXNigiriBusySymbol is null) throw new Exception("[Nigiri] failed to load image 'UI/Nigiri-Busy'");
            UXBlitBusySymbol = Resources.Load("UI/NKLI_Nigiri_Blit_BusySymbol") as ComputeShader;
            if (UXBlitBusySymbol is null) throw new Exception("[Nigiri] failed to load compute shader 'NKLI_Nigiri_Blit_BusySymbol'");

            // Run continuously in edit mode
#if UNITY_EDITOR
            EditorApplication.update += LazyUpdate;
            EditorApplication.QueuePlayerLoopUpdate();
#else
            // Lazy update loop that only runs twice per second
            InvokeRepeating("LazyUpdate", 0.5f, 0.5f);
#endif

            // Register for callbacks
            OctreeManager.RegisterForSystemCallbacks(this);

            yield return null;
        }


        /// <summary>
        /// Executed immediately before image render
        /// </summary>
        void OnPreRender()
        {
            //Volumetric Lighting
            if (renderVolumetricLighting && !(volumetrics is null))
            {
                volumetrics.PreRender(localCam);
            }
        }

        public bool shouldRender = true;
        /// <summary>
        ///  Executed immediately after image render
        /// </summary>
        /// <param name="source"></param>
        /// <param name="destination"></param>
        [ImageEffectOpaque] // -- If we want to run before or after transparent draw
        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!shouldRender)
            {
                Graphics.Blit(source, destination);
                return;
            }
            // If the octree is missing we blit and return
            if (waitingForOctree)
            {
                Graphics.Blit(source, destination);
                return;
            }

            if (!resourcesInitialized)
                Setup();

            //  raytracer.RenderCustomDepth(localCam, _renderSettings);

            if (cachedWidth != source.width || cachedHeight != source.height)
            {
                // Store values
                cachedWidth = source.width;
                cachedHeight = source.height;

                Setup();
            }

            // We run anti-aliasing before GI
            if (smaa_Settings.render)
            {
                // SMAA
                smaa?.Render(source);
            }

            //Fix stereo rendering matrix
            if (localCam.stereoEnabled)
            {
                // Left and Right Eye inverse View Matrices
                Matrix4x4 leftToWorld = localCam.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse;
                Matrix4x4 rightToWorld = localCam.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse;
                Shader.SetGlobalMatrix("_LeftEyeToWorld", leftToWorld);
                Shader.SetGlobalMatrix("_RightEyeToWorld", rightToWorld);

                Matrix4x4 leftEye = localCam.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left);
                Matrix4x4 rightEye = localCam.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right);

                // Compensate for RenderTexture...
                leftEye = GL.GetGPUProjectionMatrix(leftEye, true).inverse;
                rightEye = GL.GetGPUProjectionMatrix(rightEye, true).inverse;
                // Negate [1,1] to reflect Unity's CBuffer state
                leftEye[1, 1] *= -1;
                rightEye[1, 1] *= -1;

                Shader.SetGlobalMatrix("_LeftEyeProjection", leftEye);
                Shader.SetGlobalMatrix("_RightEyeProjection", rightEye);
            }
            //Fix stereo rendering matrix/


            raytracer._quality = _renderSettings;


            Shader.SetGlobalTexture("NoiseTexture", blueNoise[frameSwitch % blueNoise.Length]);

            //raytracer.blueNoise = blueNoise[frameSwitch % 7];

            if (smaa_Settings.render)
                renderTextures.gi = raytracer.Trace(smaa.RenderTexture_Output, renderTextures.gi, lights);
            else
                renderTextures.gi = raytracer.Trace(source, renderTextures.gi, lights);


            //Advance the frame counter
            frameSwitch = (frameSwitch + 1) % (blueNoise.Length);


            // Post-processing
            // ---------------------------------------------------------------------------------------------------

#if UNITY_EDITOR
            // Busy symbol
            if (!Application.isPlaying)
            {
                if (OctreeManager.octreeBusyStatus)
                {
                    UXBlitBusySymbol.SetTexture(0, "MainTex", renderTextures.gi);
                    UXBlitBusySymbol.SetTexture(0, "BusySymbol", UXNigiriBusySymbol);
                    UXBlitBusySymbol.Dispatch(0, 8, 8, 1);
                }
            }
#endif

            //Volumetric Lighting
            if (renderVolumetricLighting && !(volumetrics is null))
            {
                volumetrics.Render(renderTextures.gi, _renderSettings.visualizeVolumetricLight);

                // Tone mapping
                if (toneMapping_Settings.toneMapping)
                {
                    toneMapping.Render(volumetrics.RenderTexture_Output);
                    Graphics.Blit(toneMapping.RenderTexture_Output, destination);
                }
                else
                {
                    Graphics.Blit(volumetrics.RenderTexture_Output, destination);
                }
            }
            else
            {
                // Tone mapping
                if (toneMapping_Settings.toneMapping)
                {

                    toneMapping.Render(renderTextures.gi);
                    Graphics.Blit(toneMapping.RenderTexture_Output, destination);
                }
                else
                {
                    Graphics.Blit(renderTextures.gi, destination);
                }
            }


            // ---------------------------------------------------------------------------------------------------

            //Screenshots

            if (DoHDRScreenshot)
            {
                DoHDRScreenshot = false;
                SaveRTToFile(destination, true, "EXRTest");
                // StartCoroutine(CaptureScreen());
            }

            if (DoPNGScreenshot)
            {

                RenderTexture temp = new RenderTexture(localCam.pixelWidth, localCam.pixelHeight, 24);

                //  RenderTexture.GetTemporary(localCam.pixelWidth, localCam.pixelHeight, 0, RenderTextureFormat.ARGBHalf,
                //    RenderTextureReadWrite.Default, 1, RenderTextureMemoryless.None, localCam.stereoEnabled ? XRSettings.eyeTextureDesc.vrUsage : VRTextureUsage.None);
                // temp.filterMode = FilterMode.Bilinear;
                //temp.sRGB = true;
                Graphics.Blit(destination, temp);

                DoPNGScreenshot = false;
                SaveRTToFile(temp, false, "PNGTest");

                Destroy(temp);
            }

            if (DoPassesScreenshot)
            {

                RenderTexture temp = new RenderTexture(raytracer._GI.convergedFrames.width, raytracer._GI.convergedFrames.height, 24);

                string currentDateTime = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                Graphics.Blit(source, temp);
                SaveRTToFile(temp, false, currentDateTime + "_Pass_Albedo");
                //Destroy(temp);

                Graphics.Blit(raytracer._GI.convergedFrames, temp);
                SaveRTToFile(temp, false, currentDateTime + "_Pass_GI");
                //Destroy(temp);

                //temp = new RenderTexture(raytracer._Reflection.convergedFrames.width, raytracer._Reflection.convergedFrames.height, 24);
                Graphics.Blit(raytracer._Reflection.convergedFrames, temp);
                SaveRTToFile(temp, false, currentDateTime + "_Pass_Reflections");
                //Destroy(temp);



                //temp = new RenderTexture(raytracer._Shadows.convergedFrames.width, raytracer._Shadows.convergedFrames.height, 24);
                Graphics.Blit(raytracer._Shadows.convergedFrames, temp);
                SaveRTToFile(temp, false, currentDateTime + "_Pass_Shadows");

                Graphics.Blit(destination, temp);

                DoPNGScreenshot = false;
                SaveRTToFile(temp, false, currentDateTime + "_Combined");
                Destroy(temp);

                DoPassesScreenshot = false;

            }
        }


        /// <summary>
        /// Save RT to either EXR or PNG
        /// </summary>
        private static void SaveRTToFile(RenderTexture rTex, bool EXR, string name = "")
        {
            RenderTexture.active = rTex;
            Texture2D tex = EXR ? new Texture2D(rTex.width, rTex.height, TextureFormat.RGBAHalf, false, true) : new Texture2D(rTex.width, rTex.height, TextureFormat.RGB24, false, true);
            tex.ReadPixels(new Rect(0, 0, rTex.width, rTex.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;

            byte[] bytes;
            if (EXR)
                bytes = tex.EncodeToEXR();
            else
            {
                bytes = tex.EncodeToPNG();

            }

            System.IO.File.WriteAllBytes(name + (EXR ? ".exr" : ".png"), bytes);
            Debug.Log("Saved EXR");
        }

        public int bitValue(RenderTexture x)
        {

            int bit = 0;
            switch (x.format)
            {
                case RenderTextureFormat.ARGB32:
                    break;
                case RenderTextureFormat.Depth:
                    break;
                case RenderTextureFormat.ARGBHalf:
                    bit = 16 * 4;
                    break;
                case RenderTextureFormat.Shadowmap:
                    break;
                case RenderTextureFormat.RGB565:
                    break;
                case RenderTextureFormat.ARGB4444:
                    break;
                case RenderTextureFormat.ARGB1555:
                    break;
                case RenderTextureFormat.Default:
                    break;
                case RenderTextureFormat.ARGB2101010:
                    break;
                case RenderTextureFormat.DefaultHDR:
                    break;
                case RenderTextureFormat.ARGB64:
                    break;
                case RenderTextureFormat.ARGBFloat:
                    break;
                case RenderTextureFormat.RGFloat:
                    break;
                case RenderTextureFormat.RGHalf:
                    break;
                case RenderTextureFormat.RFloat:
                    bit = 32;
                    break;
                case RenderTextureFormat.RHalf:
                    bit = 16;
                    break;
                case RenderTextureFormat.R8:
                    bit = 8;
                    break;
                case RenderTextureFormat.ARGBInt:
                    break;
                case RenderTextureFormat.RGInt:
                    break;
                case RenderTextureFormat.RInt:
                    break;
                case RenderTextureFormat.BGRA32:
                    break;
                case RenderTextureFormat.RGB111110Float:
                    break;
                case RenderTextureFormat.RG32:
                    break;
                case RenderTextureFormat.RGBAUShort:
                    break;
                case RenderTextureFormat.RG16:
                    break;
                case RenderTextureFormat.BGRA10101010_XR:
                    break;
                case RenderTextureFormat.BGR101010_XR:
                    break;
                default:
                    break;
            }
            if (bit == 0)
                Debug.Log(bit + " " + x.name + " bit Value is 0, resolve");
            return bit;
        }

        ///// <summary>
        ///// Estimates the RAM usage.
        ///// </summary>
        private float ramUsage  //TODO: Update vRAM usage calculation
        {
            get
            {
                if (!enabled)
                {
                    return 0.0f;
                }
                long v = 0;

                // SVO Tree
                v += SVO.RAM_Usage;

                float vram = (v / 8388608.0f);

                return vram;
            }
        }

        ///// <summary>
        ///// Estimates the VRAM usage of all the render textures used to render GI.
        ///// </summary>
        private float vramUsage  //TODO: Update vRAM usage calculation
        {
            get
            {
                if (!enabled)
                {
                    return 0.0f;
                }
                long v = 0;

                // Render Textures
                v += renderTextures.VRAM_Usage;

                // SVO Tree
                v += SVO.VRAM_Usage;

                float vram = (v / 8388608.0f);

                return vram;
            }
        }

        /// <summary>
        /// Required OctreeManager callback
        /// </summary>
        public void ManagerCallbackUpdateSVORefence()
        {
            // Store locally
            SVO = OctreeManager.ReturnTree();
        }


        // Set up the temporary assets.
        private bool Setup()
        {
            if (!OctreeManager.Exists())
            {
                return false;
            }


            Camera cam = this.GetComponent<Camera>();

            // Instantiate render textures
            textureResolution.x = cam.pixelWidth / _renderSettings.subsamplingRatio;
            textureResolution.y = cam.pixelHeight / _renderSettings.subsamplingRatio;
            renderTextures = ScriptableObject.CreateInstance<RenderTextures>();
            renderTextures.Create(cam, textureResolution, _renderSettings.subsamplingRatio);

            // SMAA
            if (!(smaa is null)) smaa.Dispose();
            smaa = ScriptableObject.CreateInstance<SMAA>();
            smaa.Create(cam, smaa_Settings);

            // Lights
            lights?.DisposeLightBuffers();
            lights = new Lights();

            // Volumetrics
            if (!(volumetrics is null)) OctreeManager.DestroyVolumetrics(this, volumetrics);
            volumetrics = OctreeManager.CreateVolumetrics(this, localCam, volumetrics_Settings);

            // Tone-mapping
            if (!(toneMapping is null)) toneMapping.Dispose();
            toneMapping = ScriptableObject.CreateInstance<NKLI_Nigiri_ToneMapping>();
            toneMapping.Create(this.GetComponent<Camera>(), cam.pixelWidth, cam.pixelHeight, toneMapping_Settings);

            // Ray-tracer
            if (!(raytracer is null)) OctreeManager.DestroyRaytracer(this, raytracer);
            raytracer = OctreeManager.CreateRaytracer(this, GetComponent<Camera>(), _renderSettings.sunLight);

            // Returns the Octree
            SVO = OctreeManager.CreateTree();

            // SVGF
            //if (denoiser != null) denoiser.Dispose();
            //denoiser = ScriptableObject.CreateInstance<Nigiri.Denoiser.SVGF>();
            //denoiser.Create(localCam, cam.pixelWidth, cam.pixelHeight);

            resourcesInitialized = true;
            //Debug.Log("Setup Nigiri Complete")

            // Success
            return true;
        }

        void OnDrawGizmosSelected()
        {
            if (raytracer == null) return;
            if (raytracer._Shadow3DTexture == null) return;
            float nearShadowDistance = raytracer._Shadow3DTexture.width * (raytracer.nodeSize * ((int)raytracer._quality._shadowResolution) * 0.5f);
            float farShadowDistance = raytracer._Shadow3DTextureFar.width * (raytracer.nodeSize * ((int)raytracer._quality._shadowResolution) * 0.5f);
            farShadowDistance *= 2.0f;
            Gizmos.DrawWireCube(transform.position, Vector3.one * nearShadowDistance);
            Gizmos.DrawWireCube(transform.position, Vector3.one * farShadowDistance);
        }


        #region IDisposable + Unity Scripted Destruction support
        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                // If the octree has yet to show up, just return
                if (waitingForOctree) return;

                // Dispose SMAA
                if (!(smaa is null)) smaa.Dispose();

                // Dispose volumetrics
                if (!(volumetrics is null)) OctreeManager.DestroyVolumetrics(this, volumetrics);

                // Dispose ray-tracer
                if (!(raytracer is null)) OctreeManager.DestroyRaytracer(this, raytracer);

                // Dispose lights
                lights?.Dispose();

                // Drop these references
                SVO = null;

                // If the manager object is alive
                if (OctreeManager.Exists())
                {
                    // De-register callbacks
                    OctreeManager.DeregisterForUpdateCallbacks(this);
                }

                // SVGF
                //if (denoiser != null) denoiser.Dispose();


                // Destroy render textures
                Helpers.DestroyScriptableObject(ref renderTextures);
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

        ~Nigiri_Camera()
        {
            Dispose();
        }
        #endregion
    }
}
