//HOW TO USE??


//float3 dirLighting =    CalculateDirectLighting(worldPos+worldSpaceNormal*(rayOffset));
//dirLighting = pixelColor*dirLighting;



///LIGHTS

struct Light {
    float angleInnerCone;
    float angleOuterCone;

    float ambient;//Intensity
    float indirectAmbient;//Indirect Ambient
    float3 color;

    float3 position;
    float3 direction;

    uint shadowType;
    float attenuation;//Range
};

const uint DIRECTIONAL_LIGHTS;
const uint POINT_LIGHTS;
const uint SPOT_LIGHTS;

uniform float coneShadowAperture;
uniform float shadowDistance;

float3 currentNoise;

StructuredBuffer<Light> directionalLight;
StructuredBuffer<Light> pointLight;
StructuredBuffer<Light> spotLight;

Light directionalLightFromNigiriSun(float3 direction, float3 color, float intensity, uint shadowType){
    Light newLight;
    newLight.angleInnerCone =0;
    newLight.angleOuterCone = 0;
    newLight.ambient = intensity;
    newLight.indirectAmbient = 0;
    newLight.color = color;
    newLight.position =0;
    newLight.direction = direction;
    newLight.shadowType = shadowType;
    newLight.attenuation = 0;
    return newLight;
}



float4 TraceShadow(Ray ray, bool hardOrSoft, float Distance, float3 normal) 
{
    // scaling factor
    // float k = traceShadowHit * traceShadowHit;
    // navigation
    float voxelTexSize = nodeSize;
    // move one voxel further to avoid self collision
    float dst = voxelTexSize;//nodeDiameter/2.0;
    ray.position += normal*voxelTexSize;
    float3 samplePos = ray.direction * dst + ray.position;
    // control variables
    float visibility = 0.0f;
    // accumulated sample
    float4 traceSample = 0.0f;

    float3 visibleFace;
    visibleFace.x = (ray.direction.x < 0.0) ? 1 : 0;
    visibleFace.y = (ray.direction.y < 0.0) ? 3 : 2;
    visibleFace.z = (ray.direction.z < 0.0) ? 5 : 4;
    float3 t0 = { 0, 0, 0 };
    float3 t1 = { 0, 0, 0 };


    while (visibility <= 1.0f && dst <= Distance) 
    {
        float a = (1.0-visibility);
        float b = a*a;
        // if (samplePos.x < 0.0f || samplePos.y < 0.0f || samplePos.z < 0.0f
        // || samplePos.x > 1.0f || samplePos.y > 1.0f || samplePos.z > 1.0f) 
        // { 
            //     break; 
        // }
        
        //  traceSample = ceil(texture(voxelAlbedo, samplePos).a) * k;
        bool isEmission = false;
        //   float4 currentSample = (GetVoxelColourSVO(samplePos, 0, isEmission, t0, t1));
        float  voxelalpha = GetVoxelAlphaSVO(samplePos,0, 0, 0, t0, t1);
        float falloff = dst/Distance;
        //falloff *= falloff;

        //traceSample.rgb += currentSample.rgb*a;
        // // hard shadows mode
        if(hardOrSoft && voxelalpha > EPSILON) { return 0.0f; }

        // accumulate
        visibility += (1.0f - visibility) * voxelalpha *(1.0 - falloff);
        // move further into volume
        dst += voxelTexSize;
        samplePos = ray.direction * dst + ray.position;
    }

    return 
    1.0f - visibility;
    //float4(traceSample.rgb +(1.0f - visibility), 1.0f - visibility);
}


