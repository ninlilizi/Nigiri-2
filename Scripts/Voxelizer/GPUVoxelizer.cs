using System.Runtime.InteropServices;

using UnityEngine;
using UnityEngine.Rendering;
using VoxelSystem;

namespace NKLI.Nigiri.VoxelSystem
{

    public class GPUVoxelizer
    {

        private protected const string kVolumeKernelKey = "Volume", kSurfaceFrontKernelKey = "SurfaceFront", kSurfaceBackKernelKey = "SurfaceBack", kTextureKernelKey = "BuildTexture3D";
        private protected const string kStartKey = "_Start", kEndKey = "_End", kSizeKey = "_Size";
        private protected const string kUnitKey = "_Unit", kInvUnitKey = "_InvUnit", kHalfUnitKey = "_HalfUnit";
        private protected const string kWidthKey = "_Width", kHeightKey = "_Height", kDepthKey = "_Depth";
        private protected const string kTriCountKey = "_TrianglesCount", kTriIndexesKey = "_TriangleIndexes";
        private protected const string kVertBufferKey = "_VertBuffer", kUVBufferKey = "_UVBuffer", kTriBufferKey = "_TriBuffer", kNormalBufferKey = "_NormalBuffer";
        private protected const string kVoxelBufferKey = "_VoxelBuffer", kVoxelTextureKey = "_VoxelTexture";
        private protected const string kColorTextureKey = "_ColorTexture";


        private static int GetNearPow2(float n)
        {
            if (n <= 0)
            {
                return 0;
            }
            int k = Mathf.CeilToInt(Mathf.Log(n, 2));
            return (int)Mathf.Pow(2, k);
        }


