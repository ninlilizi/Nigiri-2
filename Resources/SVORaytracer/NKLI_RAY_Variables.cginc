//Textures
Texture2D<float4> output;

RWTexture2D<float4> _ReflectionTexture;
RWTexture2D<float4> _GiTexture;
Texture3D<float4> _ShadowTexture;
int _ShadowTextureWidth;
int _ShadowTextureFarWidth;

float _shadowDistanceNear;
float _shadowDistanceFar;
Texture3D<float4> _ShadowTextureFar;


Texture3D<float4>  _ShadowTexture1;
Texture3D<float4>  _ShadowTexture2;
Texture3D<float4>  _ShadowTexture3;
Texture3D<float4>  _ShadowTexture4;
Texture3D<float4>  _ShadowTexture5;
Texture3D<float4>  _ShadowTexture6;
int aniso;

Texture2D<float4> _CameraDepthTexture;
SamplerState sampler_CameraDepthTexture;
Texture2D<float4> _Lighting;
Texture2D<float4> _CameraGBufferTexture0;
Texture2D<float4> _CameraGBufferTexture1;
Texture2D<float4> _CameraGBufferTexture2;
Texture2D<float4> _CameraGBufferTexture3;
Texture2D<float4> _CameraDepthNormalsTexture;

// SamplerState _LinearClamp;
// SamplerState _PointClamp;
Texture2D<float4> _BentNormalWorld;
Texture2D<float4> NoiseTexture;

TextureCube<float4> _SkyBox;
SamplerState sampler_SkyBox;


int _subsamplingRatio;
int VoxelBentNormal;
//Mode Switches
uniform int stereoRender;
uniform int _isPurePathtracer;
uniform int _isPathtracer;
uniform int _AgressiveTemporalTrace;
//Fix Stereo View Matrix/

float4x4 _CameraToWorldL;
float4x4 _CameraToWorldR;
float4x4 _CameraInverseProjectionL;
float4x4 _CameraInverseProjectionR;

//Trace Properties

uniform float maximumIterations;
uniform int _maximumBounces;
uniform float _coneAngle;
uniform float _coneWidth;
uniform float _coneLength;


uniform float rayStepReflection;
uniform float rayOffsetReflection;
uniform float rayStepGI;
uniform float rayOffsetGI;
uniform float rayOffsetShadows;


uniform float maximumIterationsReflection;
uniform int DoReflections;
uniform float BalanceGain;
uniform float skyReflectionIntensity;


uniform float maximumCones;

uniform float GIGain;
uniform float NearLightGain;
uniform float OcclusionStrength;

uniform int sphericalSunlight;
uniform half4 sunColor;
uniform half4 skyColor;
uniform int _skyMode;
uniform float _skyInjection;
uniform float _shadowFalloff;
uniform float _overallShadowStrength;
uniform float3 sunLight;

uniform float sunLightInjection;

uniform int StochasticSampling;
uniform float stochasticSamplingScale;
uniform float indirectLightingStrength;

float3 VoxelSpaceOriginDelta;
float3 VoxelSpaceOrigin;
float3 VoxelSpaceOriginFar;

//Debug 
//uniform int _VisualizationMode;
uniform int _visualiseGI;
uniform int _visualizeReflections;
uniform int _visualizeVoxels;
uniform int _visualizeWpos;
uniform int _visualizeDepth;
uniform int _visualizeVoxelNormals;
uniform int _visualizeVoxelAlpha;
uniform int _visualizeShadows;
uniform int _visualizeCachedShadows;
uniform int _traceShadows;
uniform int _visualiseRayBudget;
uniform int _rayBudgetRatio;

uniform float _visualizePositionOffset;

int _VoxelLevelToViz;

//Optimizations
uniform int depthStopOptimization;
uniform int depthStopOptimizationReflection;

//VR Optimizations
int RenderOneEye;

//camera data
float4x4 worldspace_frustum_corners;
float4 screen_size;
float4 camera_position;
float4 camera_normal;

//This is UV coords
float2 _Pixel;
int2 _PixelOut;

float2 _InputPixel;
float _Seed;
int start_seed;



uniform float skyVisibility;

//voxelInfo
float nodeSize;
float nodeResolution;
float nodeDiameter;

//Sample all Mips in traversal
int _sampleMip;

//Should sample Alpha or use input sampleCount
int sampleTextureAlpha;
float _currentSample;

//Sizes for UV Calcs
float width, height;
float width2, height2;


float4 blueNoise;

//CONE VARIABLES FOR RAYTRACER
int amountOfCones;

//BlueNoise
float2 _NoiseCoord;
int _BlueNoiseWidth;
Texture2D<float4> _BlueNoise;

//Optimization

uniform int _gridMode;
uniform int _skipPixelRendering;
uniform int _GridPixelRendering;
uniform int _GridSize;
Texture2D<float4> _RayMask;


