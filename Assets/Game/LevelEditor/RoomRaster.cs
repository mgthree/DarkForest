public static class RoomRaster
{
    public static void Build(RoomData room, int scale, bool includeHiddenOccluders,
        out bool[][] geometry, out byte[][] materials)
    {
        int width = RoomData.Width * scale;
        int height = RoomData.Height * scale;
        int count = width * height;
        geometry = new bool[RoomData.DepthCount][];
        materials = new byte[RoomData.DepthCount][];
        for (int depth = 0; depth < RoomData.DepthCount; depth++)
        {
            bool visible = !room.IsHidden(depth);
            if (includeHiddenOccluders)
                geometry[depth] = new bool[count];
            if ((!visible && !includeHiddenOccluders) || !room.HasPaintData(depth))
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

                for (int dy = 0; dy < scale; dy++)
                for (int dx = 0; dx < scale; dx++)
                {
                    int index = (y * scale + dy) * width + x * scale + dx;
                    geometry[depth][index] = true;
                    if (visible)
                        materials[depth][index] = (byte)(cell - 1);
                }
            }
        }
        if (room.Stamps.Count > 0)
            StampRaster.Write(room, scale, includeHiddenOccluders, geometry, materials);
    }
}
