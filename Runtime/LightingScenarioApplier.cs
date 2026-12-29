using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightingTools.LightmapSwitcher
{
    public static class LightingScenarioApplier
    {
        public const string MessagePrefix = "Lightmap Switcher - ";

        public static Renderer[] CollectRenderers(Scene scene)
        {
            if (!scene.IsValid())
                return Array.Empty<Renderer>();

            var roots = scene.GetRootGameObjects();
            var results = new List<Renderer>();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null)
                    continue;

                var renderers = roots[i].GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                    results.Add(renderers[r]);
            }

            return results.ToArray();
        }

        public static Terrain[] CollectTerrains(Scene scene)
        {
            if (!scene.IsValid())
                return Array.Empty<Terrain>();

            var roots = scene.GetRootGameObjects();
            var results = new List<Terrain>();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null)
                    continue;

                var terrains = roots[i].GetComponentsInChildren<Terrain>(true);
                for (int t = 0; t < terrains.Length; t++)
                    results.Add(terrains[t]);
            }

            return results.ToArray();
        }

        public static string GetHierarchyPath(Transform transform)
        {
            if (transform == null)
                return string.Empty;

            int depth = 0;
            for (var current = transform; current != null; current = current.parent)
                depth++;

            var names = new string[depth];
            var node = transform;
            for (int i = depth - 1; i >= 0; i--)
            {
                names[i] = Segment(node);
                node = node.parent;
            }

            return string.Join("/", names);
        }

        static string Segment(Transform node)
        {
            int index = SameNameSiblingIndex(node);
            if (index < 0)
                return node.name;

            return node.name + "#" + index;
        }

        static int SameNameSiblingIndex(Transform node)
        {
            var parent = node.parent;
            if (parent == null)
                return RootSameNameIndex(node);

            int index = 0;
            int matches = 0;
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child.name != node.name)
                    continue;

                if (child == node)
                    index = matches;
                matches++;
            }

            return matches > 1 ? index : -1;
        }

        static int RootSameNameIndex(Transform node)
        {
            var scene = node.gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded)
                return -1;

            var roots = scene.GetRootGameObjects();
            int index = 0;
            int matches = 0;
            for (int i = 0; i < roots.Length; i++)
            {
                var root = roots[i];
                if (root == null || root.name != node.name)
                    continue;

                if (root.transform == node)
                    index = matches;
                matches++;
            }

            return matches > 1 ? index : -1;
        }

        public static LightmapData[] BuildLightmaps(Texture2D[] colors, Texture2D[] directional, Texture2D[] shadowMasks)
        {
            if (colors == null || colors.Length == 0)
                return null;

            var lightmaps = new LightmapData[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                lightmaps[i] = new LightmapData
                {
                    lightmapColor = colors[i],
                    lightmapDir = TextureAt(directional, i),
                    shadowMask = TextureAt(shadowMasks, i)
                };
            }

            return lightmaps;
        }

        public static int Apply(LevelLightmapData.RendererInfo[] infos, IList<Renderer> renderers, IList<Terrain> terrains, bool applyScaleAndOffset)
        {
            var rendererBindings = new Dictionary<string, LevelLightmapData.RendererInfo>();
            var terrainBindings = new Dictionary<string, LevelLightmapData.RendererInfo>();
            if (infos != null)
            {
                for (int i = 0; i < infos.Length; i++)
                {
                    var info = infos[i];
                    if (info == null || string.IsNullOrEmpty(info.hierarchyPath))
                        continue;

                    var target = info.isTerrain ? terrainBindings : rendererBindings;
                    if (!target.ContainsKey(info.hierarchyPath))
                        target.Add(info.hierarchyPath, info);
                }
            }

            if (renderers != null)
            {
                for (int i = 0; i < renderers.Count; i++)
                {
                    var renderer = renderers[i];
                    if (renderer == null)
                        continue;
                    if (!rendererBindings.TryGetValue(GetHierarchyPath(renderer.transform), out var info))
                        continue;

                    renderer.lightmapIndex = info.lightmapIndex;
                    if (applyScaleAndOffset)
                        renderer.lightmapScaleOffset = info.lightmapScaleOffset;
                    rendererBindings.Remove(info.hierarchyPath);
                }
            }

            if (terrains != null)
            {
                for (int i = 0; i < terrains.Count; i++)
                {
                    var terrain = terrains[i];
                    if (terrain == null)
                        continue;
                    if (!terrainBindings.TryGetValue(GetHierarchyPath(terrain.transform), out var info))
                        continue;

                    terrain.lightmapIndex = info.lightmapIndex;
                    if (applyScaleAndOffset)
                        terrain.lightmapScaleOffset = info.lightmapScaleOffset;
                    terrainBindings.Remove(info.hierarchyPath);
                }
            }

            return rendererBindings.Count + terrainBindings.Count;
        }

        public static void ApplyReflectionProbes(LightingScenarioData.ReflectionProbeInfo[] infos, IList<ReflectionProbe> probes)
        {
            if (infos == null || infos.Length == 0 || probes == null)
                return;

            var byPath = new Dictionary<string, Texture>(infos.Length);
            for (int i = 0; i < infos.Length; i++)
            {
                var info = infos[i];
                if (info == null || string.IsNullOrEmpty(info.hierarchyPath) || info.bakedTexture == null)
                    continue;
                if (!byPath.ContainsKey(info.hierarchyPath))
                    byPath.Add(info.hierarchyPath, info.bakedTexture);
            }

            for (int i = 0; i < probes.Count; i++)
            {
                var probe = probes[i];
                if (probe == null)
                    continue;
                if (byPath.TryGetValue(GetHierarchyPath(probe.transform), out var texture))
                    probe.bakedTexture = texture;
            }
        }

        public static void ApplySkybox(LightingScenarioData data)
        {
            if (data == null || !data.hasSkybox)
                return;

            RenderSettings.skybox = data.skybox;
            DynamicGI.UpdateEnvironment();
        }

        public static string InvalidPresetMessage(LightingScenarioData data)
        {
            string name = data != null && !string.IsNullOrEmpty(data.name) ? data.name : "Unnamed";
            return MessagePrefix + name + " has no valid lightmap textures or renderer associations. Keeping previous lighting.";
        }

        public static bool IsApplicable(LightingScenarioData data)
        {
            return data != null && HasUsableAssociations(data.lightmaps, data.rendererInfos);
        }

        public static void ApplyLightmapSettings(LightingScenarioData data)
        {
            if (data == null)
                return;

            var built = BuildLightmaps(data.lightmaps, data.lightmapsDir, data.shadowMasks);
            if (built == null)
                return;

            LightmapSettings.lightmapsMode = data.lightmapsMode;
            LightmapSettings.lightmaps = built;
        }

        public static bool TryCommitCapture(
            LightingScenarioData data,
            LightmapData[] bakedLightmaps,
            LevelLightmapData.RendererInfo[] rendererInfos,
            LightmapsMode mode,
            Material skybox)
        {
            if (data == null || !TryReferenceLightmaps(bakedLightmaps, out var colors, out var directional, out var shadowMasks))
                return false;
            if (!HasUsableAssociations(colors, rendererInfos))
                return false;

            data.lightmaps = colors;
            data.lightmapsDir = directional;
            data.shadowMasks = shadowMasks;
            data.lightmapsMode = mode;
            data.rendererInfos = rendererInfos;
            data.storeRendererInfos = true;
            data.hasSkybox = true;
            data.skybox = skybox;
            return true;
        }

        static bool TryReferenceLightmaps(
            LightmapData[] source,
            out Texture2D[] colors,
            out Texture2D[] directional,
            out Texture2D[] shadowMasks)
        {
            colors = null;
            directional = null;
            shadowMasks = null;
            if (source == null || source.Length == 0)
                return false;

            colors = new Texture2D[source.Length];
            directional = new Texture2D[source.Length];
            shadowMasks = new Texture2D[source.Length];
            bool anyColor = false;
            for (int i = 0; i < source.Length; i++)
            {
                var entry = source[i];
                if (entry == null)
                    continue;

                colors[i] = entry.lightmapColor;
                directional[i] = entry.lightmapDir;
                shadowMasks[i] = entry.shadowMask;
                if (colors[i] != null)
                    anyColor = true;
            }

            return anyColor;
        }

        static bool HasUsableAssociations(Texture2D[] colors, LevelLightmapData.RendererInfo[] infos)
        {
            if (colors == null || colors.Length == 0 || infos == null || infos.Length == 0)
                return false;

            bool any = false;
            for (int i = 0; i < infos.Length; i++)
            {
                var info = infos[i];
                if (info == null || string.IsNullOrEmpty(info.hierarchyPath))
                    continue;
                if (info.lightmapIndex < 0 || info.lightmapIndex >= colors.Length || colors[info.lightmapIndex] == null)
                    return false;

                any = true;
            }

            return any;
        }

        static Texture2D TextureAt(Texture2D[] textures, int index)
        {
            if (textures == null || index < 0 || index >= textures.Length)
                return null;
            return textures[index];
        }
    }
}
