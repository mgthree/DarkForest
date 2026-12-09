using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(40)]
public sealed class BigBirdArtPreview : MonoBehaviour
{
    [Serializable]
    private struct ArtPiece
    {
        public Sprite sprite;
        public Vector2 pivot;
    }

    [SerializeField] private ArtPiece[] source;
    [SerializeField] private BigBirdTestPose pose;
    [SerializeField] private Transform[] legJoints;
    [SerializeField] private Transform[] clawNodes;
    [SerializeField] private Transform[] eyeLayers;
    [SerializeField] private Transform lanternBob;
    [SerializeField] private Light2D lanternLight;
    [SerializeField] private Material spriteMaterial;
    [SerializeField] private bool showSkeleton;
    [SerializeField] private bool useDirectionalEyeRings;
    [SerializeField] private bool showLanternDust = true;

    private static readonly int[] LegParts = { 4, 6, 9, 5, 7, 10 };
    private static readonly int[] EyeParts = { 25, 26, 27, 29, 30, 31, 17, 15, 16 };
    private static readonly Vector2[] AuthoredLeg =
    {
        new Vector2(153, 253), new Vector2(121, 275), new Vector2(138, 297), new Vector2(172, 292),
        new Vector2(185, 260), new Vector2(163, 277), new Vector2(195, 299), new Vector2(231, 292)
    };
    private static readonly Vector2[] AuthoredClaw =
    {
        new Vector2(249, 242), new Vector2(258, 248), new Vector2(268, 257),
        new Vector2(279, 252), new Vector2(291, 247), new Vector2(303, 243),
        new Vector2(315, 239), new Vector2(325, 236), new Vector2(331, 236)
    };

    private readonly Transform[] pieces = new Transform[32];
    private readonly BigBirdEye[] ringEyes = new BigBirdEye[EyeParts.Length];
    private readonly Vector2[] legRest = new Vector2[8];
    private readonly Vector2[] legArt = new Vector2[8];
    private readonly Vector2[] legNow = new Vector2[8];
    private readonly Vector2[] clawRest = new Vector2[9];
    private readonly Vector2[] clawArt = new Vector2[9];
    private readonly Vector2[] clawNow = new Vector2[9];
    private readonly Transform[] seams = new Transform[4];
    private readonly BigBirdClawSkin[] skins = new BigBirdClawSkin[2];
    private SpriteRenderer[] placeholders;
    private bool[] placeholderVisibility;
    private Transform artwork, torso, lamp;
    private Vector3 bodyRestScale, bodyRestPosition, torsoRestPosition;
    private Vector3 lanternLightRest;
    private float lightIntensity;
    private float unitsPerPixel;
    private Vector2 canvasOrigin;
    private Vector2 lanternRestOffset;
    private float clawMotionScale;
    private Sprite seamSprite;
    private Texture2D seamTexture;
    private Sprite glowSprite;
    private Texture2D glowTexture;
    private SpriteRenderer glow;
    private Color? interactionTint;
    private Material dustMaterial;
    private ParticleSystem dust;
    private bool appliedSkeleton;
    private const float GlowRadius = .37f;