        public static GPUVoxelData Voxelize(ComputeShader voxelizer, Mesh mesh, int resolution, Bounds bounds, Transform transform, out float unit, bool pow2 = false)
        {
            Vector3[] vertices = mesh.vertices;

            ComputeBuffer vertBuffer = new ComputeBuffer(vertices.Length, Marshal.SizeOf(typeof(Vector3)));
            vertBuffer.SetData(vertices);

            // Transform verts
            Kernel transformVertsKer = new Kernel(voxelizer, "TransformVerts");
            voxelizer.SetBuffer(transformVertsKer.Index, "_VertBuffer_RW", vertBuffer);
            // voxelizer.SetVector("_Scale", transform.lossyScale);

            float maxLength = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            unit = maxLength / resolution;
            float hunit = unit * 0.5f;

            // voxelizer.SetVector("_Rotation", transform.eulerAngles);
            voxelizer.SetVector("_worldPos", transform.position);
            voxelizer.SetMatrix("_ModelMatrix", Matrix4x4.TRS(transform.position, transform.rotation, transform.lossyScale));
            voxelizer.Dispatch(transformVertsKer.Index, vertBuffer.count / 8, 1, 1);

            ComputeBuffer uvBuffer = new ComputeBuffer(vertBuffer.count, Marshal.SizeOf(typeof(Vector2)));
            if (mesh.uv.Length > 0)
            {
                Vector2[] uv = mesh.uv;
                uvBuffer.SetData(uv);
            }

            ComputeBuffer normalBuffer = new ComputeBuffer(vertBuffer.count, Marshal.SizeOf(typeof(Vector3)));
            if (mesh.uv.Length > 0)
            {
                Vector3[] normal = mesh.normals;
                normalBuffer.SetData(normal);
            }
            voxelizer.SetBuffer(transformVertsKer.Index, "_NormalBuffer_RW", normalBuffer);

            int[] triangles = mesh.triangles;
            ComputeBuffer triBuffer = new ComputeBuffer(triangles.Length, Marshal.SizeOf(typeof(int)));
            triBuffer.SetData(triangles);



            // Extend (min & max) to voxelize boundary surface correctly.
            Vector3 start = bounds.min - new Vector3(hunit, hunit, hunit);
            Vector3 end = bounds.max + new Vector3(hunit, hunit, hunit);

            Vector3 size = end - start;

            int w, h, d;
            if (!pow2)
            {
                w = Mathf.CeilToInt(size.x / unit);
                h = Mathf.CeilToInt(size.y / unit);
                d = Mathf.CeilToInt(size.z / unit);
            }
            else
            {
                w = GetNearPow2(size.x / unit);
                h = GetNearPow2(size.y / unit);
                d = GetNearPow2(size.z / unit);
            }

            ComputeBuffer voxelBuffer = new ComputeBuffer(w * h * d, Marshal.SizeOf(typeof(Voxel_g)));
            Voxel_g[] voxels = new Voxel_g[voxelBuffer.count];
            voxelBuffer.SetData(voxels); // initialize voxels explicitly

            // send bounds
            voxelizer.SetVector(kStartKey, start);
            voxelizer.SetVector(kEndKey, end);
            voxelizer.SetVector(kSizeKey, size);

            voxelizer.SetFloat(kUnitKey, unit);
            voxelizer.SetFloat(kInvUnitKey, 1f / unit);
            voxelizer.SetFloat(kHalfUnitKey, hunit);
            voxelizer.SetInt(kWidthKey, w);
            voxelizer.SetInt(kHeightKey, h);
            voxelizer.SetInt(kDepthKey, d);

            // send mesh data
            voxelizer.SetInt(kTriCountKey, triBuffer.count);
            int indexes = triBuffer.count / 3;
            voxelizer.SetInt(kTriIndexesKey, indexes);

            // surface front
            Kernel surfaceFrontKer = new Kernel(voxelizer, kSurfaceFrontKernelKey);
            voxelizer.SetBuffer(surfaceFrontKer.Index, kVertBufferKey, vertBuffer);
            voxelizer.SetBuffer(surfaceFrontKer.Index, kUVBufferKey, uvBuffer);
            voxelizer.SetBuffer(surfaceFrontKer.Index, kNormalBufferKey, normalBuffer);
            voxelizer.SetBuffer(surfaceFrontKer.Index, kTriBufferKey, triBuffer);
            voxelizer.SetBuffer(surfaceFrontKer.Index, kVoxelBufferKey, voxelBuffer);
            voxelizer.Dispatch(surfaceFrontKer.Index, indexes / (int)surfaceFrontKer.ThreadX + 1, (int)surfaceFrontKer.ThreadY, (int)surfaceFrontKer.ThreadZ);

            // surface back
            Kernel surfaceBackKer = new Kernel(voxelizer, kSurfaceBackKernelKey);
            voxelizer.SetBuffer(surfaceBackKer.Index, kVertBufferKey, vertBuffer);
            voxelizer.SetBuffer(surfaceBackKer.Index, kUVBufferKey, uvBuffer);
            voxelizer.SetBuffer(surfaceBackKer.Index, kNormalBufferKey, normalBuffer);
            voxelizer.SetBuffer(surfaceBackKer.Index, kTriBufferKey, triBuffer);
            voxelizer.SetBuffer(surfaceBackKer.Index, kVoxelBufferKey, voxelBuffer);
            voxelizer.Dispatch(surfaceBackKer.Index, indexes / (int)surfaceBackKer.ThreadX + 1, (int)surfaceBackKer.ThreadY, (int)surfaceBackKer.ThreadZ);

            // Voloume
            Kernel volumeKer = new Kernel(voxelizer, kVolumeKernelKey);
            voxelizer.SetBuffer(volumeKer.Index, kVoxelBufferKey, voxelBuffer);
            voxelizer.Dispatch(volumeKer.Index, w / (int)volumeKer.ThreadX + 1, h / (int)volumeKer.ThreadY + 1, (int)surfaceFrontKer.ThreadZ);

            // dispose
            vertBuffer.Release();
            uvBuffer.Release();
            normalBuffer.Release();
            triBuffer.Release();

            return new GPUVoxelData(voxelBuffer, w, h, d, unit);
        }


        public static RenderTexture BuildTexture3D(ComputeShader voxelizer, GPUVoxelData data, RenderTextureFormat format, FilterMode filterMode)
        {
            return BuildTexture3D(voxelizer, data, Texture2D.whiteTexture, format, filterMode);
        }


        private static RenderTexture BuildTexture3D(ComputeShader voxelizer, GPUVoxelData data, Texture2D texture, RenderTextureFormat format, FilterMode filterMode)
        {
            RenderTexture volume = CreateTexture3D(data, format, filterMode);

            Kernel kernel = new Kernel(voxelizer, kTextureKernelKey);
            voxelizer.SetBuffer(kernel.Index, kVoxelBufferKey, data.Buffer);
            voxelizer.SetTexture(kernel.Index, kVoxelTextureKey, volume);
            voxelizer.SetTexture(kernel.Index, kColorTextureKey, texture);
            voxelizer.Dispatch(kernel.Index, data.Width / (int)kernel.ThreadX + 1, data.Height / (int)kernel.ThreadY + 1, data.Depth / (int)kernel.ThreadZ + 1);

            return volume;
        }


        private static RenderTexture CreateTexture3D(GPUVoxelData data, RenderTextureFormat format, FilterMode filterMode)
        {
            RenderTexture texture = new RenderTexture(data.Width, data.Height, 0, format, RenderTextureReadWrite.Default)
            {
                dimension = TextureDimension.Tex3D,
                volumeDepth = data.Depth,
                enableRandomWrite = true,
                filterMode = filterMode,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.Create();

            return texture;
        }
    }
}