float traceShadowCone(Ray ray, bool hardOrSoft, float Distance, float3 normal){
    float3 from = ray.origin + normal * 0.05f; // Removes artifacts but makes self shadowing for dense meshes meh.

    // if (!intersect(from, ray.direction, 0, 1))
    // return 1;

    float acc = 0;

    float dist = nodeSize;
    // I'm using a pretty big margin here since I use an emissive light ball with a pretty big radius in my demo scenes.
    const float STOP = Distance;

    float3 visibleFace;
    visibleFace.x = (ray.direction.x < 0.0) ? 1 : 0;
    visibleFace.y = (ray.direction.y < 0.0) ? 3 : 2;
    visibleFace.z = (ray.direction.z < 0.0) ? 5 : 4;

    float3 t0 = { 0, 0, 0 };
    float3 t1 = { 0, 0, 0 };

    while(dist < STOP && acc < 1){	
        float3 c = from + dist * ray.direction;
        // if(!isInsideCube(c, 0)) break;
        // c = scaleAndBias(c);
        float l = pow(dist, 2); // Experimenting with inverse square falloff for shadows.
        float s1 = 0.062 * GetVoxelAlphaSVO(c, visibleFace, 1 + 0.75 * l, 0, t0, t1);
        float s2 = 0.135 *  GetVoxelAlphaSVO(c, visibleFace, 4.5 * l, 0, t0, t1);
        // float   sample = 0.062 *GetVoxelAlphaSVO(sample_position,  visibleFace, mip, 0, t0, t1);
        float s = s1 + s2;
        acc += (1 - acc) * s;
        dist += 0.9 * nodeSize * (1 + 0.05 * l);
    }
    return 1 - pow(smoothstep(0, 1, acc * 1.4), 1.0 / 1.4);
}	

float trace_shadow_conealt(in Ray ray, in float cone_ratio, in float max_dist, in float3 normal)
{
    cone_ratio = 0.00002f;
    float step_mult = 0.25f;
    // if (!intersect(ray.position, ray.direction, 0, 1))
    // return 1;

    float3 visibleFace;
    visibleFace.x = (ray.direction.x < 0.0) ? 1 : 0;
    visibleFace.y = (ray.direction.y < 0.0) ? 3 : 2;
    visibleFace.z = (ray.direction.z < 0.0) ? 5 : 4;


    // Restart traversal
    float3 t0 = { 0, 0, 0 };
    float3 t1 = { 0, 0, 0 };

    float min_voxel_diameter = nodeSize/2.0;
    //0.5 / nodeSize;
    float min_voxel_diameter_inv = 1.0 / min_voxel_diameter;

    float accum = 0.0f;

    // push out the starting point to avoid self-intersection
    float dist = min_voxel_diameter;

    float entered_svo = false;

    while (dist <= max_dist && accum < 1.0f)
    {
        float sample_diameter = max(min_voxel_diameter, cone_ratio * dist);

        float sample_lod = log2(sample_diameter * min_voxel_diameter_inv);

        float3 sample_pos = ray.position + ray.direction * dist;

        if (!in_svo(sample_pos))
        {
            if (entered_svo)
            break;
        }
        else
        entered_svo = true;

        dist += sample_diameter * step_mult;

        float   sample_value = GetVoxelAlphaSVO(sample_pos,  visibleFace, sample_lod, 0, t0, t1);

        //   float sample_value = v_normal.SampleLevel(SVOFilter, sample_pos, sample_lod).a;

        float a = 1.0 - accum;
        accum += sample_value * a;
    }

    float shadowing = saturate(1.0 - accum);

    return shadowing;
}

