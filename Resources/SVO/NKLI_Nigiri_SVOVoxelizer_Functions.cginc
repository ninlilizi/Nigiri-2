/// NKLI     : Nigiri - SVO Voxelization CGINC 
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

// Include
#include "UnityCG.cginc"
#include "NKLI_Nigiri_SVOHelpers.cginc"
//#include "NKLI_Nigiri_SVONeighbourSearch.cginc"
#include "NKLI_Nigiri_SVOMipProcessing.cginc"
#include "../SVORaytracer/NKLI_RAY_Variables.cginc"


#define META_MORTON_STRIDE 5


// Samplers
SamplerState _LinearRepeat;
//SamplerState _LinearClamp;
SamplerState _LinearMirror;
SamplerState _LinearMirrorOnce;


// Linear sample while respecting texture wrap-mode
inline float4 GetLinearSample(Texture2D<float4> source, float2 uv, uint wrapmode)
{
	switch (wrapmode)
	{
		case 0: // Repeat
		return source.SampleLevel(_LinearRepeat, float3(uv.xy, 0), 0);
		break;
		case 1: // Clamp
		return source.SampleLevel(_LinearClamp, float3(uv.xy, 0), 0);
		break;
		case 2: // Mirror
		return source.SampleLevel(_LinearMirror, float3(uv.xy, 0), 0);
		break;
		case 3: // Mirror once
		return source.SampleLevel(_LinearMirrorOnce, float3(uv.xy, 0), 0);
		break;
		default:
		break;
	}

	return (0).xxxx;
}

// Linear sample while respecting texture wrap-mode
inline float4 GetLinearGaussianSample(Texture2D<float4> source, float2 uv, uint wrapmode)
{
	uint width = 0;
	uint height = 0;
	source.GetDimensions(width, height);
	float2 texels = float2(1.0 / width, 1.0 / height);

	float4 colour = (0).xxxx;

	for (int j = 0; j < 4; j++)
	{

		switch (wrapmode)
		{
			case 0: // Repeat
			colour += source.SampleLevel(_LinearRepeat, float3(uv.xy + (texels * gaussianOffsets[j]), 0), 0);
			break;
			case 1: // Clamp
			colour += source.SampleLevel(_LinearClamp, float3(uv.xy + (texels * gaussianOffsets[j]), 0), 0);
			break;
			case 2: // Mirror
			colour += source.SampleLevel(_LinearMirror, float3(uv.xy + (texels * gaussianOffsets[j]), 0), 0);
			break;
			case 3: // Mirror once
			colour += source.SampleLevel(_LinearMirrorOnce, float3(uv.xy + (texels * gaussianOffsets[j]), 0), 0);
			break;
			default:
			break;
		}
	}

	return colour / 4;
}


/// <summary>
/// Returns mixed colour for insertion
/// </summary>
inline float4 GetNewMixedColour(uint2 orderedCoord, Texture2D<float4> lightingTexture, Texture2D<float4> texture_GBuffer0, float emissiveIntensity, float shadowStrength)
{
	return float4(min(lightingTexture[orderedCoord].rgb * emissiveIntensity, texture_GBuffer0[orderedCoord].rgb *max((1 - shadowStrength),0.000001f)), lightingTexture[orderedCoord].a);
}


