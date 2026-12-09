using UnityEditor;
using UnityEngine;

public sealed partial class RoomEditorWindow : EditorWindow
{
    [SerializeField] private RoomData room;
    [SerializeField] private int depth;
    [SerializeField] private int paintMaterial;
    [SerializeField] private int radius = 2;
    [SerializeField] private bool erase;
    [SerializeField] private float zoom = 1f;
    [SerializeField] private Vector2 pan;
    private Vector2 layersScroll;
    private Vector2Int previousCell;
    private bool stroking;
    private bool panning;
    private bool previewDirty = true;
    private RoomPreview preview;

    [MenuItem("工具/Abnormality/房间编辑器")]
    private static void Open()
    {
        var window = GetWindow<RoomEditorWindow>();
        window.titleContent = new GUIContent("房间编辑器");
        window.minSize = new Vector2(720, 420);
    }

    private void OnEnable()
    {
        preview = new RoomPreview();
        previewDirty = true;
        wantsMouseMove = true;
        Undo.undoRedoPerformed += OnUndo;
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= OnUndo;
        preview?.Release();
    }

    private void OnUndo()
    {
        selectedStamp = -1;
        InvalidatePreview();
    }

    private void InvalidatePreview()
    {
        preview.InvalidateBake();
        previewDirty = true;
        Repaint();
    }

    private void OnGUI()
    {
        DrawToolbar();
        using (new EditorGUILayout.HorizontalScope())
        {
            DrawLayers();
            DrawCanvas();
            DrawTools();
        }
    }