float trace_cone_shadow(Ray ray, bool hardOrSoft, float Distance, float3 normal)
{
    // if (!intersect(ray.position, ray.direction, 0, 1))
    // return 1;
    // float3 blueNoise = _BlueNoise[_NoiseCoord];
    // float3 offset = SampleHemisphereBlueNoise(-ray.direction, 1, blueNoise);

    //dir = normalize(dir);

    //coneShadowAperture = 0;
    float3 visibleFace;
    visibleFace.x = (ray.direction.x < 0.0) ? 1 : 0;
    visibleFace.y = (ray.direction.y < 0.0) ? 3 : 2;
    visibleFace.z = (ray.direction.z < 0.0) ? 5 : 4;


    // Restart traversal
    float3 t0 = { 0, 0, 0 };
    float3 t1 = { 0, 0, 0 };

    float visibility = 0;

    float nodeRadius = nodeDiameter;

    // if (!intersect(ray.position, ray.direction, 0, 1))
    // visibility = 1;


    float dist =  nodeDiameter/2.0;
    float3 origin = ray.position;//+ normal*nodeDiameter/2.0;
    //ray.position = ray.position -  ray.direction*(nodeDiameter/2.0+_shadowFalloff);
    // -  ray.direction*nodeDiameter;
    float3 sample_position;;
    //float k = exp2(7.0f * coneShadowAperture);
    bool entered_svo = false;
    // Step until alpha > 1 or out of bounds
    float adjustedNodeSize =nodeSize;
    // lerp(nodeSize, 1.0f, 0.5f);
    float coneSize = nodeDiameter;
    
    //[loop] // Avoid attempting to unroll these or suffer extreme compile times
    int numSteps = 0;
    
    while (visibility < 1.0 && dist < Distance)
    //for (int i = 0; i < numSteps; i++)    
    // while (dist <Distance  && visibility > 0 && beakCount<numSteps)
    //  for (int i = 0; i < numSteps; i++)
    { 
        //   if(dist >= Distance)break;
        // max(nodeDiameter/2,nodeDiameter/2*mip);
        float fi = ((float)dist) / Distance;
        //  fi = lerp(fi, 1.0f, 0.01f);
        //    float diameter = (fi*5.0);
        float diameter = max(nodeSize, 2.0f * tan(_shadowFalloff) * dist);
        float coneSize = diameter/nodeDiameter ;
        float mip = floor(coneSize);
        mip = min(mip, 5);
        //  float l = pow(dist, 2); // Experimenting with inverse square falloff for shadows.

        // float coneDistance = ((fi*fi*Distance+nodeSize));

        //coneSize = diameter;
        
        //fi * _shadowFalloff * nodeSize; ;
        //  coneSize =max(nodeSize, coneSize);
        //coneSize/=nodeDiameter;
        sample_position = origin + ray.direction *dist;

        // if (!intersect(sample_position, ray.direction, 0, 1))
        // break;
        // float mip = floor(diameter);
        // // diameter = min(diameter, 5);
        // // coneSize = min(diameter,5); 
        // mip = min(mip,5); 
        float   sample = GetVoxelAlphaSVO(sample_position,  visibleFace, mip, 0, t0, t1);

        if(sample > EPSILON) { sample = 1.0; }  
        if (!in_svo(sample_position))
        {
            if (entered_svo)
            break;
        }
        else entered_svo = true;
        // Blend mip sample with current sample color
        float a = 1.0 -visibility;
        float falloffFix = pow(fi, 2.0)+1;

        // visibility =  (1.0 - sample);//*saturate(falloffFix);
        //*sample*(diameter+1.0)*(1-fi*fi)
        //saturate(1.0 - sample*(1.0-fi));
        //  pow(saturate(1.0 - sample * (diameter * 0.2 * 1 + 1.0 + diameter * diameter * 0.05 * 1)),lerp(0.14, 1.5, min(1.0,  diameter / 5.0)));
        //   dist += max(nodeSize,diameter/2.0);
        // diameter = (mip+1)*nodeSize;
        float step_size = diameter/2.0;//max(nodeRadius,);
        // dist = distance(origin, sample_position);
        //0.5*(coneSize)*(1+0.05*l);
        dist += step_size;
        numSteps++;
        visibility += a*sample;
        //  pow(1.0- (sample)*(1.0 - fi),lerp(1.0, 2.0, _shadowFalloff)) ;

        if(numSteps>=128)break;


    }
    //visibility = visibility;

    return saturate(1.0 - visibility);
    //1.0 - pow(smoothstep(0.0f, 1.0f, visibility*1.4f ),1.0/1.4f);
}



