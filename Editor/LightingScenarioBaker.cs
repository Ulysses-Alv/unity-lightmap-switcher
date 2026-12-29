using System;
using System.Collections.Generic;
using System.IO;
using LightingTools.LightmapSwitcher;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightingTools.LightmapSwitcher.Editor
{
    public static class LightingScenarioBaker
    {
        public static bool IsBaking { get; private set; }
        public static string Status { get; private set; } = string.Empty;

        static bool s_Subscribed;
        static bool s_BakeOwnsMaterials;
        static int s_RequestId;
        static int s_ActiveRequest;
        static Action s_OnSuccess;
        static Action<string> s_OnError;
        static string s_GeometryPath;
        static LightingScenarioData s_Scenario;
        static MaterialSwapLibrary s_BakeLibrary;

        public static bool Bake(string geometryScenePath, LightingScenarioData scenario, Action onSuccess, Action<string> onError)
        {
            return Bake(geometryScenePath, scenario, onSuccess, onError, null);
        }

        public static bool Bake(string geometryScenePath, LightingScenarioData scenario, Action onSuccess, Action<string> onError, MaterialSwapLibrary materialSwapLibrary)
        {
            if (IsBaking)
            {
                onError?.Invoke("A bake is already in progress.");
                return false;
            }

            if (string.IsNullOrEmpty(geometryScenePath) || scenario == null)
            {
                onError?.Invoke("Geometry scene or lighting scenario is missing.");
                return false;
            }

            if (string.IsNullOrEmpty(scenario.lightingScenePath))
            {
                onError?.Invoke("The lighting scenario has no lighting scene assigned.");
                return false;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                onError?.Invoke("Bake cancelled.");
                return false;
            }

            int requestId = ++s_RequestId;
            s_ActiveRequest = requestId;
            s_GeometryPath = geometryScenePath;
            s_Scenario = scenario;
            s_BakeLibrary = materialSwapLibrary;
            s_OnSuccess = onSuccess;
            s_OnError = onError;
            s_BakeOwnsMaterials = false;
            IsBaking = true;
            Status = "Baking " + scenario.name + "...";

            try
            {
                LightingDataSceneBinder.BindSceneFile(geometryScenePath);
                var geometry = EditorSceneManager.OpenScene(geometryScenePath, OpenSceneMode.Single);
                ClearLightingData(geometry);
                LightingDataSceneBinder.BindSceneFile(scenario.lightingScenePath);
                var lighting = EditorSceneManager.OpenScene(scenario.lightingScenePath, OpenSceneMode.Additive);
                if (!lighting.IsValid())
                {
                    Fail(requestId, "Could not open the lighting scene.");
                    return false;
                }

                EditorSceneManager.SetActiveScene(lighting);
                ClearLightingData(lighting);
                scenario.hasRealtimeLights = SceneHasRealtimeOrMixedLights();
                EditorUtility.SetDirty(scenario);
                PrepareMaterials(geometry, scenario);

                Subscribe();
                bool started = Lightmapping.BakeAsync();
                if (s_ActiveRequest != requestId)
                    return true;

                if (!started)
                {
                    Unsubscribe();
                    Fail(requestId, "Unity could not start the bake.");
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Unsubscribe();
                Fail(requestId, exception.Message);
                return false;
            }
        }

        public static bool Import(string bakedScenePath, string geometryScenePath, ref LightingScenarioData scenario, Action onSuccess, Action<string> onError, bool promptToSave = true)
        {
            if (IsBaking)
            {
                onError?.Invoke("A bake is already in progress.");
                return false;
            }

            if (string.IsNullOrEmpty(bakedScenePath) || scenario == null)
            {
                onError?.Invoke("Lighting scene or scenario is missing.");
                return false;
            }

            if (promptToSave && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                onError?.Invoke("Import cancelled.");
                return false;
            }

            string scenarioAssetPath = AssetDatabase.GetAssetPath(scenario);
            if (string.IsNullOrEmpty(scenarioAssetPath))
            {
                const string message = "The scenario must be saved as an asset first.";
                Status = message;
                onError?.Invoke(message);
                return false;
            }

            try
            {
                string normalizedBaked = NormalizePath(bakedScenePath);
                LightingDataSceneBinder.BindSceneFile(normalizedBaked);
                var baked = EditorSceneManager.OpenScene(normalizedBaked, OpenSceneMode.Single);
                if (!baked.IsValid())
                {
                    const string message = "Could not open the lighting scene.";
                    Status = message;
                    onError?.Invoke(message);
                    return false;
                }

                scenario = ReloadScenario(scenarioAssetPath);
                scenario.lightingScenePath = normalizedBaked;
                scenario.lightingSceneName = Path.GetFileNameWithoutExtension(normalizedBaked);
                scenario.hasRealtimeLights = SceneHasRealtimeOrMixedLights();

                string normalizedGeometry = NormalizePath(geometryScenePath);
                if (!string.IsNullOrEmpty(normalizedGeometry))
                {
                    scenario.geometryScenePath = normalizedGeometry;
                    scenario.geometrySceneName = Path.GetFileNameWithoutExtension(normalizedGeometry);
                }

                EditorUtility.SetDirty(scenario);
                AddSceneToBuildSettings(normalizedBaked);
                AssetDatabase.SaveAssets();
                scenario = ReloadScenario(scenarioAssetPath);
                Status = "Lighting scene linked: " + scenario.lightingSceneName + ".";
                onSuccess?.Invoke();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Status = exception.Message;
                onError?.Invoke(exception.Message);
                return false;
            }
        }

        static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path != scenePath)
                    continue;

                if (!scenes[i].enabled)
                {
                    scenes[i] = new EditorBuildSettingsScene(scenePath, true);
                    EditorBuildSettings.scenes = scenes.ToArray();
                }

                return;
            }

            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static LightingScenarioData ReloadScenario(string assetPath)
        {
            var loaded = AssetDatabase.LoadAssetAtPath<LightingScenarioData>(assetPath);
            if (loaded == null)
                throw new InvalidOperationException("Could not reload lighting scenario asset.");
            return loaded;
        }

        static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return string.Empty;
            return path.Replace('\\', '/');
        }

        static void Subscribe()
        {
            if (s_Subscribed)
                return;

            Lightmapping.bakeCompleted += OnBakeCompleted;
            Lightmapping.bakeCancelled += OnBakeCancelled;
            s_Subscribed = true;
        }

        static void Unsubscribe()
        {
            if (!s_Subscribed)
                return;

            Lightmapping.bakeCompleted -= OnBakeCompleted;
            Lightmapping.bakeCancelled -= OnBakeCancelled;
            s_Subscribed = false;
        }

        static void OnBakeCompleted()
        {
            if (!IsBaking)
                return;

            IsBaking = false;
            s_ActiveRequest = 0;
            Unsubscribe();

            var scenario = s_Scenario;
            var geometryPath = s_GeometryPath;
            var success = s_OnSuccess;
            var error = s_OnError;
            s_OnSuccess = null;
            s_OnError = null;

            try
            {
                if (scenario == null)
                {
                    Status = "The lighting scenario was lost during the bake.";
                    error?.Invoke(Status);
                    return;
                }

                bool captured = Capture(geometryPath, scenario);
                RestoreBakeMaterials();
                SaveAndCloseLightingScene(geometryPath, scenario);
                if (!captured)
                {
                    Status = scenario.name + " has no valid textures or renderer indices. The previous scenario data was preserved.";
                    Debug.LogError(LightingScenarioApplier.MessagePrefix + Status);
                    error?.Invoke(Status);
                    return;
                }

                LightingScenarioApplier.ApplySkybox(scenario);
                AssetDatabase.SaveAssets();
                PreviewCapturedScenario(geometryPath, scenario);
                Status = "Bake complete: " + scenario.name;
                success?.Invoke();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Status = exception.Message;
                error?.Invoke(exception.Message);
            }
            finally
            {
                RestoreBakeMaterials();
                IsBaking = false;
            }
        }

        static void OnBakeCancelled()
        {
            if (!IsBaking)
                return;

            Unsubscribe();
            Fail(s_ActiveRequest, "Bake cancelled.");
        }

        static void Fail(int requestId, string message)
        {
            if (s_ActiveRequest != requestId && requestId != 0)
                return;

            RestoreBakeMaterials();
            IsBaking = false;
            s_ActiveRequest = 0;
            Status = message;
            Debug.LogError(LightingScenarioApplier.MessagePrefix + message);
            var error = s_OnError;
            s_OnSuccess = null;
            s_OnError = null;
            s_Scenario = null;
            s_BakeLibrary = null;
            error?.Invoke(message);
        }

        static void PrepareMaterials(Scene geometry, LightingScenarioData scenario)
        {
            s_BakeOwnsMaterials = false;
            MaterialSwapEditState.Clear();
            if (scenario == null)
                return;

            var data = MaterialSwapEditState.FindInScene(geometry);
            var library = data != null && data.materialSwapLibrary != null ? data.materialSwapLibrary : s_BakeLibrary;
            if (library == null)
                return;

            if (data != null && data.materialSwapLibrary != null)
                MaterialSwapEditState.Capture(data);
            else
                MaterialSwapEditState.Capture(geometry, library);

            s_BakeOwnsMaterials = true;
            MaterialSwapUtility.Apply(
                MaterialSwapUtility.Collect(geometry),
                library,
                scenario.useAlternateMaterials);
        }

        static void RestoreBakeMaterials()
        {
            if (!s_BakeOwnsMaterials)
                return;

            var geometry = SceneManager.GetSceneByPath(s_GeometryPath);
            var data = MaterialSwapEditState.FindInScene(geometry);
            if (data != null && data.materialSwapLibrary != null)
                MaterialSwapEditState.RestoreDefaults(data);
            else if (geometry.IsValid())
                MaterialSwapEditState.RestoreDefaults(geometry, s_BakeLibrary);
            else
                MaterialSwapEditState.Clear();

            s_BakeOwnsMaterials = false;
            s_BakeLibrary = null;
        }

        static void SaveAndCloseLightingScene(string geometryPath, LightingScenarioData scenario)
        {
            var geometry = SceneManager.GetSceneByPath(geometryPath);
            var lighting = SceneManager.GetSceneByPath(scenario.lightingScenePath);
            if (lighting.IsValid())
                LightingDataSceneBinder.BindLoadedScene(lighting);

            if (geometry.IsValid())
            {
                EditorSceneManager.SetActiveScene(geometry);
                EditorSceneManager.SaveScene(geometry);
            }

            if (lighting.IsValid() && lighting != geometry)
            {
                EditorSceneManager.SaveScene(lighting);
                EditorSceneManager.CloseScene(lighting, true);
            }
        }

        static void ClearLightingData(Scene scene)
        {
            if (scene.IsValid())
                Lightmapping.SetLightingDataAssetForScene(scene, null);
        }

        static bool SceneHasRealtimeOrMixedLights()
        {
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                var bakeType = lights[i].lightmapBakeType;
                if (bakeType == LightmapBakeType.Mixed || bakeType == LightmapBakeType.Realtime)
                    return true;
            }

            return false;
        }

        static bool Capture(string geometryScenePath, LightingScenarioData data)
        {
            var geometry = SceneManager.GetSceneByPath(geometryScenePath);
            if (!LightingScenarioApplier.TryCommitCapture(
                    data,
                    LightmapSettings.lightmaps,
                    CollectRendererInfos(geometry),
                    LightmapSettings.lightmapsMode,
                    RenderSettings.skybox))
                return false;

            data.geometryScenePath = geometryScenePath;
            data.geometrySceneName = geometry.IsValid() ? geometry.name : data.geometrySceneName;
            data.lightingSceneName = Path.GetFileNameWithoutExtension(data.lightingScenePath);
            ClearOwnedBakeData(data);
            EditorUtility.SetDirty(data);
            return true;
        }

        static void PreviewCapturedScenario(string geometryPath, LightingScenarioData scenario)
        {
            var geometry = SceneManager.GetSceneByPath(geometryPath);
            if (!geometry.IsValid() || scenario == null)
                return;

            var roots = geometry.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null)
                    continue;

                var data = roots[i].GetComponentInChildren<LevelLightmapData>(true);
                if (data == null)
                    continue;

                if (data.allowLoadingLightingScenes && !string.IsNullOrEmpty(scenario.lightingScenePath))
                {
                    LightingDataSceneBinder.BindSceneFile(scenario.lightingScenePath);
                    var lighting = EditorSceneManager.OpenScene(scenario.lightingScenePath, OpenSceneMode.Additive);
                    if (lighting.IsValid())
                        EditorSceneManager.SetActiveScene(lighting);
                }

                data.ApplyLightingScenario(scenario);
                return;
            }
        }

        public static bool Recover(string geometryScenePath, LightingScenarioData scenario, Action onSuccess, Action<string> onError, bool promptToSave = true)
        {
            if (IsBaking)
            {
                onError?.Invoke("A bake is already in progress.");
                return false;
            }

            if (string.IsNullOrEmpty(geometryScenePath) || scenario == null || string.IsNullOrEmpty(scenario.lightingScenePath))
            {
                onError?.Invoke("Geometry scene, lighting scene, or scenario is missing.");
                return false;
            }

            if (promptToSave && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                onError?.Invoke("Recovery cancelled.");
                return false;
            }

            string scenarioAssetPath = AssetDatabase.GetAssetPath(scenario);
            if (string.IsNullOrEmpty(scenarioAssetPath))
            {
                const string message = "The scenario must be saved as an asset first.";
                Status = message;
                onError?.Invoke(message);
                return false;
            }

            try
            {
                string normalizedGeometry = NormalizePath(geometryScenePath);
                LightingDataSceneBinder.BindSceneFile(normalizedGeometry);
                var geometry = EditorSceneManager.OpenScene(normalizedGeometry, OpenSceneMode.Single);
                if (!geometry.IsValid())
                {
                    const string message = "Could not open the geometry scene.";
                    Status = message;
                    onError?.Invoke(message);
                    return false;
                }

                string lightingPath = NormalizePath(scenario.lightingScenePath);
                LightingDataSceneBinder.BindSceneFile(lightingPath);
                var lighting = EditorSceneManager.OpenScene(lightingPath, OpenSceneMode.Additive);
                if (!lighting.IsValid())
                {
                    const string message = "Could not open the lighting scene.";
                    Status = message;
                    onError?.Invoke(message);
                    return false;
                }

                EditorSceneManager.SetActiveScene(lighting);
                scenario = ReloadScenario(scenarioAssetPath);
                if (!Capture(normalizedGeometry, scenario))
                {
                    Status = scenario.name + " has no compatible renderer associations. It needs to be baked again.";
                    onError?.Invoke(Status);
                    return false;
                }

                AssetDatabase.SaveAssets();
                PreviewCapturedScenario(normalizedGeometry, scenario);
                Status = "Recovered: " + scenario.name + ".";
                onSuccess?.Invoke();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Status = exception.Message;
                onError?.Invoke(exception.Message);
                return false;
            }
        }

        static LevelLightmapData.RendererInfo[] CollectRendererInfos(Scene geometry)
        {
            var infos = new List<LevelLightmapData.RendererInfo>();
            var seen = new HashSet<string>();
            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var terrains = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer.gameObject.scene != geometry || !IsLightmapped(renderer.lightmapIndex))
                    continue;
                TryAdd(infos, seen, renderer.transform, renderer.lightmapIndex, renderer.lightmapScaleOffset, false);
            }

            for (int i = 0; i < terrains.Length; i++)
            {
                var terrain = terrains[i];
                if (terrain.gameObject.scene != geometry || !IsLightmapped(terrain.lightmapIndex))
                    continue;
                TryAdd(infos, seen, terrain.transform, terrain.lightmapIndex, terrain.lightmapScaleOffset, true);
            }

            return infos.ToArray();
        }

        static void TryAdd(List<LevelLightmapData.RendererInfo> infos, HashSet<string> seen, Transform transform, int lightmapIndex, Vector4 scaleOffset, bool isTerrain)
        {
            var path = LightingScenarioApplier.GetHierarchyPath(transform);
            if (!seen.Add(path))
            {
                Debug.LogWarning(LightingScenarioApplier.MessagePrefix + "Duplicate hierarchy path '" + path + "'. Only the first baked object is stored.", transform);
                return;
            }

            infos.Add(new LevelLightmapData.RendererInfo
            {
                hierarchyPath = path,
                lightmapIndex = lightmapIndex,
                lightmapScaleOffset = scaleOffset,
                isTerrain = isTerrain
            });
        }

        static void ClearOwnedBakeData(LightingScenarioData data)
        {
            var path = AssetDatabase.GetAssetPath(data);
            if (string.IsNullOrEmpty(path))
                return;

            var assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < assets.Length; i++)
            {
                var asset = assets[i];
                if (asset == null || asset == data)
                    continue;
                if (asset is Texture || asset is LightProbes || asset is LightProbesAsset)
                    AssetDatabase.RemoveObjectFromAsset(asset);
            }
        }

        static bool IsLightmapped(int lightmapIndex)
        {
            return lightmapIndex >= 0 && lightmapIndex < 65534;
        }
    }
}
