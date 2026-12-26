/// <summary>
/// NKLI     : Nigiri - SVO Voxelization
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using UnityEngine;
using System.Collections.Generic;

namespace NKLI.Nigiri.SVO
{
    /// <summary>
    /// SVO Voxelization
    /// </summary>
    public class Lights : IDisposable
    {
        [Serializable]
        public struct RenderLight
        {
            //4
            public float angleInnerCone;
            //4

            public float angleOuterCone;
            //4

            public float ambient;//Intensity
            //4

            public float indirectAmbient;//Indirect Ambient
            //12
            public Vector3 color;
            //12
            public Vector3 position;
            //12
            public Vector3 direction;
            //4

            public uint shadowType;
            //4
            public float attenuation;//Range


            //50 Bytes
        };
        [System.Serializable]
        public class LightInfo
        {
            public bool needsUpdate = false;
            public RenderLight renderLight;
        };

        List<LightInfo> directionalLights = new List<LightInfo>();
        List<LightInfo> pointLights = new List<LightInfo>();
        List<LightInfo> spotLights = new List<LightInfo>();
        // Read-only properties
        public static RenderLight UpdateLight(Light newLight, RenderLight newRenderLight)
        {
            newRenderLight.color = new Vector3(newLight.color.r, newLight.color.g, newLight.color.b);
            newRenderLight.ambient = newLight.intensity;
            newRenderLight.indirectAmbient = newLight.bounceIntensity;
            newRenderLight.shadowType = (uint)newLight.shadows;
            newRenderLight.position = newLight.transform.position;
            newRenderLight.direction = newLight.transform.forward;

            if (newLight.type == LightType.Directional)
            {
                newRenderLight.angleInnerCone = 0;
                newRenderLight.angleOuterCone = 0;
                newRenderLight.attenuation = 0;
            }
            else if (newLight.type == LightType.Point)
            {
                newRenderLight.attenuation = newLight.range;

            }
            else if (newLight.type == LightType.Spot)
            {
                newRenderLight.angleInnerCone = 30 / 90;
                newRenderLight.angleOuterCone = newLight.spotAngle / 90;
                newRenderLight.attenuation = newLight.range;

            }
            return newRenderLight;

        }
        RenderLight lightFromLight(Light newLight)
        {
            RenderLight newRenderLight = new RenderLight();
            newRenderLight.color = new Vector3(newLight.color.r, newLight.color.g, newLight.color.b);
            newRenderLight.ambient = newLight.intensity;
            newRenderLight.indirectAmbient = newLight.bounceIntensity;
            newRenderLight.shadowType = (uint)newLight.shadows;
            newRenderLight.position = newLight.transform.position;
            newRenderLight.direction = newLight.transform.forward;

            if (newLight.type == LightType.Directional)
            {
                newRenderLight.angleInnerCone = 0;
                newRenderLight.angleOuterCone = 0;
                newRenderLight.attenuation = 0;
            }
            else if (newLight.type == LightType.Point)
            {
                newRenderLight.attenuation = newLight.range;

            }
            else if (newLight.type == LightType.Spot)
            {
                newRenderLight.angleInnerCone = 30 / 90;
                newRenderLight.angleOuterCone = newLight.spotAngle / 90;
                newRenderLight.attenuation = newLight.range;

            }
            return newRenderLight;
        }

        ComputeBuffer dirbuffer;
        ComputeBuffer pointbuffer;
        ComputeBuffer spotbuffer;

        // Light[] allLights = null;
        List<Light> allUnityLights = new List<Light>();
        public void AddLight(Light newLight)
        {
            if (!allUnityLights.Contains(newLight))
                allUnityLights.Add(newLight);

        }

        public void RemoveLight(Light newLight)
        {
            if (allUnityLights.Contains(newLight))
                allUnityLights.Remove(newLight);

            directionalLights.Clear();
            pointLights.Clear();
            spotLights.Clear();


            UpdateLights();

        }
        public void CheckLights(Light newLight = null)
        {
            if (allUnityLights.Count == 0)
            {
                Light[] allLights = MonoBehaviour.FindObjectsOfType<Light>();
                foreach (Light light in allLights)
                {

                    AddLight(light);
                }
                directionalLights.Clear();
                pointLights.Clear();
                spotLights.Clear();


                UpdateLights();
            }
            if (newLight != null)
            {
                AddLight(newLight);
                directionalLights.Clear();
                pointLights.Clear();
                spotLights.Clear();


                UpdateLights();
            }
        }

        public void UpdateLights()
        {

            for (int i = 0; i < allUnityLights.Count; i++)
            {
                var le = allUnityLights[i].GetComponent<Nigiri_LightEnabler>();
                if (!le) le = allUnityLights[i].gameObject.AddComponent<Nigiri_LightEnabler>();
                if (allUnityLights[i].type == LightType.Directional)
                {
                    LightInfo addThis = new LightInfo();
                    addThis.renderLight = lightFromLight(allUnityLights[i]);
                    //if (!directionalLights.Contains(addThis))
                    {
                        directionalLights.Add(addThis);
                    }
                    le.SetRenderLight(addThis);
                }
                else if (allUnityLights[i].type == LightType.Point)
                {
                    LightInfo addThis = new LightInfo();
                    addThis.renderLight = lightFromLight(allUnityLights[i]);
                    // if (!pointLights.Contains(addThis))
                    {
                        pointLights.Add(addThis);
                    }
                    le.SetRenderLight(addThis);

                }
                else if (allUnityLights[i].type == LightType.Spot)
                {
                    LightInfo addThis = new LightInfo();
                    addThis.renderLight = lightFromLight(allUnityLights[i]);
                    //if (!spotLights.Contains(addThis))
                    {
                        spotLights.Add(addThis);
                    }
                    le.SetRenderLight(addThis);

                }
            }


        }
        List<RenderLight> currentDirLights = new List<RenderLight>();
        List<RenderLight> currentPointLights = new List<RenderLight>();
        List<RenderLight> currentSpotLights = new List<RenderLight>();
        int currentDirLightsC = -1;
        int currentPointLightsC = -1;
        int currentSpotLightsC = -1;
        bool flaggedforUpdate = true;


