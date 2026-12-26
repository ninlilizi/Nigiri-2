/// <summary>
/// NKLI     : Nigiri - Post Processing - Tone mapping
/// Copyright: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

// Note: This module is based on work by Gerald Slee

using System;
using UnityEngine;

namespace NKLI.Nigiri
{
    [Serializable]
    public class ToneMapping_Settings
    {
        // White balance.
        [SerializeField, Range(-1, 1)]
        public float _colorTemp = 0.0f;
        [SerializeField, Range(-1, 1)] public float _colorTint = 0.0f;

        public float colorTemp
        {
            get { return _colorTemp; }
            set { _colorTemp = value; }
        }
        public float colorTint
        {
            get { return _colorTint; }
            set { _colorTint = value; }
        }

        // Tone mapping.
        [SerializeField] public bool _toneMapping = true;


        [SerializeField]
        public ToneMappingMode _toneMappingMode = ToneMappingMode.ACES;
        public enum ToneMappingMode
        {
            Filmic, ACES
        }

        [SerializeField, Range(0, 5)] public float _exposure = 1.0f;

        public bool toneMapping
        {
            get { return _toneMapping; }
            set { _toneMapping = value; }
        }
        public float exposure
        {
            get { return _exposure; }
            set { _exposure = value; }
        }

        // Color saturation.
        [SerializeField] public float _saturation = 1.0f;

        public float saturation
        {
            get { return _saturation; }
            set { _saturation = value; }
        }

        // Curves.
        [SerializeField] public AnimationCurve _rCurve = AnimationCurve.Linear(0, 0, 1, 1);
        [SerializeField] public AnimationCurve _gCurve = AnimationCurve.Linear(0, 0, 1, 1);
        [SerializeField] public AnimationCurve _bCurve = AnimationCurve.Linear(0, 0, 1, 1);
        [SerializeField] public AnimationCurve _cCurve = AnimationCurve.Linear(0, 0, 1, 1);

        public AnimationCurve redCurve
        {
            get { return _rCurve; }
            set { _rCurve = value; needUpdateLUT = true; }
        }
        public AnimationCurve greenCurve
        {
            get { return _gCurve; }
            set { _gCurve = value; needUpdateLUT = true; }
        }
        public AnimationCurve blueCurve
        {
            get { return _bCurve; }
            set { _bCurve = value; needUpdateLUT = true; }
        }
        public AnimationCurve rgbCurve
        {
            get { return _cCurve; }
            set { _cCurve = value; needUpdateLUT = true; }
        }

        // Dithering.
        public enum DitherMode { Off, Ordered, Triangular }
        [SerializeField] public DitherMode _ditherMode = DitherMode.Off;

        public DitherMode ditherMode
        {
            get { return _ditherMode; }
            set { _ditherMode = value; }
        }

        public bool needUpdateLUT = false;
    }

    public class NKLI_Nigiri_ToneMapping : ScriptableObject, IDisposable
    {
        // Read-only properties
        public static NKLI_Nigiri_ToneMapping Handle { get; private set; }
        public static ToneMapping_Settings Handle_Settings { get; private set; }

        // Render textures
        public RenderTexture RenderTexture_Output;

        // Camera
        Camera localCam;

        // Reference to the shader.
        [SerializeField]
        private Shader colorShader;

        // Temporary objects.
        Material _colorMaterial;
        Texture2D _lutTexture;

        // Linear colourspace test. Here to reduce GC
        bool linearColourSpace;


        /// <summary>
        /// Call this after instantiation to initialize the object
        /// </summary>
        /// <param name="width"></param>
        /// <param name="height"></param>
        public void Create(Camera cam, int width, int height, ToneMapping_Settings settings)
        {
            Handle = this;
            Handle_Settings = settings;

            // Update camera reference
            localCam = cam;

            colorShader = Shader.Find("Hidden/Nigiri_Color");

            /// Create render textures
            // Output texture
            RenderTexture_Output = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf);
            RenderTexture_Output.name = "<Nigiri> Tonemapping";

            // Colour grading
            if (_colorMaterial == null)
            {
                if (colorShader == null) colorShader = Shader.Find("Hidden/Nigiri_Color");
                _colorMaterial = new Material(colorShader);
                _colorMaterial.hideFlags = HideFlags.DontSave;
            }

            if (_lutTexture == null)
            {
                _lutTexture = new Texture2D(512, 1, TextureFormat.ARGB32, false, true);
                _lutTexture.hideFlags = HideFlags.DontSave;
                _lutTexture.wrapMode = TextureWrapMode.Clamp;
                UpdateLUT();
            }

            UpdateLUT();
        }

