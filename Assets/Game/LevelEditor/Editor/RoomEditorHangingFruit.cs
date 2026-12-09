using UnityEditor;
using UnityEngine;

public sealed partial class RoomEditorWindow
{
    [SerializeField] private bool showFruitPlacements;

    private void DrawHangingFruitPlacements()
    {
        if (room == null) return;
        showFruitPlacements = EditorGUILayout.Foldout(showFruitPlacements, "悬挂果实", true);
        if (!showFruitPlacements) return;
        var data = new SerializedObject(room);
        var entries = data.FindProperty("hangingFruit");
        for (int i = 0; i < entries.arraySize; i++)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                var item = entries.GetArrayElementAtIndex(i);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("果实 " + (i + 1));
                    if (GUILayout.Button("移除", GUILayout.Width(44)))
                    {
                        entries.DeleteArrayElementAtIndex(i);
                        break;
                    }
                }
                var anchor = item.FindPropertyRelative("anchorInCells");
                Vector2 p = EditorGUILayout.Vector2Field("锚点", anchor.vector2Value);
                anchor.vector2Value = new Vector2(Mathf.Clamp(p.x, 0, RoomData.Width - 1),
                    Mathf.Clamp(p.y, 0, RoomData.Height - 1));
                var length = item.FindPropertyRelative("hangingLengthInCells");
                length.floatValue = Mathf.Max(.1f, EditorGUILayout.FloatField("长度", length.floatValue));
                var layer = item.FindPropertyRelative("depth");
                layer.intValue = Mathf.Clamp(EditorGUILayout.IntField("深度", layer.intValue), 0, RoomData.DepthCount - 1);
            }
        }
        if (GUILayout.Button("添加果实位置"))
        {
            int index = entries.arraySize;
            entries.arraySize++;
            var item = entries.GetArrayElementAtIndex(index);
            item.FindPropertyRelative("anchorInCells").vector2Value = new Vector2(RoomData.Width * .5f, RoomData.Height * .75f);
            item.FindPropertyRelative("hangingLengthInCells").floatValue = 30f;
            item.FindPropertyRelative("depth").intValue = depth;
        }
        if (data.ApplyModifiedProperties()) Repaint();
    }

    private void DrawHangingFruitMarkers(Rect image)
    {
        if (!showFruitPlacements || room.HangingFruit.Count == 0) return;
        float scale = image.width / RoomData.Width;
        foreach (RoomData.HangingFruitPlacement item in room.HangingFruit)
        {
            if (room.IsHidden(Mathf.Clamp(item.depth, 0, RoomData.DepthCount - 1))) continue;
            Vector2 start = new Vector2(image.xMin + (item.anchorInCells.x + .5f) * scale,
                image.yMax - (item.anchorInCells.y + .5f) * scale);
            float end = Mathf.Min(image.yMax, start.y + item.hangingLengthInCells * scale);
            EditorGUI.DrawRect(new Rect(start.x - 1f, start.y, 2f, end - start.y), new Color(.54f, .74f, .42f));
            EditorGUI.DrawRect(new Rect(start.x - 3f, end - 3f, 6f, 6f), new Color(.95f, .65f, .26f));
        }
    }
}
