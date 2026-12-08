using UnityEngine;

internal sealed class RoomPreview
{
    private Texture2D data;
    private Texture2D palette;
    private Material material;
    private RenderTexture result;
    private bool[][] shadows;

    public Texture Texture => result;
    public bool HasBake => shadows != null;

    public void InvalidateBake() => shadows = null;

    public void Refresh(RoomData room, bool bake = false)
    {
        int scale = room.OutputScale;
        int width = RoomData.Width * scale;
        int height = RoomData.Height * scale;
        if (data == null || data.width != width)
        {
            Release();
            data = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            palette = room.CreatePalette();
            result = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            material = new Material(Shader.Find("Abnormality/RenderingTest/DataPaletteUnlit"))
                { hideFlags = HideFlags.HideAndDontSave };
            material.SetTexture("_PaletteTex", palette);
        }

        bool native = bake || shadows != null || room.Stamps.Count > 0;
        int stride = native ? scale : 1;
        int rasterWidth = RoomData.Width * stride;
        int rasterHeight = RoomData.Height * stride;
        int count = rasterWidth * rasterHeight;
        RoomRaster.Build(room, stride, bake, out bool[][] geometry, out byte[][] materials);

        if (bake)
            shadows = SliceShadowBaker.BakeShadows(geometry, width, height, room.ProjectionOffset);

        Color32[] pixels = SliceShadowBaker.Compose(geometry, materials, shadows, count);
        if (!native)
        {
            var expanded = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                expanded[y * width + x] = pixels[(y / scale) * RoomData.Width + x / scale];
            pixels = expanded;
        }
        data.SetPixels32(pixels);
        data.Apply(false);

        RenderTexture previous = RenderTexture.active;
        try
        {
            RenderTexture.active = result;
            GL.Clear(false, true, Color.clear);
            Graphics.Blit(data, result, material, 0);
        }
        finally
        {
            RenderTexture.active = previous;
        }
    }

    public void Release()
    {
        Object.DestroyImmediate(data);
        Object.DestroyImmediate(palette);
        Object.DestroyImmediate(result);
        Object.DestroyImmediate(material);
        data = null;
        palette = null;
        result = null;
        material = null;
        shadows = null;
    }
}
