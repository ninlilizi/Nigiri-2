//  Copyright(c) 2016, Michal Skalsky
//  Reworked in 2018 by Ninlilizi and ddutchie for SPS VR

//  All rights reserved.
//
//  Redistribution and use in source and binary forms, with or without modification,
//  are permitted provided that the following conditions are met:
//
//  1. Redistributions of source code must retain the above copyright notice,
//     this list of conditions and the following disclaimer.
//
//  2. Redistributions in binary form must reproduce the above copyright notice,
//     this list of conditions and the following disclaimer in the documentation
//     and/or other materials provided with the distribution.
//
//  3. Neither the name of the copyright holder nor the names of its contributors
//     may be used to endorse or promote products derived from this software without
//     specific prior written permission.
//
//  THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY
//  EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES
//  OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED.IN NO EVENT
//  SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
//  SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT
//  OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION)
//  HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR
//  TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE,
//  EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.




using System;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine.Rendering;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using NKLI.Nigiri;
using NKLI.Nigiri.SYS;

[ExecuteInEditMode]
[RequireComponent(typeof(Light))]
public class Nigiri_VolumetricLight : MonoBehaviour
{
    public event Action<NKLI_Nigiri_Volumetrics, Nigiri_VolumetricLight, CommandBuffer, Matrix4x4> CustomRenderEvent;

    private Light _light;
    private Material _material;
    private CommandBuffer _commandBuffer;
    private CommandBuffer _cascadeShadowCommandBuffer;

    public enum rayMarchQuality
    {
        globalSetting, low, medium, high, ultra, overkill
    }
    [Serializable]
    public enum rayMarchQualityMain
    {
        low, medium, high, ultra, overkill
    }
    rayMarchQualityMain nigiriQuality;
    public rayMarchQuality quality = rayMarchQuality.globalSetting;
    rayMarchQuality thisQuality;

    [HideInInspector]
    [Range(1, 64)]
    public int SampleCount = 8;
    [Header("Scattering Settings")]
    public bool globalScattering = true;

    [Range(0.0f, 1.0f)]
    public float ScatteringCoef = 0.1f;
    [Range(0.0f, 0.1f)]
    public float ExtinctionCoef = 0.01f;
    [Range(0.0f, 1.0f)]
    public float SkyboxExtinctionCoef = 0.33f;
    [Range(0.0f, 0.999f)]
    public float MieG = 0.1f;
    public bool HeightFog = false;
    [Range(0, 0.5f)]
    public float HeightScale = 0.10f;
    public float GroundLevel = 0;

    [Header("Noise Settings")]
    public bool globalNoise = true;
    public bool Noise = false;
    public float NoiseScale = 0.015f;
    public float NoiseIntensity = 1.0f;
    public float NoiseIntensityOffset = 0.3f;
    public Vector2 NoiseVelocity = new Vector2(3.0f, 3.0f);

    [Tooltip("")]
    public float MaxRayLength = 400.0f;

    public Light Light { get { return _light; } }
    public Material VolumetricMaterial { get { return _material; } }

    private Vector4[] _frustumCorners = new Vector4[4];

    private bool _reversedZ = false;

    NKLI.Nigiri.Volumetrics_Settings settingsRef;

    // Required to link shader refs for auto-inclusion in standalone
    [SerializeField]
    private Shader Shader_VolumeLight_VolumetricLight;

#if UNITY_2020_1_OR_NEWER
    internal static class XRUtil
    {
        public static bool isPresent()
        {
            var xrDisplaySubsystems = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();
            SubsystemManager.GetInstances<UnityEngine.XR.XRDisplaySubsystem>(xrDisplaySubsystems);
            foreach (var xrDisplay in xrDisplaySubsystems)
            {
                if (xrDisplay.running)
                {
                    return true;
                }
            }
            return false;
        }
    }
#endif

