/// <summary>
/// NKLI     : Nigiri - Post processing - volumetric lighting
/// Copyright: Abigail Sara Hocking of Newbury, 2020.
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace NKLI.Nigiri
{
    [Serializable]
    public class Volumetrics_Settings
    {
        // General properties
        [SerializeField]
        public VolumtericResolution Resolution = VolumtericResolution.Half;

        public enum VolumtericResolution
        {
            Full,
            Half,
            Quarter
        };

        [SerializeField]
        Nigiri_VolumetricLight.rayMarchQualityMain _globalQuality = Nigiri_VolumetricLight.rayMarchQualityMain.high;

        public int globalRaymarchSamples;

        public Nigiri_VolumetricLight.rayMarchQualityMain globalQuality
        {
            get
            {
                switch (_globalQuality)
                {
                    case Nigiri_VolumetricLight.rayMarchQualityMain.low:
                        globalRaymarchSamples = 4;
                        break;
                    case Nigiri_VolumetricLight.rayMarchQualityMain.medium:
                        globalRaymarchSamples = 8;

                        break;
                    case Nigiri_VolumetricLight.rayMarchQualityMain.high:
                        globalRaymarchSamples = 16;

                        break;
                    case Nigiri_VolumetricLight.rayMarchQualityMain.ultra:
                        globalRaymarchSamples = 32;

                        break;
                    case Nigiri_VolumetricLight.rayMarchQualityMain.overkill:
                        globalRaymarchSamples = 64;

                        break;
                    default:
                        break;
                }
                return _globalQuality;

            }
            set { _globalQuality = value; }
        }


        [SerializeField]
        public Texture DefaultSpotCookie;

        [SerializeField]
        public float ScatteringCoef = 0.1f;

        [SerializeField]
        public float ExtinctionCoef = 0.01f;

        [SerializeField]
        public float SkyboxExtinctionCoef = 0.33f;

        [SerializeField]
        public float MieG = 0.1f;

        [SerializeField]
        public bool HeightFog = false;

        [SerializeField]
        public float HeightScale = 0.10f;

        [SerializeField]
        public float GroundLevel = 0;

        [SerializeField]
        public bool Noise = false;

        [SerializeField]
        public float NoiseScale = 0.015f;

        [SerializeField]
        public float NoiseIntensity = 1.0f;

        [SerializeField]
        public float NoiseIntensityOffset = 0.3f;

        [SerializeField]
        public Vector2 NoiseVelocity = new Vector2(3.0f, 3.0f);

        [SerializeField]
        public bool addGIToEffect = false;
    }


    public class NKLI_Nigiri_Volumetrics : ScriptableObject, IDisposable
    {
        // Read-only properties
        public static Volumetrics_Settings Handle_Settings { get; private set; }
        public Vector2Int RTDimensions { get; private set; }
        public long VRAM_Usage { get; private set; } // VRAM usage

        // Render textures
        public RenderTexture RenderTexture_Output;

        // Camera
        Camera localCam;


        public static event Action<NKLI_Nigiri_Volumetrics, Volumetrics_Settings, Matrix4x4> PreRenderEvent;

        private static Mesh _pointLightMesh;
        private static Mesh _spotLightMesh;
        private static Material _lightMaterial;

        private CommandBuffer _preLightPass;
        //private CommandBuffer _afterLightPass;

        private Matrix4x4 _viewProj;
        private Material _blitAddMaterial;
        public static Material _bilateralBlurMaterial;

        private RenderTexture _volumeLightTexture;
        private RenderTexture _halfVolumeLightTexture;
        private RenderTexture _quarterVolumeLightTexture;
        private static Texture _defaultSpotCookie;

        private RenderTexture _halfDepthBuffer;
        private RenderTexture _quarterDepthBuffer;
        private Volumetrics_Settings.VolumtericResolution _currentResolution = Volumetrics_Settings.VolumtericResolution.Half;
        private Texture2D _ditheringTexture;
        private Texture3D _noiseTexture;

        // So we can link shader refs preventing failure in release builds
        [SerializeField]
        private Shader Shader_BlitAdd;
        [SerializeField]
        private Shader Shader_BilateralBlur;
        [SerializeField]
        private Shader Shader_VolumetricLight;

        public static RenderTexture blitStatic(RenderTexture source, int subsampling)
        {
            RenderTexture temp = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGBHalf,
                RenderTextureReadWrite.Default, 1, RenderTextureMemoryless.None, XRSettings.eyeTextureDesc.vrUsage);

            temp.filterMode = FilterMode.Bilinear;

            //if (subsampling == 1)
            {
                // horizontal bilateral blur at full res
                Graphics.Blit(source, temp, _bilateralBlurMaterial, 12);

                // vertical bilateral blur at full res
                Graphics.Blit(temp, source, _bilateralBlurMaterial, 13);
            }
            // else if (subsampling == 2)
            // {
            //     // // horizontal bilateral blur at half res
            //     Graphics.Blit(source, temp, _bilateralBlurMaterial, 14);

            //     // vertical bilateral blur at half res
            //     Graphics.Blit(temp, source, _bilateralBlurMaterial, 15);
            // }
            // else if (subsampling == 3)
            // {
            //     // // horizontal bilateral blur at half res
            //     Graphics.Blit(source, temp, _bilateralBlurMaterial, 16);

            //     // vertical bilateral blur at half res
            //     Graphics.Blit(temp, source, _bilateralBlurMaterial, 17);
            // }




            RenderTexture.ReleaseTemporary(temp);


            return source;
        }

        public static RenderTexture blitStaticUpscale(RenderTexture source)
        {
            RenderTexture temp = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGBHalf,
                RenderTextureReadWrite.Default, 1, RenderTextureMemoryless.None, XRSettings.eyeTextureDesc.vrUsage);

            temp.filterMode = FilterMode.Bilinear;

            // horizontal bilateral blur at half res
            Graphics.Blit(source, temp, _bilateralBlurMaterial, 0);

            // vertical bilateral blur at half res
            Graphics.Blit(temp, source, _bilateralBlurMaterial, 5);
            RenderTexture.ReleaseTemporary(temp);


            return source;
        }

        public CommandBuffer GlobalCommandBuffer { get { return _preLightPass; } }
        //public CommandBuffer GlobalCommandBuffer2 { get { return _afterLightPass; } }

        public static Material GetLightMaterial()
        {
            return _lightMaterial;
        }

        public static Mesh GetPointLightMesh()
        {
            return _pointLightMesh;
        }

        public static Mesh GetSpotLightMesh()
        {
            return _spotLightMesh;
        }

        public RenderTexture GetVolumeLightBuffer()
        {
            if (Handle_Settings.Resolution == Volumetrics_Settings.VolumtericResolution.Quarter)
                return _quarterVolumeLightTexture;
            else if (Handle_Settings.Resolution == Volumetrics_Settings.VolumtericResolution.Half)
                return _halfVolumeLightTexture;
            else
                return _volumeLightTexture;
        }

        public RenderTexture GetVolumeLightDepthBuffer()
        {
            if (Handle_Settings.Resolution == Volumetrics_Settings.VolumtericResolution.Quarter)
                return _quarterDepthBuffer;
            else if (Handle_Settings.Resolution == Volumetrics_Settings.VolumtericResolution.Half)
                return _halfDepthBuffer;
            else
                return null;
        }

        public static Texture GetDefaultSpotCookie()
        {
            return _defaultSpotCookie;
        }


        /// <summary>
        /// Call this after instantiation to initialize the object
        /// </summary>
        /// <param name="width"></param>
        /// <param name="height"></param>
        public void Create(Camera cam, int width, int height, Volumetrics_Settings settings)
        {
            Handle_Settings = settings;

            // Update camera reference
            localCam = cam;

            /// Create render textures
            // Output texture
            RenderTexture_Output = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf)
            {
                name = "<Nigiri> Volumetrics output"
            };

            // Set parameters
            SetRenderTextureParams(ref RenderTexture_Output);

            // Render texture dimensions
            RTDimensions = new Vector2Int(width, height);


            // Awake function
            if (localCam.actualRenderingPath == RenderingPath.Forward)
                localCam.depthTextureMode |= DepthTextureMode.Depth;

            _currentResolution = Handle_Settings.Resolution;

            Shader_BlitAdd = Shader.Find("Nigiri_VolumeLight_BlitAdd");
            if (Shader_BlitAdd is null)
                throw new Exception("Critical Error: \"Hidden/BlitAdd\" shader is missing. Make sure it is included in \"Always Included Shaders\" in ProjectSettings/Graphics.");
            _blitAddMaterial = new Material(Shader_BlitAdd);

            Shader_BilateralBlur = Shader.Find("Nigiri_VolumeLight_BilateralBlur");
            if (Shader_BilateralBlur is null)
                throw new Exception("Critical Error: \"Hidden/BilateralBlur\" shader is missing. Make sure it is included in \"Always Included Shaders\" in ProjectSettings/Graphics.");
            _bilateralBlurMaterial = new Material(Shader_BilateralBlur);

            _preLightPass = new CommandBuffer
            {
                name = "[Nigiri] <Volumetric> Prepass"
            };

            ChangeResolution();

            if (_pointLightMesh is null)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _pointLightMesh = go.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(go);
            }

            if (_spotLightMesh is null)
            {
                _spotLightMesh = CreateSpotLightMesh();
            }

            if (_lightMaterial is null)
            {
                Shader_VolumetricLight = Shader.Find("Nigiri_VolumeLight_VolumetricLight");
                if (Shader_VolumetricLight is null)
                    throw new Exception("Critical Error: \"Sandbox/VolumetricLight\" shader is missing. Make sure it is included in \"Always Included Shaders\" in ProjectSettings/Graphics.");
                _lightMaterial = new Material(Shader_VolumetricLight);
            }

            if (_defaultSpotCookie is null)
            {
                _defaultSpotCookie = Handle_Settings.DefaultSpotCookie;
            }

            LoadNoise3dTexture();
            GenerateDitherTexture();


            // OnEnable function
            localCam.AddCommandBuffer(CameraEvent.BeforeLighting, _preLightPass);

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

        public void PreRender(Camera cam)
        {
            // Update camera reference
            localCam = cam;


            // use very low value for near clip plane to simplify cone/frustum intersection
            Matrix4x4 proj = Matrix4x4.Perspective(localCam.fieldOfView, localCam.aspect, 0.01f, localCam.farClipPlane);

#if UNITY_2017_2_OR_NEWER
            if (UnityEngine.XR.XRSettings.enabled)
            {
                // when using VR override the used projection matrix
                proj = Camera.current.projectionMatrix;
            }
#endif

            proj = GL.GetGPUProjectionMatrix(proj, true);
            _viewProj = proj * localCam.worldToCameraMatrix;

            _preLightPass.Clear();

            bool dx11 = SystemInfo.graphicsShaderLevel > 40;

            if (Handle_Settings.Resolution == Volumetrics_Settings.VolumtericResolution.Quarter)
            {
                Texture nullTexture = null;
                // down sample depth to half res
                _preLightPass.Blit(nullTexture, _halfDepthBuffer, _bilateralBlurMaterial, dx11 ? 4 : 10);
                // down sample depth to quarter res
                _preLightPass.Blit(nullTexture, _quarterDepthBuffer, _bilateralBlurMaterial, dx11 ? 6 : 11);

                _preLightPass.SetRenderTarget(_quarterVolumeLightTexture);
            }
            else if (Handle_Settings.Resolution == Volumetrics_Settings.VolumtericResolution.Half)
            {
                Texture nullTexture = null;
                // down sample depth to half res
                _preLightPass.Blit(nullTexture, _halfDepthBuffer, _bilateralBlurMaterial, dx11 ? 4 : 10);

                _preLightPass.SetRenderTarget(_halfVolumeLightTexture);
            }
            else
            {
                _preLightPass.SetRenderTarget(_volumeLightTexture);
            }

            _preLightPass.ClearRenderTarget(false, true, new Color(0, 0, 0, 1));

            UpdateMaterialParameters();

            PreRenderEvent?.Invoke(this, Handle_Settings, _viewProj);
        }


        public void Render(RenderTexture source, bool visualizeVolumetricLight)
        {
            if (Handle_Settings.Resolution == Volumetrics_Settings.VolumtericResolution.Quarter)
            {
                if (_quarterDepthBuffer is null) ChangeResolution();
                RenderTexture temp = RenderTexture.GetTemporary(_quarterDepthBuffer.width, _quarterDepthBuffer.height, 0, RenderTextureFormat.ARGBHalf,
                    RenderTextureReadWrite.Default, 1, RenderTextureMemoryless.None, XRSettings.eyeTextureDesc.vrUsage);

                temp.filterMode = FilterMode.Bilinear;

                // horizontal bilateral blur at quarter res
                Graphics.Blit(_quarterVolumeLightTexture, temp, _bilateralBlurMaterial, 8);
                // vertical bilateral blur at quarter res
                Graphics.Blit(temp, _quarterVolumeLightTexture, _bilateralBlurMaterial, 9);

                // upscale to full res
                Graphics.Blit(_quarterVolumeLightTexture, _volumeLightTexture, _bilateralBlurMaterial, 7);

                RenderTexture.ReleaseTemporary(temp);
            }
            else if (Handle_Settings.Resolution == Volumetrics_Settings.VolumtericResolution.Half)
            {
                if (_halfVolumeLightTexture is null) ChangeResolution();

                RenderTexture temp = RenderTexture.GetTemporary(_halfVolumeLightTexture.width, _halfVolumeLightTexture.height, 0, RenderTextureFormat.ARGBHalf,
                    RenderTextureReadWrite.Default, 1, RenderTextureMemoryless.None, XRSettings.eyeTextureDesc.vrUsage);

                temp.filterMode = FilterMode.Bilinear;

                // horizontal bilateral blur at half res
                Graphics.Blit(_halfVolumeLightTexture, temp, _bilateralBlurMaterial, 2);

                // vertical bilateral blur at half res
                Graphics.Blit(temp, _halfVolumeLightTexture, _bilateralBlurMaterial, 3);

                // upscale to full res
                Graphics.Blit(_halfVolumeLightTexture, _volumeLightTexture, _bilateralBlurMaterial, 5);
                RenderTexture.ReleaseTemporary(temp);
            }
            else
            {
                if (_volumeLightTexture is null) ChangeResolution();

                RenderTexture temp = RenderTexture.GetTemporary(_volumeLightTexture.width, _volumeLightTexture.height, 0, RenderTextureFormat.ARGBHalf,
                    RenderTextureReadWrite.Default, 1, RenderTextureMemoryless.None, XRSettings.eyeTextureDesc.vrUsage);

                temp.filterMode = FilterMode.Bilinear;

                // horizontal bilateral blur at full res
                Graphics.Blit(_volumeLightTexture, temp, _bilateralBlurMaterial, 0);
                // vertical bilateral blur at full res
                Graphics.Blit(temp, _volumeLightTexture, _bilateralBlurMaterial, 1);
                RenderTexture.ReleaseTemporary(temp);
            }

            // add volume light buffer to rendered scene
            if (visualizeVolumetricLight) Graphics.Blit(_volumeLightTexture, RenderTexture_Output);
            else
            {
                _blitAddMaterial.SetTexture("_Source", source);
                Graphics.Blit(_volumeLightTexture, RenderTexture_Output, _blitAddMaterial, 0);
            }
        }

        void ChangeResolution()
        {
            int width = localCam.pixelWidth;
            int height = localCam.pixelHeight;

            if (_volumeLightTexture != null)
                DestroyImmediate(_volumeLightTexture);

            _volumeLightTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Default)
            {
                name = "<Nigiri> Volumetrics _volumeLightTexture"
            };

            if (localCam.stereoEnabled)
            {
#if UNITY_2019_2_OR_NEWER
                _volumeLightTexture.vrUsage = VRTextureUsage.DeviceSpecific;
#else
                _volumeLightTexture.vrUsage = VRTextureUsage.TwoEyes;
#endif
            }

            _volumeLightTexture.name = "VolumeLightBuffer";
            _volumeLightTexture.filterMode = FilterMode.Bilinear;

            if (_halfDepthBuffer != null)
                DestroyImmediate(_halfDepthBuffer);
            if (_halfVolumeLightTexture != null)
                DestroyImmediate(_halfVolumeLightTexture);

            if (Handle_Settings.Resolution == Volumetrics_Settings.VolumtericResolution.Half || Handle_Settings.Resolution == Volumetrics_Settings.VolumtericResolution.Quarter)
            {
                _halfVolumeLightTexture = new RenderTexture(width / 2, height / 2, 0, RenderTextureFormat.ARGBHalf);
                _volumeLightTexture.name = "<Nigiri> Volumetrics _halfVolumeLightTexture";

                _halfVolumeLightTexture.name = "VolumeLightBufferHalf";
                _halfVolumeLightTexture.filterMode = FilterMode.Bilinear;

                _halfDepthBuffer = new RenderTexture(width / 2, height / 2, 0, RenderTextureFormat.RFloat);

                if (localCam.stereoEnabled)
                {
#if UNITY_2019_2_OR_NEWER
                    _halfVolumeLightTexture.vrUsage = VRTextureUsage.DeviceSpecific;
                    _halfDepthBuffer.vrUsage = VRTextureUsage.DeviceSpecific;
#else
                    _halfVolumeLightTexture.vrUsage = VRTextureUsage.TwoEyes;
                    _halfDepthBuffer.vrUsage = VRTextureUsage.TwoEyes;
#endif
                }
                _halfDepthBuffer.name = "VolumeLightHalfDepth";
                _halfDepthBuffer.Create();
                _halfDepthBuffer.filterMode = FilterMode.Point;
            }

            if (_quarterVolumeLightTexture != null)
                DestroyImmediate(_quarterVolumeLightTexture);
            if (_quarterDepthBuffer != null)
                DestroyImmediate(_quarterDepthBuffer);

            if (Handle_Settings.Resolution == Volumetrics_Settings.VolumtericResolution.Quarter)
            {
                _quarterVolumeLightTexture = new RenderTexture(width / 4, height / 4, 0, RenderTextureFormat.ARGBHalf)
                {
                    name = "<Nigiri> Volumetrics _quarterVolumeLightTexture"
                };

                _quarterVolumeLightTexture.name = "VolumeLightBufferQuarter";
                _quarterVolumeLightTexture.filterMode = FilterMode.Bilinear;

                _quarterDepthBuffer = new RenderTexture(width / 4, height / 4, 0, RenderTextureFormat.RFloat)
                {
                    name = "<Nigiri> Volumetrics _quarterDepthBuffer"
                };

                if (localCam.stereoEnabled)
                {
#if UNITY_2019_2_OR_NEWER
                    _quarterVolumeLightTexture.vrUsage = VRTextureUsage.DeviceSpecific;
                    _quarterDepthBuffer.vrUsage = VRTextureUsage.DeviceSpecific;
#else
                    _quarterVolumeLightTexture.vrUsage = VRTextureUsage.TwoEyes;
                    _quarterDepthBuffer.vrUsage = VRTextureUsage.TwoEyes;
#endif
                }
                _quarterDepthBuffer.name = "VolumeLightQuarterDepth";
                _quarterDepthBuffer.Create();
                _quarterDepthBuffer.filterMode = FilterMode.Point;
            }
        }

        private void UpdateMaterialParameters()
        {
            _bilateralBlurMaterial.SetTexture("_HalfResDepthBuffer", _halfDepthBuffer);
            _bilateralBlurMaterial.SetTexture("_HalfResColor", _halfVolumeLightTexture);
            _bilateralBlurMaterial.SetTexture("_QuarterResDepthBuffer", _quarterDepthBuffer);
            _bilateralBlurMaterial.SetTexture("_QuarterResColor", _quarterVolumeLightTexture);

            Shader.SetGlobalTexture("_DitherTexture", _ditheringTexture);
            Shader.SetGlobalTexture("_NoiseTexture", _noiseTexture);
        }

        void LoadNoise3dTexture()
        {
            // basic dds loader for 3d texture - !not very robust!

            TextAsset data = Resources.Load("NoiseVolume") as TextAsset;

            byte[] bytes = data.bytes;

            uint height = BitConverter.ToUInt32(data.bytes, 12);
            uint width = BitConverter.ToUInt32(data.bytes, 16);
            uint pitch = BitConverter.ToUInt32(data.bytes, 20);
            uint depth = BitConverter.ToUInt32(data.bytes, 24);
            uint formatFlags = BitConverter.ToUInt32(data.bytes, 20 * 4);
            //uint fourCC = BitConverter.ToUInt32(data.bytes, 21 * 4);
            uint bitdepth = BitConverter.ToUInt32(data.bytes, 22 * 4);
            if (bitdepth == 0)
                bitdepth = pitch / width * 8;


            // doesn't work with TextureFormat.Alpha8 for some reason
            _noiseTexture = new Texture3D((int)width, (int)height, (int)depth, TextureFormat.RGBA32, false)
            {
                name = "3D Noise"
            };

            Color[] c = new Color[width * height * depth];

            uint index = 128;
            if (data.bytes[21 * 4] == 'D' && data.bytes[21 * 4 + 1] == 'X' && data.bytes[21 * 4 + 2] == '1' && data.bytes[21 * 4 + 3] == '0' &&
                (formatFlags & 0x4) != 0)
            {
                uint format = BitConverter.ToUInt32(data.bytes, (int)index);
                if (format >= 60 && format <= 65)
                    bitdepth = 8;
                else if (format >= 48 && format <= 52)
                    bitdepth = 16;
                else if (format >= 27 && format <= 32)
                    bitdepth = 32;

                //Debug.Log("DXGI format: " + format);
                // dx10 format, skip dx10 header
                //Debug.Log("DX10 format");
                index += 20;
            }

            uint byteDepth = bitdepth / 8;
            pitch = (width * bitdepth + 7) / 8;

            for (int d = 0; d < depth; ++d)
            {
                //index = 128;
                for (int h = 0; h < height; ++h)
                {
                    for (int w = 0; w < width; ++w)
                    {
                        float v = (bytes[index + w * byteDepth] / 255.0f);
                        c[w + h * width + d * width * height] = new Color(v, v, v, v);
                    }

                    index += pitch;
                }
            }

            _noiseTexture.SetPixels(c);
            _noiseTexture.Apply();
        }

        private void GenerateDitherTexture()
        {
            if (_ditheringTexture != null)
            {
                return;
            }

            int size = 8;
#if DITHER_4_4
        size = 4;
#endif
            // again, I couldn't make it work with Alpha8
            _ditheringTexture = new Texture2D(size, size, TextureFormat.Alpha8, false, true)
            {
                filterMode = FilterMode.Point
            };
            Color32[] c = new Color32[size * size];

            byte b;
#if DITHER_4_4
        b = (byte)(0.0f / 16.0f * 255); c[0] = new Color32(b, b, b, b);
        b = (byte)(8.0f / 16.0f * 255); c[1] = new Color32(b, b, b, b);
        b = (byte)(2.0f / 16.0f * 255); c[2] = new Color32(b, b, b, b);
        b = (byte)(10.0f / 16.0f * 255); c[3] = new Color32(b, b, b, b);

        b = (byte)(12.0f / 16.0f * 255); c[4] = new Color32(b, b, b, b);
        b = (byte)(4.0f / 16.0f * 255); c[5] = new Color32(b, b, b, b);
        b = (byte)(14.0f / 16.0f * 255); c[6] = new Color32(b, b, b, b);
        b = (byte)(6.0f / 16.0f * 255); c[7] = new Color32(b, b, b, b);

        b = (byte)(3.0f / 16.0f * 255); c[8] = new Color32(b, b, b, b);
        b = (byte)(11.0f / 16.0f * 255); c[9] = new Color32(b, b, b, b);
        b = (byte)(1.0f / 16.0f * 255); c[10] = new Color32(b, b, b, b);
        b = (byte)(9.0f / 16.0f * 255); c[11] = new Color32(b, b, b, b);

        b = (byte)(15.0f / 16.0f * 255); c[12] = new Color32(b, b, b, b);
        b = (byte)(7.0f / 16.0f * 255); c[13] = new Color32(b, b, b, b);
        b = (byte)(13.0f / 16.0f * 255); c[14] = new Color32(b, b, b, b);
        b = (byte)(5.0f / 16.0f * 255); c[15] = new Color32(b, b, b, b);
#else
            int i = 0;
            b = (byte)(1.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(49.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(13.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(61.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(4.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(52.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(16.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(64.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);

            b = (byte)(33.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(17.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(45.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(29.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(36.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(20.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(48.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(32.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);

            b = (byte)(9.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(57.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(5.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(53.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(12.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(60.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(8.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(56.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);

            b = (byte)(41.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(25.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(37.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(21.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(44.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(28.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(40.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(24.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);

            b = (byte)(3.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(51.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(15.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(63.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(2.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(50.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(14.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(62.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);

            b = (byte)(35.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(19.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(47.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(31.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(34.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(18.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(46.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(30.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);

            b = (byte)(11.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(59.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(7.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(55.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(10.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(58.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(6.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(54.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);

            b = (byte)(43.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(27.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(39.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(23.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(42.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(26.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(38.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
            b = (byte)(22.0f / 65.0f * 255); c[i++] = new Color32(b, b, b, b);
#endif

            _ditheringTexture.SetPixels32(c);
            _ditheringTexture.Apply();
        }


        private Mesh CreateSpotLightMesh()
        {
            // copy & pasted from other project, the geometry is too complex, should be simplified
            Mesh mesh = new Mesh();

            const int segmentCount = 16;
            Vector3[] vertices = new Vector3[2 + segmentCount * 3];
            Color32[] colors = new Color32[2 + segmentCount * 3];

            vertices[0] = new Vector3(0, 0, 0);
            vertices[1] = new Vector3(0, 0, 1);

            float angle = 0;
            float step = Mathf.PI * 2.0f / segmentCount;
            float ratio = 0.9f;

            for (int i = 0; i < segmentCount; ++i)
            {
                vertices[i + 2] = new Vector3(-Mathf.Cos(angle) * ratio, Mathf.Sin(angle) * ratio, ratio);
                colors[i + 2] = new Color32(255, 255, 255, 255);
                vertices[i + 2 + segmentCount] = new Vector3(-Mathf.Cos(angle), Mathf.Sin(angle), 1);
                colors[i + 2 + segmentCount] = new Color32(255, 255, 255, 0);
                vertices[i + 2 + segmentCount * 2] = new Vector3(-Mathf.Cos(angle) * ratio, Mathf.Sin(angle) * ratio, 1);
                colors[i + 2 + segmentCount * 2] = new Color32(255, 255, 255, 255);
                angle += step;
            }

            mesh.vertices = vertices;
            mesh.colors32 = colors;

            int[] indices = new int[segmentCount * 3 * 2 + segmentCount * 6 * 2];
            int index = 0;

            for (int i = 2; i < segmentCount + 1; ++i)
            {
                indices[index++] = 0;
                indices[index++] = i;
                indices[index++] = i + 1;
            }

            indices[index++] = 0;
            indices[index++] = segmentCount + 1;
            indices[index++] = 2;

            for (int i = 2; i < segmentCount + 1; ++i)
            {
                indices[index++] = i;
                indices[index++] = i + segmentCount;
                indices[index++] = i + 1;

                indices[index++] = i + 1;
                indices[index++] = i + segmentCount;
                indices[index++] = i + segmentCount + 1;
            }

            indices[index++] = 2;
            indices[index++] = 1 + segmentCount;
            indices[index++] = 2 + segmentCount;

            indices[index++] = 2 + segmentCount;
            indices[index++] = 1 + segmentCount;
            indices[index++] = 1 + segmentCount + segmentCount;

            //------------
            for (int i = 2 + segmentCount; i < segmentCount + 1 + segmentCount; ++i)
            {
                indices[index++] = i;
                indices[index++] = i + segmentCount;
                indices[index++] = i + 1;

                indices[index++] = i + 1;
                indices[index++] = i + segmentCount;
                indices[index++] = i + segmentCount + 1;
            }

            indices[index++] = 2 + segmentCount;
            indices[index++] = 1 + segmentCount * 2;
            indices[index++] = 2 + segmentCount * 2;

            indices[index++] = 2 + segmentCount * 2;
            indices[index++] = 1 + segmentCount * 2;
            indices[index++] = 1 + segmentCount * 3;

            ////-------------------------------------
            for (int i = 2 + segmentCount * 2; i < segmentCount * 3 + 1; ++i)
            {
                indices[index++] = 1;
                indices[index++] = i + 1;
                indices[index++] = i;
            }

            indices[index++] = 1;
            indices[index++] = 2 + segmentCount * 2;
            indices[index++] = segmentCount * 3 + 1;

            mesh.triangles = indices;
            mesh.RecalculateBounds();

            return mesh;
        }

        #region IDisposable + Unity Scripted Destruction support
        private bool disposedValue = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // Command buffer
                    if (localCam != null)
                    {
                        try
                        {
                            if (_preLightPass != null) localCam.RemoveCommandBuffer(CameraEvent.BeforeLighting, _preLightPass);
                        }
                        catch { }
                    }

                    // Render texture
                    Helpers.DisposeTextureRef(ref RenderTexture_Output, false);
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

        ~NKLI_Nigiri_Volumetrics()
        {
            Dispose();
        }
        #endregion
    }
}