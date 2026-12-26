/// <summary>
/// NKLI     : Nigiri - SVO VolumeTextures
/// Copywrite: Abigail Sara Hocking of Newbury, 2020.
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using UnityEngine;

namespace NKLI.Nigiri.SVO
{
    /// <summary>
    /// Holds all render textures.
    /// Robust implementation of ScriptableObject destruction and IDisposable to ensure memory leak-proof lifetime management.
    /// </summary>
    public class VolumeTextures : ScriptableObject, IDisposable
    {
        // Read-only properties
        public long RAM_Usage { get; private set; } // RAM usage
        public long VRAM_Usage { get; private set; } // VRAM usage
        public long Usage_Brick_Textures { get; private set; } // Friendly usage string

        // Render textures
        public RenderTexture node_Brick_Colour_Texture;
        public RenderTexture node_Brick_Normal_Texture;
        public RenderTexture node_Brick_NodeRef_Texture;

        // Descriptors
        public RenderTextureDescriptor node_Brick_Descriptor_ARGBHalf;
        public RenderTextureDescriptor node_Brick_Descriptor_ARGB32;
        public RenderTextureDescriptor node_Brick_Descriptor_NodeRef;

        // static constants
        public int node_Brick_Resolution = 128;
        public int node_Brick_ResolutionAbs;

        // Debug handle
        public static VolumeTextures Handle;

        /// <summary>
        /// Generic create method
        /// </summary>
        /// <param name="localCam"></param>
        /// <param name="injectionTextureResolution"></param>
        /// <param name="subsamplingRatio"></param>
        public void Awake()
        {
            // Assign
            Handle = this;

            // Bricks are padded
            node_Brick_ResolutionAbs = node_Brick_Resolution * 3;
        }

