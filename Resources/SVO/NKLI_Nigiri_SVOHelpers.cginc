/// <summary>
/// NKLI     : Nigiri - Helper functions 
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

#include "NKLI_Nigiri_SVONode.cginc"
#include "NKLI_Nigiri_SVOMipQueue.cginc"
///

#define MAX_BRIGHTNESS 12
#define VOLUME_STRIDE 3
#define META_MORTON_STRIDE 5
#define BRICK_RESOLUTION 128
#define GRID_RESOLUTION 384

// null constants to reduce register wastage
const float4 nullFloat4 = float4(0, 0, 0, 0);
const float4 nullHalf4 = half4(0, 0, 0, 0);
const float3 nullFloat3 = float3(0, 0, 0);
const float4 nullFloat = 0;

SamplerState _LinearClamp;
SamplerState _PointClamp;

uniform RWStructuredBuffer<SVONode> _nigiri_SVO;
uniform StructuredBuffer<SVONode> _nigiri_SVO_RO;

// Mip processing queue
RWStructuredBuffer<SVOMipQueue> _nigiri_SVO_MipQueue;

// SVO Internal Counters
RWStructuredBuffer<uint> _nigiri_SVO_Counters_Internal;
StructuredBuffer<uint> _nigiri_SVO_Counters_Internal_RO;

uniform Texture3D<half4> _nigiri_SVO_Brick_Colour;
uniform Texture3D<half4> _nigiri_SVO_Brick_Normal;
uniform Texture3D<uint> _nigiri_SVO_Brick_NodeRef;

uniform RWTexture3D<half4> _nigiri_SVO_Brick_ColourRW;
uniform RWTexture3D<half4> _nigiri_SVO_Brick_NormalRW;

// Traversal breadcrumb
RWStructuredBuffer<uint> _nigiri_SVO_Breadcrumb;
StructuredBuffer<uint> _nigiri_SVO_Breadcrumb_RO;

// Occupancy bitmap
RWStructuredBuffer<uint> _nigiri_SVO_OccupancyBitmap;
StructuredBuffer<uint> _nigiri_SVO_OccupancyBitmap_RO;

uniform uint _nigiri_mipFilterMode;

// SVO pointer buffer
StructuredBuffer<uint> _nigiri_SVO_PTR_RO;

// Neighbour pointer buffer
/*struct neighbourStruct
{
    uint3 positive;
    uint3 negative;
};

uniform RWStructuredBuffer<neighbourStruct> _nigiri_SVO_Neighbours;
uniform StructuredBuffer<neighbourStruct> _nigiri_SVO_Neighbours_RO;*/

// Global floats
uniform const float _nigiri_giAreaSize;
uniform const float2 _nigiri_giAreaExtents;
uniform const float _nigiri_SVO_bitmapNodeSize; // world-space size of one occupancy bitmap node
uniform const float _nigiri_SVO_bitmapResolution; // resolution of occupancy bitmap
uniform const float _nigiri_SVO_bitmapHalfResolution; // half resolution of occupancy bitmap

// Global ints
uniform const uint _nigiri_MaxMipTTL;
uniform const uint _nigiri_MipStartDepth;
uniform const uint _nigiri_MaxDepth;

const float3 anisoOffsets[8] =
{
    float3(1, 1, 1),
    float3(1, 1, 0),
    float3(1, 0, 1),
    float3(1, 0, 0),
    float3(0, 1, 1),
    float3(0, 1, 0),
    float3(0, 0, 1),
    float3(0, 0, 0)
};

float3 filterOffsets[6] =
{
    float3(2.0, 1.0, 1.0),
    float3(0.0, 1.0, 1.0),
    float3(1.0, 2.0, 1.0),
    float3(1.0, 0.0, 1.0),
    float3(1.0, 1.0, 2.0),
    float3(1.0, 1.0, 0.0),
};

float2 gaussianOffsets[4] =
{
    float2(1.0, 1.0),
    float2(1.0, -1.0),
    float2(-1.0, 1.0),
    float2(-1.0, -1.0),
};

struct jobEntry
{
    uint type;
    uint targetPTR;
};


/// ---------------------------------- 3D / 1D Coordinate conversion
// LogRes: 16 = 4, 32 = 5, 64 = 6, 128 = 7, 256 = 8, 512 = 9, etc...
#define Node_Brick_LogRes 7 // the log of the resolution
inline uint3 GetVolumeCoord(uint index1d)
{
    //int res = 256; // resolution of the voxel grid
    //int logRes = Node_Brick_LogRes; // the log of the resolution

    // Do the math
    return uint3(index1d >> (Node_Brick_LogRes << 1),
        (index1d >> Node_Brick_LogRes) & (BRICK_RESOLUTION - 1),
        index1d & (BRICK_RESOLUTION - 1));
}


