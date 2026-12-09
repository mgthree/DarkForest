using UnityEditor;
using UnityEngine;

namespace Game.EnvironmentRendering.Editor
{
    [CustomEditor(typeof(EnvironmentRoomRenderer))]
    internal sealed class EnvironmentRoomRendererEditor : UnityEditor.Editor
    {
        private int editPlacement;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var renderer = (EnvironmentRoomRenderer)target;
            var placements = serializedObject.FindProperty("placements");
            if (!Application.isPlaying && placements.arraySize > 0)
            {
                EditorGUI.BeginChangeCheck();
                editPlacement = EditorGUILayout.IntSlider("场景视图定位物件", editPlacement + 1, 1, placements.arraySize) - 1;
                if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            }
            if (Application.isPlaying)
                EditorGUILayout.LabelField("可见 / 已缓存区块层", $"{renderer.VisibleLayers} / {renderer.CachedLayers}");
        }

        private void OnSceneGUI()
        {
            if (Application.isPlaying) return;
            serializedObject.Update();
            var placements = serializedObject.FindProperty("placements");
            if (editPlacement >= placements.arraySize) return;
            var entry = placements.GetArrayElementAtIndex(editPlacement);
            var coordinates = entry.FindPropertyRelative("position");
            var room = (EnvironmentRoomRenderer)target;
            Vector3 origin = room.transform.position;
            Vector3 world = origin + (Vector3)coordinates.vector2Value;
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(world, Quaternion.identity);
            if (!EditorGUI.EndChangeCheck()) return;
            coordinates.vector2Value = (Vector2)moved - (Vector2)origin;
            serializedObject.ApplyModifiedProperties();
        }
    }
}