/// <summary>
/// Blends immediate neighbours within brick
/// </summary>
inline void BlendBrickNeighbours(uint3 startBrickCoord, uint3 brickChild)
{

	// Row 0
	// 0, 0, 0 = 1, 0, 0 0, 1, 0 0, 0, 1
	// 1, 0, 0 = 0, 0, 0 1, 1, 0 1, 0, 1
	// 0, 1, 0 = 0, 0, 0 1, 1, 1 0, 1, 1
	// 1, 1, 0 = 0, 1, 0 1, 0, 0 1, 1, 1
	if (!brickChild.x && !brickChild.y && !brickChild.z) // 0, 0, 0
	{
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)], 0.5);
	}
	else if (brickChild.x && !brickChild.y && !brickChild.z) // 1, 0, 0
	{
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)], 0.5);
	}
	else if (!brickChild.x && brickChild.y && !brickChild.z) // 0, 1, 0
	{
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
	}
	else if (brickChild.x && brickChild.y && !brickChild.z) // 1, 1, 0
	{
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
	}

	// Row 1
	// 0, 0, 1 = 0, 0, 0 1, 0, 1 0, 1, 1
	// 1, 0, 1 = 0, 0, 1 1, 1, 1 1, 0, 0
	// 0, 1, 1 = 0, 0, 1 1, 1, 1 0, 1, 0
	// 1, 1, 1 = 0, 1, 1 1, 0, 1 1, 1, 0
	else if (!brickChild.x && !brickChild.y && brickChild.z) // 0, 0, 1
	{
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
	}
	else if (brickChild.x && !brickChild.y && brickChild.z) // 1, 0, 1
	{
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], 0.5);
	}
	else if (!brickChild.x && brickChild.y && brickChild.z) // 0, 1, 1
	{
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
	}
	else if (brickChild.x && brickChild.y && brickChild.z) // 1, 1, 1
	{
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)], 0.5);
		_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
	}
}


/// <summary>
/// Blends brick padding
/// </summary>
inline void BlendBrickPadding(uint3 startBrickCoord, uint3 brickChild)
{
	// Layer 0
	// X
	if (!brickChild.z)
	{
		// 2, 0, 0 = 0, 0, 0 + 1, 0, 0
		if (!brickChild.x)
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 2, startBrickCoord.y, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 2, startBrickCoord.y, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], 0.5);
		}
		// 2, 1, 0 = 0, 1, 0 + 1, 1, 0
		else
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 2, startBrickCoord.y + 1, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 2, startBrickCoord.y + 1, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
		}
		// Y
		// 0, 2, 0 = 0, 0, 0 + 0, 1, 0
		if (!brickChild.y)
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 2, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y + 2, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
		}
		// 1, 2, 0 = 1, 0, 0 + 1, 1, 0
		else
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 2, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 2, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
		}
	}
	// Layer 1
	// X
	else
	{
		// 2, 0, 1 = 0, 0, 1 + 1, 0, 1
		if (!brickChild.x)
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 2, startBrickCoord.y, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 2, startBrickCoord.y, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], 0.5);
		}
		// 2, 1, 1 = 0, 1, 1 + 1, 1, 1
		else
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 2, startBrickCoord.y + 1, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 2, startBrickCoord.y + 1, startBrickCoord.z)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], 0.5);
		}
		// Y
		// 0, 2, 1 = 0, 0, 1 + 0, 1, 1
		if (!brickChild.y)
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 2, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y + 2, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
		}
		// 1, 2, 1 = 1, 0, 1 + 1, 1, 1
		else
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 2, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 2, startBrickCoord.z + 1)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
		}
	}

	// Layer 2
	if (!brickChild.y)
	{
		// 0, 0, 2 = 0, 0, 0 + 0, 0, 1
		if (!brickChild.x)
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 2)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 2)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y, startBrickCoord.z + 1)], 0.5);
		}
		// 1, 0, 2 = 1, 0, 0 + 1, 0, 1
		else
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 2)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 2)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y, startBrickCoord.z + 1)], 0.5);
		}
	}
	else
	{
		// 0, 1, 2 = 0, 1, 0 + 0, 1, 1
		if (!brickChild.x)
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 2)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 2)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
		}
		// 1, 1, 2 = 1, 1, 0 + 1, 1, 1
		else
		{
			_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 2)] = lerp(_nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_ColourRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
			_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 2)] = lerp(_nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z)], _nigiri_SVO_Brick_NormalRW[uint3(startBrickCoord.x + 1, startBrickCoord.y + 1, startBrickCoord.z + 1)], 0.5);
		}
	}
}




