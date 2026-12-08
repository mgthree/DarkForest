using UnityEngine;

[DefaultExecutionOrder(25)]
public sealed class BigBirdDebugEyes : MonoBehaviour
{
    [SerializeField] private Transform bodySprite;
    [SerializeField] private BigBirdEye[] mainEyes;
    [SerializeField] private Transform[] minorPupils;
    [SerializeField, Range(0f, .03f)] private float minorTremor = .008f;
    private BigBirdUtilityAI behavior;
    private Vector3 restScale, restPosition;
    private SpriteRenderer[] renderers;
    private Color[] originalColors;
    public System.Collections.Generic.IReadOnlyList<BigBirdEye> MainEyes => mainEyes;

    private void Awake()
    {
        behavior = GetComponentInParent<BigBirdUtilityAI>();
        restScale = bodySprite.localScale;
        restPosition = bodySprite.localPosition;
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        originalColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) originalColors[i] = renderers[i].color;
    }

    public void SetColorState(Color tint)
    {
        for (int i = 0; i < renderers.Length; i++) renderers[i].color = originalColors[i] * tint;
    }

    private void LateUpdate()
    {
        Vector3 scale = bodySprite.localScale;
        transform.localScale = new Vector3(scale.x / restScale.x, scale.y / restScale.y, 1f);
        transform.localPosition = bodySprite.localPosition - restPosition;
        Vector2? focus = behavior != null && behavior.isActiveAndEnabled ? behavior.LookPosition : null;
        foreach (BigBirdEye eye in mainEyes)
            if (eye != null) eye.Animate(Time.deltaTime, focus);
        for (int i = 0; i < minorPupils.Length; i++)
            if (minorPupils[i] != null)
                minorPupils[i].localPosition = Vector3.right * (Mathf.PerlinNoise(i * 7f, Time.time * .9f) - .5f) * minorTremor;
    }
}