    private void SwitchQuality()
    {
        switch (quality)
        {
            case rayMarchQuality.globalSetting:
                nigiriQuality = settingsRef.globalQuality;
                SampleCount = settingsRef.globalRaymarchSamples;
                //Debug.Log(SampleCount);
                break;
            case rayMarchQuality.low:
                SampleCount = 4;
                break;
            case rayMarchQuality.medium:
                SampleCount = 8;

                break;
            case rayMarchQuality.high:
                SampleCount = 16;

                break;
            case rayMarchQuality.ultra:
                SampleCount = 32;

                break;
            case rayMarchQuality.overkill:
                SampleCount = 64;

                break;
            default:
                break;
        }
        thisQuality = quality;
    }
    void SetParamaters()
    {
        if (globalNoise)
        {
            Noise = settingsRef.Noise;
            NoiseScale = settingsRef.NoiseScale;
            NoiseIntensity = settingsRef.NoiseIntensity;
            NoiseIntensityOffset = settingsRef.NoiseIntensityOffset;
            NoiseVelocity = settingsRef.NoiseVelocity;
        }

        if (globalScattering)
        {

            ScatteringCoef = settingsRef.ScatteringCoef;

            ExtinctionCoef = settingsRef.ExtinctionCoef;

            SkyboxExtinctionCoef = settingsRef.SkyboxExtinctionCoef;

            MieG = settingsRef.MieG;
            HeightFog = settingsRef.HeightFog;

            HeightScale = settingsRef.HeightScale;
            GroundLevel = settingsRef.GroundLevel;

        }


    }


    /// <summary>
    /// Starts the lazyEnable function
    /// </summary>
    void OnEnable()
    {
        settingsRef = NKLI_Nigiri_Volumetrics.Handle_Settings;

        /*#if UNITY_5_5_OR_NEWER
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D12 ||
                    SystemInfo.graphicsDeviceType == GraphicsDeviceType.Metal || SystemInfo.graphicsDeviceType == GraphicsDeviceType.PlayStation4 ||
                    SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan || SystemInfo.graphicsDeviceType == GraphicsDeviceType.XboxOne)
                {
                    _reversedZ = true;
                }
        #endif*/

        _reversedZ = true;

        _commandBuffer = new CommandBuffer();
        _commandBuffer.name = "[Nigiri] <Volumetric> Light Command Buffer";

        _cascadeShadowCommandBuffer = new CommandBuffer();
        _cascadeShadowCommandBuffer.name = "[Nigiri] <Volumetric> Dir Light Command Buffer";
        _cascadeShadowCommandBuffer.SetGlobalTexture("_CascadeShadowMapTexture", new UnityEngine.Rendering.RenderTargetIdentifier(UnityEngine.Rendering.BuiltinRenderTextureType.CurrentActive));
        _light = GetComponent<Light>();
        if (_light != null)
        {
            _light.RemoveAllCommandBuffers();
            if (_light.type == LightType.Directional)
            {
                _light.AddCommandBuffer(LightEvent.BeforeScreenspaceMask, _commandBuffer);
                _light.AddCommandBuffer(LightEvent.AfterShadowMap, _cascadeShadowCommandBuffer);
            }
            else
                _light.AddCommandBuffer(LightEvent.AfterShadowMap, _commandBuffer);

        }
        Shader_VolumeLight_VolumetricLight = Shader.Find("Nigiri_VolumeLight_VolumetricLight");
        if (Shader_VolumeLight_VolumetricLight is null)
            throw new Exception("Critical Error: \"Sandbox/VolumetricLight\" shader is missing. Make sure it is included in \"Always Included Shaders\" in ProjectSettings/Graphics.");
        _material = new Material(Shader_VolumeLight_VolumetricLight);


        NKLI_Nigiri_Volumetrics.PreRenderEvent += Nigiri_PreRenderEvent;
    }


    void OnDisable()
    {
        NKLI_Nigiri_Volumetrics.PreRenderEvent -= Nigiri_PreRenderEvent;
        GetComponent<Light>().RemoveAllCommandBuffers();
    }