/// <summary>
/// Writes colour value to node without depth test
/// </summary>
bool SetNodeColourStatic(uint offset, uint3 t0, uint3 tM, half4 colour, half3 worldNormal, uint treeDepth, float3 worldPosition, uint voxelImportance, uint voxelIllumination)
{
	SVONode node = _nigiri_SVO[offset];

	// Get the brick coordinates and adjusts appropriately
	uint3 brickCoord = _nigiri_SVO[offset].GetMipmapCoord();
	uint3 brickCoordAdjust = GetAdjustedFinalBrickCoord(brickCoord, t0, tM);

	uint svoImportance = _nigiri_SVO[offset].GetImportance();
	uint svoIllumination = _nigiri_SVO[offset].GetContainsIllumination();

	if (!(_nigiri_SVO[offset].GetRollingAverageIndex() < 255)) return false;

	if (_nigiri_SVO[offset].GetIsStaticVoxel()) // If already contains static data we use the max value
	{
		if (!svoIllumination && voxelIllumination)
		{
			node.ZeroRollingAverageIndex();
			node.IncrementRollingAverageIndex();
			node.SetContainsIllumination();
			_nigiri_SVO_Brick_ColourRW[brickCoordAdjust] = colour;
			_nigiri_SVO_Brick_NormalRW[brickCoordAdjust] = half4(worldNormal, 0);
		}
		else if (svoIllumination && voxelIllumination)
		{
			_nigiri_SVO_Brick_ColourRW[brickCoordAdjust] *= colour;
			_nigiri_SVO_Brick_NormalRW[brickCoordAdjust] *= half4(worldNormal, 0);
		}
		else if (!svoImportance && voxelImportance) // If important but not marked we overwrite then set
		{
			node.ZeroRollingAverageIndex();
			node.IncrementRollingAverageIndex();
			node.SetImportance();
			_nigiri_SVO_Brick_ColourRW[brickCoordAdjust] = colour;
			_nigiri_SVO_Brick_NormalRW[brickCoordAdjust] = half4(worldNormal, 0);
		}
		else if (svoImportance == voxelImportance) // If importance flag matches
		{
			// We perform a rolling average blend

			uint rollingAverage = _nigiri_SVO[offset].IncrementReturnRollingAverageIndex();

			// Blend colour
			float4 rollingColour = _nigiri_SVO_Brick_ColourRW[brickCoordAdjust];
			rollingColour *= rollingAverage;
			rollingColour += colour;
			rollingColour /= (rollingAverage + 1);
			_nigiri_SVO_Brick_ColourRW[brickCoordAdjust] = rollingColour;

			// Blend normal
			if(worldNormal.r > 0 || worldNormal.g > 0 || worldNormal.b > 0)
			{
				float3 rollingNormal = _nigiri_SVO_Brick_NormalRW[brickCoordAdjust];
				rollingNormal *= rollingAverage;
				rollingNormal += worldNormal;
				rollingNormal /= (rollingAverage + 1);
				_nigiri_SVO_Brick_NormalRW[brickCoordAdjust] = half4(rollingNormal, 0);
			}
		}
	}
	else // Otherwise we just overwrite and treat as a first sample
	{
		node.ZeroRollingAverageIndex();
		node.IncrementRollingAverageIndex();
		_nigiri_SVO_Brick_ColourRW[brickCoordAdjust] = colour;
		_nigiri_SVO_Brick_NormalRW[brickCoordAdjust] = half4(worldNormal, 0);

		// If it's an illumination
		if (voxelIllumination) node.SetContainsIllumination();

		// Mark as containing static data
		node.SetIsStaticVoxel();
	}

	// Flag for mip-mapping
	node.SetNeedsMipmappingLocal();

	// Write back node
	_nigiri_SVO[offset] = node;

	// Opaque flag for tracing
	if (min(colour.a, 1) == 1)
	_nigiri_SVO[offset].SetIsOpaque();
	else
	_nigiri_SVO[offset].ClearIsOpaque();

	// Blend bricks and padding
	uint3 startBrickCoord = GetAdjustedStartBrickCoord(brickCoord);
	uint3 brickChild = GetBrickChildOffset(t0, tM);
	//BlendBrickNeighbours(startBrickCoord, brickChild);
	BlendBrickPadding(startBrickCoord, brickChild);

	return true;
}


