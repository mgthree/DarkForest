using UnityEngine;

[DefaultExecutionOrder(50)]
[RequireComponent(typeof(BodyChunk))]
public sealed class BigBirdGait : MonoBehaviour
{
    [SerializeField] private BigBirdLeg leftLeg;
    [SerializeField] private BigBirdLeg rightLeg;
    [SerializeField, Min(0f)] private float stepLength = 0.35f;
    [SerializeField] private BigBirdStepProfile stepProfile = new BigBirdStepProfile();
    [SerializeField, Tooltip("X 为最小抬脚高度，Y 为最大抬脚高度。")]
    private Vector2 liftHeightRange = new Vector2(0.06f, 0.09f);
    [SerializeField, Range(0f, 0.5f)] private float strideVariation = 0.17f;
    [SerializeField, Range(0f, 0.5f)] private float foldVariation = 0.22f;
    [SerializeField] private int motionSeed = 37;
    [SerializeField, Min(0f)] private float stepThreshold = 0.08f;
    [SerializeField, Min(0f)] private float supportReachMargin = 0.025f;
    [SerializeField] private LayerMask groundLayers = Physics2D.DefaultRaycastLayers;

    [SerializeField] private bool recoverBlockedStride;
    private float requestedDirection;
    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[16];
    private BodyChunk body;
    private Rigidbody2D rigidBody;
    private BigBirdTestPose pose;
    private BigBirdLeg swinging;
    private bool hadSupport;
    private System.Random motionRandom;
    private int currentSeed;
    private Vector3 variation;
    private bool hasVariation;
    private float initialSupportX;

    private void Awake()
    {
        body = GetComponent<BodyChunk>();
        rigidBody = GetComponent<Rigidbody2D>();
        pose = GetComponent<BigBirdTestPose>();
    }

    private void LateUpdate() => Step(Time.deltaTime);

    public float LimitMoveInput(float input, float deltaTime)
    {
        requestedDirection = Mathf.Sign(input) * (input != 0f ? 1f : 0f);
        if (input == 0f || !body.IsSupported || pose.MaxMoveSpeed <= 0f || leftLeg == null || rightLeg == null)
            return input;

        float direction = Mathf.Sign(input);
        float distanceToLimit = Mathf.Min(RemainingReach(leftLeg, direction), RemainingReach(rightLeg, direction));
        // 给下一物理帧和减速留出余量。摆动完成后恢复玩家请求的速度。
        float room = Mathf.Max(0f, distanceToLimit - Mathf.Abs(body.Velocity.x) * deltaTime);
        float safeSpeed = Mathf.Sqrt(2f * pose.StopDeceleration * room);
        return Mathf.Sign(input) * Mathf.Min(Mathf.Abs(input), safeSpeed / pose.MaxMoveSpeed);
    }

    private float RemainingReach(BigBirdLeg leg, float direction)
    {
        if (leg.State != BigBirdLeg.MotionState.Planted ||
            !leg.TryGetReach(out Vector2 center, out _, out float reach))
            return float.PositiveInfinity;
        Vector2 delta = center - leg.LandingPoint;
        float radius = Mathf.Max(0f, reach - supportReachMargin);
        float horizontalReach = Mathf.Sqrt(Mathf.Max(0f, radius * radius - delta.y * delta.y));
        return horizontalReach - delta.x * direction;
    }

    public void Step(float deltaTime)
    {
        if (leftLeg == null || rightLeg == null)
            return;

        if (!body.IsSupported)
        {
            leftLeg.Release();
            rightLeg.Release();
            swinging = null;
        }
        else
        {
            if (!hadSupport)
            {
                initialSupportX = rigidBody.position.x;
                SeedFoot(leftLeg);
                SeedFoot(rightLeg);
            }

            ReleaseIfOutOfReach(leftLeg);
            ReleaseIfOutOfReach(rightLeg);
            if (swinging != null)
            {
                swinging.AdvanceSwing(deltaTime);
                if (swinging.State != BigBirdLeg.MotionState.Swinging)
                {
                    swinging = null;
                }
            }
            if (swinging == null)
                ChooseStep();
        }

        hadSupport = body.IsSupported;
        leftLeg.ApplyPose(groundLayers, deltaTime);
        rightLeg.ApplyPose(groundLayers, deltaTime);
    }

