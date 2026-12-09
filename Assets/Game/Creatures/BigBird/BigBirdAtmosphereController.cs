using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(70)]
public sealed class BigBirdAtmosphereController : MonoBehaviour
{
    [SerializeField] private VisionSensor sensor;
    [SerializeField] private PaletteTextureGenerator environment;
    [SerializeField] private Light2D lanternLight;
    [SerializeField] private SpriteRenderer lanternGlow;
    [Header("视觉确认与暗化")]
    [SerializeField, Min(.01f)] private float darkenSeconds = 4f;
    [SerializeField, Min(.01f)] private float recoverSeconds = 3f;
    [SerializeField] private Color darkTint = new Color(.51f, .65f, .91f, 1f);
    [SerializeField, Range(0f, 1f)] private float nearDarkening = .58f;
    [SerializeField, Range(0f, 1f)] private float farDarkening = .83f;
    [SerializeField] private Vector4 materialDarkening = new Vector4(.63f, .89f, 1f, .89f);
    [Header("灯笼")]
    [SerializeField] private Color lanternColor = new Color(1f, .66f, .27f, 1f);
    [SerializeField, Min(0f)] private float normalBrightness = .40f;
    [SerializeField, Min(0f)] private float darkBrightness = 1.35f;
    [SerializeField, Min(.01f)] private float normalRadius = 1.15f;
    [SerializeField, Min(.01f)] private float darkRadius = 2.25f;
    [SerializeField, Range(0f, 1f)] private float paletteLightStrength = .62f;
    [SerializeField, Range(0f, .5f)] private float pulseAmount = .14f;
    [SerializeField, Min(0f)] private float pulseRate = .32f;
    [SerializeField] private int pulseSeed = 37;
    [Header("预留音频输出")]
    [SerializeField, Range(0f, 1f)] private float darkVolume = .58f;
    [SerializeField, Min(20f)] private float darkLowPassHz = 1250f;

    public float Intensity { get; private set; }
    public bool Confirms(VisionTarget target) => target != null && sensor != null && sensor.isActiveAndEnabled
        && sensor.Visible.ContainsKey(target.GetInstanceID());
    public float EnvironmentVolume => Mathf.Lerp(1f, darkVolume, Intensity);
    public float LowPassHz => Mathf.Exp(Mathf.Lerp(Mathf.Log(22000f), Mathf.Log(Mathf.Max(20f, darkLowPassHz)), Intensity));
    public event Action<float, float> AudioStateChanged;

    private bool encounterSuppressed;
    internal void SuppressEncounter(bool suppress) => encounterSuppressed = suppress;
    internal bool IsOutsideLantern(Vector2 point) => lanternLight == null ||
        Vector2.Distance(point, lanternLight.transform.position) >= lanternLight.pointLightOuterRadius;
    private Color? lanternTintOverride;
    internal void SetLanternTint(Color? color) => lanternTintOverride = color;

    private Texture2D sourcePalette;
    private Texture2D darkPalette;
    private bool paletteDirty = true;

    private void OnValidate() => paletteDirty = true;
    private void LateUpdate() => Step(Time.deltaTime, Time.time);

    public void Step(float dt, float time)
    {
        bool confirmed = !encounterSuppressed && sensor != null && sensor.isActiveAndEnabled && sensor.Visible.Count > 0;
        float before = Intensity;
        Intensity = Mathf.MoveTowards(Intensity, confirmed ? 1f : 0f,
            dt / Mathf.Max(.01f, confirmed ? darkenSeconds : recoverSeconds));
        if (before != Intensity)
            AudioStateChanged?.Invoke(EnvironmentVolume, LowPassHz);

        float noise = Mathf.PerlinNoise(pulseSeed * .173f, time * pulseRate);
        float pulse = 1f + (noise * 2f - 1f) * pulseAmount;
        float brightness = Mathf.Lerp(normalBrightness, darkBrightness, Intensity) * pulse;
        float radius = Mathf.Lerp(normalRadius, darkRadius, Intensity);
        Color activeLanternColor = lanternTintOverride ?? lanternColor;
        Vector2 center = transform.position;
        if (lanternLight != null)
        {
            center = lanternLight.transform.position;
            lanternLight.intensity = brightness;
            lanternLight.color = activeLanternColor;
            lanternLight.pointLightOuterRadius = radius;
            lanternLight.pointLightInnerRadius = radius * .16f;
        }
        if (lanternGlow != null)
        {
            Color tint = activeLanternColor;
            tint.a *= Mathf.Clamp01(brightness * .48f);
            lanternGlow.color = tint;
        }
        if (environment == null || environment.NormalPalette == null)
            return;
        if (paletteDirty || sourcePalette != environment.NormalPalette)
            RefreshDarkPalette(environment.NormalPalette);
        environment.SetAtmosphere(darkPalette, Intensity, center, activeLanternColor, radius, brightness * paletteLightStrength);
    }

    private void RefreshDarkPalette(Texture2D normal)
    {
        sourcePalette = normal;
        paletteDirty = false;
        if (darkPalette == null)
        {
            darkPalette = new Texture2D(normal.width, normal.height, TextureFormat.RGBA32, false)
                { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        }
        Color32[] pixels = normal.GetPixels32();
        for (int row = 0; row < normal.height; row++)
        for (int depth = 0; depth < normal.width; depth++)
        {
            int index = row * normal.width + depth;
            float amount = Mathf.Clamp01(materialDarkening[row / 2] *
                Mathf.Lerp(nearDarkening, farDarkening, (float)depth / Mathf.Max(1, normal.width - 1)));
            Color original = pixels[index];
            Color dark = original * darkTint * .4f;
            dark.a = original.a;
            pixels[index] = Color.Lerp(original, dark, amount);
        }
        darkPalette.SetPixels32(pixels);
        darkPalette.Apply(false);
    }

    private void OnDisable()
    {
        if (environment != null)
            environment.SetAtmosphere(null, 0f, Vector2.zero, Color.white, 1f, 0f);
        if (darkPalette != null)
        {
            Destroy(darkPalette);
            darkPalette = null;
        }
        sourcePalette = null;
        Intensity = 0f;
        AudioStateChanged?.Invoke(EnvironmentVolume, LowPassHz);
    }
}
