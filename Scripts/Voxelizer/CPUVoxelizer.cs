using System;
using System.Collections.Generic;
using NKLI.Nigiri.SYS;
using UnityEngine;

namespace NKLI.Nigiri.VoxelSystem
{

    public class CPUVoxelizer
    {

        public class Triangle
        {
            public Vector3 a, b, c;
            public Bounds bounds;
            public bool frontFacing;

            public Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 dir)
            {
                this.a = a;
                this.b = b;
                this.c = c;

                Vector3 cross = Vector3.Cross(b - a, c - a);
                this.frontFacing = (Vector3.Dot(cross, dir) <= 0f);

                Vector3 min = Vector3.Min(Vector3.Min(a, b), c);
                Vector3 max = Vector3.Max(Vector3.Max(a, b), c);
                bounds.SetMinMax(min, max);
            }

            public Vector2 GetUV(Vector3 p, Vector2 uva, Vector2 uvb, Vector2 uvc)
            {
                float u, v, w;
                Barycentric(p, out u, out v, out w);
                return uva * u + uvb * v + uvc * w;
            }

            public Vector2 GetNorm(Vector3 p, Vector3 norma, Vector3 normb, Vector3 normc)
            {
                float u, v, w;
                Barycentric(p, out u, out v, out w);
                return norma * u + normb * v + normc * w;
            }

            // https://gamedev.stackexchange.com/questions/23743/whats-the-most-efficient-way-to-find-barycentric-coordinates
            public void Barycentric(Vector3 p, out float u, out float v, out float w)
            {
                Vector3 v0 = b - a, v1 = c - a, v2 = p - a;
                float d00 = Vector3.Dot(v0, v0);
                float d01 = Vector3.Dot(v0, v1);
                float d11 = Vector3.Dot(v1, v1);
                float d20 = Vector3.Dot(v2, v0);
                float d21 = Vector3.Dot(v2, v1);
                float denom = 1f / (d00 * d11 - d01 * d01);
                v = (d11 * d20 - d01 * d21) * denom;
                w = (d00 * d21 - d01 * d20) * denom;
                u = 1.0f - v - w;
            }

        }

