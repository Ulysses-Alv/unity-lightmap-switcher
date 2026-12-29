using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightingTools.LightmapSwitcher
{
    public static class MaterialSwapUtility
    {
        public const int ApplyBatchSize = 32;

        public static Renderer[] Collect(Scene scene)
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

        public static IEnumerator ApplyOverFrames(Scene scene, MaterialSwapLibrary library, bool useAlternate)
        {
            if (!scene.IsValid() || library == null || !TryBuildReplacements(library, useAlternate, out var replacements))
                yield break;

            var excludedPrefixes = library.excludedNamePrefixes;
            var roots = scene.GetRootGameObjects();
            int visited = 0;
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null)
                    continue;

                var stack = new Stack<Transform>();
                stack.Push(roots[i].transform);
                while (stack.Count > 0)
                {
                    var current = stack.Pop();
                    if (current == null)
                        continue;

                    var renderer = current.GetComponent<Renderer>();
                    if (renderer != null)
                        ApplyRenderer(renderer, replacements, excludedPrefixes);

                    for (int c = current.childCount - 1; c >= 0; c--)
                        stack.Push(current.GetChild(c));

                    visited++;
                    if (visited >= ApplyBatchSize)
                    {
                        visited = 0;
                        yield return null;
                    }
                }
            }
        }

        public static int Apply(IList<Renderer> renderers, MaterialSwapLibrary library, bool useAlternate)
        {
            if (renderers == null || library == null || !TryBuildReplacements(library, useAlternate, out var replacements))
                return 0;

            var excludedPrefixes = library.excludedNamePrefixes;
            int replaced = 0;
            for (int i = 0; i < renderers.Count; i++)
                replaced += ApplyRenderer(renderers[i], replacements, excludedPrefixes);

            return replaced;
        }

        static int ApplyRenderer(Renderer renderer, Dictionary<Material, Material> replacements, string[] excludedPrefixes)
        {
            if (renderer == null || IsExcluded(renderer.gameObject, excludedPrefixes))
                return 0;

            var materials = renderer.sharedMaterials;
            bool changed = false;
            int replaced = 0;
            for (int slot = 0; slot < materials.Length; slot++)
            {
                var material = materials[slot];
                if (material == null || !replacements.TryGetValue(material, out var replacement) || material == replacement)
                    continue;

                materials[slot] = replacement;
                changed = true;
                replaced++;
            }

            if (changed)
                renderer.sharedMaterials = materials;

            return replaced;
        }

        public static bool IsTarget(Renderer renderer, MaterialSwapLibrary library)
        {
            if (renderer == null || library == null || IsExcluded(renderer.gameObject, library.excludedNamePrefixes))
                return false;

            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (Matches(library, materials[i]))
                    return true;
            }

            return false;
        }

        static bool IsExcluded(GameObject gameObject, string[] excludedPrefixes)
        {
            if (gameObject == null || excludedPrefixes == null || excludedPrefixes.Length == 0)
                return false;

            var current = gameObject.transform;
            while (current != null)
            {
                var name = current.name;
                for (int i = 0; i < excludedPrefixes.Length; i++)
                {
                    var prefix = excludedPrefixes[i];
                    if (!string.IsNullOrEmpty(prefix) && name.StartsWith(prefix, StringComparison.Ordinal))
                        return true;
                }

                current = current.parent;
            }

            return false;
        }

        static bool Matches(MaterialSwapLibrary library, Material material)
        {
            if (material == null || library.pairs == null)
                return false;

            for (int i = 0; i < library.pairs.Length; i++)
            {
                var pair = library.pairs[i];
                if (material == pair.defaultMaterial || material == pair.alternateMaterial)
                    return true;
            }

            return false;
        }

        static bool TryBuildReplacements(MaterialSwapLibrary library, bool useAlternate, out Dictionary<Material, Material> replacements)
        {
            replacements = null;
            if (library.pairs == null || library.pairs.Length == 0)
                return false;

            replacements = new Dictionary<Material, Material>(library.pairs.Length);
            for (int i = 0; i < library.pairs.Length; i++)
            {
                var pair = library.pairs[i];
                if (pair.defaultMaterial == null || pair.alternateMaterial == null || pair.defaultMaterial == pair.alternateMaterial)
                    continue;

                var source = useAlternate ? pair.defaultMaterial : pair.alternateMaterial;
                var destination = useAlternate ? pair.alternateMaterial : pair.defaultMaterial;
                replacements[source] = destination;
            }

            return replacements.Count > 0;
        }
    }
}
