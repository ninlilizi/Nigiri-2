/// NKLI     : Nigiri - SVO Mipmapping CGINC
/// Copywrite: Abigail Sara Hocking of Newbury, 2020.
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>


inline void GaussainPointSampleDirect(inout half4 colourAccumulator, inout half4 normalAccumulator, uint ttl, uint3 brickStartCoord)
{
	float3 filterCoord = nullFloat3;

	[unroll(8)]
	for (int i = 0; i < 8; i++)
	{
		filterCoord = brickStartCoord + anisoOffsets[i];
		colourAccumulator += _nigiri_SVO_Brick_ColourRW.Load(float3(filterCoord));
		normalAccumulator += _nigiri_SVO_Brick_NormalRW.Load(float3(filterCoord));
	}

	colourAccumulator *= 0.0625;
	normalAccumulator *= 0.0625;
}


/// <summary>
/// Traverses the tree to a target TTL and then linear samples the mip children
/// </summary>
inline void AccumulateSVOColourNormalDirect(float3 worldPosition, float2 giAreaExtents, inout half4 sampleColour, inout half4 sampleNormal, uint ttlTarget)
{
	/// Calculate initial values
	// AABB Min/Max x,y,z
	float3 t0 = float3(giAreaExtents.x, giAreaExtents.x, giAreaExtents.x);
	float3 t1 = float3(giAreaExtents.y, giAreaExtents.y, giAreaExtents.y);

	// Traverse tree
	uint offset = 0;
	uint relOffset = 0;
	uint trustedTTL = _nigiri_MaxDepth;
	float3 tM = nullFloat3;
	[loop]
	for (uint currentDepth = 0; currentDepth < _nigiri_MaxDepth + 1; ++currentDepth)
	{
		// Get relative offset
		relOffset = _nigiri_SVO_PTR_RO[offset];

		// Middle of node coordinates
		tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

		// Get child offset and extents
		uint childIndex = SelectChildExtents(worldPosition, t0, t1, tM);

		// If no children then tag for split queue consideration
		if (!relOffset || trustedTTL == ttlTarget)
		{
			// Retrieve node
			SVONode node = _nigiri_SVO[offset];

			if (node.mipReference)
			{
				uint3 brickCoord = node.GetMipmapCoord();
				float3 startCoord = GetAdjustedStartBrickCoord(brickCoord);

				// For point sampling with non linear inputs
				GaussainPointSampleDirect(sampleColour, sampleNormal, trustedTTL, startCoord);

				return;
			}
			else
				return;

		}
		else
		{
			// We're authoritative over the stored TTL. Verify as we go.
			trustedTTL--;

			// Reconstruct absolute offset
			offset = GetAbsoluteOffset(relOffset, childIndex);
		}
	}
}


/// <summary>
/// Performs a Gaussian sampling pattern for storage as a mip-map sample
/// </summary>
inline void SampleForLinearMipGaussianPointDirect(RWTexture3D<half4> colourBrick, RWTexture3D<half4> normalBrick, uint offset, inout half4 colourSample, inout half4 normalSample, float3 startCoord)
{
	float3 filterCoords[6];

	filterCoords[0] = startCoord + filterOffsets[0];
	filterCoords[1] = startCoord + filterOffsets[1];
	filterCoords[2] = startCoord + filterOffsets[2];
	filterCoords[3] = startCoord + filterOffsets[3];
	filterCoords[4] = startCoord + filterOffsets[4];
	filterCoords[5] = startCoord + filterOffsets[5];

	// Sample colours
	colourSample += colourBrick[filterCoords[0]];
	colourSample += colourBrick[filterCoords[1]];
	colourSample += colourBrick[filterCoords[2]];
	colourSample += colourBrick[filterCoords[3]];
	colourSample += colourBrick[filterCoords[4]];
	colourSample += colourBrick[filterCoords[5]];

	//  Sample normals
	normalSample += normalBrick[filterCoords[0]];
	normalSample += normalBrick[filterCoords[1]];
	normalSample += normalBrick[filterCoords[2]];
	normalSample += normalBrick[filterCoords[3]];
	normalSample += normalBrick[filterCoords[4]];
	normalSample += normalBrick[filterCoords[5]];

	// Average values
	colourSample *= 0.125;
	normalSample *= 0.125;
}


inline void FetchTexelsForMipDirect(float3 worldPosition, float nodeSize, float2 giAreaExtents, inout half4 colourValues[8], inout half4 normalValues[8], uint ttl)
{
	half4 colourAccumulator = (0).xxxx;
	half4 normalAccumulator = (0).xxxx;

	[unroll(8)]
	for (int i = 0; i < 8; i++)
	{
		AccumulateSVOColourNormalDirect(worldPosition + anisoOffsets[i] * nodeSize, giAreaExtents, colourAccumulator, normalAccumulator, ttl);

		colourAccumulator *= 0.125;
		normalAccumulator *= 0.125;

		colourValues[i] = colourAccumulator;
		normalValues[i] = normalAccumulator;
	}
}


