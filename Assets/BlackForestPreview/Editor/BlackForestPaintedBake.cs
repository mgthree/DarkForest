using System.IO;
using UnityEditor;
using UnityEngine;
using Game.EnvironmentRendering;

public static class BlackForestPaintedBake
{
    private const string Folder = "Assets/BlackForestPreview";
    private const string Output = Folder + "/PaintedBands";
    private const int Width = 3840, Height = 720, GridWidth = 960, GridHeight = 180;
    private static readonly int[][] SourceLayers =
    {
        new[] { 6, 10, 9 }, new[] { 7 }, new[] { 3, 4 }, new[] { 5, 8 },
    };
    private static readonly int[] Depths = { 23, 16, 12, 5 };
    private static readonly string[] Names = { "Far", "Mid", "Gameplay", "Near" };

    [MenuItem("Tools/黑森林/重烘焙手绘渲染分组")]
    private static void BakeCurrent()
    {
        var room = Object.FindObjectOfType<EnvironmentRoomRenderer>();
        if (room == null || room.gameObject.scene.path != Folder + "/BlackForestPreview.unity")
        {
            Debug.LogWarning("请打开 BlackForestPreview 后再烘焙手绘分组。");
            return;
        }
        Configure(room);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
    }

    public static void Configure(EnvironmentRoomRenderer room)
    {
        Directory.CreateDirectory(Output);
        var occupied = new uint[GridWidth * GridHeight];
        var colors = new Texture2D[Names.Length];
        var linear = new float[256];
        for (int i = 0; i < linear.Length; i++) linear[i] = Mathf.GammaToLinearSpace(i / 255f);

        for (int band = 0; band < Names.Length; band++)
        {
            var pixels = new Color32[Width * Height];
            foreach (int source in SourceLayers[band])
                Composite(pixels, ReadLayer(source), linear);

            uint bit = 1u << Depths[band];
            for (int y = 0; y < GridHeight; y++)
            for (int x = 0; x < GridWidth; x++)
            {
                int texel = (y * 4 + 2) * Width + x * 4 + 2;
                if (pixels[texel].a >= 128)
                    occupied[y * GridWidth + x] |= bit;
            }

            string path = Output + "/" + Names[band] + ".png";
            var image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            try
            {
                image.SetPixels32(pixels);
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(image); }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 4096;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            colors[band] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Match the existing 4-pixel physical raster for gameplay shadow occupancy.
        byte[] collision = File.ReadAllBytes(Folder + "/Textures/Collision.bytes");
        for (int i = 0; i < occupied.Length; i++)
        {
            const uint gameplay = 1u << 12;
            occupied[i] = (occupied[i] & ~gameplay) | (collision[i] != 0 ? gameplay : 0u);
        }
        var packed = new byte[occupied.Length * 4];
        for (int i = 0; i < occupied.Length; i++)
        for (int b = 0; b < 4; b++)
            packed[i * 4 + b] = (byte)(occupied[i] >> (8 * b));
        string occupancyPath = Output + "/DepthOccupancy.bytes";
        File.WriteAllBytes(occupancyPath, packed);
        AssetDatabase.ImportAsset(occupancyPath, ImportAssetOptions.ForceSynchronousImport);

        var state = new SerializedObject(room);
        var bands = state.FindProperty("paintedBands");
        bands.arraySize = Names.Length;
        for (int i = 0; i < Names.Length; i++)
        {
            var band = bands.GetArrayElementAtIndex(i);
            band.FindPropertyRelative("albedo").objectReferenceValue = colors[i];
            band.FindPropertyRelative("depth").intValue = Depths[i];
            band.FindPropertyRelative("horizontalBleed").floatValue = i == 0 ? 3f : 0f;
        }

        state.FindProperty("paintedOccupancy").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(occupancyPath);
        state.FindProperty("preservePaintedAlbedo").boolValue = true;
        state.FindProperty("lightSamplesPerUnit").intValue = 25;
        state.FindProperty("storageMode").enumValueIndex = 0;
        state.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Color32[] ReadLayer(int index)
    {
        var image = new Texture2D(2, 2);
        try
        {
            if (!image.LoadImage(File.ReadAllBytes(Folder + "/Textures/Layer " + index + ".png"))
                || image.width != Width || image.height != Height)
                throw new InvalidDataException("Unexpected Black Forest source layer " + index);
            var pixels = image.GetPixels32();
            if (index == 8) BlackForestHarvestArt.ClearStaticPixels(pixels, Width, Height);
            return pixels;
        }
        finally { Object.DestroyImmediate(image); }
    }

    private static void Composite(Color32[] bottom, Color32[] top, float[] linear)
    {
        for (int i = 0; i < bottom.Length; i++)
        {
            Color32 src = top[i];
            if (src.a == 0) continue;
            Color32 dst = bottom[i];
            if (src.a == 255 || dst.a == 0)
            {
                bottom[i] = src;
                continue;
            }

            float a = src.a / 255f;
            float remaining = (1f - a) * dst.a / 255f;
            float sum = a + remaining;
            byte Channel(byte srcValue, byte dstValue)
            {
                float mixed = (linear[srcValue] * a + linear[dstValue] * remaining) / sum;
                return (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(mixed) * 255f);
            }

            bottom[i] = new Color32(Channel(src.r, dst.r), Channel(src.g, dst.g),
                Channel(src.b, dst.b), (byte)Mathf.RoundToInt(sum * 255f));
        }
    }
}
