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
    public class LightingScenarioWindow : EditorWindow
    {
        [SerializeField] LightingScenarioCatalog m_Catalog;
        [SerializeField] SceneAsset m_GeometryScene;
        [SerializeField] SceneAsset m_TargetScene;
        [SerializeField] List<LightingScenarioCatalog.ScenarioEntry> m_Entries = new();
        [SerializeField] Vector2 m_Scroll;

        readonly List<int> m_BakeQueue = new();
        MaterialSwapLibrary m_QueuedLibrary;
        bool m_HasQueuedLibrary;
        string m_Status = string.Empty;

        static Texture s_ScenarioIcon;
        static GUIContent s_LightmapsLinked;
        static GUIContent s_LightmapsMissing;
        static GUIStyle s_LightmapsLinkedStyle;
        static GUIStyle s_LightmapsMissingStyle;

        [MenuItem("Tools/Lightmap Switcher/Lighting Scenarios", false, 149)]
        public static void Open()
        {
            Open(null);
        }

        public static void Open(LightingScenarioCatalog catalog)
        {
            var window = GetWindow<LightingScenarioWindow>("Lighting Scenarios");
            window.minSize = new Vector2(460, 560);
            if (catalog != null)
                window.LoadCatalog(catalog);
        }

        public void LoadCatalog(LightingScenarioCatalog catalog)
        {
            m_Catalog = catalog;
            if (catalog == null)
                return;

            m_GeometryScene = catalog.geometryScene;
            m_TargetScene = catalog.targetScene;
            m_Entries = new List<LightingScenarioCatalog.ScenarioEntry>();
            if (catalog.scenarios != null)
            {
                for (int i = 0; i < catalog.scenarios.Count; i++)
                {
                    var entry = catalog.scenarios[i];
                    if (entry == null)
                        continue;

                    m_Entries.Add(new LightingScenarioCatalog.ScenarioEntry
                    {
                        name = entry.name,
                        lightingScene = entry.lightingScene,
                        scenario = entry.scenario
                    });
                }
            }

            Repaint();
        }

        void SaveToCatalog()
        {
            if (m_Catalog == null)
                return;

            Undo.RecordObject(m_Catalog, "Save Lighting Scenario Catalog");
            m_Catalog.geometryScene = m_GeometryScene;
            m_Catalog.targetScene = m_TargetScene;
            m_Catalog.scenarios = new List<LightingScenarioCatalog.ScenarioEntry>(m_Entries.Count);
            for (int i = 0; i < m_Entries.Count; i++)
            {
                var entry = m_Entries[i];
                if (entry == null)
                    continue;

                m_Catalog.scenarios.Add(new LightingScenarioCatalog.ScenarioEntry
                {
                    name = entry.name,
                    lightingScene = entry.lightingScene,
                    scenario = entry.scenario
                });
            }

            EditorUtility.SetDirty(m_Catalog);
            AssetDatabase.SaveAssets();
            m_Status = "Saved to catalog: " + m_Catalog.name + ".";
        }

        void OnEnable()
        {
            m_Entries ??= new List<LightingScenarioCatalog.ScenarioEntry>();
            if (m_Entries.Count == 0)
                m_Entries.Add(new LightingScenarioCatalog.ScenarioEntry());
        }

        void Update()
        {
            if (LightingScenarioBaker.IsBaking)
                Repaint();
        }

        void OnGUI()
        {
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            EditorGUILayout.LabelField("Lighting Scenarios", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Scenarios are stored in the listed order inside LevelLightmapData. Baking combines the Geometry Scene with each Lighting Scene. If Target Scene is empty, the Geometry Scene holds the LevelLightmapData component.",
                MessageType.None);

            EditorGUI.BeginChangeCheck();
            var selectedCatalog = (LightingScenarioCatalog)EditorGUILayout.ObjectField("Catalog", m_Catalog, typeof(LightingScenarioCatalog), false);
            if (EditorGUI.EndChangeCheck())
                LoadCatalog(selectedCatalog);

            bool baking = LightingScenarioBaker.IsBaking;
            EditorGUI.BeginDisabledGroup(baking || m_Catalog == null);
            if (GUILayout.Button("Save to Catalog"))
                SaveToCatalog();
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space();
            m_GeometryScene = (SceneAsset)EditorGUILayout.ObjectField("Geometry Scene", m_GeometryScene, typeof(SceneAsset), false);
            m_TargetScene = (SceneAsset)EditorGUILayout.ObjectField("Target Scene (Optional)", m_TargetScene, typeof(SceneAsset), false);
            EditorGUILayout.Space();

            int pendingRemoveIndex = -1;
            int pendingMoveFrom = -1;
            int pendingMoveTo = -1;

            for (int i = 0; i < m_Entries.Count; i++)
            {
                DrawEntry(i, baking, out bool remove, out int moveDelta);
                if (remove)
                    pendingRemoveIndex = i;
                else if (moveDelta != 0)
                {
                    pendingMoveFrom = i;
                    pendingMoveTo = i + moveDelta;
                }
            }

            if (pendingRemoveIndex >= 0 && pendingRemoveIndex < m_Entries.Count)
            {
                m_Entries.RemoveAt(pendingRemoveIndex);
                Repaint();
            }
            else if (pendingMoveFrom >= 0 && pendingMoveTo >= 0 && pendingMoveTo < m_Entries.Count)
            {
                var moved = m_Entries[pendingMoveFrom];
                m_Entries.RemoveAt(pendingMoveFrom);
                m_Entries.Insert(pendingMoveTo, moved);
                Repaint();
            }

            EditorGUI.BeginDisabledGroup(baking);
            if (GUILayout.Button("+ Add Scenario"))
                m_Entries.Add(new LightingScenarioCatalog.ScenarioEntry());

            EditorGUILayout.Space();
            if (GUILayout.Button("Link All Scenes"))
                ImportAll();
            if (GUILayout.Button("Bake All Scenarios"))
                BakeAll();
            if (GUILayout.Button("Setup LevelLightmapData"))
                EnsureComponent();
            EditorGUI.EndDisabledGroup();

            if (baking)
            {
                var rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
                EditorGUI.ProgressBar(rect, Lightmapping.buildProgress, LightingScenarioBaker.Status);
            }
            else if (!string.IsNullOrEmpty(m_Status))
            {
                EditorGUILayout.HelpBox(m_Status, MessageType.Info);
            }

            EditorGUILayout.EndScrollView();
        }

        void DrawEntry(int index, bool baking, out bool remove, out int moveDelta)
        {
            EnsureGuiContent();
            remove = false;
            moveDelta = 0;

            var entry = m_Entries[index];
            if (entry == null)
            {
                entry = new LightingScenarioCatalog.ScenarioEntry();
                m_Entries[index] = entry;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(s_ScenarioIcon, GUILayout.Width(18), GUILayout.Height(18));
            entry.name = EditorGUILayout.TextField(entry.name);

            EditorGUI.BeginDisabledGroup(baking || index == 0);
            if (GUILayout.Button("\u25B2", GUILayout.Width(24)))
                moveDelta = -1;
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(baking || index >= m_Entries.Count - 1);
            if (GUILayout.Button("\u25BC", GUILayout.Width(24)))
                moveDelta = 1;
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(baking);
            if (GUILayout.Button("\u00D7", GUILayout.Width(24)))
                remove = true;
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            entry.lightingScene = (SceneAsset)EditorGUILayout.ObjectField("Lighting Scene", entry.lightingScene, typeof(SceneAsset), false);
            entry.scenario = (LightingScenarioData)EditorGUILayout.ObjectField("Scenario Data", entry.scenario, typeof(LightingScenarioData), false);

            bool linked = entry.scenario != null && LightingScenarioApplier.IsApplicable(entry.scenario);
            DrawLightmapLinkStatus(linked);

            EditorGUI.BeginDisabledGroup(baking);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Open"))
                OpenEntry(index);
            if (GUILayout.Button("Bake & Save"))
                BakeSingle(index);
            if (GUILayout.Button("Recover"))
                RecoverSingle(index);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Link Scene"))
                ImportSingle(index);
            if (GUILayout.Button("Preview"))
                Preview(index);
            EditorGUILayout.EndHorizontal();
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(2);
        }

        static void EnsureGuiContent()
        {
            if (s_LightmapsLinked != null)
                return;

            s_ScenarioIcon = EditorGUIUtility.IconContent("LightmapEditor.WindowTitle").image;

            s_LightmapsLinked = new GUIContent(EditorGUIUtility.IconContent("TestPassed"))
            {
                text = " Lightmaps linked"
            };

            s_LightmapsMissing = new GUIContent(EditorGUIUtility.IconContent("console.erroricon.sml"))
            {
                text = " No lightmaps linked"
            };

            s_LightmapsLinkedStyle = new GUIStyle(EditorStyles.label);
            s_LightmapsLinkedStyle.normal.textColor = new Color(0.45f, 0.88f, 0.45f);

            s_LightmapsMissingStyle = new GUIStyle(EditorStyles.label);
            s_LightmapsMissingStyle.normal.textColor = new Color(1f, 0.42f, 0.42f);
            s_LightmapsMissingStyle.fontStyle = FontStyle.Bold;
        }

        static void DrawLightmapLinkStatus(bool linked)
        {
            EnsureGuiContent();
            EditorGUILayout.LabelField(
                linked ? s_LightmapsLinked : s_LightmapsMissing,
                linked ? s_LightmapsLinkedStyle : s_LightmapsMissingStyle);
        }

        string GetEntryDisplayName(int index)
        {
            if (index >= 0 && index < m_Entries.Count && m_Entries[index] != null)
            {
                var entry = m_Entries[index];
                if (!string.IsNullOrWhiteSpace(entry.name))
                    return entry.name.Trim();
                if (entry.lightingScene != null)
                    return entry.lightingScene.name;
                if (entry.scenario != null)
                    return entry.scenario.name;
            }

            return "Scenario " + (index + 1);
        }

        static string SanitizeFileName(string rawName, int fallbackIndex)
        {
            string trimmed = string.IsNullOrWhiteSpace(rawName) ? string.Empty : rawName.Trim();
            if (trimmed.Length == 0)
                return "Scenario_" + (fallbackIndex + 1);

            var invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < invalid.Length; i++)
                trimmed = trimmed.Replace(invalid[i], '_');

            return string.IsNullOrWhiteSpace(trimmed) ? "Scenario_" + (fallbackIndex + 1) : trimmed;
        }

        void OpenEntry(int index)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                m_Status = "Cancelled.";
                return;
            }

            if (!PrepareScenario(index, out var scenario, true))
                return;

            string geometryPath = AssetDatabase.GetAssetPath(m_GeometryScene);
            LightingDataSceneBinder.BindSceneFile(geometryPath);
            var geometry = EditorSceneManager.OpenScene(geometryPath, OpenSceneMode.Single);
            LightingDataSceneBinder.BindSceneFile(scenario.lightingScenePath);
            var lighting = EditorSceneManager.OpenScene(scenario.lightingScenePath, OpenSceneMode.Additive);
            if (!lighting.IsValid())
            {
                m_Status = "Could not open the lighting scene.";
                return;
            }

            EditorSceneManager.SetActiveScene(lighting);
            var data = FindLevelLightmap(geometry);
            if (data != null)
                data.LoadLightingScenario(scenario);

            m_Status = "Opened " + GetEntryDisplayName(index) + ".";
        }

        void RecoverSingle(int index)
        {
            if (!PrepareScenario(index, out var scenario, true))
                return;

            LightingScenarioBaker.Recover(
                AssetDatabase.GetAssetPath(m_GeometryScene),
                scenario,
                () =>
                {
                    if (this == null)
                        return;

                    if (index >= 0 && index < m_Entries.Count && m_Entries[index] != null)
                        m_Entries[index].scenario = scenario;
                    m_Status = LightingScenarioBaker.Status;
                    Repaint();
                },
                OnBakeError);
        }

        static LevelLightmapData FindLevelLightmap(Scene scene)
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
                    return data;
            }

            return null;
        }

        void BakeSingle(int index)
        {
            m_BakeQueue.Clear();
            m_BakeQueue.Add(index);
            BeginBakeQueue();
        }

        void ImportSingle(int index)
        {
            m_BakeQueue.Clear();
            m_BakeQueue.Add(index);
            ImportNext();
        }

        void ImportAll()
        {
            m_BakeQueue.Clear();
            if (m_GeometryScene == null)
            {
                m_Status = "Select a Geometry Scene first.";
                return;
            }

            for (int i = 0; i < m_Entries.Count; i++)
            {
                if (m_Entries[i] != null && m_Entries[i].lightingScene != null)
                    m_BakeQueue.Add(i);
            }

            if (m_BakeQueue.Count == 0)
            {
                m_Status = "Assign at least one Lighting Scene.";
                return;
            }

            ImportNext();
        }

        void BakeAll()
        {
            m_BakeQueue.Clear();
            if (m_GeometryScene == null)
            {
                m_Status = "Select a Geometry Scene first.";
                return;
            }

            for (int i = 0; i < m_Entries.Count; i++)
            {
                if (m_Entries[i] != null && m_Entries[i].lightingScene != null)
                    m_BakeQueue.Add(i);
            }

            if (m_BakeQueue.Count == 0)
            {
                m_Status = "Assign at least one Lighting Scene.";
                return;
            }

            BeginBakeQueue();
        }

        void BeginBakeQueue()
        {
            m_HasQueuedLibrary = true;
            m_QueuedLibrary = ResolveMaterialSwapLibrary();
            BakeNext();
        }

        void BakeNext()
        {
            if (m_BakeQueue.Count == 0)
                return;

            int index = m_BakeQueue[0];
            m_BakeQueue.RemoveAt(0);
            if (!PrepareScenario(index, out var scenario, true))
            {
                m_BakeQueue.Clear();
                m_HasQueuedLibrary = false;
                return;
            }

            var library = m_HasQueuedLibrary ? m_QueuedLibrary : ResolveMaterialSwapLibrary();
            LightingScenarioBaker.Bake(
                AssetDatabase.GetAssetPath(m_GeometryScene),
                scenario,
                OnBakeFinished,
                OnBakeError,
                library);
        }

        void ImportNext()
        {
            if (m_BakeQueue.Count == 0)
                return;

            int index = m_BakeQueue[0];
            m_BakeQueue.RemoveAt(0);
            if (!PrepareScenario(index, out var scenario, false))
            {
                m_BakeQueue.Clear();
                return;
            }

            LightingScenarioBaker.Import(
                AssetDatabase.GetAssetPath(m_Entries[index].lightingScene),
                AssetDatabase.GetAssetPath(m_GeometryScene),
                ref scenario,
                OnImportFinished,
                OnBakeError);
            m_Entries[index].scenario = scenario;
        }

        void OnImportFinished()
        {
            if (this == null)
                return;

            m_Status = LightingScenarioBaker.Status;
            if (m_BakeQueue.Count > 0)
                ImportNext();
            Repaint();
        }

        void OnBakeFinished()
        {
            if (this == null)
                return;

            m_Status = LightingScenarioBaker.Status;
            if (m_BakeQueue.Count > 0)
                BakeNext();
            else
            {
                m_HasQueuedLibrary = false;
                m_QueuedLibrary = null;
            }

            Repaint();
        }

        void OnBakeError(string message)
        {
            if (this == null)
                return;

            m_BakeQueue.Clear();
            m_HasQueuedLibrary = false;
            m_QueuedLibrary = null;
            m_Status = message;
            Repaint();
        }

        bool PrepareScenario(int index, out LightingScenarioData scenario, bool assignLightingScene)
        {
            scenario = null;
            if (m_GeometryScene == null)
            {
                m_Status = "Select a Geometry Scene first.";
                return false;
            }

            if (index < 0 || index >= m_Entries.Count || m_Entries[index] == null || m_Entries[index].lightingScene == null)
            {
                m_Status = "Missing Lighting Scene for " + GetEntryDisplayName(index) + ".";
                return false;
            }

            try
            {
                var entry = m_Entries[index];
                string geometryPath = AssetDatabase.GetAssetPath(m_GeometryScene);
                string lightingPath = AssetDatabase.GetAssetPath(entry.lightingScene);
                string assetName = SanitizeFileName(GetEntryDisplayName(index), index);

                scenario = entry.scenario != null ? entry.scenario : CreateScenarioAsset(geometryPath, assetName);
                scenario.geometryScenePath = geometryPath;
                scenario.geometrySceneName = m_GeometryScene.name;
                if (assignLightingScene)
                {
                    scenario.lightingScenePath = lightingPath;
                    scenario.lightingSceneName = entry.lightingScene.name;
                }

                EditorUtility.SetDirty(scenario);
                entry.scenario = scenario;
                return true;
            }
            catch (Exception exception)
            {
                m_Status = exception.Message;
                return false;
            }
        }

        static LightingScenarioData CreateScenarioAsset(string geometryPath, string presetName)
        {
            string directory = Path.GetDirectoryName(geometryPath);
            if (string.IsNullOrEmpty(directory))
                throw new InvalidOperationException("The geometry scene does not belong to a valid folder.");

            directory = directory.Replace('\\', '/');
            string folder = directory + "/LightingScenarios";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(directory, "LightingScenarios");

            string assetPath = folder + "/" + presetName + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<LightingScenarioData>(assetPath);
            if (existing != null)
                return existing;

            var created = CreateInstance<LightingScenarioData>();
            AssetDatabase.CreateAsset(created, assetPath);
            return created;
        }

        void Preview(int index)
        {
            if (index < 0 || index >= m_Entries.Count || m_Entries[index] == null || m_Entries[index].scenario == null)
            {
                m_Status = "No scenario data available for " + GetEntryDisplayName(index) + ".";
                return;
            }

            var data = FindPreviewData();
            if (data == null)
            {
                if (m_Status != "Cancelled.")
                {
                    m_Status = m_TargetScene != null
                        ? "The Target Scene does not contain a LevelLightmapData component."
                        : "The open scene does not contain a LevelLightmapData component.";
                }

                return;
            }

            data.LoadLightingScenario(m_Entries[index].scenario);
            m_Status = "Previewing " + GetEntryDisplayName(index) + ".";
        }

        LevelLightmapData FindPreviewData()
        {
            if (m_TargetScene == null)
                return FindFirstObjectByType<LevelLightmapData>(FindObjectsInactive.Include);

            string path = AssetDatabase.GetAssetPath(m_TargetScene);
            var scene = SceneManager.GetSceneByPath(path);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    m_Status = "Cancelled.";
                    return null;
                }

                LightingDataSceneBinder.BindSceneFile(path);
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            }

            return FindLevelLightmap(scene);
        }

        MaterialSwapLibrary ResolveMaterialSwapLibrary()
        {
            if (m_TargetScene == null || m_TargetScene == m_GeometryScene)
                return null;

            string path = AssetDatabase.GetAssetPath(m_TargetScene);
            if (string.IsNullOrEmpty(path))
                return null;

            var scene = SceneManager.GetSceneByPath(path);
            bool opened = false;
            if (!scene.IsValid() || !scene.isLoaded)
            {
                LightingDataSceneBinder.BindSceneFile(path);
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                opened = scene.IsValid() && scene.isLoaded;
            }

            var data = FindLevelLightmap(scene);
            var library = data != null ? data.materialSwapLibrary : null;
            if (opened)
                EditorSceneManager.CloseScene(scene, true);

            return library;
        }

        void EnsureComponent()
        {
            if (m_GeometryScene == null)
            {
                m_Status = "Select a Geometry Scene first.";
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                m_Status = "Cancelled.";
                return;
            }

            var scenarios = new List<LightingScenarioData>();
            for (int i = 0; i < m_Entries.Count; i++)
            {
                var entry = m_Entries[i];
                if (entry == null || entry.lightingScene == null)
                    continue;
                if (!PrepareScenario(i, out var prepared, false))
                    return;
                if (prepared != null)
                    scenarios.Add(prepared);
            }

            var componentScene = m_TargetScene != null ? m_TargetScene : m_GeometryScene;
            string componentPath = AssetDatabase.GetAssetPath(componentScene);
            LightingDataSceneBinder.BindSceneFile(componentPath);
            EditorSceneManager.OpenScene(componentPath, OpenSceneMode.Single);

            var existing = FindObjectsByType<LevelLightmapData>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            LevelLightmapData data;
            if (existing.Length > 0)
            {
                data = existing[0];
            }
            else
            {
                var go = new GameObject("Lighting");
                Undo.RegisterCreatedObjectUndo(go, "Add LevelLightmapData");
                data = go.AddComponent<LevelLightmapData>();
            }

            Undo.RecordObject(data, "Assign lighting scenarios");
            data.allowLoadingLightingScenes = true;
            data.SetScenarios(scenarios.ToArray());
            EditorUtility.SetDirty(data);
            EditorSceneManager.MarkSceneDirty(data.gameObject.scene);
            m_Status = existing.Length > 1
                ? "Multiple LevelLightmapData components found. Updated the first one in " + componentScene.name + "."
                : "LevelLightmapData is ready in " + componentScene.name + ".";
        }
    }
}
