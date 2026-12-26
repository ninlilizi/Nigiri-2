/// <summary>
/// NKLI     : Nigiri - RenderTextures
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using UnityEngine;

namespace NKLI.Nigiri
{
    /// <summary>
    /// Holds all render textures.
    /// Robust implementation of ScriptableObject destruction and IDisposable to ensure memory leak-proof lifetime management.
    /// </summary>
    public class RenderTextures : ScriptableObject, IDisposable
    {
        // Read-only properties
        public long RAM_Usage { get; private set; } // RAM usage
        public long VRAM_Usage { get; private set; } // VRAM usage
        public Vector2Int TextureDimensions { get; private set; } // RenderTexture dimensions

        // Debug handle
        public static RenderTextures Handle;

        // Render Textures
        public RenderTexture gi;

        /// <summary>
        /// Generic create method
        /// </summary>
        /// <param name="localCam"></param>
        /// <param name="textureResolution"></param>
        /// <param name="subsamplingRatio"></param>
        public void Create(Camera localCam, Vector2Int textureResolution, int subsamplingRatio)
        {
            // Assign
            Handle = this;

            // Create render textures
            CreateRenderTextures(localCam, textureResolution, subsamplingRatio);
        }

        /// <summary>
        /// Create render texture
        /// </summary>
        /// <param name="localCam"></param>
        /// <param name="textureDimensions"></param>
        /// <param name="subsamplingRatio"></param>
        public void CreateRenderTextures(Camera localCam, Vector2Int textureDimensions, int subsamplingRatio)
        {
            // First release any existing
            DisposeRenderTextures(false);

            if (!(gi is null)) gi.Release();
            gi = new RenderTexture(textureDimensions.x * subsamplingRatio, textureDimensions.y * subsamplingRatio, 0, RenderTextureFormat.DefaultHDR, RenderTextureReadWrite.Linear)
            {
                autoGenerateMips = false,
                enableRandomWrite = true,

                name = "<Nigiri> GI output",
                filterMode = FilterMode.Point
            };

            if (localCam.stereoEnabled)
            {
#if UNITY_2019_2_OR_NEWER
                gi.vrUsage = VRTextureUsage.DeviceSpecific;
#else
                gi.vrUsage = VRTextureUsage.TwoEyes;
#endif
            }

            gi.Create();

            if (!(gi is null))
                VRAM_Usage += gi.width * gi.height * bitValue(gi);
        }

        int bitValue(RenderTexture x)
        {

            int bit = 0;
            switch (x.format)
            {
                case RenderTextureFormat.ARGBFloat:
                    bit = 32 * 4;
                    break;
                case RenderTextureFormat.ARGBHalf:
                    bit = 16 * 4;
                    break;
                case RenderTextureFormat.RFloat:
                    bit = 32;
                    break;
                case RenderTextureFormat.RHalf:
                    bit = 16;
                    break;
                default:
                    break;
            }
            if (bit == 0)
                Debug.Log(bit + " " + x.name + " bit Value is 0, resolve");
            return bit;
        }

        /// <summary>
        /// Disposes all textures, optionally also Destroys
        /// </summary>
        /// <param name="destroy"></param>
        public void DisposeTextures(bool destroy)
        {
            DisposeRenderTextures(destroy);
        }

        /// <summary>
        /// Disposes all render textures, optionally also Destroys
        /// </summary>
        /// <param name="destroy"></param>
        public void DisposeRenderTextures(bool destroy)
        {
            // Zero VRAM usage meter
            VRAM_Usage = 0;

            // Dispose render textures
            Helpers.DisposeTextureRef(ref gi, destroy);

        }

#region IDisposable + Unity Scripted Destruction support
        private bool disposedValue = false; // To detect redundant calls

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // Attempt to dispose any existing textures
                    DisposeTextures(true);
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

        ~RenderTextures()
        {
            Dispose();
        }
#endregion
    }
}
