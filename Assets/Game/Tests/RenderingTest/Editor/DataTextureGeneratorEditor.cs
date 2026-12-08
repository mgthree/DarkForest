using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DataTextureGenerator))]
public sealed class DataTextureGeneratorEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var generator = (DataTextureGenerator)target;
        if (GUILayout.Button("Bake"))
        {
            generator.Bake();
            SceneView.RepaintAll();
        }

        if (generator.DataTexture != null)
        {
            Texture2D texture = generator.DataTexture;
            EditorGUILayout.LabelField("上次烘焙",
                $"{texture.width} × {texture.height}  ·  {generator.LastBakeMilliseconds:F1} ms");
            EditorGUILayout.LabelField("每层投影偏移", generator.LastOffset.ToString());
        }
    }
}