    private void DrawToolbar()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (GUILayout.Button("新建", EditorStyles.toolbarButton))
            {
                string path = EditorUtility.SaveFilePanelInProject("新建房间", "NewRoom", "asset", "选择房间资产位置");
                if (!string.IsNullOrEmpty(path))
                {
                    path = AssetDatabase.GenerateUniqueAssetPath(path);
                    var asset = CreateInstance<RoomData>();
                    AssetDatabase.CreateAsset(asset, path);
                    AssetDatabase.SaveAssetIfDirty(asset);
                    SelectRoom(asset);
                }
            }
            if (GUILayout.Button("打开", EditorStyles.toolbarButton))
            {
                string path = EditorUtility.OpenFilePanel("打开房间", Application.dataPath, "asset");
                if (!string.IsNullOrEmpty(path))
                {
                    var asset = AssetDatabase.LoadAssetAtPath<RoomData>(FileUtil.GetProjectRelativePath(path));
                    if (asset != null)
                        SelectRoom(asset);
                    else
                        ShowNotification(new GUIContent("请选择项目内的 RoomData 资产"));
                }
            }
            using (new EditorGUI.DisabledScope(room == null))
            {
                if (GUILayout.Button("保存", EditorStyles.toolbarButton))
                {
                    AssetDatabase.SaveAssetIfDirty(room);
                    ShowNotification(new GUIContent("房间已保存"));
                }
                if (GUILayout.Button("撤销", EditorStyles.toolbarButton))
                    Undo.PerformUndo();
                if (GUILayout.Button("重做", EditorStyles.toolbarButton))
                    Undo.PerformRedo();
                if (GUILayout.Button("烘焙阴影", EditorStyles.toolbarButton))
                {
                    preview.Refresh(room, true);
                    previewDirty = false;
                }
            }
            GUILayout.FlexibleSpace();
            var selected = (RoomData)EditorGUILayout.ObjectField(room, typeof(RoomData), false, GUILayout.Width(170));
            if (selected != room)
                SelectRoom(selected);
        }
    }

    private void SelectRoom(RoomData asset)
    {
        room = asset;
        selectedStamp = -1;
        preview.Release();
        previewDirty = true;
        pan = Vector2.zero;
        zoom = 1f;
        Repaint();
    }

    private void DrawLayers()
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(154), GUILayout.ExpandHeight(true)))
        {
            GUILayout.Label("深度切片", EditorStyles.boldLabel);
            int space = EditorGUILayout.Popup(layerSpace, new[] { "全部 30 层", "前景 · 0–9", "中景 · 10–19", "远景 · 20–29" });
            if (space != layerSpace)
                SelectLayerSpace(space);
            int first = layerSpace == 0 ? 0 : (layerSpace - 1) * 10;
            int end = layerSpace == 0 ? RoomData.DepthCount : first + 10;
            using (var scroll = new EditorGUILayout.ScrollViewScope(layersScroll))
            {
                layersScroll = scroll.scrollPosition;
                using (new EditorGUI.DisabledScope(room == null))
                for (int i = first; i < end; i++)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        string title = i == 0 ? "00 近" : i == 29 ? "29 远" : i.ToString("00");
                        if (GUILayout.Toggle(depth == i, title, EditorStyles.miniButton, GUILayout.Width(53)))
                            depth = i;
                        bool hidden = room != null && room.IsHidden(i);
                        bool locked = room != null && room.IsLocked(i);
                        bool newHidden = GUILayout.Toggle(hidden, "隐", GUILayout.Width(35));
                        bool newLocked = GUILayout.Toggle(locked, "锁", GUILayout.Width(35));
                        if (room != null && (hidden != newHidden || locked != newLocked))
                        {
                            Undo.RecordObject(room, "编辑切片可见性和锁定");
                            room.SetHidden(i, newHidden);
                            room.SetLocked(i, newLocked);
                            EditorUtility.SetDirty(room);
                            previewDirty |= hidden != newHidden;
                        }
                    }
                }
            }
        }
    }

    private void DrawTools()
    {
        float previous = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 42f;
        try { DrawToolFields(); }
        finally { EditorGUIUtility.labelWidth = previous; }
    }

    private void DrawToolFields()
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(166), GUILayout.ExpandHeight(true)))
        {
            stampMode = GUILayout.Toolbar(stampMode ? 1 : 0, new[] { "画笔", "深度图章" }) == 1;
            if (stampMode)
                DrawStampTools();
            else
            {
                erase = GUILayout.Toolbar(erase ? 1 : 0, new[] { "绘制", "擦除" }) == 1;
                radius = EditorGUILayout.IntSlider("半径", radius, 0, 24);
                using (new EditorGUI.DisabledScope(erase))
                    paintMaterial = EditorGUILayout.Popup("材质", paintMaterial, new[] { "材质 0", "材质 1", "材质 2", "材质 3" });
            }
            DrawHangingFruitPlacements();
            GUILayout.Space(10);
            GUILayout.Label("输出与预览", EditorStyles.boldLabel);
            if (room != null)
            {
                var resolution = (RoomData.OutputSize)EditorGUILayout.Popup("输出", (int)room.Resolution,
                    new[] { "1280 × 720", "960 × 540" });
                if (resolution != room.Resolution)
                {
                    Undo.RecordObject(room, "调整输出分辨率");
                    room.Resolution = resolution;
                    EditorUtility.SetDirty(room);
                    InvalidatePreview();
                }
                EditorGUILayout.HelpBox(preview.HasBake ? "已预览烘焙阴影。隐藏切片仍参与投影。" :
                    "当前为受光预览。绘制后可重新烘焙阴影。", MessageType.Info);
            }
            if (GUILayout.Button("适合窗口"))
            {
                pan = Vector2.zero;
                zoom = 1f;
            }
            EditorGUILayout.LabelField("滚轮缩放 / 中键拖动");
        }
    }

    private void DrawCanvas()
    {
        Rect viewport = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        EditorGUI.DrawRect(viewport, new Color(0.105f, 0.115f, 0.13f));
        if (room == null)
        {
            GUI.Label(viewport, "新建或打开房间开始绘制", EditorStyles.centeredGreyMiniLabel);
            return;
        }

        float fit = Mathf.Max(0.01f, Mathf.Min(viewport.width / RoomData.Width, viewport.height / RoomData.Height));
        Vector2 size = new Vector2(RoomData.Width, RoomData.Height) * (fit * zoom);
        var image = new Rect(viewport.center + pan - size * 0.5f, size);
        HandleCanvas(viewport, image);
        if (Event.current.type != EventType.Repaint)
            return;

        if (previewDirty)
        {
            preview.Refresh(room);
            previewDirty = false;
        }
        GUI.BeginGroup(viewport);
        image.position -= viewport.position;
        EditorGUI.DrawRect(image, new Color(0.18f, 0.20f, 0.23f));
        if (preview.Texture != null)
            GUI.DrawTexture(image, preview.Texture, ScaleMode.StretchToFill, true);
        DrawHangingFruitMarkers(image);
        Vector2 pointer = Event.current.mousePosition;
        if (stampMode)
            DrawStampBounds(image);
        else if (image.Contains(pointer) && !room.IsHidden(depth) && !room.IsLocked(depth))
        {
            float cellSize = image.width / RoomData.Width;
            Vector2 center = pointer;
            Handles.BeginGUI();
            Color old = Handles.color;
            Handles.color = Color.white;
            Handles.DrawWireDisc(center, Vector3.forward, (radius + 0.5f) * cellSize);
            Handles.color = old;
            Handles.EndGUI();
        }
        GUI.EndGroup();
    }

    private void HandleCanvas(Rect viewport, Rect image)
    {
        Event evt = Event.current;
        int control = GUIUtility.GetControlID(FocusType.Passive);
        bool inside = viewport.Contains(evt.mousePosition);
        if (evt.type == EventType.MouseMove)
            Repaint();
        if (evt.type == EventType.ScrollWheel && inside)
        {
            float next = Mathf.Clamp(zoom * Mathf.Pow(1.12f, -evt.delta.y), 0.25f, 24f);
            pan = evt.mousePosition - viewport.center + (viewport.center + pan - evt.mousePosition) * next / zoom;
            zoom = next;
            evt.Use();
            return;
        }
        if (evt.type == EventType.MouseDown && inside)
        {
            if (evt.button == 2)
                panning = true;
            else if (evt.button == 0 && image.Contains(evt.mousePosition) && stampMode)
            {
                BeginStampAction(image, evt.mousePosition);
                evt.Use();
            }
            else if (evt.button == 0 && image.Contains(evt.mousePosition) && !room.IsHidden(depth) && !room.IsLocked(depth))
            {
                Undo.RegisterCompleteObjectUndo(room, erase ? "擦除地形" : "绘制地形");
                stroking = true;
                previousCell = CanvasCell(image, evt.mousePosition);
                PaintLine(previousCell, previousCell);
            }
            if (stroking || panning || movingStamp)
            {
                GUIUtility.hotControl = control;
                if (evt.type != EventType.Used)
                    evt.Use();
            }
        }
        if (GUIUtility.hotControl != control)
            return;
        if (evt.type == EventType.MouseDrag)
        {
            if (panning)
                pan += evt.delta;
            else if (movingStamp && HasSelection)
            {
                StampInstance stamp = room.Stamps[selectedStamp];
                stamp.origin = CanvasCell(image, evt.mousePosition) - moveOffset;
                if (stamp.origin != room.Stamps[selectedStamp].origin && CanEditStamp(stamp))
                {
                    room.SetStamp(selectedStamp, stamp);
                    StampChanged();
                }
            }
            else if (stroking && inside)
            {
                var cell = CanvasCell(image, evt.mousePosition);
                PaintLine(previousCell, cell);
                previousCell = cell;
            }
            evt.Use();
        }
        else if (evt.type == EventType.MouseUp)
        {
            stroking = panning = false;
            movingStamp = false;
            GUIUtility.hotControl = 0;
            evt.Use();
        }
        Repaint();
    }

    private static Vector2Int CanvasCell(Rect image, Vector2 mouse) => new Vector2Int(
        Mathf.Clamp(Mathf.FloorToInt((mouse.x - image.xMin) / image.width * RoomData.Width), 0, RoomData.Width - 1),
        Mathf.Clamp(RoomData.Height - 1 - Mathf.FloorToInt((mouse.y - image.yMin) / image.height * RoomData.Height), 0, RoomData.Height - 1));

    private void PaintLine(Vector2Int from, Vector2Int to)
    {
        int steps = Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y));
        byte value = erase ? (byte)0 : (byte)(paintMaterial + 1);
        bool changed = false;
        for (int i = 0; i <= steps; i++)
        {
            var cell = Vector2Int.RoundToInt(Vector2.Lerp(from, to, steps == 0 ? 0f : (float)i / steps));
            for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
                if (dx * dx + dy * dy <= radius * radius)
                    changed |= room.PaintCell(depth, cell.x + dx, cell.y + dy, value);
        }
        if (changed)
        {
            EditorUtility.SetDirty(room);
            preview.InvalidateBake();
            previewDirty = true;
        }
    }
}
