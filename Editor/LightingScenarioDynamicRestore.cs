using LightingTools.LightmapSwitcher;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightingTools.LightmapSwitcher.Editor
{
    public static class LightingScenarioDynamicRestore
    {
        static bool s_Restoring;

        public static bool TryRestore(GameObject gameObject)
        {
            if (gameObject == null || s_Restoring || LightingScenarioBaker.IsBaking)
                return false;

            var scenario = FindScenario(gameObject.scene);
            if (scenario == null || !LightingScenarioApplier.IsApplicable(scenario))
                return false;

            s_Restoring = true;
            try
            {
                bool changed = false;
                var renderers = gameObject.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                    changed |= RestoreRenderer(renderers[i], scenario);

                var terrains = gameObject.GetComponentsInChildren<Terrain>(true);
                for (int i = 0; i < terrains.Length; i++)
                    changed |= RestoreTerrain(terrains[i], scenario);

                return changed;
            }
            finally
            {
                s_Restoring = false;
            }
        }

        static LightingScenarioData FindScenario(Scene scene)
        {
            if (!scene.IsValid())
                return null;

            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null)
                    continue;

                var data = roots[i].GetComponentInChildren<LevelLightmapData>(true);
                if (data != null)
                    return data.CurrentScenario;
            }

            return null;
        }

        static bool RestoreRenderer(Renderer renderer, LightingScenarioData scenario)
        {
            if (renderer == null || ContributesGI(renderer.gameObject))
                return false;
            if (!TryFind(scenario, LightingScenarioApplier.GetHierarchyPath(renderer.transform), false, out var info))
                return false;
            if (renderer.lightmapIndex == info.lightmapIndex && renderer.lightmapScaleOffset == info.lightmapScaleOffset)
                return false;

            renderer.lightmapIndex = info.lightmapIndex;
            renderer.lightmapScaleOffset = info.lightmapScaleOffset;
            EditorUtility.SetDirty(renderer);
            if (PrefabUtility.IsPartOfPrefabInstance(renderer))
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            return true;
        }

        static bool RestoreTerrain(Terrain terrain, LightingScenarioData scenario)
        {
            if (terrain == null || ContributesGI(terrain.gameObject))
                return false;
            if (!TryFind(scenario, LightingScenarioApplier.GetHierarchyPath(terrain.transform), true, out var info))
                return false;
            if (terrain.lightmapIndex == info.lightmapIndex && terrain.lightmapScaleOffset == info.lightmapScaleOffset)
                return false;

            terrain.lightmapIndex = info.lightmapIndex;
            terrain.lightmapScaleOffset = info.lightmapScaleOffset;
            EditorUtility.SetDirty(terrain);
            if (PrefabUtility.IsPartOfPrefabInstance(terrain))
                PrefabUtility.RecordPrefabInstancePropertyModifications(terrain);
            return true;
        }

        static bool TryFind(LightingScenarioData scenario, string path, bool terrain, out LevelLightmapData.RendererInfo info)
        {
            info = null;
            var infos = scenario.rendererInfos;
            if (infos == null || string.IsNullOrEmpty(path))
                return false;

            for (int i = 0; i < infos.Length; i++)
            {
                var candidate = infos[i];
                if (candidate == null || candidate.isTerrain != terrain || candidate.hierarchyPath != path)
                    continue;

                info = candidate;
                return true;
            }

            return false;
        }

        static bool ContributesGI(GameObject gameObject)
        {
            return (GameObjectUtility.GetStaticEditorFlags(gameObject) & StaticEditorFlags.ContributeGI) != 0;
        }
    }
}
