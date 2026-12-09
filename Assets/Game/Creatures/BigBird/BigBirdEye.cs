using System;
using UnityEngine;

public sealed class BigBirdEye : MonoBehaviour
{
    [Serializable]
    private struct Ring
    {
        public SpriteRenderer renderer;
        [Range(0f, .4f)] public float displacement;
    }

    [SerializeField] private Ring[] rings;
    [SerializeField] private Vector2 forward = Vector2.right;
    [SerializeField] private Vector2 idleHoldRange = new Vector2(.7f, 2.7f);
    [SerializeField, Range(0f, 80f)] private float wanderAngle = 32f;
    [SerializeField, Min(0f)] private float turnSpeed = 100f;
    [SerializeField] private int seed = 19;
    private System.Random random;
    private float remaining, currentAngle, idleAngle;

    public Vector2 Forward => transform.TransformDirection(forward.sqrMagnitude > 0f ? forward.normalized : Vector2.right);

    public float GazeAngle => currentAngle;
    public Vector2 GazeDirection
    {
        get
        {
            float angle = currentAngle * Mathf.Deg2Rad;
            return ((Vector2)transform.TransformVector(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)))).normalized;
        }
    }

    private void Awake()
    {
        random = new System.Random(seed);
    }

    public void Animate(float dt, Vector2? focus)
    {
        if (!focus.HasValue && (remaining -= dt) <= 0f)
        {
            idleAngle = ((float)random.NextDouble() * 2f - 1f) * wanderAngle;
            remaining = Mathf.Max(.05f, Mathf.Lerp(idleHoldRange.x, idleHoldRange.y, (float)random.NextDouble()));
        }
        Vector2 local = focus.HasValue ? (Vector2)transform.InverseTransformPoint(focus.Value) : Vector2.zero;
        float target = focus.HasValue ? Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg : idleAngle;
        currentAngle = Mathf.MoveTowardsAngle(currentAngle, target, turnSpeed * dt);
        float angle = currentAngle * Mathf.Deg2Rad;
        Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        foreach (Ring ring in rings)
            if (ring.renderer != null)
                ring.renderer.transform.localPosition = direction * (ring.displacement * (focus.HasValue ? 1f : .48f));
    }
}
