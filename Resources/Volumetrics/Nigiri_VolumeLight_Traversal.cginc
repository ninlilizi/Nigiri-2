/// <summary>
/// NKLI     : Nigiri - Volumetrics GI contributory traversal
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

#define META_MORTON_STRIDE 5

// Brick samplers
SamplerState sampler_SVO_Brick_Colour {
    Filter = MIN_MAG_MIP_LINEAR_POINT;

};


float4 GetVoxelColourSVO(float3 worldPosition)
{
    uint offset = 0;
    uint relOffset = 0;
    uint trustedTTL = 0;
    uint childIndex = 0;
    float3 tM = nullFloat3;
    uint breadCrumb = 0;

    /// Calculate initial values
    // AABB Min/Max x,y,z
    float halfArea = _nigiri_giAreaSize / 2;
    float3 t0 = float3(-halfArea, -halfArea, -halfArea);
    float3 t1 = float3(halfArea, halfArea, halfArea);
    trustedTTL = _nigiri_MaxDepth;


    if ((worldPosition.x < t0.x || worldPosition.x > t1.x) || (worldPosition.y < t0.y || worldPosition.y > t1.y) || (worldPosition.z < t0.z || worldPosition.z > t1.z))
    {
        // We're done here
        return (0).xxxx;
    }

    float4 accumColour = (0).xxxx;

    // Traverse tree
    [loop] // We need this to guarantee a benefit from early exits
    for (uint currentDepth = 0; currentDepth < 15; ++currentDepth)
    {
        // Breadcrumb accelerator
        if (currentDepth < 9)
        {
            if (currentDepth == 8)
            {
                offset = _nigiri_SVO_Breadcrumb_RO[breadCrumb];
                relOffset = _nigiri_SVO_PTR_RO[offset];
            }
            else
                relOffset = 1;
        }
        else
            relOffset = _nigiri_SVO_PTR_RO[offset];

        // Middle of node coordinates
        tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

        // There's only colour data stored
        //  when this is set
        if (trustedTTL < 5 || !relOffset)
        {
            // Retrieve node 
            SVONode node = _nigiri_SVO_RO[offset];

            // Only do this if theres a brick assigned
            if (node.mipReference)
            {
                float3 mipmapCoord = node.GetMipmapCoord();
                float3 mipStartCoord = GetAdjustedStartBrickCoord(mipmapCoord);

                accumColour += SampleColour(node, trustedTTL, mipStartCoord);
            }

            if (!relOffset) return accumColour;
        }
        else
        {
            // Calculate breadcrumb
            if (currentDepth < 9) breadCrumb = (breadCrumb << 3) | childIndex;

            // Get child offset and extents
            childIndex = SelectChildExtents(worldPosition, t0, t1, tM);

            offset = relOffset + childIndex;
        }

        trustedTTL--;

    }
    return accumColour;
}