inline uint GetIndex(uint3 coord)
{
    return coord.z * (BRICK_RESOLUTION * BRICK_RESOLUTION) + (coord.y * BRICK_RESOLUTION) + coord.x;
}
/// ----------------------------------------------------------------


// Converts 3d coordinate to linear index for occupancy bitmap checks
inline uint GetBitmapIndex(uint3 coord)
{
    return coord.z * (_nigiri_SVO_bitmapResolution * _nigiri_SVO_bitmapResolution) + (coord.y * _nigiri_SVO_bitmapResolution) + coord.x;
}


inline float3 GetMipmapCoord(uint referencePointer)
{
    return float3((referencePointer >> 22) & 0x3FF, (referencePointer >> 12) & 0x3FF, (referencePointer >> 2) & 0x3FF);
}


inline uint SetMipmapCoord(uint3 coord)
{
    return ((coord.x & 0x3FF) << 22) | ((coord.y & 0x3FF) << 12) | ((coord.z & 0x3FF) << 2);
}


//#define MipRes 384
inline half4 Get3DLinearSample(Texture3D<half4> source, float3 brickCoord, uint gridRes)
{
    float3 fcoord = brickCoord / gridRes;
    float texel = 1.0 / gridRes;

    return source.SampleLevel(_LinearClamp, fcoord + texel * 0.5, 0.0f);
}


//#define MipRes 384
inline half3 Get3DLinearNormalSample(Texture3D<half4> source, float3 brickCoord, uint gridRes)
{
    float3 fcoord = fcoord = brickCoord / gridRes;
    float texel = 1.0 / gridRes;

    return source.SampleLevel(_LinearClamp, fcoord + texel * 0.5, 0.0f).rgb;
}


//#define MipRes 384
inline half Get3DLinearAplhaSample(Texture3D<half4> source, float3 brickCoord, uint gridRes)
{
    float3 fcoord = brickCoord / gridRes;
    float texel = 1.0 / gridRes;

    return source.SampleLevel(_LinearClamp, fcoord + texel * 0.5, 0.0f).a;
}


//#define MipRes 384
inline half Get3DPointAplhaSample(Texture3D<half4> source, float3 brickCoord, uint gridRes)
{
    float3 fcoord = brickCoord / gridRes;
    float texel = 1.0 / gridRes;

    return source.SampleLevel(_PointClamp, fcoord + texel * 0.5, 0.0f).a;
}


//#define MipRes 384
inline half4 Get3DPointSample(Texture3D<half4> source, float3 brickCoord, uint gridRes)
{
	//float3 fcoord = brickCoord / gridRes;
	//float texel = 1.0 / gridRes;

	//return source.SampleLevel(_PointClamp, fcoord + texel * 0.5, 0.0f);

	return source.Load(float4(brickCoord, 0));
}


/// <summary>
/// Encodes HDR half4 into uint
/// Credits to: https://github.com/keijiro/PackedRGBMShader
/// </summary>
/*inline uint EncodeNormal(half3 rgb)
{
    half y = max(max(rgb.r, rgb.g), rgb.b);
    y = clamp(ceil(y * 255), 1, 255);
    rgb *= 255 * 255 / y;
    uint4 i = half4(rgb, y);
    return i.x | (i.y << 8) | (i.z << 16) | (i.w << 24);
}*/


/// <summary>
/// Decodes HDR half4 from uint
/// Credits to: https://github.com/keijiro/PackedRGBMShader
/// </summary>
/*inline half3 DecodeNormal(uint data)
{
    half r = (data) & 0xff;
    half g = (data >> 8) & 0xff;
    half b = (data >> 16) & 0xff;
    half a = (data >> 24) & 0xff;
    return half3(r, g, b) * a / (255 * 255);
}*/


/// <summary>
/// Returns Entry angle for trilinear sampling
/// </summary>
/*inline float GetEntryAngle(float3 tX, float3 tM)
{
    uint entryEdige = 0;
    float maxvalue = max(max(tX.x, tX.y), tX.z);
    
    if (tX.x == maxvalue)
    return 0; // Entry plane YZ
    else if (tX.y == maxvalue)
    return 1; // Entry plane XZ
    else
    return 2; // Entry plane XY
}*/


