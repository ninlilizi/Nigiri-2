static const float PI = 3.147159265;

float4 grid_origin;
float4 grid_size;


float3 grid_min;
float3 grid_max;

float Width;
float Height;

struct Ray
{
	float3 origin;
	float3 position;
	float3 direction;
	
};

Ray MakeRay(float3 origin, float3 direction)
{
	Ray output;
	output.origin = origin;
	output.position = origin;
	output.direction = direction;
	return output;
}




bool in_svo(in float3 P)
{
	float halfArea = _nigiri_giAreaSize / 2;
	float3 mi = (-halfArea).xxx;
	float3 ma = (halfArea).xxx;

	return (P.x > mi.x && P.y > mi.y && P.z > mi.z) &&
	(P.x < ma.x && P.y < ma.y && P.z < ma.z);
}

bool intersect(in float3 P, in float3 V, in float t0, in float t1)
{

	float halfArea = _nigiri_giAreaSize / 2;
	float3 mi = (-halfArea).xxx;
	float3 ma = (halfArea).xxx;

	float3 bounds[2] = { mi, ma };

	float tmin, tmax, tymin, tymax, tzmin, tzmax;

	if (V.x >= 0)
	{
		tmin = (bounds[0].x - P.x) / V.x;
		tmax = (bounds[1].x - P.x) / V.x;
	}
	else
	{
		tmin = (bounds[1].x - P.x) / V.x;
		tmax = (bounds[0].x - P.x) / V.x;
	}

	if (V.y >= 0)
	{
		tymin = (bounds[0].y - P.y) / V.y;
		tymax = (bounds[1].y - P.y) / V.y;
	}
	else
	{
		tymin = (bounds[1].y - P.y) / V.y;
		tymax = (bounds[0].y - P.y) / V.y;
	}

	if ((tmin > tymax) || (tymin > tmax))
	return false;

	if (tymin > tmin)
	tmin = tymin;

	if (tymax < tmax)
	tmax = tymax;

	if (V.z >= 0)
	{
		tzmin = (bounds[0].z - P.z) / V.z;
		tzmax = (bounds[1].z - P.z) / V.z;
	}
	else
	{
		tzmin = (bounds[1].z - P.z) / V.z;
		tzmax = (bounds[0].z - P.z) / V.z;
	}

	if ((tmin > tzmax) || (tzmin > tmax))
	return false;

	if (tzmin > tmin)
	tmin = tzmin;

	if (tzmax < tmax)
	tmax = tzmax;

	return ((tmin < t1) && (tmax > t0));
}



static const float EPSILON = 1e-8;



Ray CreateCameraRay(float2 uv)
{
	// Transform the camera origin to world space
	float3 origin = mul(_CameraToWorldL, float4(0.0f, 0.0f, 0.0f, 1.0f)).xyz;
	
	// Invert the perspective projection of the view-space position
	float3 direction = mul(_CameraInverseProjectionL, float4(uv, 0.0f, 1.0f)).xyz;
	// Transform the direction from camera to world space and normalize
	direction = mul(_CameraToWorldL, float4(direction, 0.0f)).xyz;
	direction = normalize(direction);

	return MakeRay(origin, direction);
	
}
//Simple Sky Gradient 
float3 SimpleGradient(Ray r) {
	float3 unitDirection = (r.direction);
	float t = 0.5 * (unitDirection.y + 1.0);
	return 1.0 * ((1.0 - t) * float3(0.2,0.2,0.2) + t * float3(0.3, 0.5, 0.80 ));
}


float4 GetSkyColor(Ray ray){
	float4 colour;
	//HDRI
	if(_skyMode == 0){
		half4 skyData = UNITY_SAMPLE_TEXCUBE_LOD(_SkyBox, ray.direction, 0);
		
		//half4 skyData = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,  ray.direction,0);
		// decode cubemap data into actual color
		half3 skyColor = DecodeHDR (skyData, unity_SpecCube0_HDR);

		skyColor = float4(1.0 * skyData.rgb * skyData.a, 1);;
		skyData.rgb = skyColor.rgb;
		colour  = clamp(skyData, 0, 1);
	}
	//Simple Gradient
	else if(_skyMode == 1){
		colour = float4(SimpleGradient(ray),1);
	}
	//SkyColor
	else if(_skyMode == 2){
		colour = skyColor;
	}
	return colour;
}


