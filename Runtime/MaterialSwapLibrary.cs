using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace LightingTools.LightmapSwitcher
{
    [CreateAssetMenu(fileName = "MaterialSwapLibrary", menuName = "Lighting/Material Swap Library")]
    public class MaterialSwapLibrary : ScriptableObject
    {
        [Serializable]
        public struct MaterialPair
        {
            [FormerlySerializedAs("day")]
            public Material defaultMaterial;

            [FormerlySerializedAs("dark")]
            public Material alternateMaterial;
        }

        [Tooltip("Pairs of default and alternate materials swapped when a scenario enables alternate materials.")]
        public MaterialPair[] pairs = Array.Empty<MaterialPair>();

        [Tooltip("Optional GameObject name prefixes to exclude (including their descendants) from material swapping.")]
        public string[] excludedNamePrefixes = Array.Empty<string>();
    }
}
