using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Profiling;

namespace Game.EnvironmentRendering
{
    public sealed partial class EnvironmentRoomRenderer
    {
        public enum StorageMode { SliceMeshes, VisibleSurface, DepthBands }

        private struct SourcePixels
        {
            public Color32[] color, data, emission;
        }

        private sealed class CachedSurface
        {
            public Rect bounds;
            public MeshRenderer renderer;
            public int plane;
        }

        [SerializeField] private StorageMode storageMode;
        [SerializeField, Range(25, 100)] private int cachePixelsPerUnit = 100;
        [SerializeField] private bool compressCacheAlbedo = true;
        private readonly List<CachedSurface> cachedSurfaces = new List<CachedSurface>();
        private readonly List<Texture2D> cacheTextures = new List<Texture2D>();
        private readonly List<Material> cacheMaterials = new List<Material>();
        private GameObject cacheRoot;
        private static readonly int[] NearFar = { 0, 8, 17, 30 };
        private static readonly int[] BandPlane = { 4, Plane, 23 };

        public int CacheBlockCount => cachedSurfaces.Count;
        public long SampledTextureBytes { get; private set; }
        public long SampledUnityTextureBytes { get; private set; }
        public string CacheAlbedoFormat { get; private set; }

        public void SetStorage(StorageMode mode, int density, bool compress)
        {
            ReleaseCachedSurfaces();
            storageMode = mode;
            cachePixelsPerUnit = Mathf.Clamp(density, 25, 100);
            compressCacheAlbedo = compress;
            MeasureSharedTextures();
            if (mode != StorageMode.SliceMeshes) BakeCache();
        }

        private void MeasureSharedTextures()
        {
            SampledTextureBytes = PackedGridBytes;
            SampledUnityTextureBytes = Profiler.GetRuntimeMemorySizeLong(occupancy) + Profiler.GetRuntimeMemorySizeLong(shadows);
            if (storageMode != StorageMode.SliceMeshes) return;
            var unique = new HashSet<EnvironmentArt>();
            foreach (var entry in placements)
            {
                var art = entry.art;
                if (art == null || !unique.Add(art)) continue;
                SampledTextureBytes += ((art.emission != null ? 3 : 2) + art.masks.depth) * (long)art.Width * art.Height * 4;
                SampledUnityTextureBytes += Profiler.GetRuntimeMemorySizeLong(art.albedo) +
                    Profiler.GetRuntimeMemorySizeLong(art.surface) + Profiler.GetRuntimeMemorySizeLong(art.masks);
                if (art.emission != null) SampledUnityTextureBytes += Profiler.GetRuntimeMemorySizeLong(art.emission);
            }
        }

        private void BakeCache()
        {
            if (quad == null || placements == null) return;
            var sources = new Dictionary<EnvironmentArt, SourcePixels>();
            foreach (var entry in placements)
                if (entry.art != null && !sources.ContainsKey(entry.art))
                    sources.Add(entry.art, new SourcePixels
                    {
                        color = Read(entry.art.albedo, false),
                        data = Read(entry.art.surface, true),
                        emission = entry.art.emission != null ? Read(entry.art.emission, false) : null
                    });
            cacheRoot = new GameObject("Experimental Baked Surface Cache");
            cacheRoot.transform.SetParent(transform, false);
            int bands = storageMode == StorageMode.VisibleSurface ? 1 : BandPlane.Length;
            for (int band = 0; band < bands; band++)
            for (int screen = 0; screen < screens; screen++)
                BakeBlock(screen, band, bands, sources);
        }