//random numbers using xorshift and wang hash
uint rand_xorshift(uint rng_state)
{
	// Xorshift algorithm from George Marsaglia's paper
	rng_state ^= (rng_state << 13);
	rng_state ^= (rng_state >> 17);
	rng_state ^= (rng_state << 5);
	return rng_state;
}

uint wang_hash(uint seed)
{
	seed = (seed ^ 61) ^ (seed >> 16);
	seed *= 9;
	seed = seed ^ (seed >> 4);
	seed *= 0x27d4eb2d;
	seed = seed ^ (seed >> 15);
	return seed;
}


float3x3 GetTangentSpace(float3 normal)
{
	// Choose a helper vector for the cross product
	float3 helper = float3(1, 0, 0);
	if (abs(normal.x) > 0.99f)
	helper = float3(0, 0, 1);

	// Generate vectors
	float3 tangent = normalize(cross(normal, helper));
	float3 binormal = normalize(cross(normal, tangent));
	return float3x3(tangent, binormal, normal);
}

//random samples on the hemisphere
float3 HemisphereSample(float u, float v, float3 N)
{
	float phi = v * 2.0 * PI;
	float cosTheta = 1.0 - u;
	float sinTheta = sqrt(1.0 - cosTheta * cosTheta);
	float3 H = float3(cos(phi) * sinTheta, sin(phi) * sinTheta, cosTheta);

	float3 UpVector = abs(N.y) != 1.0 ? float3(0, 1, 0) : float3(1, 0, 0);
	float3 TangentX = normalize(cross(N, UpVector));
	float3 TangentY = cross(N, TangentX);
	
	return TangentX * H.x + TangentY * H.y + N * H.z;
}

float3 SampleHemisphere(float3 normal, float alpha, uint seed)
{

	seed = rand_xorshift(seed);
	float u = seed * (1.0 / 4294967296.0);
	seed = rand_xorshift(seed);
	float v = seed * (1.0 / 4294967296.0);
	// Sample the hemisphere, where alpha determines the kind of the sampling
	float cosTheta = pow(u, 1.0f / (alpha + 1.0f));
	float sinTheta = sqrt(1.0f - cosTheta * cosTheta);
	float phi = 2 * PI * v;
	float3 tangentSpaceDir = float3(cos(phi) * sinTheta, sin(phi) * sinTheta, cosTheta);

	// Transform direction to world space
	return mul(tangentSpaceDir, GetTangentSpace(normal));
}

int seeded;

float3 SampleHemisphereBlueNoise(float3 normal, float alpha, float3 bluenoise)
{
	float u = bluenoise.r;

	float v = bluenoise.g;
	// Sample the hemisphere, where alpha determines the kind of the sampling
	float cosTheta = pow(u, 1.0f / (alpha + 1.0f));
	float sinTheta = sqrt(1.0f - cosTheta * cosTheta);
	float phi = 2 * PI * v;
	float3 tangentSpaceDir = float3(cos(phi) * sinTheta, sin(phi) * sinTheta, cosTheta);



	// Transform direction to world space
	return mul(tangentSpaceDir, GetTangentSpace(normal));
}


float3 CosineSampleHemisphere(float3 bluenoise, float3 normal)
{
	float u1 = bluenoise.r;
	float u2 = bluenoise.g;
	float r = sqrt(bluenoise);
	float theta = 2 * PI * u2;
	
	float x = r * cos(theta);
	float y = r * sin(theta);
	float3 tangentSpaceDir = float3(x, y, sqrt(max(0.0f, 1 - u1)));
	
	return mul(tangentSpaceDir, GetTangentSpace(normal));

}






float roughnessToVoxelConeTracingApertureAngle(float roughness)
{
	roughness = clamp(roughness, 0.0, 1.0);
	//// #if 1
	//return tan(0.0003474660443456835 + (roughness * (1.3331290497744692 - (roughness * 0.5040552688878546)))); // <= used in the 64k
	// #elif 1
	return tan(acos(pow(0.244, 1.0 / (clamp(2.0 / max(1e-4, (roughness * roughness)) - 2.0, 4.0, 1024.0 * 16.0) + 1.0))));
	// #else
	//return clamp(tan((PI * (0.5 * 0.75)) * max(0.0, roughness)), 0.00174533102, 3.14159265359);
	//#endif
}