        // http://blog.wolfire.com/2009/11/Triangle-mesh-voxelization
        public static void Voxelize(Vector2[] uvs, Vector3[] normals, int[] indices, Vector3 boundsMin, Vector3 boundsMax, Vector3 boundsSize, Vector3[] vertices, int resolution, string ObjectName, out List<Voxel_t> voxels, out float unit)
        {
            //mesh.RecalculateBounds();
            resolution = Mathf.Max(resolution, 1);
            //var bounds = mesh.bounds;
            float maxLength = Mathf.Max(boundsSize.x, Mathf.Max(boundsSize.y, boundsSize.z));
            unit = maxLength / resolution;
            float hunit = unit * 0.5f;

            Vector3 start = boundsMin - new Vector3(hunit, hunit, hunit);
            Vector3 end = boundsMax + new Vector3(hunit, hunit, hunit);
            Vector3 size = end - start;

            int width = Mathf.CeilToInt(size.x / unit);
            int height = Mathf.CeilToInt(size.y / unit);
            int depth = Mathf.CeilToInt(size.z / unit);

            Voxel_t[,,] volume = new Voxel_t[1, 1, 1];
            try
            {
                volume = new Voxel_t[width, height, depth]; // Temporary fat storage
            }
            catch (Exception ex)
            {
                ThreadManager.Instance().Enqueue(() => Debug.LogError(
                    "voxing error. width:" + width + ", height:" + height + ", depth:" + depth +
                    ", boundsMin" + boundsMin + ", boundsMax" + boundsMax + ", boundsSize" + boundsSize +
                    ", maxLength:" + maxLength + ", resolution:" + resolution + ", unit:" + (maxLength / resolution) + ", object: " + ObjectName + Environment.NewLine + ex));

                voxels = new List<Voxel_t>();
                return;
            }

            bool[,,] filled = new bool[width, height, depth]; // Temporary voxel filled status
            Bounds[,,] boxes = new Bounds[width, height, depth];
            Vector3 voxelSize = Vector3.one * unit;
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int z = 0; z < depth; z++)
                    {
                        var p = new Vector3(x, y, z) * unit + start;
                        var aabb = new Bounds(p, voxelSize);
                        boxes[x, y, z] = aabb;
                    }
                }
            }

            // build triangles
            Vector2 uv00 = Vector2.zero;
            Vector3 norm00 = Vector3.zero;
            Vector3 direction = Vector3.forward;

            for (int i = 0, n = indices.Length; i < n; i += 3)
            {
                Triangle tri = new Triangle(
                    vertices[indices[i]],
                    vertices[indices[i + 1]],
                    vertices[indices[i + 2]],
                    direction
                );

                // TODO - Later we can remove some passes to sample during insertion rather than in advance
                Vector2 uva, uvb, uvc;
                if (uvs.Length > 0)
                {
                    uva = uvs[indices[i]];
                    uvb = uvs[indices[i + 1]];
                    uvc = uvs[indices[i + 2]];
                }
                else
                {
                    uva = uvb = uvc = uv00;
                }

                Vector3 norma, normb, normc;
                if (uvs.Length > 0)
                {
                    norma = normals[indices[i]];
                    normb = normals[indices[i + 1]];
                    normc = normals[indices[i + 2]];
                }
                else
                {
                    norma = normb = normc = uv00;
                }

                Vector3 min = tri.bounds.min - start;
                Vector3 max = tri.bounds.max - start;
                int iminX = Mathf.RoundToInt(min.x / unit), iminY = Mathf.RoundToInt(min.y / unit), iminZ = Mathf.RoundToInt(min.z / unit);
                int imaxX = Mathf.RoundToInt(max.x / unit), imaxY = Mathf.RoundToInt(max.y / unit), imaxZ = Mathf.RoundToInt(max.z / unit);

                iminX = Mathf.Clamp(iminX, 0, width - 1);
                iminY = Mathf.Clamp(iminY, 0, height - 1);
                iminZ = Mathf.Clamp(iminZ, 0, depth - 1);
                imaxX = Mathf.Clamp(imaxX, 0, width - 1);
                imaxY = Mathf.Clamp(imaxY, 0, height - 1);
                imaxZ = Mathf.Clamp(imaxZ, 0, depth - 1);

                for (int x = iminX; x <= imaxX; x++)
                {
                    for (int y = iminY; y <= imaxY; y++)
                    {
                        for (int z = iminZ; z <= imaxZ; z++)
                        {
                            if (Intersects(tri, boxes[x, y, z]))
                            {
                                Voxel_t voxel = volume[x, y, z];
                                voxel.position = boxes[x, y, z].center;

                                // TODO - Later we can remove some passes to sample during insertion rather than in advance
                                voxel.uv = tri.GetUV(voxel.position, uva, uvb, uvc);

                                Vector3 triNormal = tri.GetNorm(voxel.position, norma, normb, normc);
                                //new Vector3(triNormal.x, triNormal.y, 0);
                                Plane plane = new Plane(tri.a, tri.b, tri.c);

                                Vector3 norm = plane.normal;

                                voxel.normal =
                                norm;
                                //triNormal;

                                filled[x, y, z] = filled[x, y, z] | true;
                                volume[x, y, z] = voxel;
                            }
                        }
                    }
                }
            }

            int misSizedArrayErrorCounter = 0;
        Voxelize_RetryCopyAsError:
            try
            {
                voxels = new List<Voxel_t>();
                for (int x = 0; x < width; x++)
                {
                    for (int y = 0; y < height; y++)
                    {
                        for (int z = 0; z < depth; z++)
                        {
                            if (filled[x, y, z])
                            {
                                voxels.Add(volume[x, y, z]);
                            }
                        }
                    }
                }
            }
            catch (ArgumentException) // Mis-sized array
            {
                ++misSizedArrayErrorCounter;
                if (misSizedArrayErrorCounter > 5)
                {
                    voxels = new List<Voxel_t>(0);
                    return;
                }

                voxels = new List<Voxel_t>(width * height * depth);
                goto Voxelize_RetryCopyAsError;
            }
            catch (IndexOutOfRangeException)
            {
                voxels = new List<Voxel_t>(0);
                return;
            }
        }

        public static bool Intersects(Triangle tri, Bounds aabb)
        {
            float p0, p1, p2, r;

            Vector3 center = aabb.center, extents = aabb.max - center;

            Vector3 v0 = tri.a - center,
                v1 = tri.b - center,
                v2 = tri.c - center;

            Vector3 f0 = v1 - v0,
                f1 = v2 - v1,
                f2 = v0 - v2;

            Vector3 a00 = new Vector3(0, -f0.z, f0.y),
                a01 = new Vector3(0, -f1.z, f1.y),
                a02 = new Vector3(0, -f2.z, f2.y),
                a10 = new Vector3(f0.z, 0, -f0.x),
                a11 = new Vector3(f1.z, 0, -f1.x),
                a12 = new Vector3(f2.z, 0, -f2.x),
                a20 = new Vector3(-f0.y, f0.x, 0),
                a21 = new Vector3(-f1.y, f1.x, 0),
                a22 = new Vector3(-f2.y, f2.x, 0);

            // Test axis a00
            p0 = Vector3.Dot(v0, a00);
            p1 = Vector3.Dot(v1, a00);
            p2 = Vector3.Dot(v2, a00);
            r = extents.y * Mathf.Abs(f0.z) + extents.z * Mathf.Abs(f0.y);

            if (Mathf.Max(-Mathf.Max(p0, p1, p2), Mathf.Min(p0, p1, p2)) > r)
            {
                return false;
            }

            // Test axis a01
            p0 = Vector3.Dot(v0, a01);
            p1 = Vector3.Dot(v1, a01);
            p2 = Vector3.Dot(v2, a01);
            r = extents.y * Mathf.Abs(f1.z) + extents.z * Mathf.Abs(f1.y);

            if (Mathf.Max(-Mathf.Max(p0, p1, p2), Mathf.Min(p0, p1, p2)) > r)
            {
                return false;
            }

            // Test axis a02
            p0 = Vector3.Dot(v0, a02);
            p1 = Vector3.Dot(v1, a02);
            p2 = Vector3.Dot(v2, a02);
            r = extents.y * Mathf.Abs(f2.z) + extents.z * Mathf.Abs(f2.y);

            if (Mathf.Max(-Mathf.Max(p0, p1, p2), Mathf.Min(p0, p1, p2)) > r)
            {
                return false;
            }

            // Test axis a10
            p0 = Vector3.Dot(v0, a10);
            p1 = Vector3.Dot(v1, a10);
            p2 = Vector3.Dot(v2, a10);
            r = extents.x * Mathf.Abs(f0.z) + extents.z * Mathf.Abs(f0.x);
            if (Mathf.Max(-Mathf.Max(p0, p1, p2), Mathf.Min(p0, p1, p2)) > r)
            {
                return false;
            }

            // Test axis a11
            p0 = Vector3.Dot(v0, a11);
            p1 = Vector3.Dot(v1, a11);
            p2 = Vector3.Dot(v2, a11);
            r = extents.x * Mathf.Abs(f1.z) + extents.z * Mathf.Abs(f1.x);

            if (Mathf.Max(-Mathf.Max(p0, p1, p2), Mathf.Min(p0, p1, p2)) > r)
            {
                return false;
            }

            // Test axis a12
            p0 = Vector3.Dot(v0, a12);
            p1 = Vector3.Dot(v1, a12);
            p2 = Vector3.Dot(v2, a12);
            r = extents.x * Mathf.Abs(f2.z) + extents.z * Mathf.Abs(f2.x);

            if (Mathf.Max(-Mathf.Max(p0, p1, p2), Mathf.Min(p0, p1, p2)) > r)
            {
                return false;
            }

            // Test axis a20
            p0 = Vector3.Dot(v0, a20);
            p1 = Vector3.Dot(v1, a20);
            p2 = Vector3.Dot(v2, a20);
            r = extents.x * Mathf.Abs(f0.y) + extents.y * Mathf.Abs(f0.x);

            if (Mathf.Max(-Mathf.Max(p0, p1, p2), Mathf.Min(p0, p1, p2)) > r)
            {
                return false;
            }

            // Test axis a21
            p0 = Vector3.Dot(v0, a21);
            p1 = Vector3.Dot(v1, a21);
            p2 = Vector3.Dot(v2, a21);
            r = extents.x * Mathf.Abs(f1.y) + extents.y * Mathf.Abs(f1.x);

            if (Mathf.Max(-Mathf.Max(p0, p1, p2), Mathf.Min(p0, p1, p2)) > r)
            {
                return false;
            }

            // Test axis a22
            p0 = Vector3.Dot(v0, a22);
            p1 = Vector3.Dot(v1, a22);
            p2 = Vector3.Dot(v2, a22);
            r = extents.x * Mathf.Abs(f2.y) + extents.y * Mathf.Abs(f2.x);

            if (Mathf.Max(-Mathf.Max(p0, p1, p2), Mathf.Min(p0, p1, p2)) > r)
            {
                return false;
            }

            if (Mathf.Max(v0.x, v1.x, v2.x) < -extents.x || Mathf.Min(v0.x, v1.x, v2.x) > extents.x)
            {
                return false;
            }

            if (Mathf.Max(v0.y, v1.y, v2.y) < -extents.y || Mathf.Min(v0.y, v1.y, v2.y) > extents.y)
            {
                return false;
            }

            if (Mathf.Max(v0.z, v1.z, v2.z) < -extents.z || Mathf.Min(v0.z, v1.z, v2.z) > extents.z)
            {
                return false;
            }

            Vector3 normal = Vector3.Cross(f1, f0).normalized;
            Plane pl = new Plane(normal, Vector3.Dot(normal, tri.a));
            return Intersects(pl, aabb);
        }

        public static bool Intersects(Plane pl, Bounds aabb)
        {
            Vector3 center = aabb.center;
            Vector3 extents = aabb.max - center;

            float r = extents.x * Mathf.Abs(pl.normal.x) + extents.y * Mathf.Abs(pl.normal.y) + extents.z * Mathf.Abs(pl.normal.z);
            float s = Vector3.Dot(pl.normal, center) - pl.distance;

            return Mathf.Abs(s) <= r;
        }

    }

}