    private void Awake()
    {
        placeholders = GetComponentsInChildren<SpriteRenderer>(true);
        if (useDirectionalEyeRings)
            for (int i = 0; i < ringEyes.Length; i++)
                ringEyes[i] = eyeLayers[i].GetComponentInParent<BigBirdEye>();
        placeholderVisibility = Array.ConvertAll(placeholders, r => r.enabled);
        bodyRestScale = pose.BodySprite.localScale;
        bodyRestPosition = pose.BodySprite.localPosition;
        unitsPerPixel = pose.BodySize.x / source[2].sprite.rect.width;
        canvasOrigin = RootPoint(pose.BodySprite.position) - PixelOffset(source[2].pivot);
        // Register the lowest painted sole with the existing rig's support plane.
        BigBirdLeg rightLeg = legJoints[6].GetComponentInParent<BigBirdLeg>();
        canvasOrigin.y += RootPoint(rightLeg.Foot).y - CanvasPoint(new Vector2(0, 307)).y;

        artwork = Create("BigBird V1 Artwork", transform);
        torso = Create("Body art and eyes", pose.BodyAssembly);
        torsoRestPosition = pose.BodyAssembly.InverseTransformPoint(transform.TransformPoint(CanvasPoint(source[2].pivot)));
        lamp = Create("Lantern art", artwork);
        for (int i = 0; i < 2; i++)
            AddPiece(i + 1, lamp, PixelOffset(source[i].pivot - source[1].pivot));
        AddPiece(3, torso, Vector2.zero);
        for (int id = 15; id <= 31; id++)
            AddPiece(id, torso, PixelOffset(source[id - 1].pivot - source[2].pivot));

        for (int i = 0; i < legArt.Length; i++)
        {
            legRest[i] = RootPoint(legJoints[i].position);
            legArt[i] = CanvasPoint(AuthoredLeg[i]);
        }
        foreach (int id in LegParts)
            AddPiece(id, artwork, CanvasPoint(source[id - 1].pivot));
        CreateSeams();

        float rigLength = 0f;
        float paintLength = 0f;
        for (int i = 0; i < clawArt.Length; i++)
        {
            clawArt[i] = CanvasPoint(AuthoredClaw[i]);
            clawRest[i] = RootPoint(clawNodes[i].position);
            if (i == 0) continue;
            rigLength += Vector2.Distance(clawRest[i - 1], clawRest[i]);
            paintLength += Vector2.Distance(clawArt[i - 1], clawArt[i]);
        }
        clawMotionScale = paintLength / rigLength;
        for (int i = 0; i < skins.Length; i++)
        {
            int id = 12 + i;
            ArtPiece piece = source[id - 1];
            skins[i] = new BigBirdClawSkin(Create(piece.sprite.name, artwork).gameObject,
                piece.sprite, CanvasPoint(piece.pivot), unitsPerPixel, clawArt, id);
        }
        lanternRestOffset = CanvasPoint(source[1].pivot) - clawArt[8];
        lanternLightRest = lanternLight.transform.localPosition;
        lightIntensity = lanternLight.intensity;
        CreateGlow();
        CreateDust();
    }

    private void OnEnable()
    {
        if (artwork == null) return;
        artwork.gameObject.SetActive(true);
        torso.gameObject.SetActive(true);
        ApplyPlaceholderVisibility();
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (artwork == null) return;
        UpdateTorso();
        UpdateLegs();
        UpdateClawAndLantern();
        if (appliedSkeleton != showSkeleton) ApplyPlaceholderVisibility();
    }

    private void ApplyPlaceholderVisibility()
    {
        for (int i = 0; i < placeholders.Length; i++)
        {
            SpriteRenderer renderer = placeholders[i];
            renderer.enabled = showSkeleton && IsRigMarker(renderer.transform);
        }
        appliedSkeleton = showSkeleton;
    }

    public void SetInteractionTint(Color? tint)
    {
        var block = new MaterialPropertyBlock();
        var color = tint ?? new Color(0f, 0f, 0f, 0f);
        int feedbackColor = Shader.PropertyToID("_FeedbackColor");
        int feedbackEmission = Shader.PropertyToID("_FeedbackEmission");
        for (int id = 1; id <= 31; id++)
        {
            if ((id > 2 && id < 15) || pieces[id] == null) continue;
            var renderer = pieces[id].GetComponent<SpriteRenderer>();
            renderer.GetPropertyBlock(block);
            block.SetColor(feedbackColor, color);
            block.SetFloat(feedbackEmission, id == 2 && tint.HasValue ? .45f : 0f);
            renderer.SetPropertyBlock(block);
        }
        interactionTint = tint;
    }