// bool Refract(float3 v, float3 n, float niOverNt, out float3 refracted) {
	// 	float3 uv = normalize(v);
	// 	float dt = dot(uv, n);
	// 	float discriminant = 1.0 - niOverNt * niOverNt * (1 - dt * dt);
	// 	if (discriminant > 0) {
		// 		refracted = niOverNt * (v - n * dt) - n * sqrt(discriminant);
		// 		return true;
	// 	}
	// 	return false;
// }

// float Schlick(float cosine, float refIdx) {
	// 	float r0 = (1 - refIdx) / (1 + refIdx);
	// 	r0 = r0 * r0;
	// 	return r0 + (1 - r0) * pow((1 - cosine), 5);
// }
// float sdot(float3 x, float3 y, float f = 1.0f)
// {
	// 	return saturate(dot(x, y) * f);
// }

// float energy(float3 color)
// {
	// 	return dot(color, 1.0f / 3.0f);
// }

float SmoothnessToPhongAlpha(float s)
{
	return pow(1000.0f, s * s);
}

float4 clampedColor(float2 inUV, float2 reproject, float blend){

	float3 minPrev = float3(10000, 10000, 10000);
	float3 maxPrev = float3(0, 0, 0);

	float2 size = float2(1/width,1/height);
	float3 s0 = output[inUV+float2(0.75, 0.75)].rgb;
	//tex2Dlod(_MainTex, float4(uv.xy + _MainTex_TexelSize.xy * float2(0.75, 0.75), 0, 0)).rgb;
	minPrev = s0;
	maxPrev = s0;
	s0 = output[inUV+float2(0.75, -0.75)].rgb;
	minPrev = min(minPrev, s0);
	maxPrev = max(maxPrev, s0);
	s0 = output[inUV+float2(-0.75, 0.75)].rgb;

	minPrev = min(minPrev, s0);
	maxPrev = max(maxPrev, s0);
	s0 = output[inUV+float2(-0.75, -0.75)].rgb;

	minPrev = min(minPrev, s0);
	maxPrev = max(maxPrev, s0);

	// float3 sigma = sqrt(max((0.0).xxx, maxPrev  - minPrev));
	// float errorWindow = 0.0;
	// float3 minColorFinal = minPrev - (errorWindow) * sigma;
	// float3 maxColorFinal = maxPrev + (errorWindow) * sigma;
	
	float4 prevGI = output[inUV-reproject];	
	prevGI.rgb = lerp(prevGI.rgb, clamp(prevGI.rgb, minPrev, maxPrev), blend);
	return prevGI;
}

// int3 textureSpaceFromWorlPos(float3 inputCoord, int Width, float shadowMapDistance){

	// 	inputCoord-=( VoxelSpaceOrigin) ;
	// 	inputCoord/= ((shadowMapDistance));


	// 	int3 uvSpace = ((float3)inputCoord + 0.5)*(Width);


	// 	//camera_position


	// 	return uvSpace;

// }



int3  textureSpaceFromWorlPos(float3 inputCoord, int Width, float shadowMapDistance){
	float pixelSize = 1.0/Width;
	inputCoord -= (VoxelSpaceOrigin);
	float multiple = 0.5;
	if(Width > 128) multiple = 1.0;
	inputCoord /=(nodeSize*multiple);

	int3 unclampedHalf = (int3)inputCoord + int3(Width*0.5,Width*0.5,Width*0.5);

	return unclampedHalf;
}



// int3 textureSpaceFromWorlPos(float3 inputCoord){

	// 	inputCoord/= (_nigiri_giAreaSize*2.0);


	// 	int3 uvSpace = ((float3)inputCoord + 0.5)*(256);


	// 	//camera_position


	// 	return uvSpace;

// }