        public void Render(RenderTexture source)
        {
            if (Handle_Settings.needUpdateLUT)
            {
                UpdateLUT();

                Handle_Settings.needUpdateLUT = false;
            }

            //Color Settings
            linearColourSpace = QualitySettings.activeColorSpace == ColorSpace.Linear;

            if (linearColourSpace)
                _colorMaterial.EnableKeyword("COLORSPACE_LINEAR");
            else
                _colorMaterial.DisableKeyword("COLORSPACE_LINEAR");

            if (Handle_Settings._colorTemp != 0.0f || Handle_Settings._colorTint != 0.0f)
            {
                _colorMaterial.EnableKeyword("BALANCING_ON");
                _colorMaterial.SetVector("_Balance", CalculateColorBalance());
            }
            else
                _colorMaterial.DisableKeyword("BALANCING_ON");

            if (Handle_Settings._toneMapping && linearColourSpace)
            {
                _colorMaterial.EnableKeyword("TONEMAPPING_ON");
                 _colorMaterial.SetInt("_Mode", (int)Handle_Settings._toneMappingMode);
                 _colorMaterial.SetFloat("_Exposure", Handle_Settings._exposure);
            }
            else
                _colorMaterial.DisableKeyword("TONEMAPPING_ON");

            _colorMaterial.SetTexture("_Curves", _lutTexture);
            _colorMaterial.SetFloat("_Saturation", Handle_Settings._saturation);

            if (Handle_Settings._ditherMode == ToneMapping_Settings.DitherMode.Ordered)
            {
                _colorMaterial.EnableKeyword("DITHER_ORDERED");
                _colorMaterial.DisableKeyword("DITHER_TRIANGULAR");
            }
            else if (Handle_Settings._ditherMode == ToneMapping_Settings.DitherMode.Triangular)
            {
                _colorMaterial.DisableKeyword("DITHER_ORDERED");
                _colorMaterial.EnableKeyword("DITHER_TRIANGULAR");
            }
            else
            {
                _colorMaterial.DisableKeyword("DITHER_ORDERED");
                _colorMaterial.DisableKeyword("DITHER_TRIANGULAR");
            }



            Graphics.Blit(source, RenderTexture_Output, _colorMaterial);


        }

        // Update the LUT texture.
        public void UpdateLUT()
        {
            for (var x = 0; x < _lutTexture.width; x++)
            {
                var u = 1.0f / (_lutTexture.width - 1) * x;
                var r = Handle_Settings._cCurve.Evaluate(Handle_Settings._rCurve.Evaluate(u));
                var g = Handle_Settings._cCurve.Evaluate(Handle_Settings._gCurve.Evaluate(u));
                var b = Handle_Settings._cCurve.Evaluate(Handle_Settings._bCurve.Evaluate(u));
                _lutTexture.SetPixel(x, 0, EncodeRGBM(r, g, b));
            }
            _lutTexture.Apply();
        }

        // Calculate the color balance coefficients.
        Vector3 CalculateColorBalance()
        {
            // Get the CIE xy chromaticity of the reference white point.
            // Note: 0.31271 = x value on the D65 white point
            var x = 0.31271f - Handle_Settings._colorTemp * (Handle_Settings._colorTemp < 0.0f ? 0.1f : 0.05f);
            var y = StandardIlluminantY(x) + Handle_Settings._colorTint * 0.05f;

            // Calculate the coefficients in the LMS space.
            var w1 = new Vector3(0.949237f, 1.03542f, 1.08728f); // D65 white point
            var w2 = CIExyToLMS(x, y);
            return new Vector3(w1.x / w2.x, w1.y / w2.y, w1.z / w2.z);
        }

        //ColorSUITE
        // RGBM encoding.
        static Color EncodeRGBM(float r, float g, float b)
        {
            var a = Mathf.Max(Mathf.Max(r, g), Mathf.Max(b, 1e-6f));
            a = Mathf.Ceil(a * 255) / 255;
            return new Color(r / a, g / a, b / a, a);
        }

        // An analytical model of chromaticity of the standard illuminant, by Judd et al.
        // http://en.wikipedia.org/wiki/Standard_illuminant#Illuminant_series_D
        // Slightly modifed to adjust it with the D65 white point (x=0.31271, y=0.32902).
        static float StandardIlluminantY(float x)
        {
            return 2.87f * x - 3.0f * x * x - 0.27509507f;
        }

        // CIE xy chromaticity to CAT02 LMS.
        // http://en.wikipedia.org/wiki/LMS_color_space#CAT02
        static Vector3 CIExyToLMS(float x, float y)
        {
            var Y = 1.0f;
            var X = Y * x / y;
            var Z = Y * (1.0f - x - y) / y;

            var L = 0.7328f * X + 0.4296f * Y - 0.1624f * Z;
            var M = -0.7036f * X + 1.6975f * Y + 0.0061f * Z;
            var S = 0.0030f * X + 0.0136f * Y + 0.9834f * Z;

            return new Vector3(L, M, S);
        }

        #region IDisposable + Unity Scriped Destruction support
        private bool disposedValue = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {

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

        ~NKLI_Nigiri_ToneMapping()
        {
            Dispose();
        }
        #endregion
    }
}