using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EnvironmentRendering
{
    [DefaultExecutionOrder(60)]
    public sealed partial class EnvironmentRoomRenderer : MonoBehaviour
    {
        public enum DebugView { Final, Depth, StaticShadows, Normals, Data, Albedo, Lantern }

        [Serializable]
        public struct Placement
        {
            public EnvironmentArt art;
            public Vector2 position;
            [Range(0, 29)] public int depth;
            [Range(1, 30)] public int thickness;
            [Min(1)] public float pixelsPerUnit;
            public Color tint;
        }

        private sealed class Layer
        {
            public Transform transform;
            public int depth;
            public Rect bounds;
            public readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        }

        private static readonly ProfilerMarker BuildMarker = new ProfilerMarker("Environment V03 Build Sparse Layers");
        private static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("Environment V03 Update Visibility");
        private const int Plane = 12;
        private const float ScreenWidth = 12.8f;
        private const float Height = 7.2f;

        [SerializeField] private Camera roomCamera;
        [SerializeField] private Shader surfaceShader;
        [SerializeField] private Placement[] placements;
        [SerializeField, Range(1, 3)] private int screens = 3;
        [SerializeField, Range(25, 100)] private int lightSamplesPerUnit = 25;
        [SerializeField] private Vector2 parallaxAnchor = new Vector2(6.4f, 3.6f);
        [SerializeField] private Transform lantern;
        [SerializeField] private Color lanternColor = new Color(1f, .70f, .37f);
        [SerializeField, Range(0, 29)] private int lanternDepth = 7;
        [SerializeField, Min(.05f)] private float lanternRadius = 4f;
        [SerializeField, Min(0)] private float lanternStrength = 1.6f;
        [SerializeField, Range(0f, 1f)] private float darkness;
        [SerializeField] private Color fog = new Color(.13f, .20f, .24f, .56f);
        [SerializeField] private bool dynamicLight = true;
        [SerializeField] private DebugView view;

        private readonly Dictionary<int, Layer> layers = new Dictionary<int, Layer>();
        private readonly HashSet<int> occupiedDepths = new HashSet<int>();
        private readonly List<Material> materials = new List<Material>();
        private Mesh quad;
        private MaterialPropertyBlock layerInputs;
        private Texture2D occupancy, shadows;
        private int width, height;

        public int CachedLayers => layers.Count;
        public int OccupiedDepths => occupiedDepths.Count;
        public int VisibleLayers { get; private set; }
        public int PackedGridBytes => width * height * 8;
        public Shader SurfaceShader => surfaceShader;

        private void Awake()
        {
            using (BuildMarker.Auto())
            {
                width = Mathf.RoundToInt(screens * ScreenWidth * lightSamplesPerUnit);
                height = Mathf.RoundToInt(Height * lightSamplesPerUnit);
                layerInputs = new MaterialPropertyBlock();
                Vector2 origin = transform.position;
                var grid = new EnvironmentOccupancy(width, height, origin, lightSamplesPerUnit);
                quad = CreateQuad();
                if (placements != null)
                    foreach (var placement in placements)
                        if (placement.art != null && placement.pixelsPerUnit > 0f)
                            AddPlacement(placement, grid);
                AddPaintedBands(grid);
                occupancy = grid.CreateOccupancyTexture();
                int shadowOffset = Mathf.Max(1, Mathf.RoundToInt(lightSamplesPerUnit * .04f));
                shadows = grid.BakeShadows(new Vector2Int(shadowOffset, -shadowOffset));
                MeasureSharedTextures();
                if (storageMode != StorageMode.SliceMeshes) BakeCache();
            }
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += SetCameraInputs;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= SetCameraInputs;

        private void AddPlacement(Placement placement, EnvironmentOccupancy grid)
        {
            var art = placement.art;
            Vector2 position = placement.position + (Vector2)transform.position;
            Vector2 size = new Vector2(art.Width, art.Height) / placement.pixelsPerUnit;
            int screen = Mathf.Clamp(Mathf.FloorToInt((placement.position.x + size.x * .5f) / ScreenWidth), 0, screens - 1);
            var range = new Rect(position, size);
            for (int localDepth = 0; localDepth < placement.thickness; localDepth++)
            {
                int depth = localDepth + placement.depth;
                if (depth >= 30) break;
                int slice = art.SliceAt(localDepth);
                if (slice < 0 || !HasOccupancy(art, slice, localDepth)) continue;
                occupiedDepths.Add(depth);
                int key = screen * 30 + depth;
                if (!layers.TryGetValue(key, out Layer layer))
                {
                    var root = new GameObject($"Chunk {screen + 1} / Depth {depth:00}").transform;
                    root.SetParent(transform, false);
                    layers.Add(key, layer = new Layer { transform = root, depth = depth, bounds = range });
                }
                else
                {
                    Vector2 min = Vector2.Min(layer.bounds.min, range.min);
                    Vector2 max = Vector2.Max(layer.bounds.max, range.max);
                    layer.bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                }
                var obj = new GameObject(art.name);
                obj.transform.SetParent(layer.transform, false);
                obj.transform.position = position;
                obj.transform.localScale = new Vector3(size.x, size.y, 1f);
                obj.AddComponent<MeshFilter>().sharedMesh = quad;
                var renderer = obj.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                var material = new Material(surfaceShader);
                materials.Add(material);
                material.mainTexture = art.albedo;
                material.SetTexture("_SurfaceTex", art.surface);
                material.SetTexture("_SliceMasks", art.masks);
                if (art.emission != null) material.SetTexture("_EmissionTex", art.emission);
                material.SetVector("_SourceSize", new Vector4(art.Width, art.Height, 1f / placement.pixelsPerUnit, art.hasDepthMap ? 1f : 0f));
                material.SetColor("_AlbedoTint", placement.tint);
                material.SetFloat("_Depth", depth);
                material.SetFloat("_LocalDepth", localDepth);
                material.SetFloat("_Slice", slice);
                material.SetFloat("_UsesSlices", art.usesKeySlices ? 1f : 2f);
                material.SetFloat("_UsesEmission", art.emission != null ? 1f : 0f);
                renderer.sharedMaterial = material;
                layer.renderers.Add(renderer);
                grid.Add(art, slice, localDepth, depth, position, placement.pixelsPerUnit);
            }
        }

        private static bool HasOccupancy(EnvironmentArt art, int slice, int localDepth)
        {
            byte[] mask = art.slices[slice].occupied;
            for (int i = 0; i < mask.Length; i++)
                if (mask[i] != 0 && (art.usesKeySlices || art.depthPixels[i] <= localDepth)) return true;
            return false;
        }

        private static Mesh CreateQuad()
        {
            var mesh = new Mesh { name = "Environment pixel cutout quad" };
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up, Vector3.right + Vector3.up };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            mesh.colors32 = new Color32[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            return mesh;
        }

        public Vector2 VisibleParallaxOffset(int depth)
        {
            return roomCamera != null ? ParallaxOffset(depth, roomCamera.transform.position) : Vector2.zero;
        }

        private Vector2 ParallaxOffset(int depth, Vector2 center)
        {
            Vector2 offset = (center - parallaxAnchor) * ((Plane - depth) * .019f);
            return (Vector2)Vector2Int.RoundToInt(offset * 100f) / 100f;
        }

        private void LateUpdate()
        {
            if (roomCamera == null) return;
            using (UpdateMarker.Auto())
            {
                Vector2 center = roomCamera.transform.position;
                float w = roomCamera.orthographicSize * roomCamera.aspect;
                float h = roomCamera.orthographicSize;
                // Margin also covers the next few pixel-snapped positions at a viewport edge.
                var viewport = Rect.MinMaxRect(center.x - w - .1f, center.y - h - .1f,
                    center.x + w + .1f, center.y + h + .1f);
                VisibleLayers = 0;
                foreach (Layer layer in layers.Values)
                {
                    Vector2 offset = ParallaxOffset(layer.depth, center);
                    var moved = new Rect(layer.bounds.position + offset, layer.bounds.size);
                    bool visible = storageMode == StorageMode.SliceMeshes && moved.Overlaps(viewport);
                    if (layer.transform.gameObject.activeSelf != visible) layer.transform.gameObject.SetActive(visible);
                    if (visible) VisibleLayers++;
                    if ((Vector2)layer.transform.localPosition == offset) continue;
                    layer.transform.localPosition = offset;
                    layerInputs.SetVector("_ParallaxOffset", new Vector4(offset.x, offset.y, 0f, 0f));
                    foreach (var renderer in layer.renderers)
                        renderer.SetPropertyBlock(layerInputs);
                }
                UpdateCachedSurfaces(center, viewport);
            }
        }

        private void SetCameraInputs(ScriptableRenderContext context, Camera camera)
        {
            if (camera != roomCamera || occupancy == null) return;
            Vector2 origin = transform.position;
            Shader.SetGlobalVector("_EnvGrid", new Vector4(origin.x, origin.y, lightSamplesPerUnit, width));
            Shader.SetGlobalFloat("_EnvGridHeight", height);
            Shader.SetGlobalTexture("_EnvOccupancy", occupancy);
            Shader.SetGlobalTexture("_EnvShadows", shadows);
            Shader.SetGlobalColor("_EnvFog", fog);
            Shader.SetGlobalFloat("_EnvView", (int)view);
            Shader.SetGlobalFloat("_EnvDarkness", darkness);
            Shader.SetGlobalFloat("_EnvNeutralAlbedo", preservePaintedAlbedo ? 1f : 0f);
            Shader.SetGlobalFloat("_EnvPaintedDarkBrightness", paintedDarkBrightness);
            Shader.SetGlobalFloat("_EnvLighting", dynamicLight ? 1f : 0f);
            Vector2 light = lantern != null ? lantern.position : Vector3.zero;
            Shader.SetGlobalVector("_EnvLamp", new Vector4(light.x, light.y, lanternDepth, lanternRadius));
            Color color = QualitySettings.activeColorSpace == ColorSpace.Linear ? lanternColor.linear : lanternColor;
            color.a = lantern != null ? lanternStrength : 0f;
            Shader.SetGlobalVector("_EnvLampColor", color);
        }

        private void OnDestroy()
        {
            ReleaseCachedSurfaces();
            foreach (Material material in materials) Destroy(material);
            Destroy(quad);
            Destroy(occupancy);
            Destroy(shadows);
        }
    }
}
