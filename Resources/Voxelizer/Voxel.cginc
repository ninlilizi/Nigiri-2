#ifndef __VOXEL_COMMON_INCLUDED__
#define __VOXEL_COMMON_INCLUDED__

struct Voxel {
    float3 position;
    float2 uv;
    float3 normal;
    bool fill;
};

bool is_empty_voxel(Voxel v)
{
    return !v.fill;
}

#endif
