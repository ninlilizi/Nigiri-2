/// <summary>
/// NKLI     : Nigiri - SVONode CGINC
/// Copywrite: Abigail Sara Hocking of Newbury, 2020.
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

///

/// <summary>
/// Packed octree node data format
/// Length (24B / 192b)
/// </summary>
struct SVONode
{
    // Pack 32 bits
	// IO = Is opaque?, 1b
    // NM = Needs Mip-map generation
	// SC = TTL since voxel last hit, 8b - Removed
    // SV - Static voxel
    // IS - Importance sampling
    // RA - Rolling sample average index
    // IL - Illumination - Contains emission or light source
    // Structure [00] [01] [02] [03] [04] [05] [06] [07] [08] [09] [10] [11] [12] [13] [14] [15]
    //            IO   NM   SV   IS   IL   RA   RA   RA   RA   RA   RA   RA   RA   --   --   --
    //           [16]-[17]-[18]-[19] [20]-[21]-[22]-[23] [24]-[25]-[26]-[27] [28]-[29]-[30]-[31]
    //            --   --   --   --   --   --   --   --   --   --   --   --   --   --   --   --
    uint packedMeta;

    // RenderTexture X position, 10b
    // RenderTexture Y position, 10b
    // RenderTexture Z position, 10b
    uint mipReference;


    // When used in shader, pad to fit 128 bit cache alignment
    //uint pad0;
    //uint pad1;
    // In cases of 64 bit payloads, this is unnecessary

    /// <summary>
    /// Initializes node
    /// </summary
    inline void Intialize()
    {
        packedMeta = 0;
        mipReference = 0;
    }


    inline uint3 GetMipmapCoord()
    {
        // Return coordinate
        return uint3((mipReference >> 22) & 0x3FF, (mipReference >> 12) & 0x3FF, (mipReference >> 2) & 0x3FF);
    }

    inline void SetMipmapCoord(uint3 coord)
    {
        mipReference = ((coord.x & 0x3FF) << 22) | ((coord.y & 0x3FF) << 12) | ((coord.z & 0x3FF) << 2);
    }


    /// <summary>
    /// Sets the flag to mark the node as static data
    /// </summary>
    inline void SetIsStaticVoxel()
    {
        // Set the bit
        packedMeta |= (1 << 29);
    }


    /// <summary>
    /// Gets the flag to mark the node as static data
    /// </summary>
    inline uint GetIsStaticVoxel()
    {
        return (packedMeta >> 29) & 1;
    }


    /// <summary>
	/// Clears the flag to mark the node as static data
	/// </summary>
    inline void ClearIsStaticVoxel()
    {
        packedMeta &= ~(1 << 29);
    }


    /// <summary>
    /// Sets the flag to mark the node for importance sample
    /// </summary>
    inline void SetImportance()
    {
        // Set the bit
        packedMeta |= (1 << 28);
    }


    /// <summary>
    /// Gets the flag to mark the node for importance sample
    /// </summary>
    inline uint GetImportance()
    {
        return (packedMeta >> 28) & 1;
    }


    /// <summary>
    /// Clears the flag to mark the node for importance sample
    /// </summary>
    inline void ClearImportance()
    {
        packedMeta &= ~(1 << 28);
    }


    /// <summary>
    /// Returns the current sample count
    /// </summary>
    inline uint GetRollingAverageIndex()
    {
        return (packedMeta >> 12) & 0xFF;
    }


    /// <summary>
    /// Zeros the counter
    /// </summary>
    inline void ZeroRollingAverageIndex()
    {
        packedMeta &= ~(0xFF << 19);
    }


    /// <summary>
    /// Increments the counter and returns original value
    /// </summary>
    inline uint IncrementReturnRollingAverageIndex()
    {
        uint count = (packedMeta >> 19) & 0xFF;

        InterlockedAnd(packedMeta, ~(0xF << 19));
        InterlockedOr(packedMeta, count++);

        return count;
    }


    /// <summary>
    /// Increments the counter
    /// </summary>
    inline void IncrementRollingAverageIndex()
    {
        uint count = (packedMeta >> 19) & 0xF;

        packedMeta &= ~(0xF << 19);
        packedMeta |= count++;

        return;
    }


    /// <summary>
    /// Gets the flag to mark if contains a source of illumination
    /// </summary>
    inline uint GetContainsIllumination()
    {
        return (packedMeta >> 27) & 1;
    }


    /// <summary>
    /// Sets the flag to mark if contains a source of illumination
    /// </summary>
    inline void SetContainsIllumination()
    {
        packedMeta |= (1 << 27);
    }


    /// <summary>
    /// Clears the flag to mark if contains a source of illumination
    /// </summary>
    inline void ClearContainsIllumination()
    {
        packedMeta &= ~(1 << 27);
    }


    /// <summary>
    /// Gets the flag to mark if a 2 way node reference error is detected
    /// </summary>
    inline uint GetNeedsMipmapping()
    {
        return (packedMeta >> 30) & 1;
    }


    /// <summary>
    /// Sets the flag to mark if a 2 way node reference error is detected
    /// </summary>
    inline void SetNeedsMipmapping()
    {
        InterlockedOr(packedMeta, (1 << 30));
    }


    /// <summary>
    /// Sets the flag to mark if a 2 way node reference error is detected
    /// </summary>
    inline void SetNeedsMipmappingLocal()
    {
        packedMeta |= (1 << 30);
    }


    /// <summary>
    /// Clears the flag that marks if mip-mapping is required
    /// while returning the previous bit value
    /// </summary>
    inline uint ClearNeedsMipmapping()
    {
        // Clear the bit
        uint originalValue = 0;
        InterlockedAnd(packedMeta, ~(1 << 30), originalValue);

        // Return the previous bit value
        return (originalValue >> 30) & 1;
    }


    /// <summary>
    /// Returns weather node is opaque
    /// </summary>
    inline uint GetIsOpaque()
    {
        return (packedMeta >> 27) & 1;
    }


    /// <summary>
    /// Sets the node as opaque, but only
    /// if not already set for performance
    /// </summary>
    inline void SetIsOpaque()
    {
        if (!((packedMeta >> 31) & 1))
            packedMeta |= (1 << 31);
    }


    /// <summary>
    /// Clears the node as opaque
    /// </summary>
    inline void ClearIsOpaque()
    {
        packedMeta &= ~(1 << 31);
    }
};