    private void ChooseStep()
    {
        float speed = body.Velocity.x;
        float direction = Mathf.Abs(speed) > 0.025f ? Mathf.Sign(speed) : 0f;
        bool stalled = recoverBlockedStride && direction == 0f && requestedDirection != 0f;
        if (stalled) direction = requestedDirection;
        bool leftNeedsSupport = leftLeg.State == BigBirdLeg.MotionState.Unplanted;
        bool rightNeedsSupport = rightLeg.State == BigBirdLeg.MotionState.Unplanted;
        if (leftNeedsSupport && TryStart(leftLeg, direction, speed))
            return;
        if (rightNeedsSupport)
        {
            TryStart(rightLeg, direction, speed);
            return;
        }
        if (leftNeedsSupport || direction == 0f)
            return;

        if (!stalled && Mathf.Abs(rigidBody.position.x - initialSupportX) < stepThreshold)
            return;

        float left = RemainingReach(leftLeg, direction);
        float right = RemainingReach(rightLeg, direction);
        Vector4 phases = stepProfile.Durations;
        float planningDistance = Mathf.Abs(speed) * (phases.x + phases.y + phases.z + phases.w) * .78f + supportReachMargin;
        if (stalled || Mathf.Min(left, right) <= planningDistance)
            TryStart(left <= right ? leftLeg : rightLeg, direction, speed);
    }

    private bool TryStart(BigBirdLeg leg, float direction, float speed)
    {
        if (Other(leg).State != BigBirdLeg.MotionState.Planted)
        {
            SeedFoot(Other(leg));
            if (Other(leg).State != BigBirdLeg.MotionState.Planted)
                return false;
        }
        if (motionRandom == null || currentSeed != motionSeed)
        {
            currentSeed = motionSeed;
            motionRandom = new System.Random(motionSeed);
            hasVariation = false;
        }
        if (!hasVariation)
        {
            variation = new Vector3((float)motionRandom.NextDouble(), (float)motionRandom.NextDouble(),
                (float)motionRandom.NextDouble());
            hasVariation = true;
        }

        Vector4 durations = stepProfile.Durations * Mathf.Lerp(.92f, 1.18f, variation.x);
        float stepTime = durations.x + durations.y + durations.z + durations.w;
        float liftHeight = Mathf.Max(0f, Mathf.Lerp(liftHeightRange.x, liftHeightRange.y, variation.y));
        float fold = Mathf.Lerp(1f - foldVariation, 1f + foldVariation, variation.z);
        float reach = stepLength * Mathf.Lerp(1f - strideVariation, 1f + strideVariation, variation.x);
        // 从理想步幅往回采样，并为迈步期间身体的水平位移留出余量。
        Vector2 predictedHip = leg.Hip + Vector2.right * (speed * stepTime);
        for (int i = 0; i <= 6; i++)
        {
            float stride = Mathf.Min(reach, leg.MaxReach) * (1f - i / 6f);
            float x = direction == 0f ? leg.RestFoot.x : leg.Hip.x + direction * stride;
            if (!TryGround(leg, x, out Vector2 point) || !leg.CanReach(point, predictedHip))
                continue;
            if (leg.State == BigBirdLeg.MotionState.Planted &&
                (point.x - leg.LandingPoint.x) * direction <= 0.01f)
                continue;

            leg.BeginSwing(point, stepProfile, durations, liftHeight, fold, direction);
            hasVariation = false;
            swinging = leg;
            return true;
        }
        return false;
    }

    private void SeedFoot(BigBirdLeg leg)
    {
        if (TryGround(leg, leg.RestFoot.x, out Vector2 point))
            leg.Plant(point);
    }

    private bool TryGround(BigBirdLeg leg, float x, out Vector2 point)
    {
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(groundLayers);
        Vector2 origin = new Vector2(x, leg.Hip.y);
        int count = Physics2D.Raycast(origin, Vector2.down, filter, groundHits, leg.MaxReach * 1.5f);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = groundHits[i];
            if (hit.rigidbody == rigidBody || hit.distance == 0f || hit.normal.y < 0.75f)
                continue;
            if (leg.CanReach(hit.point, leg.Hip))
            {
                point = hit.point;
                return true;
            }
        }

        point = default;
        return false;
    }

    private static void ReleaseIfOutOfReach(BigBirdLeg leg)
    {
        if (leg.State == BigBirdLeg.MotionState.Planted && !leg.CanReach(leg.LandingPoint, leg.Hip))
            leg.Release();
    }

    private BigBirdLeg Other(BigBirdLeg leg) => leg == leftLeg ? rightLeg : leftLeg;
}