        /// <summary>
        /// Create render texture
        /// </summary>
        /// <param name="localCam"></param>
        /// <param name="injectionTextureResolution"></param>
        /// <param name="subsamplingRatio"></param>
        public void CreateVolumeTextures()
        {
            // First release any existing
            DisposeVolumeTextures(false);


            // Descriptor
            node_Brick_Descriptor_ARGBHalf = new RenderTextureDescriptor();
            node_Brick_Descriptor_ARGBHalf.bindMS = false;
            node_Brick_Descriptor_ARGBHalf.colorFormat = RenderTextureFormat.ARGBHalf;
            node_Brick_Descriptor_ARGBHalf.depthBufferBits = 0;
            node_Brick_Descriptor_ARGBHalf.dimension = UnityEngine.Rendering.TextureDimension.Tex3D;
            node_Brick_Descriptor_ARGBHalf.enableRandomWrite = true;
            node_Brick_Descriptor_ARGBHalf.width = node_Brick_ResolutionAbs;
            node_Brick_Descriptor_ARGBHalf.height = node_Brick_ResolutionAbs;
            node_Brick_Descriptor_ARGBHalf.volumeDepth = node_Brick_ResolutionAbs;
            node_Brick_Descriptor_ARGBHalf.msaaSamples = 1;
            node_Brick_Descriptor_ARGBHalf.sRGB = false;
            node_Brick_Descriptor_ARGBHalf.autoGenerateMips = false;
            node_Brick_Descriptor_ARGBHalf.useMipMap = false;

            // Descriptor
            node_Brick_Descriptor_ARGB32 = new RenderTextureDescriptor();
            node_Brick_Descriptor_ARGB32.bindMS = false;
            node_Brick_Descriptor_ARGB32.colorFormat = RenderTextureFormat.ARGB32;
            node_Brick_Descriptor_ARGB32.depthBufferBits = 0;
            node_Brick_Descriptor_ARGB32.dimension = UnityEngine.Rendering.TextureDimension.Tex3D;
            node_Brick_Descriptor_ARGB32.enableRandomWrite = true;
            node_Brick_Descriptor_ARGB32.width = node_Brick_ResolutionAbs;
            node_Brick_Descriptor_ARGB32.height = node_Brick_ResolutionAbs;
            node_Brick_Descriptor_ARGB32.volumeDepth = node_Brick_ResolutionAbs;
            node_Brick_Descriptor_ARGB32.msaaSamples = 1;
            node_Brick_Descriptor_ARGB32.sRGB = false;
            node_Brick_Descriptor_ARGB32.autoGenerateMips = false;
            node_Brick_Descriptor_ARGB32.useMipMap = false;

            // Descriptor
            node_Brick_Descriptor_NodeRef = new RenderTextureDescriptor();
            node_Brick_Descriptor_NodeRef.bindMS = false;
            node_Brick_Descriptor_NodeRef.colorFormat = RenderTextureFormat.RInt;
            node_Brick_Descriptor_NodeRef.depthBufferBits = 0;
            node_Brick_Descriptor_NodeRef.dimension = UnityEngine.Rendering.TextureDimension.Tex3D;
            node_Brick_Descriptor_NodeRef.enableRandomWrite = true;
            node_Brick_Descriptor_NodeRef.width = node_Brick_Resolution;
            node_Brick_Descriptor_NodeRef.height = node_Brick_Resolution;
            node_Brick_Descriptor_NodeRef.volumeDepth = node_Brick_Resolution;
            node_Brick_Descriptor_NodeRef.msaaSamples = 1;
            node_Brick_Descriptor_NodeRef.sRGB = false;
            node_Brick_Descriptor_NodeRef.autoGenerateMips = false;
            node_Brick_Descriptor_NodeRef.useMipMap = false;

            // Create textures
            node_Brick_Colour_Texture = new RenderTexture(node_Brick_Descriptor_ARGBHalf);
            node_Brick_Normal_Texture = new RenderTexture(node_Brick_Descriptor_ARGB32);
            node_Brick_NodeRef_Texture = new RenderTexture(node_Brick_Descriptor_NodeRef);

            // Tags for profiler visibility
            node_Brick_Colour_Texture.name = "<Nigiri> SVO Colour bricks";
            node_Brick_Normal_Texture.name = "<Nigiri> SVO Normal bricks";
            node_Brick_NodeRef_Texture.name = "<Nigiri> SVO Brick node references";

            // Must not be filtered
            node_Brick_Colour_Texture.filterMode = FilterMode.Bilinear;
            node_Brick_Normal_Texture.filterMode = FilterMode.Bilinear;
            node_Brick_NodeRef_Texture.filterMode = FilterMode.Point;

            node_Brick_Colour_Texture.wrapMode = TextureWrapMode.Clamp;
            node_Brick_Normal_Texture.wrapMode = TextureWrapMode.Clamp;
            node_Brick_NodeRef_Texture.wrapMode = TextureWrapMode.Clamp;

            // Create textures
            node_Brick_Colour_Texture.Create();
            node_Brick_Normal_Texture.Create();
            node_Brick_NodeRef_Texture.Create();

            // Zero before accumulating
            Usage_Brick_Textures = 0;

            // VRAM estimation
            if (!(node_Brick_Colour_Texture is null))
                Usage_Brick_Textures += (long)node_Brick_ResolutionAbs * node_Brick_ResolutionAbs * node_Brick_ResolutionAbs * bitValue(node_Brick_Colour_Texture);

            // VRAM estimation
            if (!(node_Brick_Colour_Texture is null))
                Usage_Brick_Textures += (long)node_Brick_ResolutionAbs * node_Brick_ResolutionAbs * node_Brick_ResolutionAbs * bitValue(node_Brick_Normal_Texture);

            VRAM_Usage += Usage_Brick_Textures;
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
                case RenderTextureFormat.RInt:
                    bit = 32;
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
            DisposeVolumeTextures(destroy);
        }

        /// <summary>S`1``1`1
        /// Disposes all render textures, optionally also Destroys
        /// </summary>
        /// <param name="destroy"></param>
        public void DisposeVolumeTextures(bool destroy)
        {
            // Zero VRAM usage meter
            VRAM_Usage = 0;

            // Dispose render textures
            Nigiri.Helpers.DisposeTextureRef(ref node_Brick_Colour_Texture, destroy);
            Nigiri.Helpers.DisposeTextureRef(ref node_Brick_Normal_Texture, destroy);
            Nigiri.Helpers.DisposeTextureRef(ref node_Brick_NodeRef_Texture, destroy);
        }

        #region IDisposable + Unity Scriped Destruction support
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

        ~VolumeTextures()
        {
            Dispose();
        }
        #endregion
    }
}
