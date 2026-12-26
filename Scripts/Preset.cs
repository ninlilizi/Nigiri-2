/// <summary>
/// NKLI     : Nigiri - RenderPreset
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using System;
using UnityEngine;

namespace NKLI.Nigiri
{
    /// <summary>
    /// Holds all render quality settings.
    /// </summary>
    [CreateAssetMenu(fileName = "QualityPreset", menuName = "NIGIRI/Quality Preset", order = 1)]
    [Serializable]
    public class Preset : ScriptableObject
    {
        [SerializeField]
        public RenderQuality containedQuality;

        public void SetQualtity(RenderQuality newQuality)
        {
            containedQuality = newQuality;
        }

    }
}
