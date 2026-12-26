#include "Utils.cginc"


// Brick samplers
SamplerState sampler_SVO_Brick_Colour {
    Filter = MIN_MAG_MIP_LINEAR_POINT;

};
SamplerState sampler_SVO_Brick_Normal;


// Returns the occupancy bit for a position
inline uint returnOccupancyBit(float3 world_position)
{
    // Calculate bitmap coordinate
    const int3 bitmap_coord = float3(
    floor(world_position.x / _nigiri_SVO_bitmapNodeSize) + _nigiri_SVO_bitmapHalfResolution,
    floor(world_position.y / _nigiri_SVO_bitmapNodeSize) + _nigiri_SVO_bitmapHalfResolution,
    floor(world_position.z / _nigiri_SVO_bitmapNodeSize) + _nigiri_SVO_bitmapHalfResolution);

    // Convert to linear index
    const uint bitmap_index = GetBitmapIndex(bitmap_coord);

    // If occupancy bit is null we early exit
    return (_nigiri_SVO_OccupancyBitmap_RO[floor(bitmap_index / 32)] >> (bitmap_index % 32)) & 1;
}


float4 GetVoxelColourSVO(float3 worldPosition, uint mipToSample, out bool isEmission, inout float3 t0, inout float3 t1)
{
    // Calculate initial values
    // AABB Min/Max x,y,z
    float halfArea = _nigiri_giAreaSize * 0.5;
    t0 = float3(-halfArea, -halfArea, -halfArea);
    t1 = float3(halfArea, halfArea, halfArea);


    // Check we're within the GI aread bounds
    if ((worldPosition.x < t0.x || worldPosition.x > t1.x) || (worldPosition.y < t0.y || worldPosition.y > t1.y) || (worldPosition.z < t0.z || worldPosition.z > t1.z))
    {
        // We're done here
        return (0).xxxx;
    }

    // Check the occupancy bit is set
    // if (!mipToSample)
    // if (!returnOccupancyBit(worldPosition)) 
    // return (0).xxxx;

    uint offset = 0;
    uint relOffset = 0;
    uint trustedTTL = 0;
    uint childIndex = 0;
    float3 tM = (0).xxx;

    // bread crumb skip logic
    uint breadCrumb = 0;
    uint breadCrumbTargetDepth = min(8, _nigiri_MaxDepth - mipToSample - 1);

    trustedTTL = _nigiri_MaxDepth;

    float4 tempColour = (0).xxxx;

    // Traverse tree

    [loop] // We need this to gaurentee a benefit from early exits
    for (uint currentDepth = 0; currentDepth < _nigiri_MaxDepth + 1; ++currentDepth)
    {
        // Breadcrumb accelerator
        if (currentDepth <= breadCrumbTargetDepth)
        {
            if (currentDepth == breadCrumbTargetDepth)
            {
                // Fetch the crumb
                uint crumb = _nigiri_SVO_Breadcrumb_RO[breadCrumb];

                // Early exits if we detect a ghost recursion
                if ((crumb & 0xF) != currentDepth) return (0).xxxx;

                // Restore
                offset = (crumb >> 4) & 0xFFFFFFF;
                relOffset = _nigiri_SVO_PTR_RO[offset];

                // Early exits if we've hit empty space
                if (!offset || !relOffset) return (0).xxxx;
            }

            // Middle of node coordiates
            tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

            // Get child offset and extents
            childIndex = SelectChildExtents(worldPosition, t0, t1, tM);

            breadCrumb = breadCrumb << 3 | childIndex;
        }
        else
        {
            relOffset = _nigiri_SVO_PTR_RO[offset];

            // There's only colour data stored
            //  when this is set
            if (trustedTTL == mipToSample)
            {
                // Retrieve node 
                SVONode node = _nigiri_SVO[offset];

                // Only do this if theres a brick assigned
                if (node.mipReference)
                {
                    tempColour = SampleColour(node, mipToSample, GetAdjustedStartBrickCoord(node.GetMipmapCoord()));
                }

                isEmission = node.GetContainsIllumination();
                return tempColour;
            }

            // Middle of node coordiates
            tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

            // Get child offset and extents
            childIndex = SelectChildExtents(worldPosition, t0, t1, tM);
        }

        offset = relOffset + childIndex;

        --trustedTTL;
    }
    
    isEmission = false;
    return tempColour;
}


