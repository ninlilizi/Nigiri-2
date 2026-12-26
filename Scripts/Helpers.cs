/// <summary>
/// NKLI     : Nigiri - Helpers
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using System.Collections.Generic;
using UnityEngine;
using MessagePack;

namespace NKLI.Nigiri
{
    public class Helpers : ScriptableObject
    {
        /// <summary>
        /// Dispose and optionally destroy a texture
        /// </summary>
        /// <param name="rt"></param>
        public static void DisposeTextureRef(ref RenderTexture rt, bool destroy)
        {
            if (rt != null)
            {
                if (RenderTexture.active != rt) rt.Release();
                if (destroy)
                {
                    if (Application.isEditor) DestroyImmediate(rt);
                    else Destroy(rt);
                }
            }
        }


        /// <summary>
        /// Destroy a scriptable object using optimal method
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="refereceObject"></param>
        public static void DestroyScriptableObject<T>(ref T refereceObject)
        {
            var scriptableObject = Convert.ChangeType(refereceObject, typeof(T));
            if (Application.isEditor) DestroyImmediate((ScriptableObject)scriptableObject);
            else Destroy((ScriptableObject)scriptableObject);
        }

        /// <summary>
        /// Destroy a game object using optimal method
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="refereceObject"></param>
        public static void DestroyGameObject<T>(ref T refereceObject)
        {
            var gameObject = Convert.ChangeType(refereceObject, typeof(T));
            if (Application.isEditor) DestroyImmediate((GameObject)gameObject);
            else Destroy((GameObject)gameObject);
        }

        /// <summary>
        /// Destroy a game object using optimal method
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="refereceObject"></param>
        public static void DestroyComponent<T>(ref T refereceObject)
        {
            var gameObject = Convert.ChangeType(refereceObject, typeof(T));
            if (Application.isEditor) DestroyImmediate((Component)gameObject);
            else Destroy((Component)gameObject);
        }

        /// <summary>
        /// Rounds up to the nearest multiple
        /// </summary>
        /// <param name="num"></param>
        /// <param name="multiple"></param>
        /// <returns></returns>
        public static int RoundUp(int num, int multiple)
        {
            if (multiple == 0)
                return 0;
            int add = multiple / Math.Abs(multiple);
            return ((num + multiple - add) / multiple) * multiple;
        }

        /// <summary>
        /// Returns supplied ratio as string containing percentage
        /// </summary>
        /// <param name="ratio"></param>
        /// <returns></returns>
        public static string FormatPercentage(double ratio)
        {
            return string.Format("{0:0.0%}", ratio);
        }

        /// <summary>
        /// Formats byte size value into readable string
        /// </summary>
        /// <param name="size"></param>
        /// <returns></returns>
        public static string FormatSize(long size)
        {
            if (size > 1073741824) return String.Format("{0:n2}", ((decimal)size / (decimal)1073741824)) + "GB";
            else if (size > 1048576) return String.Format("{0:n2}", ((decimal)size / (decimal)1048576)) + "MB";
            else if (size > 1024) return String.Format("{0:n2}", ((decimal)size / (decimal)1024)) + "KB";
            else return size + "B";
        }

        /// <summary>
        /// Formats byte size value into readable string
        /// </summary>
        /// <param name="size"></param>
        /// <returns></returns>
        public static string FormatSize(ulong size)
        {
            if (size > 1073741824) return String.Format("{0:n2}", ((decimal)size / (decimal)1073741824)) + "GB";
            else if (size > 1048576) return String.Format("{0:n2}", ((decimal)size / (decimal)1048576)) + "MB";
            else if (size > 1024) return String.Format("{0:n2}", ((decimal)size / (decimal)1024)) + "KB";
            else return size + "B";
        }

        /// <summary>
        /// Formats byte size value into readable string
        /// </summary>
        /// <param name="size"></param>
        /// <returns></returns>
        public static string FormatSize(int size)
        {
            if (size > 1073741824) return String.Format("{0:n2}", ((decimal)size / (decimal)1073741824)) + "GB";
            else if (size > 1048576) return String.Format("{0:n2}", ((decimal)size / (decimal)1048576)) + "MB";
            else if (size > 1024) return String.Format("{0:n2}", ((decimal)size / (decimal)1024)) + "KB";
            else return size + "B";
        }

        public static Matrix4x4 GetTRSMatrix(Transform transform)
        {
            return Matrix4x4.TRS(transform.localPosition, transform.localRotation, transform.localScale);
        }
    }

    #region Serializable Vector2
    /// <summary>
    /// Since unity doesn't flag the Vector3 as serializable, we
    /// need to create our own version. This one will automatically convert
    /// between Vector3 and SerializableVector3
    /// </summary>
    [Serializable]
    [MessagePackObject]
    [MessagePackFormatter(typeof(VoxelSystem.Formatters.NKLI.Nigiri.SerializableVector2Formatter))]
    public struct SerializableVector2
    {
        /// <summary>
        /// x component
        /// </summary>
        [Key(0)]
        public float x;