bool ShouldRender(uint2 currentUV, float lin01depth, float3 bluenoise){
	
	bool shouldRenderPixel = true;
	_GridSize*=6;
	if (_gridMode == 3 ||_gridMode == 4 ){
		_GridSize*=2;
		_GridSize /= (lin01depth);
		
	}
	
	uint offset = _currentSample % (_GridSize+(bluenoise.r));   
	uint offsetx = _currentSample %(_GridSize*2+(bluenoise.r));
	uint offsety = _currentSample %(_GridSize*2+(bluenoise.r));

	//bool edges =  ( (input.DTid.x)  > (uint)width-5 || (input.DTid.y) > (uint)height-5)|| ( (input.DTid.x)  < 5 || (input.DTid.y) < 5);
	if(currentUV.x<(uint)width/2 && currentUV.y>(uint)height/2){
		offsety *= -1;
	}
	else if(currentUV.x>(uint)width/2 && currentUV.y>(uint)height/2)
	{
		offsetx *= -1;
		offsety *= -1;
	}
	else if(currentUV.x>(uint)width/2 && currentUV.y<(uint)height/2)
	{
		offsetx *= -1;
	}
	else if(currentUV.x<(uint)width/2 && currentUV.y<(uint)height/2)
	{}
	bool globalTraceGrid;
	bool checkerboard;

	globalTraceGrid = (!(((currentUV.x+offsetx) % (_GridSize)) ) && !(((currentUV.y+offsety)% (_GridSize)) ));
	checkerboard = !(((currentUV.x+offsetx) % (_GridSize*2)) ) || !(((currentUV.y+offsety) % (_GridSize*2)) );
	//checkerboard = !( (currentUV.x+offsetx) % (_GridSize*2) ) && ( (currentUV.y+offsety) % (_GridSize*2) );

	if(_gridMode == 0){
		shouldRenderPixel = !((currentUV.x+offset) % 2 ) || !((currentUV.y+offset) % 2);
		shouldRenderPixel = true;
	}


	else if(_gridMode == 1){

		shouldRenderPixel = !((currentUV.x+offset) % 6) || !((currentUV.y+offset) % 6);
	}
	else if (_gridMode == 2){

		
		shouldRenderPixel =  checkerboard || globalTraceGrid;

	}
	else if (_gridMode == 3){
		// globalTraceGrid = _GridPixelRendering?((input.DTid.x+offsetx) % (_GridSize) ==0 && (input.DTid.y+offsety)%(_GridSize) ==0):false;
		/// checkerboard = (input.DTid.x+offsetx) % (_GridSize*2) ==0 || (input.DTid.y+offsety) % (_GridSize*2) ==0;
		shouldRenderPixel =  checkerboard;// || globalTraceGrid;
		
	}
	else if (_gridMode == 4){
		checkerboard = ((currentUV.x+offsetx*2) % (_GridSize*2) ^ 0) && ((currentUV.y+offsety) % (_GridSize*2) ^ 0);

		// globalTraceGrid = _GridPixelRendering?((input.DTid.x+offsetx) % (_GridSize) ==0 && (input.DTid.y+offsety)%(_GridSize) ==0):false;
		/// checkerboard = (input.DTid.x+offsetx) % (_GridSize*2) ==0 || (input.DTid.y+offsety) % (_GridSize*2) ==0;
		shouldRenderPixel =  checkerboard && globalTraceGrid;
		
	}
	//if(lin01depth /_ScreenParams.w <  0.05)shouldRenderPixel = false;
	return shouldRenderPixel;

}

/////////////////BicubicSampler
void Bicubic2DCatmullRom(in float2 UV, in float2 Size, in float2 InvSize, out float2 Sample[3], out float2 Weight[3])
{
	UV *= Size;

	float2 tc = floor(UV - 0.5) + 0.5;
	float2 f = UV - tc;
	float2 f2 = f * f;
	float2 f3 = f2 * f;

	float2 w0 = f2 - 0.5 * (f3 + f);
	float2 w1 = 1.5 * f3 - 2.5 * f2 + 1;
	float2 w3 = 0.5 * (f3 - f2);
	float2 w2 = 1 - w0 - w1 - w3;

	Weight[0] = w0;
	Weight[1] = w1 + w2;
	Weight[2] = w3;

	Sample[0] = tc - 1;
	Sample[1] = tc + w2 / Weight[1];
	Sample[2] = tc + 2;

	Sample[0] *= InvSize;
	Sample[1] *= InvSize;
	Sample[2] *= InvSize;
}


