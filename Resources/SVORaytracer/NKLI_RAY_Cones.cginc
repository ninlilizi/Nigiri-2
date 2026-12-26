

// {float3(0,1,0)};
// #ifdef _VoxelCones16
static const float3 diffuseConeDirections6[6] = { 
    float3(0, 0, 1),
    float3(0, 0.866025f, 0.5f),
    float3(0.823639f, 0.267617f, 0.5f),
    float3(0.509037f, -0.700629f, 0.5f),
    float3(-0.509037f, -0.700629f, 0.5f),
    float3(-0.823639f, 0.267617f, 0.5f),

};	
static const float aperture6 = 0.57735026919f;

static const float3 diffuseConeDirections8[8] = { 
    float3(0.57735, 0.57735, 0.57735),
    float3(-0.57735, -0.57735, 0.57735),
    float3(-0.903007, 0.182696, 0.388844),
    float3(0.903007, -0.182696, 0.388844),
    float3(0.388844, -0.903007, 0.182696),
    float3(-0.388844, 0.903007, 0.182696),
    float3(-0.182696, 0.388844, 0.903007),
    float3(0.182696, -0.388844, 0.903007)
    
};	
static const float aperture8 = 0.4363325f;

static const float3 diffuseConeDirections16[16] = { 
    float3(0.57735f, 0.57735f, 0.57735f),
    float3(0.57735f, -0.57735f, -0.57735f),
    float3(-0.57735f, 0.57735f, -0.57735f),
    float3(-0.57735f, -0.57735f, 0.57735f),
    float3(-0.903007f, -0.182696f, -0.388844f),
    float3(-0.903007f, 0.182696f, 0.388844f), 
    float3(0.903007f, -0.182696f, 0.388844f),
    float3(0.903007f, 0.182696f, -0.388844f),
    float3(-0.388844f, -0.903007f, -0.182696f), 
    float3(0.388844f, -0.903007f, 0.182696f),
    float3(0.388844f, 0.903007f, -0.182696f),
    float3(-0.388844f, 0.903007f, 0.182696f),
    float3(-0.182696f, -0.388844f, -0.903007f), 
    float3(0.182696f, 0.388844f, -0.903007f), 
    float3(-0.182696f, 0.388844f, 0.903007f),
    float3(0.182696f, -0.388844f, 0.903007f)
};	
static const float aperture16 = 0.872665f;
//     #define NUM_CONES 16
// #endif
// #ifdef _VoxelCones32
static const float3 diffuseConeDirections32[32] = { 
    float3(0.898904f, 0.435512f, 0.0479745f),
    float3(0.898904f, -0.435512f, -0.0479745f),
    float3(0.898904f, 0.0479745f, -0.435512f), 
    float3(0.898904f, -0.0479745f, 0.435512f), 
    float3(-0.898904f, 0.435512f, -0.0479745f), 
    float3(-0.898904f, -0.435512f, 0.0479745f), 
    float3(-0.898904f, 0.0479745f, 0.435512f),
    float3(-0.898904f, -0.0479745f, -0.435512f),
    float3(0.0479745f, 0.898904f, 0.435512f), 
    float3(-0.0479745f, 0.898904f, -0.435512f), 
    float3(-0.435512f, 0.898904f, 0.0479745f),
    float3(0.435512f, 0.898904f, -0.0479745f),
    float3(-0.0479745f, -0.898904f, 0.435512f),
    float3(0.0479745f, -0.898904f, -0.435512f),
    float3(0.435512f, -0.898904f, 0.0479745f), 
    float3(-0.435512f, -0.898904f, -0.0479745f),
    float3(0.435512f, 0.0479745f, 0.898904f), 
    float3(-0.435512f, -0.0479745f, 0.898904f), 
    float3(0.0479745f, -0.435512f, 0.898904f),
    float3(-0.0479745f, 0.435512f, 0.898904f),
    float3(0.435512f, -0.0479745f, -0.898904f),
    float3(-0.435512f, 0.0479745f, -0.898904f),
    float3(0.0479745f, 0.435512f, -0.898904f), 
    float3(-0.0479745f, -0.435512f, -0.898904f),
    float3(0.57735f, 0.57735f, 0.57735f),
    float3(0.57735f, 0.57735f, -0.57735f),
    float3(0.57735f, -0.57735f, 0.57735f),
    float3(0.57735f, -0.57735f, -0.57735f), 
    float3(-0.57735f, 0.57735f, 0.57735f),
    float3(-0.57735f, 0.57735f, -0.57735f),
    float3(-0.57735f, -0.57735f, 0.57735f),
    float3(-0.57735f, -0.57735f, -0.57735f) 
};
static const float aperture32 = 0.628319f;



//16 Cone directions https://github.com/turanszkij/WickedEngine/blob/master/WickedEngine/voxelConeTracingHF.hlsli
// static const float3 CONES[] =
// {
    //     float3(0.57735, 0.57735, 0.57735),
    //     float3(0.57735, -0.57735, -0.57735),
    //     float3(-0.57735, 0.57735, -0.57735),
    //     float3(-0.57735, -0.57735, 0.57735),
    //     float3(-0.903007, -0.182696, -0.388844),
    //     float3(-0.903007, 0.182696, 0.388844),
    //     float3(0.903007, -0.182696, 0.388844),
    //     float3(0.903007, 0.182696, -0.388844),
    //     float3(-0.388844, -0.903007, -0.182696),
    //     float3(0.388844, -0.903007, 0.182696),
    //     float3(0.388844, 0.903007, -0.182696),
    //     float3(-0.388844, 0.903007, 0.182696),
    //     float3(-0.182696, -0.388844, -0.903007),
    //     float3(0.182696, 0.388844, -0.903007),
    //     float3(-0.182696, 0.388844, 0.903007),
    //     float3(0.182696, -0.388844, 0.903007)