float3 GetVoxelNormalSVO(float3 worldPosition, float3 visibleFace, uint mipToSample, int sampleNeighbours, inout float3 t0, inout float3 t1)
{
    /// Calculate initial values
    // AABB Min/Max x,y,z
    float halfArea = _nigiri_giAreaSize / 2;
    t0 = float3(-halfArea, -halfArea, -halfArea);
    t1 = float3(halfArea, halfArea, halfArea);


    // Check we're within the GI aread bounds
    if ((worldPosition.x < t0.x || worldPosition.x > t1.x) || (worldPosition.y < t0.y || worldPosition.y > t1.y) || (worldPosition.z < t0.z || worldPosition.z > t1.z))
    {
        // We're done here
        return (0).xxxx;
    }

    // Check the occupancy bit is set
    // if (!mipToSample)
    // if (!returnOccupancyBit(worldPosition))
    // return (0).xxxx;


    uint offset = 0;
    uint relOffset = 0;
    uint trustedTTL = 0;
    uint childIndex = 0;
    float3 tM = (0).xxx;

    // bread crumb skip logic
    uint breadCrumb = 0;
    uint breadCrumbTargetDepth = min(8, _nigiri_MaxDepth - mipToSample - 1);

    trustedTTL = _nigiri_MaxDepth;

    float3 tempColour = (0).xxx;

    // Traverse tre
    [loop] // We need this to gaurentee a benefit from early exits
    for (uint currentDepth = 0; currentDepth < _nigiri_MaxDepth + 1; ++currentDepth)
    {
        // Breadcrumb accelerator
        if (currentDepth <= breadCrumbTargetDepth)
        {
            if (currentDepth == breadCrumbTargetDepth)
            {
                // Fetch the crumb
                uint crumb = _nigiri_SVO_Breadcrumb_RO[breadCrumb];

                // Early exits if we detect a ghost recursion
                if ((crumb & 0xF) != currentDepth) return (0).xxxx;

                // Restore
                offset = (crumb >> 4) & 0xFFFFFFF;
                relOffset = _nigiri_SVO_PTR_RO[offset];

                // Early exits if we've hit empty space
                if (!offset || !relOffset) return (0).xxxx;
            }

            // Middle of node coordiates
            tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

            // Get child offset and extents
            childIndex = SelectChildExtents(worldPosition, t0, t1, tM);

            breadCrumb = breadCrumb << 3 | childIndex;
        }
        else
        {
            relOffset = _nigiri_SVO_PTR_RO[offset];

            // There's only colour data stored
            //  when this is set
            if (trustedTTL == mipToSample)
            {
                // Retrieve node 
                SVONode node = _nigiri_SVO[offset];

                // Only do this if theres a brick assigned
                if (node.mipReference)
                {
                    tempColour = SampleNormal(mipToSample, GetAdjustedStartBrickCoord(node.GetMipmapCoord()));
                }

                return (tempColour);
            }

            // Middle of node coordiates
            tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

            // Get child offset and extents
            childIndex = SelectChildExtents(worldPosition, t0, t1, tM);
        }

        offset = relOffset + childIndex;

        --trustedTTL;
    }

    return (tempColour);
}


/*float3 GetVoxelNormalSVOFromOffset(float3 worldPosition, float3 visibleFace, uint mipToSample, int sampleNeighbours, float3 t0, float3 t1, uint recentPTR)
{
    // Retrieve node 
    SVONode node = _nigiri_SVO[recentPTR];

    // There's only colour data stored
    //  when this is set
    if (node.GetTTL() == mipToSample)
    {
        // Only do this if theres a brick assigned
        if (node.mipReference)
        {
            return SampleNormal(mipToSample, GetAdjustedStartBrickCoord(node.GetMipmapCoord()));
        }

        return nullFloat3;
    }

    return nullFloat3;
}*/