/// <summary>
/// Dynamic objects we just write the max value
/// </summary>
void SetNodeColourDynamic(uint offset, uint3 t0, uint3 tM, half4 colour, half3 worldNormal, uint treeDepth, float3 worldPosition, uint voxelImportance, uint voxelIllumination)
{
	SVONode node = _nigiri_SVO[offset];

	// Get the brick coordinates and adjusts appropriately
	uint3 brickCoord = node.GetMipmapCoord();
	uint3 brickCoordAdjust = GetAdjustedFinalBrickCoord(brickCoord, t0, tM);

	// Fetch flags
	uint svoImportance = node.GetImportance();
	uint svoIllumination = node.GetContainsIllumination();
	if (!node.GetIsStaticVoxel())
	{
		if (!svoIllumination && voxelIllumination)
		{
			node.SetContainsIllumination();
			_nigiri_SVO_Brick_ColourRW[brickCoordAdjust] = colour;
			_nigiri_SVO_Brick_NormalRW[brickCoordAdjust] = half4(worldNormal, 0);
		}
		else if (svoIllumination && voxelIllumination)
		{
			_nigiri_SVO_Brick_ColourRW[brickCoordAdjust] *= colour;
			_nigiri_SVO_Brick_NormalRW[brickCoordAdjust] *= half4(worldNormal, 0);
		}
		else if (!svoImportance && voxelImportance) // If important but not marked we overwrite then set
		{
			node.SetImportance();
			_nigiri_SVO_Brick_ColourRW[brickCoordAdjust] = colour;
			_nigiri_SVO_Brick_NormalRW[brickCoordAdjust] = half4(worldNormal, 0);
		}
		else if (svoImportance == voxelImportance) // If importance flag matches we max()
		{
			node.IncrementRollingAverageIndex();
			_nigiri_SVO_Brick_ColourRW[brickCoordAdjust] = max(_nigiri_SVO_Brick_ColourRW[brickCoordAdjust], colour);
			_nigiri_SVO_Brick_NormalRW[brickCoordAdjust] = max(_nigiri_SVO_Brick_NormalRW[brickCoordAdjust], half4(worldNormal, 0));
		}


		// If it's an illumination
		if (voxelIllumination) node.SetContainsIllumination();

		// Flag for mip-mapping
		node.SetNeedsMipmappingLocal();

		// Write back node
		_nigiri_SVO[offset] = node;

		// Opaque flag for tracing
		if (min(colour.a, 1) == 1)
		node.SetIsOpaque();
		else
		node.ClearIsOpaque();

		// Blend bricks and padding
		uint3 startBrickCoord = GetAdjustedStartBrickCoord(brickCoord);
		uint3 brickChild = GetBrickChildOffset(t0, tM);
		//BlendBrickNeighbours(startBrickCoord, brickChild);
		BlendBrickPadding(startBrickCoord, brickChild);
	}
}


/// <summary>
/// Writes colour value to node without depth test
/// </summary>
void ClearNode(SVONode node, uint offset, uint3 t0, uint3 tM)
{
	// Get the brick coordinates and adjusts appropriately
	uint3 brickCoord = node.GetMipmapCoord();
	uint3 brickCoordAdjust = GetAdjustedFinalBrickCoord(brickCoord, t0, tM);

	node.ClearIsOpaque();
	node.ClearImportance();
	node.ClearIsStaticVoxel();
	node.ClearContainsIllumination();
	node.ZeroRollingAverageIndex();
	_nigiri_SVO[offset] = node;

	_nigiri_SVO_Brick_ColourRW[brickCoordAdjust] = (0).xxxx;
	_nigiri_SVO_Brick_NormalRW[brickCoordAdjust] = (0).xxxx;
}


/// <summary>
/// Appends to the queue of nodes to be split
/// </summary>
inline void AppendSVOMipmapQueue(RWStructuredBuffer<uint> mipmapBuffer, RWStructuredBuffer<uint> counterBuffer, uint offset)
{
	// Only if within bounds
	if (mipmapBuffer[0] < counterBuffer[3])
	{
		//  Get write index
		uint index;
		InterlockedAdd(mipmapBuffer[0], 1, index);
		
		// Append to split queue it within bounds
		//  offset is +1 because index zero contains counter
		if (index < counterBuffer[3])
		if (mipmapBuffer[index] ^ offset)
		mipmapBuffer[index + 1] = offset;
	}
}