// };

// //8
// const float3 coneDirections[8] = {
    //     float3(0.57735, 0.57735, 0.57735),
    //     float3(-0.57735, -0.57735, 0.57735),
    //     float3(-0.903007, 0.182696, 0.388844),
    //     float3(0.903007, -0.182696, 0.388844),
    //     float3(0.388844, -0.903007, 0.182696),
    //     float3(-0.388844, 0.903007, 0.182696),
    //     float3(-0.182696, 0.388844, 0.903007),
    //     float3(0.182696, -0.388844, 0.903007)
// };    

//https://github.com/armory3d/armory/issues/1225

//     #define NUM_CONES 32
// #endif




//GET RID OF THIS AFTER APPLYING FALLOFF TO CONETRACING
// float4 ConeTrace(Ray ray, float3 worldNormal, out float3 hitNormal)
// {
    //     if (!intersect(ray.position, ray.direction, 0, 1))
    //     return 0;

    //     float skyVisibility = 1.0;

    //     float3 currentPosition = ray.position;
    //     //+ (rayOffsetGI * worldNormal);
    //     //float coneAperture = tan(PI * 0.5f * 0.33f);

    //     float min_voxel_diameter = nodeDiameter;
    //     float min_voxel_diameter_inv = 1.0 / min_voxel_diameter;

    //     //float coneAperture = tan(_coneAngle);
    //     float coneAperture = (_coneAngle);
    //     float dst = 3*nodeSize*rayOffsetGI;

    //     float3 gi = float3(0,0,0);	
    //     float3 visibleFace;
    //     visibleFace.x = (ray.direction.x < 0.0) ? 1 : 0;
    //     visibleFace.y = (ray.direction.y < 0.0) ? 3 : 2;
    //     visibleFace.z = (ray.direction.z < 0.0) ? 5 : 4;

    //     int mipLevel;
    //     float alpha = 0;
    //     float3 voxelCheckCoord;
    //     bool forceStop = false;
    //     bool entered_svo = false;
    //     while (dst < maximumIterations && !forceStop)
    //     {
        //         //0.623
        //         //float diameter = max(nodeSize, 2.0f * (_coneAngle) * dst);
        //         float diameter = max(min_voxel_diameter, 2.0f * (coneAperture) * dst);
        //         //float diameter = max(min_voxel_diameter, 0.6 * dst);
        //         mipLevel = log2(diameter *min_voxel_diameter_inv);
        //         mipLevel = min(5, mipLevel);        
        //         float falloff = dst/maximumIterations;
        //         voxelCheckCoord = currentPosition + ray.direction.xyz * dst;

        //         if (!in_svo(voxelCheckCoord))
        //         {
            //             if (entered_svo)
            //             break;
        //         }
        //         else
        //         entered_svo = true;

        //         float4 sample = (0).xxxx;
        //         // if(mipLevel<8)
        //         sample = GetVoxelInfoSVO(voxelCheckCoord,  visibleFace, mipLevel, _sampleMip, 0);        
        //         // else{
            //             //     sample = (0).xxxx;
        //         // }
        //         float occlusion = skyVisibility * skyVisibility;        
        


        //         float falloffFix = pow(falloff, 1.0) * 8.0 + NearLightGain;
        //         gi.rgb += sample.rgb * occlusion*falloffFix;

        //         sample.a *= OcclusionStrength;

        //         alpha += sample.a;
        //         if(sample.a>0 && depthStopOptimization){
            //             forceStop = true;
        //         }

        //         skyVisibility *=pow(saturate(1.0 - (sample.a) * (diameter * 0.2 + 1.0 + diameter * diameter * 0.08)), lerp(0.014, 1.0, min(1.0, diameter / 5.0)));
        
        
        
        //         dst += diameter * rayStepGI;
        
    //     }

    //     skyVisibility *= saturate(dot(worldNormal, ray.direction));
    //     skyVisibility *= lerp(saturate(dot(ray.direction, float3(0.0, 1.0, 0.0)) * 10.0), 1.0, sphericalSunlight);

    //     gi *= saturate(dot(worldNormal, ray.direction));

    //     float3 skyColor2 = float3(0.0, 0.0, 0.0);

    //     float upGradient = saturate(dot(ray.direction, float3(0.0, 1.0, 0.0)));
    //     float sunGradient = saturate(dot(ray.direction, -sunLight.xyz));
    //     skyColor2 += lerp(skyColor.rgb * 2.0, skyColor.rgb, pow(upGradient, (0.5).xxx));
    //     skyColor2 += sunColor.rgb * pow(sunGradient, (4.0).xxx) * sunLightInjection;


    //     gi *= GIGain;

    //     gi += skyColor2 * skyVisibility;

    //     ray.position = voxelCheckCoord;
    //     hitNormal =  GetVoxelInfoSVO(voxelCheckCoord,visibleFace, mipLevel, 0, 1);

    //     ray.direction =  reflect(ray.direction,hitNormal);

    //     return float4(gi.rgb, (1-alpha));
// }