        private void BakeBlock(int screen, int band, int bands, Dictionary<EnvironmentArt, SourcePixels> sources)
        {
            int density = cachePixelsPerUnit;
            int w = Mathf.RoundToInt(ScreenWidth * density), h = Mathf.RoundToInt(Height * density);
            int near = bands == 1 ? 0 : NearFar[band], far = bands == 1 ? 30 : NearFar[band + 1];
            float baseX = screen * ScreenWidth;
            var albedo = new Color32[w * h];
            var data = new Color32[w * h];
            var emit = new Color32[w * h];
            for (int i = 0; i < data.Length; i++) data[i].r = 255;
            int minX = w, minY = h, maxX = 0, maxY = 0;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            foreach (var entry in placements)
            {
                var art = entry.art;
                if (art == null || entry.depth >= far || entry.depth + entry.thickness <= near) continue;
                var source = sources[art];
                int left = Mathf.Max(0, Mathf.FloorToInt((entry.position.x - baseX) * density));
                int right = Mathf.Min(w, Mathf.CeilToInt((entry.position.x - baseX + art.Width / entry.pixelsPerUnit) * density));
                int bottom = Mathf.Max(0, Mathf.FloorToInt(entry.position.y * density));
                int top = Mathf.Min(h, Mathf.CeilToInt((entry.position.y + art.Height / entry.pixelsPerUnit) * density));
                int first = Mathf.Max(near, entry.depth), end = Mathf.Min(far, entry.depth + entry.thickness);
                for (int y = bottom; y < top; y++)
                {
                    int v = Mathf.FloorToInt(((y + .5f) / density - entry.position.y) * entry.pixelsPerUnit);
                    if (v < 0 || v >= art.Height) continue;
                    for (int x = left; x < right; x++)
                    {
                        int u = Mathf.FloorToInt((baseX + (x + .5f) / density - entry.position.x) * entry.pixelsPerUnit);
                        if (u < 0 || u >= art.Width) continue;
                        int raw = v * art.Width + u, at = y * w + x;
                        for (int depth = first; depth < end && depth <= data[at].r; depth++)
                        {
                            int local = depth - entry.depth, slice = art.SliceAt(local);
                            if (slice < 0) continue;
                            byte[] mask = art.slices[slice].occupied;
                            if (mask[raw] == 0 || (!art.usesKeySlices && art.depthPixels[raw] > local)) continue;
                            Color original = source.color[raw];
                            albedo[at] = linear ? (original.linear * entry.tint.linear).gamma : original * entry.tint;
                            data[at] = EncodeSurface(source, art, mask, u, v, depth, entry.pixelsPerUnit);
                            emit[at] = source.emission == null ? default : source.emission[raw];
                            minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y);
                            maxX = Mathf.Max(maxX, x + 1); maxY = Mathf.Max(maxY, y + 1);
                            break;
                        }
                    }
                }
            }
            if (maxX <= minX || maxY <= minY) return;
            // Align compression blocks against the room grid, not the cropped rectangle.
            minX &= ~3; minY &= ~3;
            maxX = Mathf.Min(w, (maxX + 3) & ~3); maxY = Mathf.Min(h, (maxY + 3) & ~3);
            int cw = maxX - minX, ch = maxY - minY;
            var area = new Rect(baseX + minX / (float)density, minY / (float)density, cw / (float)density, ch / (float)density);
            var rect = new RectInt(minX, minY, cw, ch);
            var diffuse = MakeBlock(albedo, w, rect, "Cached Albedo", false, compressCacheAlbedo);
            var packed = MakeBlock(data, w, rect, "Cached Depth Material Normal", true, false);
            Texture2D emissive = null;
            for (int i = 0; i < emit.Length; i++)
                if (emit[i].a != 0) { emissive = MakeBlock(emit, w, rect, "Cached Emission", false, true); break; }

            var obj = new GameObject($"Surface cache {screen + 1}.{band + 1}");
            obj.transform.SetParent(cacheRoot.transform, false);
            obj.transform.localPosition = area.position;
            obj.transform.localScale = new Vector3(area.width, area.height, 1);
            obj.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = obj.AddComponent<MeshRenderer>();
            var material = new Material(surfaceShader);
            material.EnableKeyword("ENV_BAKED");
            material.mainTexture = diffuse;
            material.SetTexture("_SurfaceTex", packed);
            material.SetVector("_SourceSize", new Vector4(cw, ch, 0, 0));
            if (emissive != null)
            {
                material.SetTexture("_EmissionTex", emissive);
                material.SetFloat("_UsesEmission", 1);
            }
            renderer.sharedMaterial = material;
            cacheMaterials.Add(material);
            var bounds = new Rect(area.position + (Vector2)transform.position, area.size);
            cachedSurfaces.Add(new CachedSurface { renderer = renderer, bounds = bounds, plane = bands == 1 ? Plane : BandPlane[band] });
            CacheAlbedoFormat = diffuse.format.ToString();
        }

