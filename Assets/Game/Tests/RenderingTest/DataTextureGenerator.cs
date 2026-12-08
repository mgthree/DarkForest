using System;
using System.Diagnostics;
using UnityEngine;

[ExecuteAlways]
public sealed class DataTextureGenerator : MonoBehaviour
{
    private const int ReferenceWidth = 960;
    private const int ReferenceHeight = 540;

    private enum Resolution { Pixels960x540, Pixels1280x720 }
    private enum Shape { Rectangle, Rock, TreeTrunk, Branch }

    [Serializable]
    private struct Figure
    {
        public Shape shape;
        public RectInt bounds;
        [Range(0, 29)] public int depth;
        [Range(0, 3)] public int material;

        public Figure(Shape shape, RectInt bounds, int depth, int material)
        {
            this.shape = shape;
            this.bounds = bounds;
            this.depth = depth;
            this.material = material;
        }
    }

    [SerializeField] private Resolution resolution;
    [SerializeField] private RoomData roomDefinition;
    [SerializeField, Tooltip("光线投向远层的方向。X 向右，Y 向上。")]
    private Vector2 lightDirection = new Vector2(1f, -1f);
    [SerializeField, Range(0f, 64f), Tooltip("以 960×540 为基准的每层投影距离（像素）。")]
    private float pixelsPerLayer = 4.25f;
    [SerializeField, Tooltip("图形边界使用 960×540 基准坐标。修改后点击 Bake。")]
    private Figure[] figures =
    {
        new Figure(Shape.TreeTrunk, new RectInt(225, 100, 190, 356), 0, 3),
        new Figure(Shape.Branch, new RectInt(315, 255, 192, 168), 0, 3),
        new Figure(Shape.Rock, new RectInt(438, 130, 280, 210), 20, 1),
        new Figure(Shape.Rectangle, new RectInt(297, 112, 355, 270), 12, 2),
        new Figure(Shape.Rectangle, new RectInt(135, 68, 682, 94), 26, 0)
    };

    public Texture2D DataTexture { get; private set; }
    public double LastBakeMilliseconds { get; private set; }
    public Vector2Int LastOffset { get; private set; }
    public RoomData RoomDefinition => roomDefinition;

    private bool[][] geometry;
    private bool[][] shadows;
    private Texture2D maskTexture;
    private int maskDepth = -1;
    private bool maskShowsShadow;

    private void OnEnable()
    {
        if (DataTexture == null)
            Bake();
    }

    public void Bake()
    {
        var timer = Stopwatch.StartNew();
        if (roomDefinition != null)
        {
            int roomScale = roomDefinition.OutputScale;
            int roomWidth = RoomData.Width * roomScale;
            int roomHeight = RoomData.Height * roomScale;
            LastOffset = roomDefinition.ProjectionOffset;
            RoomRaster.Build(roomDefinition, roomScale, true, out geometry, out byte[][] roomMaterials);
            shadows = SliceShadowBaker.BakeShadows(geometry, roomWidth, roomHeight, LastOffset);
            Color32[] roomPixels = SliceShadowBaker.Compose(geometry, roomMaterials, shadows, roomWidth * roomHeight);
            ReleaseTextures();
            DataTexture = CreateTexture(roomWidth, roomHeight, roomDefinition.name + " RGBA", roomPixels);
            LastBakeMilliseconds = timer.Elapsed.TotalMilliseconds;
            return;
        }
        int width = resolution == Resolution.Pixels1280x720 ? 1280 : ReferenceWidth;
        int height = resolution == Resolution.Pixels1280x720 ? 720 : ReferenceHeight;
        int pixelCount = width * height;
        float scale = (float)width / ReferenceWidth;
        Vector2 delta = lightDirection.normalized * (Mathf.Clamp(pixelsPerLayer, 0f, 64f) * scale);
        LastOffset = Vector2Int.RoundToInt(delta);

        geometry = new bool[SliceShadowBaker.LayerCount][];
        var materials = new byte[SliceShadowBaker.LayerCount][];
        for (int depth = 0; depth < geometry.Length; depth++)
            geometry[depth] = new bool[pixelCount];

        foreach (Figure figure in figures)
        {
            int depth = Mathf.Clamp(figure.depth, 0, geometry.Length - 1);
            if (materials[depth] == null)
                materials[depth] = new byte[pixelCount];
            Rasterize(figure, geometry[depth], materials[depth], width, height, scale);
        }

        shadows = SliceShadowBaker.BakeShadows(geometry, width, height, LastOffset);
        Color32[] pixels = SliceShadowBaker.Compose(geometry, materials, shadows, pixelCount);
        ReleaseTextures();
        DataTexture = CreateTexture(width, height, "RenderingTest Baked RGBA Data", pixels);
        LastBakeMilliseconds = timer.Elapsed.TotalMilliseconds;
    }

