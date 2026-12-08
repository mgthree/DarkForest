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

        bool native = bake || shadows != null;
        int stride = native ? scale : 1;
        int rasterWidth = RoomData.Width * stride;
        int rasterHeight = RoomData.Height * stride;
        int count = rasterWidth * rasterHeight;
        var geometry = new bool[RoomData.DepthCount][];
        var materials = new byte[RoomData.DepthCount][];
        for (int depth = 0; depth < RoomData.DepthCount; depth++)
        {
            bool visible = !room.IsHidden(depth);
            if (bake)
                geometry[depth] = new bool[count];
            if (!visible && !bake)
                continue;

            for (int y = 0; y < RoomData.Height; y++)
            for (int x = 0; x < RoomData.Width; x++)
            {
                byte cell = room.GetCell(depth, x, y);
                if (cell == 0)
                    continue;

                if (geometry[depth] == null)
                    geometry[depth] = new bool[count];
                if (visible && materials[depth] == null)
                    materials[depth] = new byte[count];

                for (int dy = 0; dy < stride; dy++)
                for (int dx = 0; dx < stride; dx++)
                {
                    int index = (y * stride + dy) * rasterWidth + x * stride + dx;
                    geometry[depth][index] = true;
                    if (visible)
                        materials[depth][index] = (byte)(cell - 1);
                }
            }
        }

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
