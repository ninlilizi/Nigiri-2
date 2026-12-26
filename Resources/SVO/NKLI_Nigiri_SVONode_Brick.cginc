/// <summary>
/// NKLI     : Nigiri - SVONode Brick CGINC 
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>


/// <summary>
/// Packed octree node data format
/// Length (16B / 128b)
/// </summary>
struct SVONodeBrick
{
	// Linked reference offset or coordinate
	// (isRoot)  Morton/Buffer, target coordinate/Offset, 32b
	// (!isRoot) This buffer offset, 32b
    //uint referenceOffset;

	// Packed metadata (32b)
    uint packedData;


	// Pack 32 bits
	// HL = Baked attenuation, 12b
	// Structure [00] [01] [02] [03] [04] [05] [06] [07] [08] [09] [10] [11] [12] [13] [14] [15]
	//            BA   BA   BA   BA   BA   BA   BA   BA   BA   BA   BA   BA   --   --   --   --
	//           [16] [17] [18] [19] [20] [21] [22] [23] [24] [25] [26] [27] [28] [29] [30] [31]
	//            --   --   --   --   --   --   --   --   --   --   --   --   --   --   --   --
    void PackStruct(uint bakedAtten)
    {
        packedData = (bakedAtten << 20);
    }


	// Unpack 32 bits
    void UnPackStruct(out uint bakedAtten)
    {
        bakedAtten = (packedData >> 20) & 0xFFF;
    }
    

    /// <summary>
    /// Initializes node
    /// </summary>
    inline void Intialize()
    {
        packedData = 0;;
    }
};
