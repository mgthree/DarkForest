using System.Collections.Generic;
using UnityEngine;

public static class StampRaster
{
    public static bool TryDepth(StampInstance stamp, DepthSlice section, out int depth)
    {
        depth = stamp.baseDepth + (section?.depthOffset ?? 0);
        return section?.alphaMask != null && depth >= 0 && depth < RoomData.DepthCount;
    }

    public static void Write(RoomData room, int scale, bool bake, bool[][] geometry, byte[][] materials)
    {
        int width = RoomData.Width * scale;
        int height = RoomData.Height * scale;
        var masks = new Dictionary<Texture2D, Color32[]>();
        foreach (StampInstance stamp in room.Stamps)
        {
            if (stamp.definition == null)
                continue;

            int pixelsPerCell = stamp.definition.PixelsPerCell;
            int stampWidth = Mathf.RoundToInt(stamp.definition.SizeInCells.x * pixelsPerCell);
            foreach (DepthSlice section in stamp.definition.Sections)
            {
                if (!TryDepth(stamp, section, out int depth))
                    continue;
                Texture2D mask = section.alphaMask;
                bool visible = !room.IsHidden(depth);
                if ((!visible && !bake) || !mask.isReadable)
                    continue;
                if (!masks.TryGetValue(mask, out Color32[] pixels))
                {
                    pixels = mask.GetPixels32();
                    masks.Add(mask, pixels);
                }

                int originX = stamp.origin.x * scale;
                int originY = stamp.origin.y * scale;
                int inset = stamp.flipX ? stampWidth - mask.width : 0;
                float ratio = (float)scale / pixelsPerCell;
                int xMin = Mathf.Max(0, originX + Mathf.FloorToInt(inset * ratio));
                int xMax = Mathf.Min(width, originX + Mathf.CeilToInt((inset + mask.width) * ratio));
                int yMin = Mathf.Max(0, originY);
                int yMax = Mathf.Min(height, originY + Mathf.CeilToInt(mask.height * ratio));
                for (int y = yMin; y < yMax; y++)
                for (int x = xMin; x < xMax; x++)
                {
                    Vector2 position = new Vector2(x - originX + 0.5f, y - originY + 0.5f) / scale;
                    if (!TryPixel(position, pixelsPerCell, stampWidth, stamp.flipX, mask, out int sx, out int sy)
                        || pixels[sy * mask.width + sx].a < 128)
                        continue;

                    if (geometry[depth] == null)
                        geometry[depth] = new bool[width * height];
                    if (visible && materials[depth] == null)
                        materials[depth] = new byte[width * height];
                    int index = y * width + x;
                    geometry[depth][index] = true;
                    if (visible)
                        materials[depth][index] = (byte)Mathf.Clamp(section.material, 0, 3);
                }
            }
        }
    }

    public static bool TryPixel(Vector2 localCells, int pixelsPerCell, int stampWidth, bool flipX,
        Texture2D mask, out int x, out int y)
    {
        x = Mathf.FloorToInt(localCells.x * pixelsPerCell);
        y = Mathf.FloorToInt(localCells.y * pixelsPerCell);
        if (flipX)
            x = stampWidth - 1 - x;
        return x >= 0 && x < mask.width && y >= 0 && y < mask.height;
    }

    public static int Pick(RoomData room, Vector2 point)
    {
        int best = -1;
        int nearest = RoomData.DepthCount;
        for (int i = 0; i < room.Stamps.Count; i++)
        {
            StampInstance stamp = room.Stamps[i];
            if (stamp.definition == null)
                continue;
            int density = stamp.definition.PixelsPerCell;
            int width = Mathf.RoundToInt(stamp.definition.SizeInCells.x * density);
            foreach (DepthSlice section in stamp.definition.Sections)
            {
                if (!TryDepth(stamp, section, out int depth) || depth > nearest || room.IsHidden(depth))
                    continue;
                Texture2D mask = section.alphaMask;
                if (mask.isReadable && TryPixel(point - (Vector2)stamp.origin, density, width, stamp.flipX, mask,
                        out int x, out int y) && mask.GetPixel(x, y).a >= 128f / 255f)
                {
                    best = i;
                    nearest = depth;
                }
            }
        }
        return best;
    }
}