float4 CalculateSpot(Light light, float3 position, float3 normal)
{

    float3 spotDirection = light.direction;
    light.direction = normalize(light.position - position);
    float cosAngle = dot(spotDirection,-light.direction );

    
    // outside the cone
    if(cosAngle <  cos(light.angleOuterCone)) { return(0.0f).xxxx; }

    // assuming they are passed as cos(angle)
    float innerMinusOuter = cos(light.angleInnerCone) - cos(light.angleOuterCone)+0.00f;
    // spot light factor for smooth transition
    float spotMark = (cosAngle -  cos(light.angleOuterCone)) / innerMinusOuter;
    float spotFalloff = smoothstep(0.0f, 1.0f, spotMark+0.00f);

    if(spotFalloff <= 0.0f) return (0.0f).xxxx;   


    float dst = distance(light.position, position);
    if(dst > light.attenuation)return (0.0f).xxxx;
    float falloff = smoothstep(0.0f,1.0f,(light.attenuation-dst)/light.attenuation);
    //float falloff = 1.0f / (light.attenuation + light.attenuation * dst
    //+ light.attenuation * dst * dst + 1.0f);   

    // float alpha = SmoothnessToPhongAlpha(0.7);
    Ray lightRay = MakeRay(position, (light.direction));
    // if(_isPathtracer != 0)
    {
        //  _Seed = rand_xorshift(_Seed);
        // float3 coneDirection = SampleHemisphere(lightRay.direction, 1, _Seed);
        //       float3 coneDirection = SampleHemisphereBlueNoise(lightRay.direction, alpha, _BlueNoise[_NoiseCoord]);


        //coneDirection *= dot(coneDirection, lightRay.direction) < 0 ? -1 : 1;
        //      lightRay.direction = normalize(lightRay.direction+coneDirection);  
    }


    if(falloff <= 0.0f) return (0.0f).xxxx;

    float visibility = 0;
    if(light.shadowType == 0)
    {
        visibility = 1;
    }
    else if(light.shadowType == 1)
    {        
        visibility = max(0.0f, TraceShadow(lightRay, true, dst,normal));        
    }
    else if(light.shadowType == 2)
    {
        visibility = max(0.0f, TraceShadow(lightRay, false,dst,normal));
    }

    //  visibility += (1-_overallShadowStrength);
    visibility = clamp(visibility,0,1);
    //if(visibility <= 0.0f) return (0.0f).xxxx; 

    
    //return light.color* falloff *spotFalloff * visibility*light.ambient;
    return float4( visibility*light.color*falloff*spotFalloff*light.ambient, 1);

}

float4 CalculatePoint(Light light, float3 position, float3 normal)
{

    light.direction = light.position - position;
    float d = length(light.direction);
    light.direction = normalize(light.direction);
    // float alpha = SmoothnessToPhongAlpha(0.7);

    float falloff = smoothstep(0.0f,1.0f,(light.attenuation-d)/light.attenuation);
    // / (light.attenuation);
    if(d > light.attenuation)return (0.0f).xxxx;
    if(falloff <= 0.0f) return (0.0f).xxxx;

    Ray lightRay = MakeRay(position, (light.direction));
    //if(_isPathtracer != 0)
    {
        //float3 coneDirection = SampleHemisphere(lightRay.direction, 1, _Seed);
        // float3 coneDirection = SampleHemisphereBlueNoise(lightRay.direction, alpha, _BlueNoise[_NoiseCoord]);


        // _Seed = rand_xorshift(_Seed);
        
        //coneDirection *= dot(coneDirection, lightRay.direction) < 0 ? -1 : 1;
        //  lightRay.direction = normalize(  lightRay.direction+coneDirection);  
    }

    float visibility = 0;
    if(light.shadowType == 0)
    {
        visibility = 1;
    }
    else if(light.shadowType == 1)
    {        
        visibility = max(0.0f, TraceShadow(lightRay, true, d,normal));        
    }
    else if(light.shadowType == 2)
    {
        visibility = max(0.0f, TraceShadow(lightRay, false,d,normal));
    }

    visibility = clamp(visibility,0,1);
    


    if(visibility <= 0.0f) return (0.0f).xxxx;  
    // visibility += (1-_overallShadowStrength);

    // return light.color* falloff * visibility*light.ambient;
    return float4( visibility*light.color*falloff*light.ambient, 1);

}



