using System;
using System.Collections.Generic;
using LightingTools.LightmapSwitcher;
using UnityEditor;
using UnityEngine;

namespace LightingTools.LightmapSwitcher.Editor
{
    [CreateAssetMenu(fileName = "LightingScenarioCatalog", menuName = "Lighting/Lighting Scenario Catalog")]
    public class LightingScenarioCatalog : ScriptableObject
    {
        [Serializable]
        public class ScenarioEntry
        {
            public string name;
            public SceneAsset lightingScene;
            public LightingScenarioData scenario;
        }

        public SceneAsset geometryScene;

        [Tooltip("Optional target scene containing the LevelLightmapData component. Uses the geometry scene if left empty.")]
        public SceneAsset targetScene;

        public List<ScenarioEntry> scenarios = new();
    }
}
