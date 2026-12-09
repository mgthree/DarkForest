using System;
using System.Collections.Generic;
using UnityEngine;

public interface IRoomTerrainQuery
{
    bool IsSolid(Vector2Int cell);
}

public interface IRoomDecorationTextureSource
{
    Texture2D GetTexture();
}

public sealed class RoomData : ScriptableObject, IRoomTerrainQuery
{
    public const int Width = 320;
    public const int Height = 180;
    public const int DepthCount = 30;

    public enum OutputSize { Pixels1280x720, Pixels960x540 }
    private enum CollisionMode { AutoContour, Manual }

    [Serializable]
    private sealed class Slice
    {
        public byte[] cells;
        public bool hidden;
        public bool locked;
    }

    [Serializable]
    public struct Decoration
    {
        public Texture2D texture;
        public Rect boundsInCells;
        [Range(0, 29)] public int depth;
    }

    [Serializable]
    public struct HangingFruitPlacement
    {
        public Vector2 anchorInCells;
        [Min(0.1f)] public float hangingLengthInCells;
        [Range(0, DepthCount - 1)] public int depth;
    }

    [SerializeField] private Slice[] slices = new Slice[DepthCount];
    [SerializeField] private OutputSize output;
    [SerializeField] private Vector2 lightDirection = new Vector2(1f, -1f);
    [SerializeField, Range(0f, 64f)] private float projectionPixels = 4.25f;
    [SerializeField] private Color32[] paletteRows =
    {
        new Color32(79, 104, 80, 255), new Color32(165, 195, 121, 255),
        new Color32(27, 84, 109, 255), new Color32(65, 178, 190, 255),
        new Color32(117, 72, 42, 255), new Color32(229, 165, 78, 255),
        new Color32(145, 68, 118, 255), new Color32(233, 134, 174, 255)
    };
    [SerializeField] private Color32 fogColor = new Color32(62, 73, 106, 255);
    [SerializeField, HideInInspector] private CollisionMode collisionMode;
    [SerializeField, HideInInspector] private byte[] collisionCells;
    [SerializeField, HideInInspector] private Decoration[] decorations = Array.Empty<Decoration>();
    [SerializeField, HideInInspector] private List<StampInstance> stamps = new List<StampInstance>();
    [SerializeField] private List<HangingFruitPlacement> hangingFruit = new List<HangingFruitPlacement>();

    public int OutputScale => output == OutputSize.Pixels960x540 ? 3 : 4;
    public OutputSize Resolution { get => output; set => output = value; }
    public IReadOnlyList<Decoration> Decorations => decorations;
    public IReadOnlyList<StampInstance> Stamps => stamps;
    public IReadOnlyList<HangingFruitPlacement> HangingFruit => hangingFruit;

    public int AddStamp(StampInstance stamp)
    {
        stamps.Add(stamp);
        return stamps.Count - 1;
    }

    public void SetStamp(int index, StampInstance stamp) => stamps[index] = stamp;
    public void RemoveStamp(int index) => stamps.RemoveAt(index);
    public Vector2Int ProjectionOffset => Vector2Int.RoundToInt(lightDirection.normalized * projectionPixels * (OutputScale / 3f));
    public Texture2D CreatePalette() => PaletteTextureGenerator.GeneratePalette(paletteRows, fogColor);
    public bool IsHidden(int depth) => slices[depth]?.hidden ?? false;
    public bool IsLocked(int depth) => slices[depth]?.locked ?? false;
    public void SetHidden(int depth, bool value) => GetSlice(depth).hidden = value;
    public void SetLocked(int depth, bool value) => GetSlice(depth).locked = value;
    public bool HasPaintData(int depth) => (slices[depth]?.cells?.Length ?? 0) != 0;

    public byte GetCell(int depth, int x, int y)
    {
        byte[] cells = slices[depth]?.cells;
        return cells == null || cells.Length == 0 ? (byte)0 : cells[y * Width + x];
    }

    public bool PaintCell(int depth, int x, int y, byte value)
    {
        if (!InBounds(x, y) || IsLocked(depth) || IsHidden(depth) || GetCell(depth, x, y) == value)
            return false;
        Slice slice = GetSlice(depth);
        if (slice.cells == null || slice.cells.Length == 0)
            slice.cells = new byte[Width * Height];
        slice.cells[y * Width + x] = value;
        return true;
    }

    public bool IsSolid(Vector2Int cell) => InBounds(cell.x, cell.y) &&
        collisionCells != null && collisionCells.Length == Width * Height && collisionCells[cell.y * Width + cell.x] != 0;

    public void SetCollisionCells(byte[] cells)
    {
        if (cells == null || cells.Length != Width * Height)
            throw new ArgumentException("Collision mask must match the room grid.", nameof(cells));
        collisionMode = CollisionMode.Manual;
        collisionCells = (byte[])cells.Clone();
    }

    private Slice GetSlice(int depth)
    {
        if (slices[depth] == null)
            slices[depth] = new Slice();
        return slices[depth];
    }

    private static bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;
}