float4 CalculateDirectional(Light light, float3 position, float3 normal)
{

    float4 visibility = 1.0f;
    float3 offsetPosition = position;//-light.direction*nodeDiameter/2.0*currentNoise.g;
    //+ (normal)*(nodeDiameter/2.0+currentNoise.g*nodeDiameter);
    Ray lightRay = MakeRay(offsetPosition, (-light.direction));
    //float4 metallic = _CameraGBufferTexture1.SampleLevel(_LinearClamp, samplerUVGlobal,0);
    float alpha = SmoothnessToPhongAlpha(0.7);
    // float ratio = _currentSample%16;
    // float noiseToCone = ratio+currentNoise.r;
    // float noise =  noiseToCone/ 16;

    // const float phi = 1.618033988;
    // const float gAngle = phi * PI * 1.0;

    // float longitude = gAngle * noiseToCone;
    // float latitude = asin(noise * 2.0 - 1.0);
    // latitude += (blueNoise.y * 2.0 - 1.0);
    // latitude = asin(latitude);
    // float3 directionFromNoise;
    // directionFromNoise.x = cos(latitude) * cos(longitude);
    // directionFromNoise.z = cos(latitude) * sin(longitude);
    // directionFromNoise.y = sin(latitude);
    // directionFromNoise =normalize (directionFromNoise + (lightRay.direction.xyz * 2.0));
    // directionFromNoise *= dot(directionFromNoise,lightRay.direction) < 0 ? -1 : 1;
    //if(_isPathtracer != 0)
    {
        //float3 coneDirection = SampleHemisphere(lightRay.direction, alpha, _Seed);
        // float3 coneDirection = SampleHemisphereBlueNoise(lightRay.direction, alpha, currentNoise);

        // coneDirection *= dot(coneDirection,-light.direction) < 0 ? -1 : 1;
        // lightRay.direction = coneDirection;

        // lightRay.direction = 
        // directionFromNoise;

        // normalize(coneDirection+lightRay.direction);  
    }
    //lightRay.direction = normalize(lightRay.direction);
    //  lightRay.position = lightRay.origin + (normal)*nodeSize/2.0;
    float3 hitNormal;
    if(light.shadowType == 0)
    {
        visibility = 1;
    }
    else if(light.shadowType == 1)
    {        
        visibility = max(0.0f, TraceShadow(lightRay, true, shadowDistance,normal));        
    }
    else if(light.shadowType == 2)
    {
        visibility = max(0.0f, TraceShadow(lightRay, false,shadowDistance,normal));
    }

    //visibility += (1-_overallShadowStrength);
    visibility = clamp(visibility,0,1);
    
    if(visibility.a <= 0.0f) return (0.0f).xxxx;  
    return float4( visibility*light.color*light.ambient, 1);
    // BRDF(light, normal, position, albedo, specular) * visibility;
}



float4 CalculateDirectLighting(float3 position, float3 normal)
{
    float3 outx, outy;
    // //if(normal == (0).xxx)
    // normal = GetVoxelNormalSVO(position,(0).xxx,  0, 0, outx, outy);

    //_Seed = wang_hash(_Pixel.x + _Pixel.y * screen_size.x + start_seed);

    // calculate directional lighting
    float4 directLighting = (0.0f).xxxx;
    currentNoise = _BlueNoise[_NoiseCoord];
    //position += normal*nodeDiameter/2.0;
    // calculate lighting for directional lights
    [loop] // Avoid attempting to unroll these or suffer extreme compile times
    for (int i = 0; i < (int) DIRECTIONAL_LIGHTS; ++i)
    {

        directLighting += CalculateDirectional(directionalLight[i], position, normal);
        //directLighting += directionalLight[i].ambient;
        //Ambient(directionalLight[i], albedo);
    }

    [loop] // Avoid attempting to unroll these or suffer extreme compile times
    for (int j = 0; j < (int) POINT_LIGHTS; ++j)
    {
        directLighting += CalculatePoint(pointLight[j], position, normal);
        //directLighting += directionalLight[i].ambient;
        //Ambient(directionalLight[i], albedo);
    }

    [loop] // Avoid attempting to unroll these or suffer extreme compile times
    for (int k = 0; k < (int) SPOT_LIGHTS; ++k)
    {
        directLighting += CalculateSpot(spotLight[k], position, normal);
        //directLighting += directionalLight[i].ambient;
        //Ambient(directionalLight[i], albedo);
    }
    //directLighting/= (SPOT_LIGHTS + POINT_LIGHTS + DIRECTIONAL_LIGHTS);

    return (directLighting);
}

