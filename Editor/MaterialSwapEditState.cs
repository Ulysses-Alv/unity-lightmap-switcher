using System.Collections.Generic;
using LightingTools.LightmapSwitcher;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightingTools.LightmapSwitcher.Editor
{
    public static class MaterialSwapEditState
    {
        static bool s_Captured;
        static Scene s_CapturedScene;
        static MaterialSwapLibrary s_Library;
        static readonly List<GameObject> s_Roots = new();
        static readonly List<PropertyModification[]> s_Modifications = new();

        public static bool HasCapture => s_Captured;

        public static Scene CapturedScene => s_CapturedScene;

        public static LevelLightmapData FindInScene(Scene scene)
        {
            if (!scene.IsValid())
                return null;

            var found = UnityEngine.Object.FindObjectsByType<LevelLightmapData>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                var data = found[i];
                if (data != null && data.gameObject.scene == scene)
                    return data;
            }

            return null;
        }

        public static void Capture(LevelLightmapData data)
        {
            Clear();
            CaptureIfNeeded(data);
        }

        public static void Capture(Scene scene, MaterialSwapLibrary library)
        {
            Clear();
            CaptureIfNeeded(scene, library);
        }

        public static void CaptureIfNeeded(LevelLightmapData data)
        {
            if (data == null)
                return;

            CaptureIfNeeded(data.gameObject.scene, data.materialSwapLibrary);
        }

        public static void CaptureIfNeeded(Scene scene, MaterialSwapLibrary library)
        {
            if (s_Captured || library == null || !scene.IsValid())
                return;

            s_CapturedScene = scene;
            s_Library = library;
            var renderers = MaterialSwapUtility.Collect(scene);
            var seen = new HashSet<int>();
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (!MaterialSwapUtility.IsTarget(renderer, library))
                    continue;
                if (!PrefabUtility.IsPartOfPrefabInstance(renderer.gameObject))
                    continue;

                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(renderer.gameObject);
                if (root == null || !seen.Add(root.GetInstanceID()))
                    continue;

                s_Roots.Add(root);
                s_Modifications.Add(Copy(PrefabUtility.GetPropertyModifications(root)));
            }

            s_Captured = true;
        }

        public static void RestoreDefaults(LevelLightmapData data)
        {
            var scene = data != null ? data.gameObject.scene : default;
            var library = data != null ? data.materialSwapLibrary : s_Library;
            RestoreDefaults(scene, library);
        }

        public static void RestoreDefaults(Scene scene, MaterialSwapLibrary library)
        {
            if (!s_Captured)
                return;

            if (library != null && scene.IsValid())
                MaterialSwapUtility.Apply(MaterialSwapUtility.Collect(scene), library, false);

            for (int i = 0; i < s_Roots.Count; i++)
            {
                var root = s_Roots[i];
                if (root == null)
                    continue;
                PrefabUtility.SetPropertyModifications(root, s_Modifications[i]);
            }

            Clear();
        }

        public static void RestoreCaptured(Scene scene)
        {
            var data = FindInScene(scene);
            if (data != null && data.materialSwapLibrary != null)
            {
                RestoreDefaults(data);
                return;
            }

            RestoreDefaults(scene, s_Library);
        }

        public static void Clear()
        {
            s_Captured = false;
            s_CapturedScene = default;
            s_Library = null;
            s_Roots.Clear();
            s_Modifications.Clear();
        }

        static PropertyModification[] Copy(PropertyModification[] source)
        {
            if (source == null || source.Length == 0)
                return System.Array.Empty<PropertyModification>();

            var copy = new List<PropertyModification>(source.Length);
            for (int i = 0; i < source.Length; i++)
            {
                var item = source[i];
                if (item == null)
                    continue;

                copy.Add(new PropertyModification
                {
                    target = item.target,
                    propertyPath = item.propertyPath,
                    value = item.value,
                    objectReference = item.objectReference
                });
            }

            return copy.ToArray();
        }
    }
}
