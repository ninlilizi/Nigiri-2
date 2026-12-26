using System.Threading.Tasks;
using System.Collections.Concurrent;
using UnityEngine;


public static class NigiriLightExtension
{
    // Stores light changed status
    private static ConcurrentDictionary<Light, bool> LightsHaveChanged = new ConcurrentDictionary<Light, bool>();


    /// <summary>
    /// Sets HasChanged flag for Nigiri
    /// </summary>
    /// <param name="parentLight"></param>
    public static void UpdateNigiri(this Light parentLight)
    {
        Task.Run(() =>
        {
            LightsHaveChanged.TryAdd(parentLight, true);
        });
    }


    /// <summary>
    /// Sets the HasChanged flag
    /// </summary>
    /// <param name="parentLight"></param>
    /// <param name="value"></param>
    public static void HasChanged(this Light parentLight, bool value)
    {
        Task.Run(() =>
        {
            LightsHaveChanged.TryAdd(parentLight, value);
        });
    }


    /// <summary>
    /// Returns true if light has changed, LightExists == false if light has been removed
    /// </summary>
    /// <param name="parentLight"></param>
    /// <param name="LightExists"></param>
    /// <returns></returns>
    public static bool HasChanged(this Light parentLight, out bool LightExists)
    {
        if (LightsHaveChanged.TryGetValue(parentLight, out bool value))
        {
            LightExists = true;
            return value;
        }
        else
        {
            LightExists = false;
            return true;
        }
    }


    /// <summary>
    /// Informs Nigiri the light has been destroyed
    /// </summary>
    /// <param name="parentLight"></param>
    public static void RemoveFromNigiri(this Light parentLight)
    {
        Task.Run(() =>
        {
            LightsHaveChanged.TryRemove(parentLight, out _);
        });
    }
}
