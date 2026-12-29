using LightingTools.LightmapSwitcher;
using UnityEditor;
using UnityEngine;

namespace LightingTools.LightmapSwitcher.Editor
{
    [CustomEditor(typeof(LevelLightmapData))]
    public class LevelLightmapDataEditor : UnityEditor.Editor
    {
        SerializedProperty m_LightingScenariosData;
        SerializedProperty m_AllowLoadingLightingScenes;
        SerializedProperty m_ApplyLightmapScaleAndOffset;
        SerializedProperty m_Verbose;
        SerializedProperty m_LatestBuildHasRealtimeLights;
        SerializedProperty m_MaterialSwapLibrary;

        void OnEnable()
        {
            m_LightingScenariosData = serializedObject.FindProperty("lightingScenariosData");
            m_AllowLoadingLightingScenes = serializedObject.FindProperty("allowLoadingLightingScenes");
            m_ApplyLightmapScaleAndOffset = serializedObject.FindProperty("applyLightmapScaleAndOffset");
            m_Verbose = serializedObject.FindProperty("verbose");
            m_LatestBuildHasRealtimeLights = serializedObject.FindProperty("latestBuildHasRealtimeLights");
            m_MaterialSwapLibrary = serializedObject.FindProperty("materialSwapLibrary");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(m_MaterialSwapLibrary);
            EditorGUILayout.PropertyField(m_AllowLoadingLightingScenes);
            EditorGUILayout.PropertyField(m_ApplyLightmapScaleAndOffset);
            EditorGUILayout.PropertyField(m_Verbose);
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.PropertyField(m_LatestBuildHasRealtimeLights);
            EditorGUILayout.PropertyField(m_LightingScenariosData, new GUIContent("Lighting Scenarios"), true);
            EditorGUI.EndDisabledGroup();

            serializedObject.ApplyModifiedProperties();

            if (GUILayout.Button("Open Lighting Scenarios"))
                LightingScenarioWindow.Open();
        }
    }
}