    private void UpdateTorso()
    {
        Vector3 scale = pose.BodySprite.localScale;
        torso.localScale = new Vector3(scale.x / bodyRestScale.x, scale.y / bodyRestScale.y, 1f);
        torso.localPosition = torsoRestPosition + pose.BodySprite.localPosition - bodyRestPosition;
        for (int i = 0; i < EyeParts.Length; i++)
        {
            int id = EyeParts[i];
            // Keep the original asymmetric ink around its pivot. Transfer the existing gaze offset.
            pieces[id].localPosition = PixelOffset(source[id - 1].pivot - source[2].pivot)
                + (Vector2)eyeLayers[i].localPosition * .30f;
            if (ringEyes[i] != null)
                pieces[id].localRotation = Quaternion.Euler(0f, 0f, Mathf.DeltaAngle(0f, ringEyes[i].GazeAngle) * (.30f + .17f * (i % 3)));
        }
    }

    private void UpdateLegs()
    {
        for (int i = 0; i < legNow.Length; i++)
            legNow[i] = legArt[i] + RootPoint(legJoints[i].position) - legRest[i];
        for (int i = 0; i < LegParts.Length; i++)
        {
            int first = i + i / 3;
            int id = LegParts[i];
            Vector2 from = legArt[first + 1] - legArt[first];
            Vector2 to = legNow[first + 1] - legNow[first];
            float stretch = Mathf.Max(.001f, to.magnitude / from.magnitude);
            float angle = Vector2.SignedAngle(from, to);
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
            Transform piece = pieces[id];
            Vector2 offset = CanvasPoint(source[id - 1].pivot) - legArt[first];
            piece.SetLocalPositionAndRotation(legNow[first] + (Vector2)(rotation * offset) * stretch, rotation);
            piece.localScale = Vector3.one * (100f * unitsPerPixel * stretch);
        }
        for (int i = 0; i < seams.Length; i++)
            seams[i].localPosition = legNow[(i / 2) * 4 + 1 + i % 2];
    }

    private void UpdateClawAndLantern()
    {
        Vector2 root = RootPoint(clawNodes[0].position);
        for (int i = 0; i < clawNow.Length; i++)
        {
            Vector2 bend = (RootPoint(clawNodes[i].position) - root) - (clawRest[i] - clawRest[0]);
            clawNow[i] = clawArt[i] + root - clawRest[0] + bend * clawMotionScale;
        }
        foreach (BigBirdClawSkin skin in skins)
            skin.Deform(clawNow);

        Quaternion swing = Quaternion.Inverse(transform.rotation) * lanternBob.rotation;
        if (transform.lossyScale.x < 0f)
            swing = Quaternion.Euler(0f, 0f, -swing.eulerAngles.z);
        lamp.SetLocalPositionAndRotation(clawNow[8] + (Vector2)(swing * lanternRestOffset), swing);
        Vector2 flame = PixelOffset(new Vector2(321, 278) - source[1].pivot);
        Vector3 lightPosition = lamp.TransformPoint(flame);
        lanternLight.transform.position = lightPosition;
        float flicker = .95f + .22f * Mathf.Sin(Time.time * 1.8f) + .08f * Mathf.Sin(Time.time * 3.1f);
        lanternLight.intensity = lightIntensity * flicker;
        Color glowColor = interactionTint ?? new Color(1f, .65f, .18f);
        glowColor.a = .25f * flicker;
        glow.color = glowColor;
        var emission = dust.emission;
        emission.enabled = showLanternDust;
    }