        public void InitLights(ComputeShader shaderToInjectLighting, RenderQuality _quality)
        {
            shaderToInjectLighting.SetFloat("coneShadowAperture", Mathf.Max(0.05f, (float)_quality.coneShadowAngle / 10.0f));
            shaderToInjectLighting.SetFloat("shadowDistance", _quality.shadowDistance);
            shaderToInjectLighting.SetFloat("rayOffsetShadows", (float)_quality.rayOffsetShadows);
            shaderToInjectLighting.SetFloat("_shadowFalloff", _quality.shadowFalloff);
            shaderToInjectLighting.SetFloat("_shadowFalloffMIP", _quality.shadowFalloffMIP);
            shaderToInjectLighting.SetFloat("_overallShadowStrength", _quality.shadowStrength);


            CheckLights();

            //Check if light array size has changed.
            foreach (var item in directionalLights)
            {
                if (item.needsUpdate) flaggedforUpdate = true;
                item.needsUpdate = false;

            }

            foreach (var item in pointLights)
            {
                if (item.needsUpdate) flaggedforUpdate = true;
                item.needsUpdate = false;

            }
            foreach (var item in spotLights)
            {
                if (item.needsUpdate) flaggedforUpdate = true;
                item.needsUpdate = false;
            }
            if (flaggedforUpdate)
            {
                currentDirLights.Clear();
                currentPointLights.Clear();
                currentSpotLights.Clear();
                // if (allLights == null) allLights = MonoBehaviour.FindObjectsOfType<Light>();
                foreach (var item in directionalLights)
                {
                    currentDirLights.Add(item.renderLight);

                }
                foreach (var item in pointLights)
                {
                    currentPointLights.Add(item.renderLight);

                }

                foreach (var item in spotLights)
                {
                    currentSpotLights.Add(item.renderLight);

                }

                flaggedforUpdate = false;
            }
            //DisposeLightBuffers();
            //Update Shader Values
            if (directionalLights.Count != currentDirLightsC)
            {
                dirbuffer?.Dispose();
                if (directionalLights.Count > 0)
                {
                    dirbuffer = new ComputeBuffer(directionalLights.Count, 60);
                    //  dirbuffer.SetData(currentDirLights);
                    //
                    //    currentDirLightsC = directionalLights.Count;
                }
                else
                {
                    dirbuffer = new ComputeBuffer(1, 60);
                    //     dirbuffer.SetData(currentDirLights);
                    // shaderToInjectLighting.SetBuffer(0, "directionalLight", dirbuffer);
                    // shaderToInjectLighting.SetInt("DIRECTIONAL_LIGHTS", 0);

                }
                currentDirLightsC = directionalLights.Count;

            }
            dirbuffer.SetData(currentDirLights);

            shaderToInjectLighting.SetBuffer(0, "directionalLight", dirbuffer);
            shaderToInjectLighting.SetInt("DIRECTIONAL_LIGHTS", currentDirLightsC);
            if (pointLights.Count != currentPointLightsC)
            {
                pointbuffer?.Dispose();

                if (pointLights.Count > 0)
                {
                    pointbuffer = new ComputeBuffer(pointLights.Count, 60);
                    // pointbuffer.SetData(currentPointLights);

                }
                else
                {
                    pointbuffer = new ComputeBuffer(1, 60);
                    // shaderToInjectLighting.SetBuffer(0, "pointLight", pointbuffer);
                    // shaderToInjectLighting.SetInt("POINT_LIGHTS", 0);

                }
                currentPointLightsC = pointLights.Count;

            }
            pointbuffer.SetData(currentPointLights);

            shaderToInjectLighting.SetBuffer(0, "pointLight", pointbuffer);
            shaderToInjectLighting.SetInt("POINT_LIGHTS", currentPointLightsC);

            if (spotLights.Count != currentSpotLightsC)
            {
                spotbuffer?.Dispose();

                if (spotLights.Count > 0)
                {
                    spotbuffer = new ComputeBuffer(spotLights.Count, 60);
                    //  spotbuffer.SetData(currentSpotLights);

                }
                else
                {
                    spotbuffer = new ComputeBuffer(1, 60);
                    //spotbuffer.SetData(currentSpotLights);
                    // shaderToInjectLighting.SetBuffer(0, "spotLight", spotbuffer);
                    // shaderToInjectLighting.SetInt("SPOT_LIGHTS", 0);

                }
                currentPointLightsC = pointLights.Count;

            }
            spotbuffer.SetData(currentSpotLights);

            shaderToInjectLighting.SetBuffer(0, "spotLight", spotbuffer);
            shaderToInjectLighting.SetInt("SPOT_LIGHTS", currentPointLightsC);
        }

        public void DisposeLightBuffers()
        {
            dirbuffer?.Dispose();
            pointbuffer?.Dispose();
            spotbuffer?.Dispose();
        }


        #region IDisposable + Unity Scriped Destruction support
        private bool disposedValue = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // Final cleanup code goes here
                    DisposeLightBuffers();
                }

                disposedValue = true;
            }
        }

        // This code added to correctly implement the disposable pattern.
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in Dispose(bool disposing) above.
            Dispose(true);
        }

        public void OnDestroy()
        {
            Dispose();
        }

        ~Lights()
        {
            Dispose();
        }
        #endregion
    }
}
