using System;
using UnityEngine;

[ExecuteAlways]
[DefaultExecutionOrder(10)]
[RequireComponent(typeof(DataTextureGenerator))]
public sealed class PaletteTextureGenerator : MonoBehaviour
{
    private const int DepthCount = 30;
    private const int RowCount = 8;

    private enum PreviewMode { RawData, Depth, Palette, GeometryMask, ShadowMask }

    [Serializable]
    private struct MaterialColors
    {
        public Color32 shadow;
        public Color32 lit;

        public MaterialColors(Color32 shadow, Color32 lit)
        {
            this.shadow = shadow;
            this.lit = lit;
        }
    }

    [SerializeField] private Shader previewShader;
    [SerializeField] private PreviewMode previewMode = PreviewMode.Palette;
    [SerializeField, Range(0, 29)] private int debugDepth = 12;
    [SerializeField] private MaterialColors material0 =
        new MaterialColors(new Color32(79, 104, 80, 255), new Color32(165, 195, 121, 255));
    [SerializeField] private MaterialColors material1 =
        new MaterialColors(new Color32(27, 84, 109, 255), new Color32(65, 178, 190, 255));
    [SerializeField] private MaterialColors material2 =
        new MaterialColors(new Color32(117, 72, 42, 255), new Color32(229, 165, 78, 255));
    [SerializeField] private MaterialColors material3 =
        new MaterialColors(new Color32(145, 68, 118, 255), new Color32(233, 134, 174, 255));
    [SerializeField] private Color32 farFogColor = new Color32(62, 73, 106, 255);

    private DataTextureGenerator generator;
    private Texture2D source;
    private Texture2D bakedData;
    private Texture2D palette;
    private Material material;
    private Sprite sprite;
    private GameObject preview;
    private bool needsRebuild;

    public Texture2D NormalPalette => palette;

    public void SetAtmosphere(Texture2D darkPalette, float blend, Vector2 lightPosition, Color lightColor,
        float radius, float strength)
    {
        if (material == null)
            return;
        material.SetTexture("_DarkPaletteTex", darkPalette);
        material.SetFloat("_Atmosphere", darkPalette != null ? Mathf.Clamp01(blend) : 0f);
        material.SetVector("_LanternPosition", new Vector4(lightPosition.x, lightPosition.y, 0f, 0f));
        material.SetColor("_LanternColor", lightColor);
        material.SetFloat("_LanternRadius", radius);
        material.SetFloat("_LanternStrength", strength);
    }

    private void OnEnable()
    {
        generator = GetComponent<DataTextureGenerator>();
        needsRebuild = true;
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.update += Update;
        #endif
        Update();
    }

    private void OnValidate() => needsRebuild = true;

    private void Update()
    {
        if (!needsRebuild && bakedData == generator.DataTexture)
            return;

        ReleasePreview();
        needsRebuild = false;
        bakedData = generator.DataTexture;
        bool maskMode = previewMode == PreviewMode.GeometryMask || previewMode == PreviewMode.ShadowMask;
        source = maskMode ? generator.GetMaskTexture(debugDepth, previewMode == PreviewMode.ShadowMask) : bakedData;
        if (source == null || previewShader == null)
            return;

        palette = generator.RoomDefinition != null ? generator.RoomDefinition.CreatePalette() : GeneratePalette();
        material = new Material(previewShader) { hideFlags = HideFlags.HideAndDontSave };
        material.SetTexture("_PaletteTex", palette);
        material.SetFloat("_PreviewMode", maskMode ? (float)PreviewMode.RawData : (float)previewMode);

        sprite = Sprite.Create(source, new Rect(0, 0, source.width, source.height),
            new Vector2(0.5f, 0.5f), source.height / 5.4f, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.HideAndDontSave;

        preview = new GameObject("GPU Data Preview", typeof(SpriteRenderer));
        preview.hideFlags = HideFlags.HideAndDontSave;
        preview.transform.SetParent(transform, false);
        var renderer = preview.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = material;
    }

    private Texture2D GeneratePalette()
    {
        var colors = new[] { material0, material1, material2, material3 };
        var rows = new Color32[RowCount];
        for (int i = 0; i < colors.Length; i++)
        {
            rows[i * 2] = colors[i].shadow;
            rows[i * 2 + 1] = colors[i].lit;
        }
        return GeneratePalette(rows, farFogColor);
    }

    public static Texture2D GeneratePalette(Color32[] nearColors, Color32 farFogColor)
    {
        var pixels = new Color32[DepthCount * RowCount];
        for (int row = 0; row < RowCount; row++)
        {
            Color32 nearColor = nearColors[row];
            for (int depth = 0; depth < DepthCount; depth++)
            {
                float fog = depth / (DepthCount - 1f);
                Color32 color = Color32.Lerp(nearColor, farFogColor, fog);
                color.a = 255;
                pixels[row * DepthCount + depth] = color;
            }
        }

        var texture = new Texture2D(DepthCount, RowCount, TextureFormat.RGBA32, mipChain: false, linear: false)
        {
            name = "RenderingTest 30x8 Palette",
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(updateMipmaps: false);
        return texture;
    }

    private void OnDisable()
    {
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= Update;
        #endif
        ReleasePreview();
    }

    private void ReleasePreview()
    {
        if (preview != null)
            preview.SetActive(false);
        Release(preview);
        Release(sprite);
        Release(material);
        Release(palette);
        preview = null;
        sprite = null;
        material = null;
        palette = null;
        source = null;
        bakedData = null;
    }

    private static void Release(UnityEngine.Object value)
    {
        if (value == null)
            return;
        if (Application.isPlaying)
            Destroy(value);
        else
            DestroyImmediate(value);
    }
}