float GetVoxelAlphaSVO(float3 worldPosition, float3 visibleFace, uint mipToSample, int sampleNeighbours, inout float3 t0, inout float3 t1)
{
    /// Calculate initial values
    // AABB Min/Max x,y,z
    float halfArea = _nigiri_giAreaSize / 2;
    t0 = float3(-halfArea, -halfArea, -halfArea);
    t1 = float3(halfArea, halfArea, halfArea);


    // Check we're within the GI aread bounds
    if ((worldPosition.x < t0.x || worldPosition.x > t1.x) || (worldPosition.y < t0.y || worldPosition.y > t1.y) || (worldPosition.z < t0.z || worldPosition.z > t1.z))
    {
        // We're done here
        return (0).xxxx;
    }

    // Check the occupancy bit is set
    // if (!mipToSample)
    // if (!returnOccupancyBit(worldPosition))
    // return (0).xxxx;


    uint offset = 0;
    uint relOffset = 0;
    uint trustedTTL = 0;
    uint childIndex = 0;
    float3 tM = (0).xxx;

    // bread crumb skip logic
    uint breadCrumb = 0;
    uint breadCrumbTargetDepth = min(8, _nigiri_MaxDepth - mipToSample - 1);

    trustedTTL = _nigiri_MaxDepth;

    float tempColour = (0).xxx;

    [loop] // We need this to gaurentee a benefit from early exits
    for (uint currentDepth = 0; currentDepth < _nigiri_MaxDepth + 1; ++currentDepth)
    {
        // Breadcrumb accelerator
        if (currentDepth <= breadCrumbTargetDepth)
        {
            if (currentDepth == breadCrumbTargetDepth)
            {
                // Fetch the crumb
                uint crumb = _nigiri_SVO_Breadcrumb_RO[breadCrumb];

                // Early exits if we detect a ghost recursion
                if ((crumb & 0xF) != currentDepth) return (0).xxxx;

                // Restore
                offset = (crumb >> 4) & 0xFFFFFFF;
                relOffset = _nigiri_SVO_PTR_RO[offset];

                // Early exits if we've hit empty space
                if (!offset || !relOffset) return (0).xxxx;
            }

            // Middle of node coordiates
            tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

            // Get child offset and extents
            childIndex = SelectChildExtents(worldPosition, t0, t1, tM);

            breadCrumb = breadCrumb << 3 | childIndex;
        }
        else
        {
            relOffset = _nigiri_SVO_PTR_RO[offset];

            // There's only colour data stored
            //  when this is set
            if (trustedTTL == mipToSample)
            {
                // Retrieve node 
                SVONode node = _nigiri_SVO[offset];

                // Only do this if theres a brick assigned
                if (node.mipReference)
                {
                    tempColour = SampleAlpha(mipToSample, GetAdjustedStartBrickCoord(node.GetMipmapCoord()));
                }

                return tempColour;
            }

            // Middle of node coordiates
            tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

            // Get child offset and extents
            childIndex = SelectChildExtents(worldPosition, t0, t1, tM);
        }

        offset = relOffset + childIndex;

        --trustedTTL;
    }
    return tempColour;
}


float GetVoxelAlphaSVOFromOffset(float3 worldPosition, float3 visibleFace, uint mipToSample, int sampleNeighbours, float3 t0, float3 t1, uint recentPTR)
{
    // Retrieve node 
    SVONode node = _nigiri_SVO[recentPTR];

    // Only do this if theres a brick assigned
    if (node.mipReference)
    {
        // Middle of node coordiates
        float3 tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

        return SampleAlpha(mipToSample, GetAdjustedStartBrickCoord(node.GetMipmapCoord()));
    }

    return 0;
}

