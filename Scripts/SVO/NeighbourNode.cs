/// <summary>
/// NKLI     : Nigiri - SVO - Neighbour Node
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using UnityEngine;

namespace NKLI.Nigiri.SVO
{
    /// <summary>
    /// Packed octree node data format
    /// Length (32B / 256b)
    /// </summary>
    struct NeighbourNode
    {
        // Neighbour sample offsets
        public uint[] offset;

        /// <summary>
        /// Initializes node
        /// </summary>
        public NeighbourNode(uint _offset_0, uint _offset_1, uint _offset_2, uint _offset_3, uint _offset_4, uint _offset_5)
        {
            offset = new uint[6];

            offset[0] = _offset_0;
            offset[1] = _offset_1;
            offset[2] = _offset_2;
            offset[3] = _offset_3;
            offset[4] = _offset_4;
            offset[5] = _offset_5;
        }
    }
}