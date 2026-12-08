using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D), typeof(BigBirdTestPose))]
public sealed class BodyChunk : MonoBehaviour
{
    [SerializeField] private LayerMask groundLayers = Physics2D.DefaultRaycastLayers;
    [SerializeField, Min(0.01f)] private float supportProbeDistance = 0.55f;
    [SerializeField, Min(0f)] private float heightResponse = 9f;
    [SerializeField, Min(0f)] private float maxSupportSpeed = 2.5f;

    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[16];
    private Rigidbody2D body;
    private CapsuleCollider2D capsule;
    private BigBirdTestPose pose;
    private float airGravityScale;

    public Vector2 Velocity => body != null ? body.velocity : Vector2.zero;
    public bool IsSupported { get; private set; }
    public RaycastHit2D SupportHit { get; private set; }
    public float ProbeDistance => supportProbeDistance;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        capsule = GetComponent<CapsuleCollider2D>();
        pose = GetComponent<BigBirdTestPose>();
        airGravityScale = body.gravityScale;

        body.freezeRotation = true;
        capsule.direction = CapsuleDirection2D.Horizontal;
        capsule.size = pose.BodySize;
        capsule.offset = transform.InverseTransformPoint(pose.BodyAssembly.position);
    }

    public void Step(float input, float deltaTime)
    {
        Vector2 velocity = body.velocity;
        float target = Mathf.Clamp(input, -1f, 1f) * pose.MaxMoveSpeed;
        bool reversing = velocity.x * target < 0f;
        float horizontalGoal = reversing ? 0f : target;
        float rate = target == 0f || reversing || Mathf.Abs(target) < Mathf.Abs(velocity.x)
            ? pose.StopDeceleration : pose.StartAcceleration;
        velocity.x = Mathf.MoveTowards(velocity.x, horizontalGoal, rate * deltaTime);

        IsSupported = TryProbeGround(out RaycastHit2D hit);
        SupportHit = hit;
        body.gravityScale = IsSupported ? 0f : airGravityScale;
        if (IsSupported)
        {
            float error = pose.BellyClearance - hit.distance;
            velocity.y = Mathf.Clamp(error * heightResponse, -maxSupportSpeed, maxSupportSpeed);
        }

        body.velocity = velocity;
    }

    // 临时支撑查询。后续可以从足部接触获得同样的支撑距离。
    private bool TryProbeGround(out RaycastHit2D support)
    {
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(groundLayers);
        int count = capsule.Cast(Vector2.down, filter, groundHits, supportProbeDistance);
        support = default;
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D candidate = groundHits[i];
            if (candidate.normal.y < 0.8f)
                continue;
            if (support.collider == null || candidate.distance < support.distance)
                support = candidate;
        }
        return support.collider != null;
    }
}