#define BICUBIC_CATMULL_ROM_SAMPLES 5

struct FCatmullRomSamples
{
	// Constant number of samples (BICUBIC_CATMULL_ROM_SAMPLES)
	uint Count;

	// Constant sign of the UV direction from master UV sampling location.
	int2 UVDir[BICUBIC_CATMULL_ROM_SAMPLES];

	// Bilinear sampling UV coordinates of the samples
	float2 UV[BICUBIC_CATMULL_ROM_SAMPLES];

	// Weights of the samples
	float Weight[BICUBIC_CATMULL_ROM_SAMPLES];

	// Final multiplier (it is faster to multiply 3 RGB values than reweights the 5 weights)
	float FinalMultiplier;
};

FCatmullRomSamples GetBicubic2DCatmullRomSamples(float2 UV, float2 Size, in float2 InvSize)
{
	FCatmullRomSamples Samples;
	Samples.Count = BICUBIC_CATMULL_ROM_SAMPLES;

	float2 Weight[3];
	float2 Sample[3];
	Bicubic2DCatmullRom(UV, Size, InvSize, Sample, Weight);

	// Optimized by removing corner samples
	Samples.UV[0] = float2(Sample[1].x, Sample[0].y);
	Samples.UV[1] = float2(Sample[0].x, Sample[1].y);
	Samples.UV[2] = float2(Sample[1].x, Sample[1].y);
	Samples.UV[3] = float2(Sample[2].x, Sample[1].y);
	Samples.UV[4] = float2(Sample[1].x, Sample[2].y);

	Samples.Weight[0] = Weight[1].x * Weight[0].y;
	Samples.Weight[1] = Weight[0].x * Weight[1].y;
	Samples.Weight[2] = Weight[1].x * Weight[1].y;
	Samples.Weight[3] = Weight[2].x * Weight[1].y;
	Samples.Weight[4] = Weight[1].x * Weight[2].y;

	Samples.UVDir[0] = int2(0, -1);
	Samples.UVDir[1] = int2(-1, 0);
	Samples.UVDir[2] = int2(0, 0);
	Samples.UVDir[3] = int2(1, 0);
	Samples.UVDir[4] = int2(0, 1);

	// Reweight after removing the corners
	float CornerWeights;
	CornerWeights = Samples.Weight[0];
	CornerWeights += Samples.Weight[1];
	CornerWeights += Samples.Weight[2];
	CornerWeights += Samples.Weight[3];
	CornerWeights += Samples.Weight[4];
	Samples.FinalMultiplier = 1 / CornerWeights;

	return Samples;
}

half4 Texture2DSampleBicubic(Texture2D Tex, SamplerState Sampler, half2 UV, half2 Size, in half2 InvSize)
{
	FCatmullRomSamples Samples = GetBicubic2DCatmullRomSamples(UV, Size, InvSize);

	half4 OutColor = 0;
	for (uint i = 0; i < Samples.Count; i++)
	{
		OutColor += Tex.SampleLevel(Sampler, Samples.UV[i], 0) * Samples.Weight[i];
	}
	OutColor *= Samples.FinalMultiplier;

	return OutColor;
}


float4 pow2(float4 x)
{
	return x * x;
}
inline half Luma4(half3 Color)
{
	return (Color.g * 2) + (Color.r + Color.b);
}

inline half HdrWeight4(half3 Color, half Exposure)
{
	return rcp(Luma4(Color) * Exposure + 4);
}