/// <summary>
/// Returns the brick offset calculated from spatial relation
/// </summary>
inline float3 GetBrickChildOffset(float3 tX, float3 tM)
{
    return float3((tX.x > tM.x), (tX.y > tM.y), (tX.z > tM.z));
}


/// <summary>
/// Adjusts brick from local to xyz min corner
/// </summary>
inline float3 GetAdjustedStartBrickCoord(float3 brickCoord)
{
    return brickCoord * VOLUME_STRIDE;
}


/// <summary>
/// Adjusts brick from local to absolute relation
/// </summary>
inline uint3 GetAdjustedFinalBrickCoord(uint3 brickCoord, float3 tX, float3 tM)
{
    return (brickCoord * VOLUME_STRIDE) + GetBrickChildOffset(tX, tM);
}


/// <summary>
/// Adjusts brick from local to absolute relation
/// </summary>
inline void AdjustBaryCentreBrickCoord(inout float3 brickCoord)
{
    brickCoord *= VOLUME_STRIDE;
    brickCoord += (1).xxx;
}


/// <summary>
/// Adjusts brick from local to absolute relation
/// </summary>
inline uint3 GetBaryCenterBrickCoord(uint3 brickCoord)
{
    AdjustBaryCentreBrickCoord(brickCoord);
    return brickCoord;
}


/// <summary>
/// Returns the node offset calculated from 
///     spatial relation without branching
/// </summary>
inline uint GetSVOBitOffset(float3 tX, float3 tM)
{
    return ((tX.x > tM.x) * 4) + ((tX.y > tM.y) * 2) + (tX.z > tM.z);
}


/// <summary>
/// Finds child node offset and world-space extents
/// </summary>
inline uint SelectChildExtents(float3 worldPosition, inout float3 t0, inout float3 t1, float3 tM)
{
    // Child node offset index
    uint childIndex = GetSVOBitOffset(worldPosition.xyz, tM);

    // Set extents of child node
    switch (childIndex)
    {
        case 0:
        t0 = float3(t0.x, t0.y, t0.z);
        t1 = float3(tM.x, tM.y, tM.z);
        break;
        case 1:
        t0 = float3(t0.x, t0.y, tM.z);
        t1 = float3(tM.x, tM.y, t1.z);
        break;
        case 2:
        t0 = float3(t0.x, tM.y, t0.z);
        t1 = float3(tM.x, t1.y, tM.z);
        break;
        case 3:
        t0 = float3(t0.x, tM.y, tM.z);
        t1 = float3(tM.x, t1.y, t1.z);
        break;
        case 4:
        t0 = float3(tM.x, t0.y, t0.z);
        t1 = float3(t1.x, tM.y, tM.z);
        break;
        case 5:
        t0 = float3(tM.x, t0.y, tM.z);
        t1 = float3(t1.x, tM.y, t1.z);
        break;
        case 6:
        t0 = float3(tM.x, tM.y, t0.z);
        t1 = float3(t1.x, t1.y, tM.z);
        break;
        case 7:
        t0 = float3(tM.x, tM.y, tM.z);
        t1 = float3(t1.x, t1.y, t1.z);
        break;
    }
    
    // We're done here
    return childIndex;
}


inline half4 SampleColour(SVONode node, uint mipLevel, uint3 brickStartCoord)
{
    return Get3DLinearSample(_nigiri_SVO_Brick_Colour, brickStartCoord, GRID_RESOLUTION);
}


inline half3 SampleNormal(uint mipLevel, uint3 brickStartCoord)
{
	return Get3DLinearNormalSample(_nigiri_SVO_Brick_Normal, brickStartCoord, GRID_RESOLUTION).rgb;
}


inline half SampleAlpha(uint mipLevel, uint3 brickStartCoord)
{
    return Get3DLinearSample(_nigiri_SVO_Brick_Colour, brickStartCoord, GRID_RESOLUTION).a;
}


/// <summary>
/// Returns absolute child pointer from relative + child
/// </summary>
inline uint GetAbsoluteOffset(uint relOffset, uint childIndex)
{
	return relOffset + childIndex;
}


float3 rgb2hsv(float3 c)
{
    float4 k = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
    float4 p = lerp(float4(c.bg, k.wz), float4(c.gb, k.xy), step(c.b, c.g));
    float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));

    float d = q.x - min(q.w, q.y);
    float e = 1.0e-10;

    return float3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
}


float3 hsv2rgb(float3 c)
{
    float4 k = float4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
    float3 p = abs(frac(c.xxx + k.xyz) * 6.0 - k.www);
    return c.z * lerp(k.xxx, saturate(p - k.xxx), c.y);
}