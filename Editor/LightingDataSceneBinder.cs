using System;
using System.Collections.Generic;
using System.IO;
using LightingTools.LightmapSwitcher;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightingTools.LightmapSwitcher.Editor
{
    public static class LightingDataSceneBinder
    {
        const string DefaultSceneRoot = "Assets";
        const string LightingDataMarker = "m_LightingDataAsset:";

        public static int BindMissingScenes(string[] searchFolders = null)
        {
            var folders = searchFolders != null && searchFolders.Length > 0
                ? searchFolders
                : new[] { DefaultSceneRoot };

            var owners = FindOwners(folders);
            var lightingGuids = AssetDatabase.FindAssets("t:LightingDataAsset", folders);
            int changed = 0;
            for (int i = 0; i < lightingGuids.Length; i++)
            {
                var guid = lightingGuids[i];
                var assetPath = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<LightingDataAsset>(assetPath);
                if (data == null || HasScene(data))
                    continue;

                if (!owners.TryGetValue(guid, out var scenePath))
                {
                    Debug.LogWarning(LightingScenarioApplier.MessagePrefix + "LightingDataAsset has no referencing scene: " + assetPath);
                    continue;
                }

                if (Bind(data, scenePath))
                    changed++;
            }

            if (changed > 0)
                AssetDatabase.SaveAssets();

            return changed;
        }

        public static bool BindSceneFile(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath))
                return false;

            scenePath = scenePath.Replace('\\', '/');
            var guid = ReadLightingDataGuid(scenePath);
            if (string.IsNullOrEmpty(guid))
                return false;

            var assetPath = AssetDatabase.GUIDToAssetPath(guid);
            var data = string.IsNullOrEmpty(assetPath) ? null : AssetDatabase.LoadAssetAtPath<LightingDataAsset>(assetPath);
            if (data == null)
            {
                Debug.LogWarning(LightingScenarioApplier.MessagePrefix + "LightingDataAsset " + guid + " was not found in the project. Scene: " + scenePath);
                return false;
            }

            if (HasScene(data) || !Bind(data, scenePath))
                return false;

            AssetDatabase.SaveAssets();
            return true;
        }

        public static bool BindLoadedScene(Scene scene)
        {
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
                return false;

            var data = Lightmapping.GetLightingDataAssetForScene(scene);
            if (data == null && SceneManager.GetActiveScene() == scene)
                data = Lightmapping.lightingDataAsset;

            if (data == null)
            {
                Debug.LogWarning(LightingScenarioApplier.MessagePrefix + "Scene " + scene.path + " has no LightingDataAsset to bind.");
                return false;
            }

            if (HasScene(data) || !Bind(data, scene.path))
                return false;

            AssetDatabase.SaveAssets();
            return true;
        }

        public static bool Bind(LightingDataAsset data, string scenePath)
        {
            if (data == null || string.IsNullOrEmpty(scenePath))
                return false;

            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
            if (sceneAsset == null)
                return false;

            var serialized = new SerializedObject(data);
            var sceneProperty = serialized.FindProperty("m_Scene");
            if (sceneProperty == null)
            {
                Debug.LogError(LightingScenarioApplier.MessagePrefix + "LightingDataAsset does not have an m_Scene property.");
                return false;
            }

            if (sceneProperty.objectReferenceValue == sceneAsset)
                return false;

            sceneProperty.objectReferenceValue = sceneAsset;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            return true;
        }

        static bool HasScene(LightingDataAsset data)
        {
            var serialized = new SerializedObject(data);
            var sceneProperty = serialized.FindProperty("m_Scene");
            return sceneProperty != null && sceneProperty.objectReferenceValue != null;
        }

        static Dictionary<string, string> FindOwners(string[] searchFolders)
        {
            var owners = new Dictionary<string, string>();
            var ambiguous = new HashSet<string>();
            var sceneGuids = AssetDatabase.FindAssets("t:Scene", searchFolders);
            for (int i = 0; i < sceneGuids.Length; i++)
            {
                var scenePath = AssetDatabase.GUIDToAssetPath(sceneGuids[i]);
                var lightingGuid = ReadLightingDataGuid(scenePath);
                if (string.IsNullOrEmpty(lightingGuid) || ambiguous.Contains(lightingGuid))
                    continue;

                if (owners.TryGetValue(lightingGuid, out var existing) && existing != scenePath)
                {
                    owners.Remove(lightingGuid);
                    ambiguous.Add(lightingGuid);
                    Debug.LogWarning(LightingScenarioApplier.MessagePrefix + "LightingDataAsset " + lightingGuid + " is referenced by both " + existing + " and " + scenePath + ".");
                    continue;
                }

                owners[lightingGuid] = scenePath;
            }

            return owners;
        }

        static string ReadLightingDataGuid(string assetPath)
        {
            var fullPath = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, assetPath);
            if (!File.Exists(fullPath))
                return null;

            foreach (var line in File.ReadLines(fullPath))
            {
                var marker = line.IndexOf(LightingDataMarker, StringComparison.Ordinal);
                if (marker < 0)
                    continue;

                var guidKey = line.IndexOf("guid:", marker, StringComparison.Ordinal);
                if (guidKey < 0)
                    return null;

                guidKey += "guid:".Length;
                while (guidKey < line.Length && line[guidKey] == ' ')
                    guidKey++;

                if (guidKey + 32 > line.Length)
                    return null;

                return line.Substring(guidKey, 32);
            }

            return null;
        }
    }
}