/// <summary>
/// Traverses the tree to a target TTL and then linear samples the mip children
/// </summary>
inline uint TraverseSVOReturnOffset(float3 worldPosition, float2 giAreaExtents, uint ttlTarget)
{
	/// Calculate initial values
	// AABB Min/Max x,y,z
	float3 t0 = float3(giAreaExtents.x, giAreaExtents.x, giAreaExtents.x);
	float3 t1 = float3(giAreaExtents.y, giAreaExtents.y, giAreaExtents.y);
	
	// Traverse tree
	uint3 tM = (0).xxx;
	uint offset = 0;
	uint relOffset = 0;
	uint childIndex = 0;

	uint trustedTTL = _nigiri_MaxDepth;


	[loop]
	for (uint currentDepth = 0; currentDepth < 15; ++currentDepth)
	{       
		// Get relative offset
		relOffset = _nigiri_SVO_PTR_RO[offset];
		
		// Middle of node coordinates
		tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));
		
		// Get child offset and extents
		childIndex = SelectChildExtents(worldPosition, t0, t1, tM);
		
		// If no children then tag for split queue consideration
		if (!(trustedTTL ^ ttlTarget))
		{
			return offset;
		}
		else if (!relOffset)
		{
			return 0;
		}
		else
		{
			// We're authoritative over the stored TTL. Verify as we go.
			trustedTTL--;
			
			// Reconstruct absolute offset
			offset = GetAbsoluteOffset(relOffset, childIndex);
		}
	}
	
	// We should never reach here!
	return 0;
}


/// <summary>
/// Traverses the SVO, either queueing nodes for splitting or writing out new colour
///	If restart != 0 then we fast forward
/// </summary>
bool TraverseSVOInsertVoxelColour(uint mipFilterLevelSwitch, float3 worldPosition, half4 colour, half3 worldNormal,
inout jobEntry _brickToAssign, inout uint _ttl, uint thread, uint voxelImportance, uint isIllumination, uint isStatic)
{
	/// Calculate initial values
	// AABB Min/Max x,y,z
	float3 t0 = float3(_nigiri_giAreaExtents.x, _nigiri_giAreaExtents.x, _nigiri_giAreaExtents.x);
	float3 t1 = float3(_nigiri_giAreaExtents.y, _nigiri_giAreaExtents.y, _nigiri_giAreaExtents.y);

	// Traverse tree
	float3 tM = (0).xxx;
	uint offset = 0;
	uint relOffset = 0;
	uint childIndex = 0;

	uint trustedTTL = _nigiri_MaxDepth;

	// Breadcrumb
	uint breadCrumb = 0;
	const uint breadCrumbTargetDepth = min(8, _nigiri_MaxDepth);

	[loop]
	for (uint currentDepth = 0; currentDepth < _nigiri_MaxDepth + 1; ++currentDepth)
	{
		relOffset = _nigiri_SVO_PTR_RO[offset];

		// Breadcrumb
		if (currentDepth <= breadCrumbTargetDepth && currentDepth)
		{
			// Tests if crumb has a PTR
			const uint breadCrumbPTR = _nigiri_SVO_Breadcrumb[breadCrumb];
			if (!((breadCrumbPTR >> 4) & 0xFFFFFFF))
			{
				// Store - 24b refOffset, 4b currentDepth
				_nigiri_SVO_Breadcrumb[breadCrumb] = (offset & 0xFFFFFFF) << 4 | currentDepth & 0xF;
			}
		}
		

		// We only do this once we reach a mip level
		if (trustedTTL <= _nigiri_MaxMipTTL)
		{
			// Retrieve node
			SVONode node = _nigiri_SVO[offset];

			// If no mip reference has been assigned
			//  then queue up a task
			if (!node.mipReference)
			{
				if (trustedTTL < _nigiri_MaxMipTTL)
				{
					_brickToAssign.type = 2; // Mip
					_brickToAssign.targetPTR = offset + 1;

					return false;
				}
			}
		}

		// Middle of node coordinates
		tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

		// Get child offset and extents
		childIndex = SelectChildExtents(worldPosition, t0, t1, tM);

		// If no children then tag for split queue consideration
		if (!relOffset)
		{
			// At max depth we just write out the voxel and quit
			if (!trustedTTL)
			{
				// We only insert the colour if the mip filter queue is not full
				const uint mipQueuePosition = _nigiri_SVO_MipQueue.IncrementCounter();
				if (mipQueuePosition < 8191)
				{
					// Attempt to update colour
					if (isStatic)
					{
						SetNodeColourStatic(offset, t0, tM, colour, worldNormal, currentDepth, worldPosition, voxelImportance, isIllumination);
					}
					else
					{
						SetNodeColourDynamic(offset, t0, tM, colour, worldNormal, currentDepth, worldPosition, voxelImportance, isIllumination);
					}

					// Insert the node into the mip processor queue immediately

					// Prepare entry for queue insertion
					SVOMipQueue mipQueueItem;
					mipQueueItem.worldPosition = worldPosition;

					// Insert into queue
					_nigiri_SVO_MipQueue[mipQueuePosition] = mipQueueItem;
				}
				else
				return false;

				// Early exit next stage as only a colour updated
				return true;
			}
			else
			{
				// Otherwise queue for filtered insertion
				_brickToAssign.type = 1; // Split
				_brickToAssign.targetPTR = offset + 1;

				// We're done here
				return false;
			}
		}
		else
		{
			// Calculate breadcrumb
			if (currentDepth <= breadCrumbTargetDepth) breadCrumb = (breadCrumb << 3) | childIndex;
			else breadCrumb = 4294967295; // Max UINT32

			// We're authoritative over the stored TTL. Verify as we go.
			trustedTTL--;

			// Reconstruct absolute offset
			offset = GetAbsoluteOffset(relOffset, childIndex);
		}
	}

	// Early exit next stage as nothing found
	return true;
}
/// <summary>
/// EncodesNormal
/// </summary>
float3 EncodeNormal(float3 normal)
{
	return normal * 0.5f + float3(0.5f, 0.5f, 0.5f);
}

