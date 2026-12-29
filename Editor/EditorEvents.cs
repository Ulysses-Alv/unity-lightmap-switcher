using LightingTools.LightmapSwitcher;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightingTools.LightmapSwitcher.Editor
{
    [InitializeOnLoad]
    public static class EditorEvents
    {
        static EditorEvents()
        {
            EditorApplication.playModeStateChanged += PlayModeChange;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            ObjectChangeEvents.changesPublished += OnObjectChanges;
            LevelLightmapData.SwitchLightingSceneInEditor = SwitchLightingSceneInEditor;
            LevelLightmapData.BeforeEditorMaterialSwap = MaterialSwapEditState.CaptureIfNeeded;
        }

        static void OnObjectChanges(ref ObjectChangeEventStream stream)
        {
            for (int i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.ChangeGameObjectOrComponentProperties)
                    continue;

                stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var change);
                var target = EditorUtility.InstanceIDToObject(change.instanceId);
                var gameObject = target as GameObject;
                if (gameObject == null && target is Component component)
                    gameObject = component.gameObject;
                if (gameObject != null)
                    LightingScenarioDynamicRestore.TryRestore(gameObject);
            }
        }

        static void OnSceneSaving(Scene scene, string path)
        {
            if (LightingScenarioBaker.IsBaking)
                return;
            if (!MaterialSwapEditState.HasCapture || MaterialSwapEditState.CapturedScene != scene)
                return;

            MaterialSwapEditState.RestoreCaptured(scene);
        }

        static void SwitchLightingSceneInEditor(string previousSceneName, string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath))
                return;

            var loaded = SceneManager.GetSceneByPath(scenePath);
            if (!loaded.IsValid() || !loaded.isLoaded)
            {
                LightingDataSceneBinder.BindSceneFile(scenePath);
                loaded = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            }

            if (!loaded.IsValid() || !loaded.isLoaded)
                return;

            EditorSceneManager.SetActiveScene(loaded);

            if (string.IsNullOrEmpty(previousSceneName))
                return;

            var previous = SceneManager.GetSceneByName(previousSceneName);
            if (!previous.IsValid() || !previous.isLoaded || previous == loaded)
                return;

            EditorSceneManager.CloseScene(previous, true);
        }

        static void PlayModeChange(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode && state != PlayModeStateChange.ExitingPlayMode)
                return;

            var lightmapData = UnityEngine.Object.FindObjectsByType<LevelLightmapData>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < lightmapData.Length; i++)
            {
                var data = lightmapData[i];
                if (data == null)
                    continue;

                if (state == PlayModeStateChange.EnteredPlayMode)
                    data.OnEnteredPlayMode_EditorOnly();
                else
                    data.OnExitingPlayMode_EditorOnly();
            }
        }
    }
}
