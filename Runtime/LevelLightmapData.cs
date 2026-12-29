using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace LightingTools.LightmapSwitcher
{
    [ExecuteInEditMode]
    public class LevelLightmapData : MonoBehaviour
    {
        [Serializable]
        public class RendererInfo
        {
            public string hierarchyPath;
            public int lightmapIndex;
            public Vector4 lightmapScaleOffset;
            public bool isTerrain;
        }

        [FormerlySerializedAs("latestBuildHasReltimeLights")]
        public bool latestBuildHasRealtimeLights;

        [Tooltip("Load the scenario's lighting scene additively and set it as the active scene.")]
        public bool allowLoadingLightingScenes = false;

        public static Action<string, string> SwitchLightingSceneInEditor;

        public static Action<LevelLightmapData> BeforeEditorMaterialSwap;

        [FormerlySerializedAs("buildingMaterials")]
        [Tooltip("Optional Material Swap Library applied when switching lighting scenarios.")]
        public MaterialSwapLibrary materialSwapLibrary;

        [Tooltip("Enable this if lighting scenarios use different lightmap resolutions. Static batching must be off. When disabled, every scenario needs the same lightmap resolution.")]
        public bool applyLightmapScaleAndOffset = true;

        [SerializeField]
        List<LightingScenarioData> lightingScenariosData = new();

        public string currentLightingScenario = "";
        public string previousLightingScenario = "";

        [SerializeField]
        public int lightingScenariosCount;

        public bool verbose = false;

        Coroutine m_SwitchSceneCoroutine;
        LightingScenarioData m_Current;
        LightingScenarioData m_Requested;

        public static int ActiveApplies { get; private set; }

        public LightingScenarioData CurrentScenario => m_Current;

        public int ScenarioCount => lightingScenariosData == null ? 0 : lightingScenariosData.Count;

        public void SetScenarios(LightingScenarioData[] scenarios)
        {
            lightingScenariosData ??= new List<LightingScenarioData>();
            lightingScenariosData.Clear();
            if (scenarios != null)
            {
                for (int i = 0; i < scenarios.Length; i++)
                    lightingScenariosData.Add(scenarios[i]);
            }

            lightingScenariosCount = lightingScenariosData.Count;
        }

        public LightingScenarioData GetScenario(int index)
        {
            if (lightingScenariosData == null || index < 0 || index >= lightingScenariosData.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return lightingScenariosData[index];
        }

        public bool RequiresLightingScene(int index)
        {
            if (lightingScenariosData == null ||
                index < 0 ||
                index >= lightingScenariosData.Count)
                return false;

            return RequiresLightingScene(lightingScenariosData[index]);
        }

        public bool RequiresLightingScene(LightingScenarioData data)
        {
            return allowLoadingLightingScenes &&
                   data != null &&
                   !string.IsNullOrEmpty(data.lightingSceneName) &&
                   LightingScenarioApplier.IsApplicable(data);
        }

        public void LoadLightingScenario(int index)
        {
            if (lightingScenariosData == null || index < 0 || index >= lightingScenariosData.Count || lightingScenariosData[index] == null)
                throw new ArgumentOutOfRangeException(nameof(index));

            LoadLightingScenario(lightingScenariosData[index]);
        }

        public void LoadLightingScenario(string scenarioName)
        {
            if (lightingScenariosData == null)
            {
                Debug.LogError(LightingScenarioApplier.MessagePrefix + "Can't find lighting scenario with name (case sensitive) " + scenarioName);
                return;
            }

            LightingScenarioData data = null;
            for (int i = 0; i < lightingScenariosData.Count; i++)
            {
                var candidate = lightingScenariosData[i];
                if (candidate != null && candidate.name == scenarioName)
                {
                    data = candidate;
                    break;
                }
            }

            if (data == null)
            {
                Debug.LogError(LightingScenarioApplier.MessagePrefix + "Can't find lighting scenario with name (case sensitive) " + scenarioName);
                return;
            }

            LoadLightingScenario(data);
        }

        public void LoadLightingScenario(LightingScenarioData data)
        {
            if (data == null || ReferenceEquals(data, m_Current) || ReferenceEquals(data, m_Requested))
                return;

            if (!LightingScenarioApplier.IsApplicable(data))
            {
                Debug.LogWarning(LightingScenarioApplier.InvalidPresetMessage(data));
                return;
            }

            if (!Application.isPlaying)
            {
                BeginLightingSceneSwitch(data);
                ApplyLightingScenario(data);
                return;
            }

            if (m_SwitchSceneCoroutine != null)
                StopCoroutine(m_SwitchSceneCoroutine);

            m_SwitchSceneCoroutine = StartCoroutine(LoadLightingScenarioRoutine(data));
        }

        public IEnumerator LoadLightingScenarioRoutine(int index)
        {
            return LoadLightingScenarioRoutine(index, null);
        }

        public IEnumerator LoadLightingScenarioRoutine(int index, Action<float> onSceneLoadProgress)
        {
            var data = GetScenario(index);
            return LoadLightingScenarioRoutine(data, onSceneLoadProgress);
        }

        public IEnumerator LoadLightingScenarioRoutine(LightingScenarioData data)
        {
            return LoadLightingScenarioRoutine(data, null);
        }

        public IEnumerator LoadLightingScenarioRoutine(
            LightingScenarioData data,
            Action<float> onSceneLoadProgress)
        {
            if (data == null)
                yield break;

            if (ReferenceEquals(data, m_Current))
            {
                onSceneLoadProgress?.Invoke(1f);
                yield break;
            }

            if (ReferenceEquals(data, m_Requested))
                yield break;

            if (!LightingScenarioApplier.IsApplicable(data))
            {
                Debug.LogWarning(LightingScenarioApplier.InvalidPresetMessage(data));
                yield break;
            }

            m_Requested = data;
            ActiveApplies++;
            try
            {
                bool hasLightingScene = RequiresLightingScene(data);
                if (hasLightingScene)
                {
                    string previousScene = m_Current != null ? m_Current.lightingSceneName : null;
                    yield return SwitchSceneCoroutine(previousScene, data.lightingSceneName, onSceneLoadProgress);
                }
                else
                {
                    onSceneLoadProgress?.Invoke(1f);
                }

                if (!ReferenceEquals(m_Requested, data))
                    yield break;

                ApplyCapturedLighting(data);
                if (materialSwapLibrary != null && gameObject.scene.IsValid())
                    yield return MaterialSwapUtility.ApplyOverFrames(gameObject.scene, materialSwapLibrary, data.useAlternateMaterials);

                if (hasLightingScene &&
                    Application.isPlaying)
                    yield return RetetrahedralizeLoadedProbes();
            }
            finally
            {
                if (ReferenceEquals(m_Requested, data))
                    m_Requested = null;
                ActiveApplies--;
            }
        }

        static IEnumerator RetetrahedralizeLoadedProbes()
        {
            yield return null;
            LightProbes probes = LightmapSettings.lightProbes;
            if (probes != null &&
                probes.count > 0)
                LightProbes.Tetrahedralize();
        }

        void BeginLightingSceneSwitch(LightingScenarioData data)
        {
            if (!allowLoadingLightingScenes || string.IsNullOrEmpty(data.lightingSceneName))
                return;

            string previousScene = m_Current != null ? m_Current.lightingSceneName : null;
            SwitchLightingScene(previousScene, data);
        }

        public void LoadLightingScenarioData(LightingScenarioData data)
        {
            LoadLightingScenario(data);
        }

        public void ApplyLightingScenario(LightingScenarioData data)
        {
            if (data == null)
                return;

            ApplyCapturedLighting(data);
            ApplyMaterials(data);
        }

        void ApplyCapturedLighting(LightingScenarioData data)
        {
            previousLightingScenario = currentLightingScenario;
            currentLightingScenario = data.name ?? string.Empty;
            m_Current = data;
            latestBuildHasRealtimeLights = data.hasRealtimeLights;
            LightingScenarioApplier.ApplyLightmapSettings(data);
            ApplyRendererAssociations(data);
            LightingScenarioApplier.ApplySkybox(data);
        }

        void ApplyRendererAssociations(LightingScenarioData data)
        {
            if (data.rendererInfos == null || data.rendererInfos.Length == 0)
                return;

            var scene = gameObject.scene;
            if (!scene.IsValid())
                return;

            LightingScenarioApplier.Apply(
                data.rendererInfos,
                LightingScenarioApplier.CollectRenderers(scene),
                LightingScenarioApplier.CollectTerrains(scene),
                applyLightmapScaleAndOffset);
        }

        void ApplyMaterials(LightingScenarioData data)
        {
            if (materialSwapLibrary == null)
                return;

            var scene = gameObject.scene;
            if (!scene.IsValid())
                return;

            if (!Application.isPlaying)
                BeforeEditorMaterialSwap?.Invoke(this);

            MaterialSwapUtility.Apply(MaterialSwapUtility.Collect(scene), materialSwapLibrary, data.useAlternateMaterials);
        }

#if UNITY_EDITOR
        UnityEngine.Rendering.SphericalHarmonicsL2[] cachedBakedProbeData;

        public void OnEnteredPlayMode_EditorOnly()
        {
            var probes = LightmapSettings.lightProbes;
            if (probes == null)
                return;

            cachedBakedProbeData = probes.bakedProbes;
            if (verbose)
                Debug.Log(LightingScenarioApplier.MessagePrefix + "Caching editor lightProbes");
        }

        public void OnExitingPlayMode_EditorOnly()
        {
            var probes = LightmapSettings.lightProbes;
            if (cachedBakedProbeData == null || probes == null || probes.bakedProbes == null)
                return;
            if (probes.bakedProbes.Length != cachedBakedProbeData.Length)
                return;

            probes.bakedProbes = cachedBakedProbeData;
            if (verbose)
                Debug.Log(LightingScenarioApplier.MessagePrefix + "Restoring editor lightProbes");
        }
#endif

        void SwitchLightingScene(string previousScene, LightingScenarioData data)
        {
            if (Application.isPlaying)
            {
                if (m_SwitchSceneCoroutine != null)
                    StopCoroutine(m_SwitchSceneCoroutine);

                m_SwitchSceneCoroutine = StartCoroutine(SwitchSceneCoroutine(previousScene, data.lightingSceneName));
                return;
            }

            SwitchLightingSceneInEditor?.Invoke(previousScene, data.lightingScenePath);
        }

        static float NormalizeSceneLoadProgress(float rawProgress)
        {
            return Mathf.Clamp01(rawProgress / 0.9f);
        }

        IEnumerator SwitchSceneCoroutine(
            string sceneToUnload,
            string sceneToLoad,
            Action<float> onSceneLoadProgress = null)
        {
            Scene loaded = default;
            if (!string.IsNullOrEmpty(sceneToLoad))
            {
                loaded = SceneManager.GetSceneByName(sceneToLoad);
                if (!loaded.IsValid() || !loaded.isLoaded)
                {
                    onSceneLoadProgress?.Invoke(0f);
                    var load = SceneManager.LoadSceneAsync(sceneToLoad, LoadSceneMode.Additive);
                    if (load != null)
                    {
                        while (!load.isDone)
                        {
                            onSceneLoadProgress?.Invoke(NormalizeSceneLoadProgress(load.progress));
                            yield return null;
                        }
                    }

                    loaded = SceneManager.GetSceneByName(sceneToLoad);
                }

                if (loaded.IsValid() && loaded.isLoaded)
                    SceneManager.SetActiveScene(loaded);
                else
                    Debug.LogWarning(LightingScenarioApplier.MessagePrefix + "Could not load lighting scene " + sceneToLoad);
            }

            if (!string.IsNullOrEmpty(sceneToUnload) && sceneToUnload != sceneToLoad)
            {
                var previous = SceneManager.GetSceneByName(sceneToUnload);
                if (previous.IsValid() &&
                    previous.isLoaded &&
                    previous != SceneManager.GetActiveScene())
                {
                    var unload = SceneManager.UnloadSceneAsync(previous);
                    if (unload != null)
                    {
                        while (!unload.isDone)
                            yield return null;
                    }
                }
            }

            if (loaded.IsValid() && loaded.isLoaded)
                onSceneLoadProgress?.Invoke(1f);
        }
    }
}