        /// <summary>
        /// y component
        /// </summary>
        [Key(1)]
        public float y;

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="rX"></param>
        /// <param name="rY"></param>
        public SerializableVector2(float rX, float rY)
        {
            x = rX;
            y = rY;
        }

        /// <summary>
        /// Returns a string representation of the object
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return String.Format("[{0}, {1}]", x, y);
        }

        /// <summary>
        /// Automatic conversion from SerializableVector3 to Vector3
        /// </summary>
        /// <param name="rValue"></param>
        /// <returns></returns>
        public static implicit operator Vector2(SerializableVector2 rValue)
        {
            return new Vector3(rValue.x, rValue.y);
        }

        /// <summary>
        /// Automatic conversion from Vector3 to SerializableVector3
        /// </summary>
        /// <param name="rValue"></param>
        /// <returns></returns>
        public static implicit operator SerializableVector2(Vector2 rValue)
        {
            return new SerializableVector2(rValue.x, rValue.y);
        }
    }
    #endregion

    #region Serializable Vector3
    /// <summary>
    /// Since unity doesn't flag the Vector3 as serializable, we
    /// need to create our own version. This one will automatically convert
    /// between Vector3 and SerializableVector3
    /// </summary>
    [Serializable]
    [MessagePackObject]
    [MessagePackFormatter(typeof(VoxelSystem.Formatters.NKLI.Nigiri.SerializableVector3Formatter))]
    public struct SerializableVector3
    {
        /// <summary>
        /// x component
        /// </summary>
        [Key(0)]
        public float x;

        /// <summary>
        /// y component
        /// </summary>
        [Key(1)]
        public float y;

        /// <summary>
        /// z component
        /// </summary>
        [Key(2)]
        public float z;

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="rX"></param>
        /// <param name="rY"></param>
        /// <param name="rZ"></param>
        public SerializableVector3(float rX, float rY, float rZ)
        {
            x = rX;
            y = rY;
            z = rZ;
        }

        /// <summary>
        /// Returns a string representation of the object
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return String.Format("[{0}, {1}, {2}]", x, y, z);
        }

        /// <summary>
        /// Automatic conversion from SerializableVector3 to Vector3
        /// </summary>
        /// <param name="rValue"></param>
        /// <returns></returns>
        public static implicit operator Vector3(SerializableVector3 rValue)
        {
            return new Vector3(rValue.x, rValue.y, rValue.z);
        }

        /// <summary>
        /// Automatic conversion from Vector3 to SerializableVector3
        /// </summary>
        /// <param name="rValue"></param>
        /// <returns></returns>
        public static implicit operator SerializableVector3(Vector3 rValue)
        {
            return new SerializableVector3(rValue.x, rValue.y, rValue.z);
        }
    }
    #endregion

    #region Serializable Vector4
    /// <summary>
    /// Since unity doesn't flag the Vector3 as serializable, we
    /// need to create our own version. This one will automatically convert
    /// between Vector3 and SerializableVector3
    /// </summary>
    [Serializable]
    [MessagePackObject]
    [MessagePackFormatter(typeof(VoxelSystem.Formatters.NKLI.Nigiri.SerializableVector4Formatter))]
    public struct SerializableVector4
    {
        /// <summary>
        /// x component
        /// </summary>
        [Key(0)]
        public float x;

        /// <summary>
        /// y component
        /// </summary>
        [Key(1)]
        public float y;

        /// <summary>
        /// z component
        /// </summary>
        [Key(2)]
        public float z;

        /// <summary>
        /// w component
        /// </summary>
        [Key(3)]
        public float w;

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="rX"></param>
        /// <param name="rY"></param>
        /// <param name="rZ"></param>
        /// <param name="rW"></param>
        public SerializableVector4(float rX, float rY, float rZ, float rW)
        {
            x = rX;
            y = rY;
            z = rZ;
            w = rW;
        }

        /// <summary>
        /// Returns a string representation of the object
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            return String.Format("[{0}, {1}, {2}, {3}]", x, y, z, w);
        }

        /// <summary>
        /// Automatic conversion from SerializableVector3 to Vector3
        /// </summary>
        /// <param name="rValue"></param>
        /// <returns></returns>
        public static implicit operator Vector4(SerializableVector4 rValue)
        {
            return new Vector4(rValue.x, rValue.y, rValue.z, rValue.w);
        }

        /// <summary>
        /// Automatic conversion from Vector3 to SerializableVector3
        /// </summary>
        /// <param name="rValue"></param>
        /// <returns></returns>
        public static implicit operator SerializableVector4(Vector4 rValue)
        {
            return new SerializableVector4(rValue.x, rValue.y, rValue.z, rValue.w);
        }
    }
    #endregion
}



