using System;
using UnityEngine;

public static class SliceShadowBaker
{
    public const int LayerCount = 30;

    public static bool[][] BakeShadows(bool[][] geometry, int width, int height, Vector2Int offset)
    {
        var shadows = new bool[LayerCount][];
        shadows[0] = new bool[width * height];
        for (int depth = 1; depth < LayerCount; depth++)
        {
            shadows[depth] = new bool[width * height];
            TranslateUnion(geometry[depth - 1], shadows[depth - 1], shadows[depth],
                width, height, offset);
        }
        return shadows;
    }

    private static void TranslateUnion(bool[] geometry, bool[] shadow, bool[] destination,
        int width, int height, Vector2Int offset)
    {
        // Intersect source bounds with the inverse-translated destination bounds.
        if (offset.x <= -width || offset.x >= width || offset.y <= -height || offset.y >= height)
            return;

        int xMin = Math.Max(0, -offset.x);
        int xMax = Math.Min(width, width - offset.x);
        int yMin = Math.Max(0, -offset.y);
        int yMax = Math.Min(height, height - offset.y);
        for (int y = yMin; y < yMax; y++)
        {
            int sourceRow = y * width;
            int targetRow = (y + offset.y) * width + offset.x;
            for (int x = xMin; x < xMax; x++)
                destination[targetRow + x] = geometry[sourceRow + x] || shadow[sourceRow + x];
        }
    }

    public static Color32[] Compose(bool[][] geometry, byte[][] materials, bool[][] shadows, int pixelCount)
    {
        var pixels = new Color32[pixelCount];
        for (int depth = 0; depth < LayerCount; depth++)
        {
            if (materials[depth] == null)
                continue;
            for (int i = 0; i < pixelCount; i++)
            {
                if (geometry[depth][i] && pixels[i].a == 0)
                    pixels[i] = new Color32((byte)depth, materials[depth][i],
                        (byte)(shadows != null && shadows[depth][i] ? 0 : 1), 255);
            }
        }
        return pixels;
    }
}