    private void Nigiri_PreRenderEvent(NKLI_Nigiri_Volumetrics renderer, Volumetrics_Settings renderer_settings, Matrix4x4 viewProj)
    {
        if (_material is null) _material = new Material(Shader_VolumeLight_VolumetricLight);
        if (settingsRef is null) settingsRef = renderer_settings;
        if (thisQuality != quality) SwitchQuality();
        if (settingsRef != null && nigiriQuality != settingsRef.globalQuality && quality == rayMarchQuality.globalSetting) SwitchQuality();
        SetParamaters();
        // light was destroyed without de-registering, de-register now
        if (_light is null || _light.gameObject is null)
        {
            NKLI_Nigiri_Volumetrics.PreRenderEvent -= Nigiri_PreRenderEvent;
            return;

        }
        UpdateCamera(Camera.current, _material);
        //UpdatePosition();

        if (!_light.gameObject.activeInHierarchy || _light.enabled == false)
            return;

        _material.SetVector("_CameraForward", Camera.current.transform.forward);

        _material.SetInt("_SampleCount", SampleCount);
        _material.SetVector("_NoiseVelocity", new Vector4(NoiseVelocity.x, NoiseVelocity.y) * NoiseScale);
        _material.SetVector("_NoiseData", new Vector4(NoiseScale, NoiseIntensity, NoiseIntensityOffset));
        _material.SetVector("_MieG", new Vector4(1 - (MieG * MieG), 1 + (MieG * MieG), 2 * MieG, 1.0f / (4.0f * Mathf.PI)));
        _material.SetVector("_VolumetricLight", new Vector4(ScatteringCoef, ExtinctionCoef, _light.range, 1.0f - SkyboxExtinctionCoef));

        _material.SetTexture("_CameraDepthTexture", renderer.GetVolumeLightDepthBuffer());


        //if (renderer.Resolution == Nigiri.VolumtericResolution.Full)
        {
            //_material.SetFloat("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
            //_material.DisableKeyword("MANUAL_ZTEST");
        }
        //else
        {
            _material.SetFloat("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            // down-sampled light buffer can't use native zbuffer for ztest, try to perform ztest in pixel shader to avoid ray marching for occluded geometry 
            //_material.EnableKeyword("MANUAL_ZTEST");
        }

        if (HeightFog)
        {
            _material.EnableKeyword("HEIGHT_FOG");

            _material.SetVector("_HeightFog", new Vector4(GroundLevel, HeightScale));
        }
        else
        {
            _material.DisableKeyword("HEIGHT_FOG");
        }

        if (_light.type == LightType.Point)
        {
            SetupPointLight(renderer, viewProj);
        }
        else if (_light.type == LightType.Spot)
        {
            SetupSpotLight(renderer, viewProj);
        }
        else if (_light.type == LightType.Directional)
        {
            SetupDirectionalLight(renderer, viewProj);
        }
    }

    private void SetupPointLight(NKLI_Nigiri_Volumetrics renderer, Matrix4x4 viewProj)
    {
        _commandBuffer.Clear();

        int pass = 0;
        if (!IsCameraInPointLightBounds())
            pass = 2;

        _material.SetPass(pass);

        Mesh mesh = NKLI_Nigiri_Volumetrics.GetPointLightMesh();

        float scale = _light.range * 2.0f;
        Matrix4x4 world = Matrix4x4.TRS(_light.transform.position, _light.transform.rotation, new Vector3(scale, scale, scale));

        _material.SetMatrix("_WorldViewProj", viewProj * world);
        _material.SetMatrix("_WorldView", Camera.current.worldToCameraMatrix * world);

        if (Noise)
            _material.EnableKeyword("NOISE");
        else
            _material.DisableKeyword("NOISE");

        _material.SetVector("_LightPos", new Vector4(_light.transform.position.x, _light.transform.position.y, _light.transform.position.z, 1.0f / (_light.range * _light.range)));
        _material.SetColor("_LightColor", _light.color * _light.intensity);

        if (_light.cookie is null)
        {
            _material.EnableKeyword("POINT");
            _material.DisableKeyword("POINT_COOKIE");
        }
        else
        {
            Matrix4x4 view = Matrix4x4.TRS(_light.transform.position, _light.transform.rotation, Vector3.one).inverse;
            _material.SetMatrix("_MyLightMatrix0", view);

            _material.EnableKeyword("POINT_COOKIE");
            _material.DisableKeyword("POINT");

            _material.SetTexture("_LightTexture0", _light.cookie);
        }

        bool forceShadowsOff = false;
        if ((_light.transform.position - Camera.current.transform.position).magnitude >= QualitySettings.shadowDistance)
            forceShadowsOff = true;

        if (_light.shadows != LightShadows.None && forceShadowsOff == false)
        {
            _material.EnableKeyword("SHADOWS_CUBE");
            _commandBuffer.SetGlobalTexture("_ShadowMapTexture", BuiltinRenderTextureType.CurrentActive);
            _commandBuffer.SetRenderTarget(renderer.GetVolumeLightBuffer());

            // _commandBuffer.DrawMesh(mesh, world, _material, 0, pass);

            //renderer.GlobalCommandBuffer.SetGlobalTexture("_ShadowMapTexture", BuiltinRenderTextureType.CurrentActive);
            //renderer.GlobalCommandBuffer.SetRenderTarget(renderer.GetVolumeLightBuffer());

            renderer.GlobalCommandBuffer.DrawMesh(mesh, world, _material, 0, pass);

            if (CustomRenderEvent != null)
                CustomRenderEvent(renderer, this, renderer.GlobalCommandBuffer, viewProj);
        }
        else
        {
            _material.DisableKeyword("SHADOWS_CUBE");
            renderer.GlobalCommandBuffer.DrawMesh(mesh, world, _material, 0, pass);

            if (CustomRenderEvent != null)
                CustomRenderEvent(renderer, this, _commandBuffer, viewProj);
        }
    }

    private void SetupSpotLight(NKLI_Nigiri_Volumetrics renderer, Matrix4x4 viewProj)
    {
        _commandBuffer.Clear();

        int pass = 1;
        if (!IsCameraInSpotLightBounds())
        {
            pass = 3;
        }

        Mesh mesh = NKLI_Nigiri_Volumetrics.GetSpotLightMesh();

        float scale = _light.range;
        float angleScale = Mathf.Tan((_light.spotAngle + 1) * 0.5f * Mathf.Deg2Rad) * _light.range;

        Matrix4x4 world = Matrix4x4.TRS(transform.position, transform.rotation, new Vector3(angleScale, angleScale, scale));

        Matrix4x4 view = Matrix4x4.TRS(_light.transform.position, _light.transform.rotation, Vector3.one).inverse;

        Matrix4x4 clip = Matrix4x4.TRS(new Vector3(0.5f, 0.5f, 0.0f), Quaternion.identity, new Vector3(-0.5f, -0.5f, 1.0f));
        Matrix4x4 proj = Matrix4x4.Perspective(_light.spotAngle, 1, 0, 1);

        _material.SetMatrix("_MyLightMatrix0", clip * proj * view);

        _material.SetMatrix("_WorldViewProj", viewProj * world);

        _material.SetVector("_LightPos", new Vector4(_light.transform.position.x, _light.transform.position.y, _light.transform.position.z, 1.0f / (_light.range * _light.range)));
        _material.SetVector("_LightColor", _light.color * _light.intensity);


        Vector3 apex = transform.position;
        Vector3 axis = transform.forward;
        // plane equation ax + by + cz + d = 0; pre-compute d here to lighten the shader
        Vector3 center = apex + axis * _light.range;
        float d = -Vector3.Dot(center, axis);

        // update material
        _material.SetFloat("_PlaneD", d);
        _material.SetFloat("_CosAngle", Mathf.Cos((_light.spotAngle + 1) * 0.5f * Mathf.Deg2Rad));

        _material.SetVector("_ConeApex", new Vector4(apex.x, apex.y, apex.z));
        _material.SetVector("_ConeAxis", new Vector4(axis.x, axis.y, axis.z));

        _material.EnableKeyword("SPOT");

        if (Noise)
            _material.EnableKeyword("NOISE");
        else
            _material.DisableKeyword("NOISE");

        if (_light.cookie is null)
        {
            _material.SetTexture("_LightTexture0", NKLI_Nigiri_Volumetrics.GetDefaultSpotCookie());
        }
        else
        {
            _material.SetTexture("_LightTexture0", _light.cookie);
        }

        bool forceShadowsOff = false;
        if ((_light.transform.position - Camera.current.transform.position).magnitude >= QualitySettings.shadowDistance)
            forceShadowsOff = true;

        if (_light.shadows != LightShadows.None && forceShadowsOff == false)
        {
            clip = Matrix4x4.TRS(new Vector3(0.5f, 0.5f, 0.5f), Quaternion.identity, new Vector3(0.5f, 0.5f, 0.5f));

            if (_reversedZ)
                proj = Matrix4x4.Perspective(_light.spotAngle, 1, _light.range, _light.shadowNearPlane);
            else
                proj = Matrix4x4.Perspective(_light.spotAngle, 1, _light.shadowNearPlane, _light.range);

            Matrix4x4 m = clip * proj;
            m[0, 2] *= -1;
            m[1, 2] *= -1;
            m[2, 2] *= -1;
            m[3, 2] *= -1;

            //view = _light.transform.worldToLocalMatrix;
            _material.SetMatrix("_MyWorld2Shadow", m * view);
            _material.SetMatrix("_WorldView", m * view);

            _material.EnableKeyword("SHADOWS_DEPTH");
            _commandBuffer.SetGlobalTexture("_ShadowMapTexture", BuiltinRenderTextureType.CurrentActive);
            _commandBuffer.SetRenderTarget(renderer.GetVolumeLightBuffer());

            renderer.GlobalCommandBuffer.DrawMesh(mesh, world, _material, 0, pass);

            if (CustomRenderEvent != null)
                CustomRenderEvent(renderer, this, _commandBuffer, viewProj);
        }
        else
        {
            _material.DisableKeyword("SHADOWS_DEPTH");
            renderer.GlobalCommandBuffer.DrawMesh(mesh, world, _material, 0, pass);

            if (CustomRenderEvent != null)
                CustomRenderEvent(renderer, this, renderer.GlobalCommandBuffer, viewProj);
        }
    }



    private void SetupDirectionalLight(NKLI_Nigiri_Volumetrics renderer, Matrix4x4 viewProj)
    {
        _commandBuffer.Clear();

        int pass = 4;

        _material.SetPass(pass);

        if (Noise)
            _material.EnableKeyword("NOISE");
        else
            _material.DisableKeyword("NOISE");

        _material.SetVector("_LightDir", new Vector4(_light.transform.forward.x, _light.transform.forward.y, _light.transform.forward.z, 1.0f / (_light.range * _light.range)));
        _material.SetVector("_LightColor", _light.color * _light.intensity);
        _material.SetFloat("_MaxRayLength", MaxRayLength);

        if (_light.cookie is null)
        {
            _material.EnableKeyword("DIRECTIONAL");
            _material.DisableKeyword("DIRECTIONAL_COOKIE");
        }
        else
        {
            _material.EnableKeyword("DIRECTIONAL_COOKIE");
            _material.DisableKeyword("DIRECTIONAL");

            _material.SetTexture("_LightTexture0", _light.cookie);
        }

        _material.SetInt("_addGIToeffect", settingsRef.addGIToEffect ? 1 : 0);
        _material.SetBuffer("_nigiri_SVO_RO", NKLI.Nigiri.SVO.OctreeManager.Instance().SVO.Buffer_SVO);
        //_material.SetBuffer("_nigiri_SVO_Neighbours_RO", NKLI.Nigiri.SVO.OctreeManager.Instance().SVO.Buffer_Neighbours);

        Texture nullTexture = null;
        if (_light.shadows != LightShadows.None)
        {
            _material.EnableKeyword("SHADOWS_DEPTH");
            _commandBuffer.Blit(nullTexture, renderer.GetVolumeLightBuffer(), _material, pass);

            if (CustomRenderEvent != null)
                CustomRenderEvent(renderer, this, _commandBuffer, viewProj);
        }
        else
        {
            _material.DisableKeyword("SHADOWS_DEPTH");
            renderer.GlobalCommandBuffer.Blit(nullTexture, renderer.GetVolumeLightBuffer(), _material, pass);

            if (CustomRenderEvent != null)
                CustomRenderEvent(renderer, this, renderer.GlobalCommandBuffer, viewProj);
        }
    }


    /// <summary>
    /// VR Fixes for SPS Stereo Raymarching
    /// </summary>
    static Vector3[] frustumCorners = new Vector3[4];

    static Matrix4x4 FrustumCornersMatrix(Camera cam, Camera.MonoOrStereoscopicEye eye)
    {
        var camtr = cam.transform;
        cam.CalculateFrustumCorners(new Rect(0, 0, 1, 1), cam.farClipPlane, eye, frustumCorners);

        Matrix4x4 frustumMatrix = Matrix4x4.identity;
        frustumMatrix.SetRow(0, camtr.TransformVector(frustumCorners[0]));
        frustumMatrix.SetRow(1, camtr.TransformVector(frustumCorners[3]));
        frustumMatrix.SetRow(2, camtr.TransformVector(frustumCorners[1]));
        frustumMatrix.SetRow(3, camtr.TransformVector(frustumCorners[2]));
        return frustumMatrix;
    }

    void UpdateCamera(Camera cam, Material m)
    {
        m.SetMatrix("_FrustumCorners", FrustumCornersMatrix(cam, cam.stereoActiveEye));

#if UNITY_2020_1_OR_NEWER
        if (cam.stereoTargetEye != StereoTargetEyeMask.None && Application.isPlaying && UnityEngine.XR.XRSettings.enabled && XRUtil.isPresent())
            m.SetMatrix("_FrustumCorners2", FrustumCornersMatrix(cam, Camera.MonoOrStereoscopicEye.Right));
#else
        if (cam.stereoTargetEye != StereoTargetEyeMask.None && Application.isPlaying && UnityEngine.XR.XRSettings.enabled && UnityEngine.XR.XRDevice.isPresent)
            m.SetMatrix("_FrustumCorners2", FrustumCornersMatrix(cam, Camera.MonoOrStereoscopicEye.Right));
#endif
    }

    private bool IsCameraInPointLightBounds()
    {
        float distanceSqr = (_light.transform.position - Camera.current.transform.position).sqrMagnitude;
        float extendedRange = _light.range + 1;
        if (distanceSqr < (extendedRange * extendedRange))
            return true;
        return false;
    }

    private bool IsCameraInSpotLightBounds()
    {
        // check range
        float distance = Vector3.Dot(_light.transform.forward, (Camera.current.transform.position - _light.transform.position));
        float extendedRange = _light.range + 1;
        if (distance > (extendedRange))
            return false;

        // check angle
        float cosAngle = Vector3.Dot(transform.forward, (Camera.current.transform.position - _light.transform.position).normalized);
        if ((Mathf.Acos(cosAngle) * Mathf.Rad2Deg) > (_light.spotAngle + 3) * 0.5f)
            return false;

        return true;
    }
}