/// <summary>
/// DecodesNormal
/// </summary>
float3 DecodeNormal(float3 normal)
{
	return normal * 2.0f - float3(1.0f, 1.0f, 1.0f);
}

/// <summary>
/// Traverses the SVO, clearing nodes as we go
/// </summary>
void TraverseSVOClearVoxel(float3 worldPosition, uint thread, uint clearStatic)
{
	/// Calculate initial values
	// AABB Min/Max x,y,z
	float3 t0 = float3(_nigiri_giAreaExtents.x, _nigiri_giAreaExtents.x, _nigiri_giAreaExtents.x);
	float3 t1 = float3(_nigiri_giAreaExtents.y, _nigiri_giAreaExtents.y, _nigiri_giAreaExtents.y);

	// Traverse tree
	float3 tM = nullFloat3;
	uint offset = 0;
	uint relOffset = 0;
	uint childIndex = 0;

	uint trustedTTL = _nigiri_MaxDepth;


	[loop]
	for (uint currentDepth = 0; currentDepth < _nigiri_MaxDepth + 1; ++currentDepth)
	{
		relOffset = _nigiri_SVO_PTR_RO[offset];

		// Middle of node coordinates
		tM = float3(0.5 * (t0.x + t1.x), 0.5 * (t0.y + t1.y), 0.5 * (t0.z + t1.z));

		// Get child offset and extents
		childIndex = SelectChildExtents(worldPosition, t0, t1, tM);

		// If no children then tag for split queue consideration
		if (!relOffset)
		{
			// At max depth we just write out the voxel and quit
			if (!trustedTTL)
			{
				SVONode node = _nigiri_SVO[offset];
				// We only clear dynamic voxels
				if (!node.GetIsStaticVoxel() || clearStatic)
				{
					// Attempt to update colour
					ClearNode(node, offset, t0, tM);

					// Insert the node into the mip processor queue immediately

					// Prepare entry for queue insertion
					SVOMipQueue mipQueueItem;
					mipQueueItem.worldPosition = worldPosition;

					// Insert into queue
					const uint mipQueuePosition = _nigiri_SVO_MipQueue.IncrementCounter();
					_nigiri_SVO_MipQueue[mipQueuePosition] = mipQueueItem;


					// Early exit
					return;
				}
			}
		}
		else
		{
			// We're authoritative over the stored TTL. Verify as we go.
			trustedTTL--;

			// Reconstruct absolute offset
			offset = GetAbsoluteOffset(relOffset, childIndex);
		}
	}

	// Early exit next stage as nothing found
	return;
}