        private static Color32 EncodeSurface(SourcePixels source, EnvironmentArt art, byte[] mask, int x, int y, int depth, float ppu)
        {
            int pixel = y * art.Width + x;
            Color32 center = source.data[pixel];
            float Gradient(int dx, int dy)
            {
                int u = x + dx, v = y + dy;
                if (u < 0 || u >= art.Width || v < 0 || v >= art.Height) return center.r;
                int p = v * art.Width + u;
                Color32 neighbor = source.data[p];
                return mask[p] == 0 || neighbor.a < 128 || neighbor.g != center.g ||
                    Mathf.Abs(neighbor.r - center.r) > 2 ? center.r : neighbor.r;
            }
            float sx = art.hasDepthMap ? Mathf.Clamp((Gradient(1, 0) - Gradient(-1, 0)) * .04f * ppu, -1, 1) : 0;
            float sy = art.hasDepthMap ? Mathf.Clamp((Gradient(0, 1) - Gradient(0, -1)) * .04f * ppu, -1, 1) : 0;
            return new Color32((byte)depth, center.g, (byte)Mathf.RoundToInt((sx * .5f + .5f) * 255), (byte)Mathf.RoundToInt((sy * .5f + .5f) * 255));
        }

        private Texture2D MakeBlock(Color32[] values, int stride, RectInt rect, string title, bool linear, bool compress)
        {
            var texture = new Texture2D(rect.width, rect.height, TextureFormat.RGBA32, false, linear)
                { name = title, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var data = new Color32[rect.width * rect.height];
            for (int y = 0; y < rect.height; y++)
                System.Array.Copy(values, (y + rect.y) * stride + rect.x, data, y * rect.width, rect.width);
            texture.SetPixels32(data);
            texture.Apply(false, false);
            if (compress) texture.Compress(true);
            texture.Apply(false, true);
            cacheTextures.Add(texture);
            long blocks = ((rect.width + 3) / 4L) * ((rect.height + 3) / 4L);
            SampledTextureBytes += texture.format == TextureFormat.DXT1 ? blocks * 8 :
                texture.format == TextureFormat.DXT5 ? blocks * 16 : (long)rect.width * rect.height * 4;
            SampledUnityTextureBytes += Profiler.GetRuntimeMemorySizeLong(texture);
            return texture;
        }

        private static Color32[] Read(Texture2D source, bool linear)
        {
            var old = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32,
                linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, linear);
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(copy);
            }
        }

        private void UpdateCachedSurfaces(Vector2 center, Rect viewport)
        {
            foreach (var block in cachedSurfaces)
            {
                Vector2 offset = (center - parallaxAnchor) * ((Plane - block.plane) * .019f);
                offset = (Vector2)Vector2Int.RoundToInt(offset * 100f) / 100f;
                var moved = new Rect(block.bounds.position + offset, block.bounds.size);
                block.renderer.enabled = moved.Overlaps(viewport);
                if (block.renderer.enabled) VisibleLayers++;
                block.renderer.transform.position = moved.position;
                layerInputs.SetVector("_ParallaxOffset", new Vector4(offset.x, offset.y));
                block.renderer.SetPropertyBlock(layerInputs);
            }
        }

        private void ReleaseCachedSurfaces()
        {
            if (cacheRoot != null) { cacheRoot.SetActive(false); Destroy(cacheRoot); }
            foreach (var texture in cacheTextures) Destroy(texture);
            foreach (var material in cacheMaterials) Destroy(material);
            cacheTextures.Clear();
            cacheMaterials.Clear();
            cachedSurfaces.Clear();
            CacheAlbedoFormat = null;
        }
    }
}
