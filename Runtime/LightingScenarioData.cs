using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace LightingTools.LightmapSwitcher
{
    [CreateAssetMenu(fileName = "LightingScenario", menuName = "Lighting/Lighting Scenario Data")]
    public class LightingScenarioData : ScriptableObject
    {
        [FormerlySerializedAs("sceneName")]
        public string lightingSceneName;
        public string geometrySceneName;
        public string lightingScenePath;
        public string geometryScenePath;
        public bool storeRendererInfos;
        public LevelLightmapData.RendererInfo[] rendererInfos = Array.Empty<LevelLightmapData.RendererInfo>();
        public Texture2D[] lightmaps = Array.Empty<Texture2D>();
        public Texture2D[] lightmapsDir = Array.Empty<Texture2D>();
        public Texture2D[] shadowMasks = Array.Empty<Texture2D>();
        public LightmapsMode lightmapsMode;
        public LightProbesAsset lightProbesAsset;
        public ReflectionProbeInfo[] reflectionProbes = Array.Empty<ReflectionProbeInfo>();
        public bool hasRealtimeLights;

        [FormerlySerializedAs("useDarkBuildingMaterials")]
        [Tooltip("When enabled, baking and applying this scenario swaps matching materials to their alternate variants in the Material Swap Library.")]
        public bool useAlternateMaterials;

        [Tooltip("True after capturing a skybox for this scenario. Older assets remain false and preserve the active skybox.")]
        public bool hasSkybox;
        public Material skybox;

        [Serializable]
        public class ReflectionProbeInfo
        {
            public string hierarchyPath;
            public Texture bakedTexture;
        }
    }
}
