using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class BlackForestSourceOutline
{
    private const string SourcePath = "Assets/BlackForestPreview/Textures/Layer 3.png";
    private const string OutlinePath = "Assets/BlackForestPreview/Textures/Layer3SourceOutline.asset";
    private const float Pixel = .01f;

    public static Mesh Bake()
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!texture.LoadImage(File.ReadAllBytes(SourcePath)))
                throw new InvalidDataException("Unable to read Layer 3 PNG.");

            Color32[] pixels = texture.GetPixels32();
            var edges = new List<Vector3>();
            TraceEdges(edges, pixels, texture.width, texture.height, false);
            TraceEdges(edges, pixels, texture.width, texture.height, true);

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(OutlinePath);
            bool newAsset = mesh == null;
            if (newAsset)
                mesh = new Mesh { name = "Layer 3 alpha outline" };
            else
                mesh.Clear();

            var colors = new Color32[edges.Count];
            var indices = new int[edges.Count];
            for (int i = 0; i < edges.Count; i++)
            {
                colors[i] = new Color32(255, 196, 66, 255);
                indices[i] = i;
            }

            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(edges);
            mesh.colors32 = colors;
            mesh.SetIndices(indices, MeshTopology.Lines, 0);
            if (newAsset)
                AssetDatabase.CreateAsset(mesh, OutlinePath);
            else
                EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssets();
            return mesh;
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    private static void TraceEdges(List<Vector3> edges, Color32[] pixels, int width, int height, bool vertical)
    {
        int majorLength = vertical ? width : height;
        int minorLength = vertical ? height : width;
        int stride = vertical ? 1 : width;
        int minorStride = vertical ? width : 1;
        for (int major = 0; major <= majorLength; major++)
        {
            int start = -1;
            for (int minor = 0; minor <= minorLength; minor++)
            {
                bool differs = false;
                if (minor < minorLength)
                {
                    int index = major * stride + minor * minorStride;
                    bool before = major > 0 && pixels[index - stride].a > 0;
                    bool after = major < majorLength && pixels[index].a > 0;
                    differs = before != after;
                }

                if (differs && start < 0)
                    start = minor;
                else if (!differs && start >= 0)
                {
                    edges.Add(new Vector3(vertical ? major * Pixel : start * Pixel, vertical ? start * Pixel : major * Pixel));
                    edges.Add(new Vector3(vertical ? major * Pixel : minor * Pixel, vertical ? minor * Pixel : major * Pixel));
                    start = -1;
                }
            }
        }
    }
}
