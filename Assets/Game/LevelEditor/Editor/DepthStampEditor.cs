using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DepthStamp))]
public sealed class DepthStampEditor : Editor
{
    private static readonly Color32[] MaterialColors =
    {
        new Color32(165, 195, 121, 255), new Color32(65, 178, 190, 255),
        new Color32(229, 165, 78, 255), new Color32(233, 134, 174, 255)
    };

    private Texture2D preview;
    private int sectionIndex;

    private void OnDisable() => DestroyImmediate(preview);

    public override void OnInspectorGUI()
    {
        if (DrawDefaultInspector())
        {
            DestroyImmediate(preview);
            RoomEditorWindow.RefreshStampPreviews();
        }
        var stamp = (DepthStamp)target;
        var sections = stamp.Sections;
        string[] labels = new string[sections.Count + 1];
        labels[0] = "合成 · 最近截面优先";
        for (int i = 0; i < sections.Count; i++)
        {
            DepthSlice section = sections[i];
            labels[i + 1] = section?.alphaMask == null ? $"截面 {i + 1} · 无遮罩" :
                $"截面 {i + 1} · 偏移 {section.depthOffset} · 材质 {section.material}";
            if (section?.alphaMask != null && !section.alphaMask.isReadable)
                EditorGUILayout.HelpBox($"{section.alphaMask.name} 需要在纹理导入设置中启用读写。", MessageType.Warning);
        }
        int selected = EditorGUILayout.Popup("图章预览", Mathf.Clamp(sectionIndex, 0, sections.Count), labels);
        if (selected != sectionIndex)
        {
            sectionIndex = selected;
            DestroyImmediate(preview);
        }
        if (GUILayout.Button("刷新纹理预览"))
        {
            DestroyImmediate(preview);
            RoomEditorWindow.RefreshStampPreviews();
        }
        if (preview == null)
            preview = BuildPreview(stamp, sectionIndex);
        Rect rect = GUILayoutUtility.GetRect(1, 150, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(rect, new Color(.14f, .16f, .19f));
        if (preview != null)
            GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit, true);
    }

    private static Texture2D BuildPreview(DepthStamp stamp, int selection)
    {
        Vector2 dimensions = stamp.SizeInCells * stamp.PixelsPerCell;
        if (dimensions == Vector2.zero)
            return null;
        float shrink = Mathf.Min(1f, 256f / Mathf.Max(dimensions.x, dimensions.y));
        int width = Mathf.Max(1, Mathf.RoundToInt(dimensions.x * shrink));
        int height = Mathf.Max(1, Mathf.RoundToInt(dimensions.y * shrink));
        var colors = new Color32[width * height];
        var depths = new int[colors.Length];
        foreach (var section in stamp.Sections)
        {
            if (section?.alphaMask == null || !section.alphaMask.isReadable)
                continue;
            if (selection != 0 && section != stamp.Sections[selection - 1])
                continue;
            Texture2D mask = section.alphaMask;
            Color32[] pixels = mask.GetPixels32();
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int sx = Mathf.FloorToInt((x + .5f) * dimensions.x / width);
                int sy = Mathf.FloorToInt((y + .5f) * dimensions.y / height);
                int index = y * width + x;
                if (sx >= mask.width || sy >= mask.height || pixels[sy * mask.width + sx].a < 128 ||
                    (colors[index].a != 0 && depths[index] < section.depthOffset))
                    continue;
                depths[index] = section.depthOffset;
                colors[index] = MaterialColors[Mathf.Clamp(section.material, 0, 3)];
            }
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
        texture.SetPixels32(colors);
        texture.Apply(false);
        return texture;
    }
}