    private void CreateGlow()
    {
        const int size = 32;
        glowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 radial = new Vector2(x + .5f, y + .5f) / (size * .5f) - Vector2.one;
            float falloff = Mathf.Clamp01(1f - radial.sqrMagnitude);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(falloff * falloff * 255f));
        }
        glowTexture.SetPixels32(pixels);
        glowTexture.Apply();
        glowSprite = Sprite.Create(glowTexture, new Rect(0, 0, size, size), Vector2.one * .5f,
            size / (2f * GlowRadius));
        Transform halo = Create("Lantern glow", lamp);
        halo.localPosition = PixelOffset(new Vector2(321, 278) - source[1].pivot);
        glow = halo.gameObject.AddComponent<SpriteRenderer>();
        glow.sprite = glowSprite;
        glow.sortingOrder = 0;
    }

    private void CreateSeams()
    {
        const int size = 9;
        seamTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            if ((x - 4) * (x - 4) + (y - 4) * (y - 4) <= 16)
                pixels[y * size + x] = new Color32(0, 0, 0, 255);
        seamTexture.SetPixels32(pixels);
        seamTexture.Apply();
        seamSprite = Sprite.Create(seamTexture, new Rect(0, 0, size, size), Vector2.one * .5f, 1f / unitsPerPixel);
        for (int i = 0; i < seams.Length; i++)
        {
            seams[i] = Create("Leg seam", artwork);
            SpriteRenderer renderer = seams[i].gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = seamSprite;
            renderer.sharedMaterial = spriteMaterial;
            renderer.sortingOrder = 4;
        }
    }

    private void CreateDust()
    {
        Transform emitter = Create("Lantern dust", lamp);
        emitter.localPosition = PixelOffset(new Vector2(321, 278) - source[1].pivot);
        dust = emitter.gameObject.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = dust.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.65f, 1.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.10f, .19f);
        main.startSize = new ParticleSystem.MinMaxCurve(.014f, .026f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .60f, .20f, .43f),
            new Color(1f, .84f, .48f, .75f));
        main.maxParticles = 16;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = dust.emission;
        emission.rateOverTime = 5f;
        var shape = dust.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = .035f;
        shape.angle = 17f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var fade = dust.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .20f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        dustMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = Texture2D.whiteTexture };
        var renderer = emitter.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = dustMaterial;
        renderer.sortingOrder = 32;
        dust.useAutoRandomSeed = false;
        dust.randomSeed = 37;
        dust.Play();
    }

    private void AddPiece(int id, Transform parent, Vector2 position)
    {
        Sprite sprite = source[id - 1].sprite;
        Transform piece = Create(sprite.name, parent);
        piece.localPosition = position;
        piece.localScale = Vector3.one * (100f * unitsPerPixel);
        SpriteRenderer renderer = piece.gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = spriteMaterial;
        renderer.sortingOrder = id;
        pieces[id] = piece;
    }

    private bool IsRigMarker(Transform target)
    {
        return Array.IndexOf(legJoints, target) >= 0 || Array.IndexOf(clawNodes, target) >= 0
            || target.name == "Body Center" || target.name.StartsWith("Segment ", StringComparison.Ordinal);
    }

    private static Transform Create(string name, Transform parent)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    private Vector2 CanvasPoint(Vector2 pixel) => canvasOrigin + PixelOffset(pixel);
    private Vector2 PixelOffset(Vector2 pixel) => new Vector2(pixel.x, -pixel.y) * unitsPerPixel;
    private Vector2 RootPoint(Vector3 world) => transform.InverseTransformPoint(world);

    private void OnDisable()
    {
        if (artwork == null) return;
        artwork.gameObject.SetActive(false);
        torso.gameObject.SetActive(false);
        for (int i = 0; i < placeholders.Length; i++)
            if (placeholders[i] != null) placeholders[i].enabled = placeholderVisibility[i];
        if (lanternLight != null)
        {
            lanternLight.transform.localPosition = lanternLightRest;
            lanternLight.intensity = lightIntensity;
        }
    }

    private void OnDestroy()
    {
        if (artwork == null) return;
        foreach (BigBirdClawSkin skin in skins) skin?.Dispose();
        Destroy(torso.gameObject);
        Destroy(artwork.gameObject);
        Destroy(seamSprite);
        Destroy(seamTexture);
        Destroy(glowSprite);
        Destroy(glowTexture);
        Destroy(dustMaterial);
    }
}