/*
float4 GetVoxelShadowSVO(float3 worldPosition, float3 visibleFace, uint mipToSample, int sampleNeighbours)
{
    /// Calculate initial values
    // AABB Min/Max x,y,z
    float halfArea = _nigiri_giAreaSize / 2;
    float3 t0 = float3(-halfArea, -halfArea, -halfArea);
    float3 t1 = float3(halfArea, halfArea, halfArea);


    if ((worldPosition.x < t0.x || worldPosition.x > t1.x) || (worldPosition.y < t0.y || worldPosition.y > t1.y) || (worldPosition.z < t0.z || worldPosition.z > t1.z))
    {
        // We're done here
        return (0).xxxx;
    }


    float4 tempColour = (0).xxxx;

    // Traverse tree
    uint offset = 0;
    uint colourCount = 0;
    uint treeDepth;

    // For debugging corruption
    uint prevTTL;

    [loop] // We need this to gaurentee a benefit from early exits
    for (uint currentDepth = 0; currentDepth < 15; ++currentDepth)
    {
        // Retrieve node 
        SVONode node = _nigiri_SVO[offset];
        //SVONode node = FetchSVOCached(_nigiri_SVO, offset, treeDepth);

        // Get relative offset 
        uint relOffset = node.GetChildPTR();

        // Middle of node coordiates
        float3 tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

        uint ttl = node.GetTTL();

        // There's only colour data stored
        //  when this is set
        if ((ttl == mipToSample) || !relOffset)
        {
            // Only do this if theres a brick assigned
            if (node.mipReference)
            {
                uint childEntryAngle = GetEntryAngle(t0, tM);

                float3 mipmapCoord = node.GetMipmapCoord();
                float3 mipStartCoord = GetAdjustedStartBrickCoord(mipmapCoord);

                if (colourCount)
                {
                    tempColour.rgb = SampleLightShadow(mipToSample, mipStartCoord);
                }
                else
                {
                    // First sample
                    tempColour.rgb = SampleLightShadow(mipToSample, mipStartCoord);

                }

                // Directional, Trilinear edge sampling
                //  using hardware, linear sampler state
                //Pointer storage we'll test asainst
                uint YNegFirstNeighbourPointer = 0;
                uint YNegSecondNeighbourPointer = 0;

                //incoming direction vectors
                //from above (0,-1,0)
                //from below (0,1,0)
                //from left (-1,0,0)
                //from right (1,0,0)
                //from front (0,0,-1)
                //from back (0,0,1)
                //This then converts to visible face which is like so depending on direction;

                // visibleFace.x = (direction.x < 0.0) ? 1 : 0;
                // visibleFace.y = (direction.y < 0.0) ? 3 : 2;
                // visibleFace.z = (direction.z < 0.0) ? 5 : 4;

                //  These are your neighbour offsets for specific faces and direction, xyz, left to right
                //  offset[0] X + 1
                //  offset[1] X - 1
                //  offset[2] Y + 1
                //  offset[3] Y - 1
                //  offset[4] Z + 1
                //  offset[5] Z - 1

                // Expensve neighbour search. But stand-over post removal of neighbourbuffer
                uint neighbourOffset[2] = { 0U, 0U };
                // YZ
                if (!childEntryAngle)
                SearchForNeighbours(_nigiri_SVO, neighbourOffset, offset, worldPosition, float2(t0.x, t1.x), 0, _nigiri_SVO[0].GetTTL(), visibleFace.y, visibleFace.z);
                // XZ
                else if (childEntryAngle < 2)
                SearchForNeighbours(_nigiri_SVO, neighbourOffset, offset, worldPosition, float2(t0.x, t1.x), 0, _nigiri_SVO[0].GetTTL(), visibleFace.x, visibleFace.z);
                // XY
                else
                SearchForNeighbours(_nigiri_SVO, neighbourOffset, offset, worldPosition, float2(t0.x, t1.x), 0, _nigiri_SVO[0].GetTTL(), visibleFace.x, visibleFace.y);

                YNegSecondNeighbourPointer = neighbourOffset[1];

                // If we have an assigned mip brick
                if (_nigiri_SVO[neighbourOffset[0]].mipReference)
                {
                    // Get either brick or mip
                    float3 firstSampleCoord = _nigiri_SVO[neighbourOffset[0]].GetMipmapCoord();

                    // Adjust to absolute coord
                    uint3 brickStartCoord = GetAdjustedStartBrickCoord(firstSampleCoord);

                    tempColour.rgb = SampleLightShadow(mipToSample, brickStartCoord);
                }

                // If we have an assigned mip brick
                if (_nigiri_SVO[neighbourOffset[1]].mipReference)
                {
                    // Get either brick or mip
                    float3 secondSampleCoord = _nigiri_SVO[neighbourOffset[1]].GetMipmapCoord();

                    // Adjust to absolute coord
                    uint3 brickStartCoord = GetAdjustedStartBrickCoord(secondSampleCoord);

                    tempColour.rgb = SampleLightShadow(mipToSample, brickStartCoord);
                }

                colourCount++;
            }

            return tempColour;
        }
        else
        {
            // Get child offset and extents
            uint childIndex = SelectChildExtents(worldPosition, t0, t1, tM);

            offset = relOffset + childIndex;

            // Required by traversal cache
            treeDepth++;
        }

        // For debugging corruption
        prevTTL = node.GetTTL();
    }
    return tempColour;
}*/