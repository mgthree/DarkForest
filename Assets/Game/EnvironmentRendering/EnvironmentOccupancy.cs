using Unity.Profiling;
using UnityEngine;

namespace Game.EnvironmentRendering
{
    internal sealed class EnvironmentOccupancy
    {
        private static readonly ProfilerMarker BakeMarker = new ProfilerMarker("Environment V03 Bake Static Shadows");
        private readonly uint[] occupancy;
        private readonly int width, height;
        private readonly Vector2 origin;
        private readonly float density;

        public EnvironmentOccupancy(int width, int height, Vector2 origin, float density)
        {
            this.width = width;
            this.height = height;
            this.origin = origin;
            this.density = density;
            occupancy = new uint[width * height];
        }

        public void Add(EnvironmentArt art, int slice, int localDepth, int depth, Vector2 position, float pixelsPerUnit)
        {
            var mask = art.slices[slice].occupied;
            int left = Mathf.Max(0, Mathf.FloorToInt((position.x - origin.x) * density));
            int bottom = Mathf.Max(0, Mathf.FloorToInt((position.y - origin.y) * density));
            int right = Mathf.Min(width, Mathf.CeilToInt((position.x + art.Width / pixelsPerUnit - origin.x) * density));
            int top = Mathf.Min(height, Mathf.CeilToInt((position.y + art.Height / pixelsPerUnit - origin.y) * density));
            uint bit = 1u << depth;
            for (int y = bottom; y < top; y++)
            {
                int v = Mathf.FloorToInt((origin.y + (y + .5f) / density - position.y) * pixelsPerUnit);
                if (v < 0 || v >= art.Height) continue;
                for (int x = left; x < right; x++)
                {
                    int u = Mathf.FloorToInt((origin.x + (x + .5f) / density - position.x) * pixelsPerUnit);
                    if (u < 0 || u >= art.Width) continue;
                    int texel = v * art.Width + u;
                    if (mask[texel] != 0 && (art.usesKeySlices || art.depthPixels[texel] <= localDepth))
                        occupancy[y * width + x] |= bit;
                }
            }
        }

        public void AddPacked(byte[] bytes)
        {
            if (bytes.Length != occupancy.Length * 4)
                throw new System.ArgumentException("Packed painted occupancy does not match the room grid.");
            for (int i = 0; i < occupancy.Length; i++)
            {
                int p = i * 4;
                occupancy[i] |= (uint)bytes[p] | ((uint)bytes[p + 1] << 8)
                    | ((uint)bytes[p + 2] << 16) | ((uint)bytes[p + 3] << 24);
            }
        }

        public Texture2D CreateOccupancyTexture() => Pack(occupancy, "V03 Occupied Depth Bits");

        public Texture2D BakeShadows(Vector2Int offset)
        {
            using (BakeMarker.Auto())
            {
                var shadow = new uint[occupancy.Length];
                var previous = new bool[occupancy.Length];
                var next = new bool[occupancy.Length];
                // One translated union per depth, with a shared addressing space across screen seams.
                int left = Mathf.Max(0, -offset.x), right = Mathf.Min(width, width - offset.x);
                int bottom = Mathf.Max(0, -offset.y), top = Mathf.Min(height, height - offset.y);
                for (int depth = 1; depth < 30; depth++)
                {
                    uint previousBit = 1u << (depth - 1);
                    uint bit = 1u << depth;
                    for (int y = bottom; y < top; y++)
                    for (int x = left; x < right; x++)
                    {
                        int start = y * width + x;
                        int end = (y + offset.y) * width + x + offset.x;
                        bool blocked = previous[start] || (occupancy[start] & previousBit) != 0;
                        next[end] = blocked;
                        if (blocked && (occupancy[end] & bit) != 0) shadow[end] |= bit;
                    }
                    (previous, next) = (next, previous);
                }
                return Pack(shadow, "V03 Static Shadow Bits");
            }
        }

        private Texture2D Pack(uint[] values, string name)
        {
            var rgba = new Color32[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                uint bits = values[i];
                rgba[i] = new Color32((byte)bits, (byte)(bits >> 8), (byte)(bits >> 16), (byte)(bits >> 24));
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
                { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(rgba);
            texture.Apply(false, true);
            return texture;
        }
    }
}