inline void ResolverAABB(Texture2D currColor, half Sharpness, half ExposureScale, half AABBScale, half2 uv, half2 TexelSize, inout half Variance, inout half4 MinColor, inout half4 MaxColor, inout half4 FilterColor)
{
	const int2 SampleOffset[9] = {int2(-1.0, -1.0), int2(0.0, -1.0), int2(1.0, -1.0), int2(-1.0, 0.0), int2(0.0, 0.0), int2(1.0, 0.0), int2(-1.0, 1.0), int2(0.0, 1.0), int2(1.0, 1.0)};
	half4 SampleColors[9];
	for(uint i = 0; i < 9; i++) {
		// #if AA_BicubicFilter
		// half4 BicubicSize = half4(TexelSize, 1.0 / TexelSize);
		// SampleColors[i] = Texture2DSampleBicubic(currColor,_LinearClamp , uv + ( SampleOffset[i] / TexelSize), BicubicSize.xy, BicubicSize.zw);
		// #else
		int2 offset = SampleOffset[i]*0.75;
		
		SampleColors[i] = currColor.SampleLevel(_LinearClamp, uv + ( offset / TexelSize),0 );
		//  #endif
	}

	// #if AA_Filter
	half SampleWeights[9];
	for(uint j = 0; j < 9; j++) {
		SampleWeights[j] = HdrWeight4(SampleColors[j].rgb, ExposureScale);
	}

	half TotalWeight = 0;
	for(uint k = 0; k < 9; k++) {
		TotalWeight += SampleWeights[k];
	}  
	SampleColors[4] = (SampleColors[0] * SampleWeights[0] + SampleColors[1] * SampleWeights[1] + SampleColors[2] * SampleWeights[2] +  SampleColors[3] * SampleWeights[3] + SampleColors[4] * SampleWeights[4] + SampleColors[5] * SampleWeights[5] +  SampleColors[6] * SampleWeights[6] + SampleColors[7] * SampleWeights[7] + SampleColors[8] * SampleWeights[8]) / TotalWeight;
	// #endif

	half4 m1 = 0.0; half4 m2 = 0.0;
	for(uint x = 0; x < 9; x++) {
		m1 += SampleColors[x];
		m2 += SampleColors[x] * SampleColors[x];
	}

	half4 mean = m1 / 9.0;
	half4 stddev = sqrt( (m2 / 9.0) - pow2(mean) );
	
	MinColor = mean - AABBScale * stddev;
	MaxColor = mean + AABBScale * stddev;

	FilterColor = SampleColors[4];
	MinColor = min(MinColor, FilterColor);
	MaxColor = max(MaxColor, FilterColor);

	half4 TotalVariance = 0;
	for(uint z = 0; z < 9; z++) {
		TotalVariance += pow2( Luminance(SampleColors[z]) - Luminance(mean) );
	}
	Variance = saturate( (TotalVariance / 9) * 256 );
	Variance *= FilterColor.a;
}
float2 samplerUVGlobal;
void GenerateUV(Texture2D intexture, uint2 inputIDX, out float2 samplerUV ){
	// Get the dimensions of the RenderTextures for uv ratio calcs        

	uint2 textureSize;
	intexture.GetDimensions(textureSize.x, textureSize.y);
	float2 samplePos = float2(inputIDX.x+0.5, inputIDX.y+0.5);
	samplerUV = saturate(((float2)samplePos) / float2(textureSize));
	samplerUVGlobal = samplerUV;
}

float GetDepthTexture(float2 uv){
	return (_CameraDepthTexture.SampleLevel(_LinearClamp,uv,0)).x;

}
void GenerateVectors(inout float2 uv, out float3 outworldpos, out float3 outdirection, out float depth, out float lineyeDepth){

	float2 uvin = uv;
	depth = DecodeFloatRG(_CameraDepthTexture.SampleLevel(_LinearClamp,uvin,0)).r;
	lineyeDepth = LinearEyeDepth(depth);


	



	//Eye Calcs--------------------------------------------------
	int isLeftEye = 1;
	float4x4 iproj, eyeToWorld;
	if (stereoRender)
	{
		if (uvin.x < .5) // Left Eye
		{
			uvin.x = saturate(uvin.x * 2); // 0..1 for left side of buffer
			iproj = _CameraInverseProjectionL;
			eyeToWorld = _CameraToWorldL;
		}
		else // Right Eye
		{
			uvin.x = saturate((uvin.x - 0.5) * 2); // 0..1 for right side of buffer
			iproj = _CameraInverseProjectionR;
			eyeToWorld = _CameraToWorldR;
			isLeftEye = 0;
		}
	}
	else
	{
		iproj = _CameraInverseProjectionL;
		eyeToWorld = _CameraToWorldL;
	}

	float2 uvClip = uvin * 2.0 - 1.0;

	float3 direction = mul(iproj, float4(uvClip,lineyeDepth, 1.0f)).xyz;
	//float3 viewVector = normalize(direction);
	
	direction = mul(eyeToWorld, direction).xyz;
	//direction = (direction);

	// Transform the camera origin to world space
	//float3 origin = mul(eyeToWorld,float4(uvClip,0, 1.0f)).xyz;
	float3 origin = mul(eyeToWorld,float4(0,0,0, 1.0f)).xyz;

	camera_position = float4(origin.xyz,1);
	outworldpos = camera_position + lineyeDepth * direction;
	outdirection = direction;
}

