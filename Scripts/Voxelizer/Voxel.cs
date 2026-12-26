using MessagePack;
using System;
using System.Runtime.InteropServices;

using UnityEngine;


namespace NKLI.Nigiri.VoxelSystem
{
    [Serializable]
    [MessagePackObject]
    [MessagePackFormatter(typeof(Formatters.NKLI.Nigiri.VoxelSystem.Voxel_tFormatter))]
    [StructLayout(LayoutKind.Sequential)]
    public struct Voxel_t // 256b 32B
    {
        [Key(0)]
        public SerializableVector3 position; // 96b
        [Key(1)]
        public SerializableVector2 uv; // 64b
        [Key(2)]
        public SerializableVector3 normal; // 96b

        public Voxel_t(SerializableVector3 _position, SerializableVector2 _uv, SerializableVector3 _normal)
        {
            position = _position;
            uv = _uv;
            normal = _normal;
        }
    }

    public struct Voxel_g // 288b 36B
    {
        public Vector3 position; // 96b
        public Vector2 uv; // 64b
        public Vector3 normal; // 96b
        public uint fill; // 32b
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Voxel_clear // 96b 12B
    {
        public Vector3 position; // 96b
    }

    [StructLayout(LayoutKind.Sequential)]
    public class Voxel_cache // 224b 28B
    {
        public float positionX; // 32b
        public float positionY; // 32b
        public float positionZ; // 32b
        public float uvX; // 32b
        public float uvY; // 32b
        public float normalX; // 32b
        public float normalY; // 32b
    }
}