/// <summary>
/// Processes the specified mip-map
/// </summary>
void ProcessMipMapDirect(uint offset, float3 worldPosition, uint ttl, uint parentOffset, float3 t0, float3 tM, float3 prevT0, float3 prevTM)
{
	// Fetch the node
	SVONode node = _nigiri_SVO[offset];

	// Calculate pointers
	float3 mipCoord = GetAdjustedFinalBrickCoord(node.GetMipmapCoord(), t0, tM);

	// Fetch the parent node
	SVONode parentNode = _nigiri_SVO[parentOffset];

	// Only if a brick as been assigned to the mip
	if (parentNode.mipReference)
	{
		// Linear filtering
		if (_nigiri_mipFilterMode == 1)
		{
			// Sampling
			half4 mipColourAccumulator = { 0, 0, 0, 0 };
			half4 mipNormalAccumulator = { 0, 0, 0, 0 };

			// Get the brick coordinate, dependant
			//  on our position in the tree
			float3 startCoord = node.GetMipmapCoord();
			float3 startBrickCoord = GetAdjustedStartBrickCoord(startCoord);

			// Get and write to parent
			float3 parentCoord = parentNode.GetMipmapCoord();
			float3 mipCoord = GetAdjustedFinalBrickCoord(parentCoord, prevT0, prevTM); // Works correctly, no colour drift. But barycenter makes more sense.

			SampleForLinearMipGaussianPointDirect(
				_nigiri_SVO_Brick_ColourRW,
				_nigiri_SVO_Brick_NormalRW, offset, mipColourAccumulator, mipNormalAccumulator, startBrickCoord);

			// Write to bricks
			_nigiri_SVO_Brick_ColourRW[mipCoord] = mipColourAccumulator;
			_nigiri_SVO_Brick_NormalRW[mipCoord] = mipNormalAccumulator;

			// Set mip flags
			_nigiri_SVO[offset].ClearNeedsMipmapping();
			if (ttl < _nigiri_MaxMipTTL)
				_nigiri_SVO[parentOffset].SetNeedsMipmapping();

		}
		// Anisotropic filtering
		else if (_nigiri_mipFilterMode == 2)
		{
			// Get parent start coordinate
			float3 parentBrickCoord = GetAdjustedStartBrickCoord(parentNode.GetMipmapCoord());

			//node size being float nodeWidth = (_giAreaSize / pow(2, OctreeMaxDepth) + 0.001);
			float nodeSize = (_nigiri_giAreaSize / pow(2, ttl));

			// Initialize accumulators
			half4 colourAccumulator = nullFloat4;
			half4 normalAccumulator = nullFloat4;
			half4 colourValues[8] = { nullFloat4, nullFloat4, nullFloat4, nullFloat4, nullFloat4, nullFloat4, nullFloat4, nullFloat4 };
			half4 normalValues[8] = { nullFloat4, nullFloat4, nullFloat4, nullFloat4, nullFloat4, nullFloat4, nullFloat4, nullFloat4 };

			worldPosition /= floor(nodeSize);
			worldPosition *= nodeSize;

			// Fetch the samples
			FetchTexelsForMipDirect(worldPosition, nodeSize, _nigiri_giAreaExtents, colourValues, normalValues, ttl);

			// Write out cardinal values
			// X-
			uint3 ansioCoord = parentBrickCoord + filterOffsets[1];

			half4 ansioColour =
				colourValues[0] + colourValues[4] * (1 - colourValues[0].a) +
				colourValues[1] + colourValues[5] * (1 - colourValues[1].a) +
				colourValues[2] + colourValues[6] * (1 - colourValues[2].a) +
				colourValues[3] + colourValues[7] * (1 - colourValues[3].a);
			_nigiri_SVO_Brick_ColourRW[ansioCoord] = ansioColour;

			half4 ansioNormal =
				normalValues[4] + normalValues[0] * (1 - colourValues[4].a) +
				normalValues[5] + normalValues[1] * (1 - colourValues[5].a) +
				normalValues[6] + normalValues[2] * (1 - colourValues[6].a) +
				normalValues[7] + normalValues[3] * (1 - colourValues[7].a);
			_nigiri_SVO_Brick_NormalRW[ansioCoord] = ansioNormal;

			// X+
			ansioCoord = parentBrickCoord + filterOffsets[0];

			ansioColour =
				colourValues[0] + colourValues[4] * (1 - colourValues[0].a) +
				colourValues[1] + colourValues[5] * (1 - colourValues[1].a) +
				colourValues[2] + colourValues[6] * (1 - colourValues[2].a) +
				colourValues[3] + colourValues[7] * (1 - colourValues[3].a);
			_nigiri_SVO_Brick_ColourRW[ansioCoord] = ansioColour;

			ansioNormal =
				normalValues[0] + normalValues[4] * (1 - colourValues[0].a) +
				normalValues[1] + normalValues[5] * (1 - colourValues[1].a) +
				normalValues[2] + normalValues[6] * (1 - colourValues[2].a) +
				normalValues[3] + normalValues[7] * (1 - colourValues[3].a);
			_nigiri_SVO_Brick_NormalRW[ansioCoord] = ansioNormal;

			// Y-
			ansioCoord = parentBrickCoord + filterOffsets[3];

			ansioColour =
				colourValues[0] + colourValues[2] * (1 - colourValues[0].a) +
				colourValues[1] + colourValues[3] * (1 - colourValues[1].a) +
				colourValues[5] + colourValues[7] * (1 - colourValues[5].a) +
				colourValues[4] + colourValues[6] * (1 - colourValues[4].a);
			_nigiri_SVO_Brick_ColourRW[ansioCoord] = ansioColour;

			ansioNormal =
				normalValues[0] + normalValues[2] * (1 - colourValues[0].a) +
				normalValues[1] + normalValues[3] * (1 - colourValues[1].a) +
				normalValues[5] + normalValues[7] * (1 - colourValues[5].a) +
				normalValues[4] + normalValues[6] * (1 - colourValues[4].a);
			_nigiri_SVO_Brick_NormalRW[ansioCoord] = ansioNormal;

			// Y+
			ansioCoord = parentBrickCoord + filterOffsets[2];

			ansioColour =
				colourValues[3] + colourValues[0] * (1 - colourValues[2].a) +
				colourValues[2] + colourValues[1] * (1 - colourValues[3].a) +
				colourValues[7] + colourValues[5] * (1 - colourValues[7].a) +
				colourValues[6] + colourValues[4] * (1 - colourValues[6].a);
			_nigiri_SVO_Brick_ColourRW[ansioCoord] = ansioColour;

			ansioNormal =
				normalValues[3] + normalValues[0] * (1 - colourValues[2].a) +
				normalValues[2] + normalValues[1] * (1 - colourValues[3].a) +
				normalValues[7] + normalValues[5] * (1 - colourValues[7].a) +
				normalValues[6] + normalValues[4] * (1 - colourValues[6].a);
			_nigiri_SVO_Brick_NormalRW[ansioCoord] = ansioNormal;

			// Z-
			ansioCoord = parentBrickCoord + filterOffsets[5];

			ansioColour =
				colourValues[4] + colourValues[0] * (1 - colourValues[0].a) +
				colourValues[2] + colourValues[3] * (1 - colourValues[2].a) +
				colourValues[4] + colourValues[5] * (1 - colourValues[4].a) +
				colourValues[6] + colourValues[7] * (1 - colourValues[6].a);
			_nigiri_SVO_Brick_ColourRW[ansioCoord] = ansioColour;

			ansioNormal =
				normalValues[4] + normalValues[0] * (1 - colourValues[0].a) +
				normalValues[2] + normalValues[3] * (1 - colourValues[2].a) +
				normalValues[4] + normalValues[5] * (1 - colourValues[4].a) +
				normalValues[6] + normalValues[7] * (1 - colourValues[6].a);
			_nigiri_SVO_Brick_NormalRW[ansioCoord] = ansioNormal;

			// Z+
			ansioCoord = parentBrickCoord + filterOffsets[4];

			ansioColour =
				colourValues[5] + colourValues[1] * (1 - colourValues[1].a) +
				colourValues[3] + colourValues[2] * (1 - colourValues[3].a) +
				colourValues[5] + colourValues[4] * (1 - colourValues[5].a) +
				colourValues[7] + colourValues[6] * (1 - colourValues[7].a);
			_nigiri_SVO_Brick_ColourRW[ansioCoord] = ansioColour;

			ansioNormal =
				normalValues[5] + normalValues[1] * (1 - colourValues[1].a) +
				normalValues[3] + normalValues[2] * (1 - colourValues[3].a) +
				normalValues[5] + normalValues[4] * (1 - colourValues[5].a) +
				normalValues[7] + normalValues[6] * (1 - colourValues[7].a);
			_nigiri_SVO_Brick_NormalRW[ansioCoord] = ansioNormal;


			// Get brick coordinate
			uint3 targetBrickCoord = parentBrickCoord + 1;

			// Sample
			half4 nodeColour = (0).xxxx;
			half4 nodeNormal = (0).xxxx;
			GaussainPointSampleDirect(nodeColour, nodeNormal, ttl, GetAdjustedStartBrickCoord(targetBrickCoord));

			// Write to bricks
			_nigiri_SVO_Brick_ColourRW[targetBrickCoord] = ansioColour;
			_nigiri_SVO_Brick_NormalRW[targetBrickCoord] = nodeNormal;

			// Set mip flags
			_nigiri_SVO[offset].ClearNeedsMipmapping();
			if (ttl < _nigiri_MaxMipTTL)
				_nigiri_SVO[parentOffset].SetNeedsMipmapping();
		}
	}
}
