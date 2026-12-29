using LightingTools.LightmapSwitcher;
using UnityEditor;
using UnityEngine;

namespace LightingTools.LightmapSwitcher.Editor
{
    [CustomEditor(typeof(LightingScenarioData))]
    public class LightingScenarioDataEditor : UnityEditor.Editor
    {
        SerializedProperty m_GeometrySceneName;
        SerializedProperty m_LightingSceneName;
        SerializedProperty m_GeometryScenePath;
        SerializedProperty m_LightingScenePath;
        SerializedProperty m_StoreRendererInfos;
        SerializedProperty m_LightmapsMode;
        SerializedProperty m_Lightmaps;
        SerializedProperty m_LightProbes;
        SerializedProperty m_RendererInfos;
        SerializedProperty m_ReflectionProbes;
        SerializedProperty m_HasRealtimeLights;
        SerializedProperty m_UseAlternateMaterials;

        void OnEnable()
        {
            m_GeometrySceneName = serializedObject.FindProperty("geometrySceneName");
            m_LightingSceneName = serializedObject.FindProperty("lightingSceneName");
            m_GeometryScenePath = serializedObject.FindProperty("geometryScenePath");
            m_LightingScenePath = serializedObject.FindProperty("lightingScenePath");
            m_StoreRendererInfos = serializedObject.FindProperty("storeRendererInfos");
            m_LightmapsMode = serializedObject.FindProperty("lightmapsMode");
            m_Lightmaps = serializedObject.FindProperty("lightmaps");
            m_LightProbes = serializedObject.FindProperty("lightProbesAsset");
            m_RendererInfos = serializedObject.FindProperty("rendererInfos");
            m_ReflectionProbes = serializedObject.FindProperty("reflectionProbes");
            m_HasRealtimeLights = serializedObject.FindProperty("hasRealtimeLights");
            m_UseAlternateMaterials = serializedObject.FindProperty("useAlternateMaterials");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(m_UseAlternateMaterials, new GUIContent("Use Alternate Materials"));
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Stored Data", EditorStyles.boldLabel);
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.PropertyField(m_GeometrySceneName);
            EditorGUILayout.PropertyField(m_LightingSceneName);
            EditorGUILayout.PropertyField(m_GeometryScenePath);
            EditorGUILayout.PropertyField(m_LightingScenePath);
            EditorGUILayout.PropertyField(m_StoreRendererInfos);
            EditorGUILayout.PropertyField(m_LightmapsMode);
            EditorGUILayout.TextField("Lightmaps count", m_Lightmaps.arraySize.ToString());
            EditorGUILayout.TextField("Renderer Infos count", m_RendererInfos.arraySize.ToString());
            EditorGUILayout.TextField("Reflection Probes count", m_ReflectionProbes.arraySize.ToString());
            EditorGUILayout.PropertyField(m_LightProbes);
            EditorGUILayout.PropertyField(m_HasRealtimeLights);
            EditorGUI.EndDisabledGroup();

            serializedObject.ApplyModifiedProperties();

            if (GUILayout.Button("Open Lighting Scenarios"))
                LightingScenarioWindow.Open();
        }
    }
}
