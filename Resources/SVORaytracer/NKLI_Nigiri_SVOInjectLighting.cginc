
//Includes
#include "UnityCG.cginc"
#include "NKLI_RAY_Variables.cginc"

#include "SVO_Trace_DD.cginc"
#include "NKLI_RAY_Lights.cginc"


inline float4 GetLightForVoxel(float3 worldPos){
    float3 dirLighting =    CalculateDirectLighting(worldPos);
    dirLighting = dirLighting; //Multiply with Emission
    return float4(dirLighting,1);
}