float4x4 PrevViewProjectionMatrix;
float4x4 ViewProjectionMatrix;

half2 CalculateMotion(float rawDepth, float2 inUV)
{
	float depth = rawDepth;
	//Linear01Depth(rawDepth);
	float3 direction = mul(_CameraInverseProjectionL, float4(inUV*2.0-1.0,depth, 1.0f)).xyz;
	float3 viewVector = direction;
	float3 ray = viewVector;
	//GetViewRay(inUV);
	float3 vPos = ray * depth;
	float4 worldPos = mul(_CameraToWorldL, float4(vPos, 1.0));

	float4 prevClipPos = mul(PrevViewProjectionMatrix, float4(vPos, 1.0));
	float4 curClipPos = mul(ViewProjectionMatrix, float4(vPos, 1.0));

	float2 prevHPos = prevClipPos.xy / prevClipPos.w;
	float2 curHPos = curClipPos.xy / curClipPos.w;

	// V is the viewport position at this pixel in the range 0 to 1.
	float2 vPosPrev = (prevHPos.xy + 1.0f) / 2.0f;
	float2 vPosCur = (curHPos.xy + 1.0f) / 2.0f;
	return vPosCur - vPosPrev;
}

half2 CalculateMotion(float3 worldPos)
{

	float4 prevClipPos = mul(PrevViewProjectionMatrix, float4(worldPos, 1.0));
	float4 curClipPos = mul(ViewProjectionMatrix, float4(worldPos, 1.0));

	float2 prevHPos = prevClipPos.xy / prevClipPos.w;
	float2 curHPos = curClipPos.xy / curClipPos.w;

	// V is the viewport position at this pixel in the range 0 to 1.
	float2 vPosPrev = (prevHPos.xy + 1.0f) / 2.0f;
	float2 vPosCur = (curHPos.xy + 1.0f) / 2.0f;
	return vPosCur - vPosPrev;
}



float4 colorFromFace(float face, float3 coord, float lod){

	float4 col = 0;
	if(face == 0)
	col = _ShadowTexture1.SampleLevel(_LinearClamp,coord, lod);
	else if(face == 1)
	col = _ShadowTexture2.SampleLevel(_LinearClamp,coord, lod);
	else if(face == 2)
	col = _ShadowTexture3.SampleLevel(_LinearClamp,coord, lod);
	else if(face == 3)
	col = _ShadowTexture4.SampleLevel(_LinearClamp,coord, lod);
	else if(face == 4)
	col = _ShadowTexture5.SampleLevel(_LinearClamp,coord, lod);
	else if(face == 5)
	col = _ShadowTexture6.SampleLevel(_LinearClamp,coord, lod);
	return col;
}

float4 AnistropicSample(float3 coord, float3 weight, float3 face, float lod)
{

	if(aniso == 1){
		// anisotropic volumes level
		float anisoLevel = max(lod - 1.0f, 0.0f);
		// directional sample
		float4 anisoSample = weight.x *colorFromFace(face.x, coord, anisoLevel)
		+ weight.y * colorFromFace(face.y, coord, anisoLevel)
		+ weight.z * colorFromFace(face.z, coord, anisoLevel);
		// linearly interpolate on base level
		if(lod < 1.0f)
		{
			float4 baseColor = _ShadowTexture.SampleLevel(_LinearClamp,coord, 0);
			anisoSample = lerp(baseColor, anisoSample, clamp(lod, 0.0f, 1.0f));
		}

		return anisoSample;           
	}    
	else{
		return _ShadowTexture.SampleLevel(_LinearClamp,coord, lod);

	}     
}

float3 DecodeNormal(float3 normal)
{
	return normal * 2.0f - float3(1.0f, 1.0f, 1.0f);
}




