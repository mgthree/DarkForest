using UnityEditor;
using UnityEngine;

public sealed partial class RoomEditorWindow
{
    [SerializeField] private bool stampMode;
    [SerializeField] private bool pickStamp;
    [SerializeField] private DepthStamp stampAsset;
    [SerializeField] private int stampSpace;
    [SerializeField] private int layerSpace;
    private int selectedStamp = -1;
    private bool movingStamp;
    private Vector2Int moveOffset;

    private bool HasSelection => room != null && selectedStamp >= 0 && selectedStamp < room.Stamps.Count;

    internal static void RefreshStampPreviews()
    {
        foreach (var window in Resources.FindObjectsOfTypeAll<RoomEditorWindow>())
            window.InvalidatePreview();
    }

    private void DrawStampTools()
    {
        stampAsset = (DepthStamp)EditorGUILayout.ObjectField("素材", stampAsset, typeof(DepthStamp), false);
        pickStamp = GUILayout.Toolbar(pickStamp ? 1 : 0, new[] { "放置", "选择／移动" }) == 1;
        int space = EditorGUILayout.Popup("空间", stampSpace, new[] { "前景 · 0", "中景 · 10", "远景 · 20" });
        if (space != stampSpace)
            SelectLayerSpace(space + 1);
        if (!HasSelection)
            return;

        StampInstance stamp = room.Stamps[selectedStamp];
        GUILayout.Label(stamp.definition != null ? stamp.definition.name : "缺失的素材", EditorStyles.boldLabel);
        int newDepth = EditorGUILayout.IntSlider("深度", stamp.baseDepth, 0, 29);
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!CanEditStamp(stamp)))
            {
                if (GUILayout.Button("水平镜像"))
                {
                    stamp.flipX = !stamp.flipX;
                    ChangeStamp(stamp, "镜像图章");
                }
                if (GUILayout.Button("删除"))
                {
                    Undo.RegisterCompleteObjectUndo(room, "删除图章");
                    room.RemoveStamp(selectedStamp);
                    selectedStamp = -1;
                    StampChanged();
                    return;
                }
            }
        }
        if (newDepth != stamp.baseDepth)
        {
            stamp.baseDepth = newDepth;
            ChangeStamp(stamp, "调整图章深度");
        }
    }

    private void BeginStampAction(Rect image, Vector2 mouse)
    {
        Vector2Int cell = CanvasCell(image, mouse);
        if (pickStamp)
        {
            Vector2 point = new Vector2((mouse.x - image.xMin) / image.width * RoomData.Width,
                (image.yMax - mouse.y) / image.height * RoomData.Height);
            selectedStamp = StampRaster.Pick(room, point);
            if (HasSelection && CanEditStamp(room.Stamps[selectedStamp]))
            {
                Undo.RegisterCompleteObjectUndo(room, "移动图章");
                moveOffset = cell - room.Stamps[selectedStamp].origin;
                movingStamp = true;
            }
        }
        else if (stampAsset != null && stampAsset.SizeInCells != Vector2.zero)
        {
            var stamp = new StampInstance { definition = stampAsset, baseDepth = stampSpace * 10, origin = cell };
            if (!CanEditStamp(stamp))
            {
                ShowNotification(new GUIContent("目标切片已锁定"));
                return;
            }
            Undo.RegisterCompleteObjectUndo(room, "放置图章");
            selectedStamp = room.AddStamp(stamp);
            StampChanged();
        }
        Repaint();
    }

    private bool CanEditStamp(StampInstance stamp)
    {
        if (stamp.definition == null)
            return true;
        foreach (DepthSlice section in stamp.definition.Sections)
            if (StampRaster.TryDepth(stamp, section, out int target) && room.IsLocked(target))
                return false;
        return true;
    }

    private void ChangeStamp(StampInstance stamp, string label)
    {
        if (!CanEditStamp(room.Stamps[selectedStamp]) || !CanEditStamp(stamp))
        {
            ShowNotification(new GUIContent("涉及的切片已锁定"));
            return;
        }
        Undo.RegisterCompleteObjectUndo(room, label);
        room.SetStamp(selectedStamp, stamp);
        StampChanged();
    }

    private void StampChanged()
    {
        EditorUtility.SetDirty(room);
        InvalidatePreview();
    }

    private void SelectLayerSpace(int space)
    {
        layerSpace = space;
        layersScroll = Vector2.zero;
        if (space == 0)
            return;

        stampSpace = space - 1;
        int first = stampSpace * 10;
        if (depth < first || depth >= first + 10)
            depth = first;
    }

    private void DrawStampBounds(Rect image)
    {
        if (!HasSelection)
            return;
        StampInstance stamp = room.Stamps[selectedStamp];
        if (stamp.definition == null)
            return;
        float scale = image.width / RoomData.Width;
        Vector2 size = stamp.definition.SizeInCells * scale;
        var rect = new Rect(image.x + stamp.origin.x * scale, image.yMax - stamp.origin.y * scale - size.y,
            size.x, size.y);
        Handles.BeginGUI();
        Color old = Handles.color;
        Handles.color = Color.cyan;
        Handles.DrawAAPolyLine(new Vector3(rect.xMin, rect.yMin), new Vector3(rect.xMax, rect.yMin),
            new Vector3(rect.xMax, rect.yMax), new Vector3(rect.xMin, rect.yMax), new Vector3(rect.xMin, rect.yMin));
        Handles.color = old;
        Handles.EndGUI();
    }
}
