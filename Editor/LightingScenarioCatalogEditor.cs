using UnityEditor;
using UnityEngine;

namespace LightingTools.LightmapSwitcher.Editor
{
    [CustomEditor(typeof(LightingScenarioCatalog))]
    public class LightingScenarioCatalogEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            if (GUILayout.Button("Open Lighting Scenarios"))
                LightingScenarioWindow.Open((LightingScenarioCatalog)target);
        }
    }
}
