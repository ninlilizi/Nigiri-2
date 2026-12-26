/// <summary>
/// NKLI     : Nigiri - SVONode
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using UnityEngine;

namespace NKLI.Nigiri.SVO
{
    /// <summary>
    /// Packed octree node data format
    /// Length (24B / 192b)
    /// </summary>
    public struct SVONode
    {
        // Pack 32 bits
        // AL = Alpha, 16b
        // LS = Contains light and shadow sample, 1b
        // NM = Needs Mipmap generation
        // OO = Contains orthographic sample only
        // OD = Depth TTL, 4b
        // SC = Sample update counter, 8b
        // Structure [00] [01] [02] [03] [04] [05] [06] [07] [08] [09] [10] [11] [12] [13] [14] [15]
        //            OD   OD   OD   OD   --   --   --   --   --   --   --   --   --   --   --   --
        //           [16]-[17]-[18]-[19] [20]-[21]-[22]-[23] [24]-[25]-[26]-[27] [28]-[29]-[30]-[31]
        //            LS   NM   OO   --   --   --   --   --   SC   SC   SC   SC   SC   SC   SC   SC
        public uint packedMeta;

        // RenderTexture X position, 10b
        // RenderTexture Y position, 10b
        // RenderTexture Z position, 10b
        public uint mipReference;

        // Constructor - UnPacked
        public SVONode(uint _packedTraversal, uint _mipReference)
        {
            // Colour
            packedMeta = _packedTraversal;
            mipReference = _mipReference;
        }

        /// <summary>
        /// Initializes node
        /// </summary>
        public void Intialize()
        {
            packedMeta = 0;
            mipReference = 0;
        }

        public Vector3Int GetMipmapCoord()
        {
            // Done
            return new Vector3Int((int)(mipReference >> 22) & 0x3FF, (int)(mipReference >> 12) & 0x3FF, (int)(mipReference >> 2) & 0x3FF);
        }

        public void SetMipmapCoord(Vector3Int coord)
        {
            mipReference = Convert.ToUInt32((coord.x << 22) | (coord.y << 12) | (coord.z << 2));
        }

        /// <summary>
        /// Returns weather node is opaque
        /// </summary>
        public uint GetIsOpaque()
        {
            return (packedMeta >> 27) & 1;
        }

        /// <summary>
        /// Sets weather node is opaque
        /// </summary>
        public void SetIsOpaque(uint value)
        {
            packedMeta = (packedMeta & (~(0x1U << 27))) | (value);
        }

        /// <summary>
        /// Returns TTL
        /// </summary>
        public uint GetTTL()
        {
            return (packedMeta >> 28) & 0xF;
        }

        /// <summary>
        /// Sets TTL
        /// </summary>    
        public void SetTTL(uint value)
        {
            packedMeta = (packedMeta & (~(0xF << 28))) | (value << 28);
        }

        /// <summary>
        /// Returns single occupancy bit
        /// </summary> 
        public bool GetOccupancyBit(int index)
        {
            return Convert.ToBoolean((packedMeta >> 1 + index) & 1);
        }

        /// <summary>
        /// Returns single occupancy bit
        /// </summary> 
        public bool GetOccupancyBit(int index, uint occupancyBitmap)
        {
            return Convert.ToBoolean((occupancyBitmap >> index) & 1);
        }

        /// <summary>
        /// Sets occupancy bitmap
        /// </summary> 
        public void SetOccupancyBitmap(uint bitmap)
        {
            packedMeta = (packedMeta & (~(0xFFU))) | (bitmap);
        }

        /// <summary>
        /// Gets occupancy bitmap
        /// </summary> 
        public uint GetOccupancyBitmap()
        {
            return (packedMeta) & 0xFF;
        }

        /// <summary>
        /// Gets the flag to mark the node as in need of neighbour populating
        /// </summary>
        public uint GetNeedsPropagation()
        {
            return (packedMeta >> 13) & 1;
        }

        /// <summary>
        /// Sets the flag to mark the node as in need of neighbour populating
        /// </summary>
        public void SetNeedsPropagation(uint value)
        {
            packedMeta = (packedMeta & (~(0x1U << 13))) | (value << 13);
        }
    }
}