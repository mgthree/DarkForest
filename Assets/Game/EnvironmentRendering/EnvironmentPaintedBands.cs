using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EnvironmentRendering
{
    public sealed partial class EnvironmentRoomRenderer
    {
        [Serializable]
        private struct PaintedBand
        {
            public Texture2D albedo;
            [Range(0, 29)] public int depth;
            [Min(0f)] public float horizontalBleed;
        }

        [Header("手绘地图 · 使用切片网格模式")]
        [SerializeField] private PaintedBand[] paintedBands;
        [SerializeField] private TextAsset paintedOccupancy;
        [SerializeField] private bool preservePaintedAlbedo;
        [SerializeField, Range(0f, 1f)] private float paintedDarkBrightness = .10f;

        public void SetAtmosphere(float amount, Transform source, Color color, float radius, float strength)
        {
            darkness = Mathf.Clamp01(amount);
            lantern = source;
            lanternColor = color;
            lanternRadius = radius;
            lanternStrength = strength;
        }

        private void AddPaintedBands(EnvironmentOccupancy grid)
        {
            if (paintedBands == null || paintedBands.Length == 0) return;
            if (paintedOccupancy != null)
                grid.AddPacked(paintedOccupancy.bytes);

            for (int i = 0; i < paintedBands.Length; i++)
            {
                PaintedBand band = paintedBands[i];
                if (band.albedo == null) continue;
                var root = new GameObject(band.albedo.name).transform;
                root.SetParent(transform, false);
                Vector2 origin = transform.position;
                var size = new Vector2(band.albedo.width, band.albedo.height) / 100f;
                float bleed = band.horizontalBleed;
                var bounds = new Rect(origin - Vector2.right * bleed, size + Vector2.right * (2f * bleed));
                var layer = new Layer { transform = root, depth = band.depth, bounds = bounds };
                layers.Add(100 + i, layer);
                occupiedDepths.Add(band.depth);

                var obj = new GameObject("Albedo band");
                obj.transform.SetParent(root, false);
                obj.transform.localPosition = new Vector3(-bleed, 0f);
                obj.transform.localScale = new Vector3(bounds.width, bounds.height, 1f);
                obj.AddComponent<MeshFilter>().sharedMesh = quad;
                var renderer = obj.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sortingOrder = -100 + (29 - band.depth);
                var material = new Material(surfaceShader);
                materials.Add(material);
                material.mainTexture = band.albedo;
                material.SetFloat("_Depth", band.depth);
                material.SetFloat("_PaintedBand", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_PaintedBleed", bleed / size.x);
                renderer.sharedMaterial = material;
                layer.renderers.Add(renderer);
            }
        }
    }
}