    public Texture2D GetMaskTexture(int depth, bool showShadow)
    {
        if (DataTexture == null)
            return null;
        depth = Mathf.Clamp(depth, 0, geometry.Length - 1);
        if (maskTexture != null && depth == maskDepth && showShadow == maskShowsShadow)
            return maskTexture;

        Release(maskTexture);
        bool[] mask = showShadow ? shadows[depth] : geometry[depth];
        var pixels = new Color32[mask.Length];
        var white = new Color32(255, 255, 255, 255);
        for (int i = 0; i < mask.Length; i++)
        {
            if (mask[i])
                pixels[i] = white;
        }
        maskDepth = depth;
        maskShowsShadow = showShadow;
        maskTexture = CreateTexture(DataTexture.width, DataTexture.height, "RenderingTest Slice Mask", pixels);
        return maskTexture;
    }

    private static void Rasterize(Figure figure, bool[] mask, byte[] materials, int width, int height, float scale)
    {
        RectInt bounds = figure.bounds;
        if (bounds.width <= 0 || bounds.height <= 0)
            return;

        int xMin = Mathf.Clamp(Mathf.FloorToInt(bounds.xMin * scale), 0, width);
        int xMax = Mathf.Clamp(Mathf.CeilToInt(bounds.xMax * scale), 0, width);
        int yMin = Mathf.Clamp(Mathf.FloorToInt(bounds.yMin * scale), 0, height);
        int yMax = Mathf.Clamp(Mathf.CeilToInt(bounds.yMax * scale), 0, height);
        byte material = (byte)Mathf.Clamp(figure.material, 0, 3);
        for (int y = yMin; y < yMax; y++)
        {
            float v = ((y + 0.5f) / scale - bounds.yMin) / bounds.height;
            for (int x = xMin; x < xMax; x++)
            {
                float u = ((x + 0.5f) / scale - bounds.xMin) / bounds.width;
                int i = y * width + x;
                if (mask[i] || u < 0f || u >= 1f || v < 0f || v >= 1f || !Contains(figure.shape, u, v))
                    continue;
                mask[i] = true;
                materials[i] = material;
            }
        }
    }

    private static bool Contains(Shape shape, float u, float v)
    {
        switch (shape)
        {
            case Shape.TreeTrunk:
                return Mathf.Abs(u - Mathf.Lerp(0.45f, 0.60f, v)) <= Mathf.Lerp(0.25f, 0.065f, v);
            case Shape.Branch:
                return Mathf.Abs(u - Mathf.Lerp(0.10f, 0.92f, v)) <= Mathf.Lerp(0.13f, 0.035f, v);
            case Shape.Rock:
                return v > 0.08f && v < 0.93f &&
                    u > Mathf.Abs(v - 0.42f) * 0.64f &&
                    u < 1f - Mathf.Abs(v - 0.50f) * 0.85f;
            default:
                return true;
        }
    }

    private static Texture2D CreateTexture(int width, int height, string textureName, Color32[] pixels)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false, linear: true)
        {
            name = textureName,
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(updateMipmaps: false);
        return texture;
    }

    private void OnDisable()
    {
        if (Application.isPlaying && roomDefinition != null)
            return;
        ReleaseTextures();
        geometry = null;
        shadows = null;
    }

    private void OnDestroy()
    {
        ReleaseTextures();
    }

    private void ReleaseTextures()
    {
        Release(DataTexture);
        Release(maskTexture);
        DataTexture = null;
        maskTexture = null;
    }

    private static void Release(Texture2D texture)
    {
        if (texture == null)
            return;
        if (Application.isPlaying)
            Destroy(texture);
        else
            DestroyImmediate(texture);
    }
}
