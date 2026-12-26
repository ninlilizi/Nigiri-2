using UnityEngine;
using NKLI.Nigiri.SVO;

/// <summary>
/// Informs Nigiri this static light exists on startup
/// </summary>
public class Nigiri_LightEnabler : MonoBehaviour
{
    // Flags on animated lights that update indendantly
    public bool UpdateEachFrame = false;

    public Lights.LightInfo renderLight;
    Lights lightManager;
    // Attached light
    Light localLight;

    public void SetRenderLight(Lights.LightInfo inLight)
    {
        renderLight = inLight;
        renderLight.needsUpdate = true;

    }
    void OnEnable()
    {
        localLight = GetComponent<Light>();
        if (lightManager == null) lightManager = FindObjectOfType<NKLI.Nigiri_Camera>().lights;
        if (localLight == null)
        {
            Debug.LogError("<Nigiri> [Nigiri_StaticLightEnabler] This script must be added to a light!");
        }
        else
        {
            if (localLight.enabled)
            {
                if (renderLight != null)
                {  // localLight.UpdateNigiri();
                    renderLight.renderLight = Lights.UpdateLight(localLight, renderLight.renderLight);
                    renderLight.needsUpdate = true;
                }
                if (lightManager != null) lightManager.CheckLights(localLight);

            }
        }
    }
    void OnDisable()
    {
        if (renderLight != null)
        {  // localLight.UpdateNigiri();
            renderLight.renderLight.ambient = 0;
            //Lights.UpdateLight(localLight, renderLight.renderLight);
            renderLight.needsUpdate = true;
        }
        if (lightManager != null && localLight != null) lightManager.RemoveLight(localLight)
      ;

    }
    private void Update()
    {
        if (UpdateEachFrame && localLight.enabled && renderLight != null)
        {
            renderLight.renderLight = Lights.UpdateLight(localLight, renderLight.renderLight);
            renderLight.needsUpdate = true;
            //   localLight.UpdateNigiri();
        }
    }

}
