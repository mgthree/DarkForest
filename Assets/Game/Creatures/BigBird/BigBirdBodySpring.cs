using UnityEngine;

[DefaultExecutionOrder(10)]
[RequireComponent(typeof(BodyChunk), typeof(BigBirdTestPose))]
public sealed class BigBirdBodySpring : MonoBehaviour
{
    [SerializeField] private BigBirdLeg leftLeg;
    [SerializeField] private BigBirdLeg rightLeg;
    [SerializeField, Min(.1f)] private float mass = 1.4f;
    [SerializeField, Min(0f)] private float stiffness = 24f;
    [SerializeField, Min(0f)] private float damping = 12f;
    [SerializeField, Min(0f)] private float maximumSink = .045f;
    [SerializeField, Min(0f)] private float maximumRise = .008f;
    [SerializeField, Range(0f, .15f)] private float weightShift = .025f;
    [SerializeField, Min(0f)] private float landingKick = .08f;
    [SerializeField, Min(0f)] private float reachMargin = .018f;
    [SerializeField, Range(0f, .15f)] private float maximumSquash = .015f;
    [SerializeField, Range(0f, 8f)] private float stepTilt = .55f;

    private BodyChunk body;
    private BigBirdTestPose pose;
    private Vector3 anchor;
    private float previous;
    private float offset;
    private float speed;
    private float tilt;
    private float interactionAngularVelocity;
    public float InteractionLean { get; private set; }
    private float previousSide;
    private float side;
    private float sideSpeed;
    private float appliedSide;
    private bool leftWasSwinging;
    private bool rightWasSwinging;

    public float Offset => offset;
    public float VerticalSpeed => speed;
    public float VisualTilt => tilt;
    public Vector2 MotionOffset => new Vector2(side, offset);
    public float AppliedOffset { get; private set; }

    private void Awake()
    {
        body = GetComponent<BodyChunk>();
        pose = GetComponent<BigBirdTestPose>();
        anchor = pose.BodyAssembly.localPosition;
    }

    internal void KickInteraction(float impulse) => interactionAngularVelocity += impulse;

    private void FixedUpdate() => Step(Time.fixedDeltaTime);

    public void Step(float dt)
    {
        if (dt <= 0f)
            return;
        previous = offset;
        previousSide = side;
        bool leftSwing = leftLeg.State == BigBirdLeg.MotionState.Swinging;
        bool rightSwing = rightLeg.State == BigBirdLeg.MotionState.Swinging;
        bool landed = (leftWasSwinging && leftLeg.State == BigBirdLeg.MotionState.Planted) ||
            (rightWasSwinging && rightLeg.State == BigBirdLeg.MotionState.Planted);
        leftWasSwinging = leftSwing;
        rightWasSwinging = rightSwing;
        BigBirdLeg moving = leftSwing ? leftLeg : rightSwing ? rightLeg : null;
        float target = 0f;
        float sideTarget = 0f;
        if (body.IsSupported && moving != null)
        {
            float reach = Vector2.Distance(moving.Hip, moving.Foot);
            float extension = Mathf.Clamp01((reach - .42f) / .29f);
            switch (moving.Phase)
            {
                case BigBirdLeg.SwingPhase.Drag: target = -maximumSink * .68f; break;
                case BigBirdLeg.SwingPhase.Retract: target = -maximumSink * Mathf.Lerp(.9f, .45f, extension); break;
                case BigBirdLeg.SwingPhase.Extend: target = maximumRise * Mathf.Lerp(.5f, 1f, extension); break;
                case BigBirdLeg.SwingPhase.Land: target = maximumRise * .45f; break;
            }
            float direction = Mathf.Abs(body.Velocity.x) > .015f ? Mathf.Sign(body.Velocity.x) : 0f;
            switch (moving.Phase)
            {
                case BigBirdLeg.SwingPhase.Drag: sideTarget = -weightShift * .5f * direction; break;
                case BigBirdLeg.SwingPhase.Retract: sideTarget = -weightShift * direction; break;
                case BigBirdLeg.SwingPhase.Extend: sideTarget = weightShift * direction; break;
                case BigBirdLeg.SwingPhase.Land: sideTarget = weightShift * .3f * direction; break;
            }
        }
        if (body.IsSupported && landed)
            speed -= landingKick;

        int substeps = Mathf.Max(1, Mathf.CeilToInt(dt / .005f));
        float h = dt / substeps;
        for (int i = 0; i < substeps; i++)
        {
            float force = stiffness * (target - offset) - damping * speed;
            speed += force / Mathf.Max(.1f, mass) * h;
            offset += speed * h;
            float limited = LimitOffset(offset);
            if (limited != offset)
            {
                offset = limited;
                speed = 0f;
            }
            if (InteractionLean != 0f || interactionAngularVelocity != 0f)
            {
                interactionAngularVelocity += (-stiffness * InteractionLean - damping * interactionAngularVelocity) / mass * h;
                InteractionLean = Mathf.Clamp(InteractionLean + interactionAngularVelocity * h, -5f, 5f);
                if (Mathf.Abs(InteractionLean) + Mathf.Abs(interactionAngularVelocity) < .001f)
                    InteractionLean = interactionAngularVelocity = 0f;
            }
            float sideForce = stiffness * (sideTarget - side) - damping * sideSpeed;
            sideSpeed += sideForce / Mathf.Max(.1f, mass) * h;
            side += sideSpeed * h;
            float limitedSide = LimitSide(side, offset);
            if (limitedSide != side)
            {
                side = limitedSide;
                sideSpeed = 0f;
            }
        }
        float requestedTilt = moving == null ? 0f :
            (leftSwing ? -1f : 1f) * stepTilt * Mathf.Clamp01(Mathf.Abs(offset) / Mathf.Max(.01f, maximumSink));
        tilt = Mathf.Lerp(tilt, requestedTilt, 1f - Mathf.Exp(-8f * dt));
    }

    private float LimitOffset(float value)
    {
        float upper = Mathf.Min(maximumRise, ReachCeiling(leftLeg), ReachCeiling(rightLeg));
        float sink = body.IsSupported ? Mathf.Min(maximumSink, Mathf.Max(0f, body.SupportHit.distance - .065f)) : maximumSink;
        return Mathf.Clamp(value, -sink, Mathf.Max(-sink, upper));
    }

    private float ReachCeiling(BigBirdLeg leg)
    {
        if (leg.State != BigBirdLeg.MotionState.Planted ||
            !leg.TryGetReach(out Vector2 center, out _, out float reach))
            return maximumRise;

        Vector2 delta = center - leg.LandingPoint;
        float radius = Mathf.Max(.001f, reach - reachMargin);
        float x = delta.x - appliedSide + side;
        float height = Mathf.Sqrt(Mathf.Max(0f, radius * radius - x * x));
        return height - (delta.y - AppliedOffset);
    }

    private float LimitSide(float value, float height)
    {
        float lower = -weightShift, upper = weightShift;
        ConstrainSide(leftLeg, height, ref lower, ref upper);
        ConstrainSide(rightLeg, height, ref lower, ref upper);
        return lower <= upper ? Mathf.Clamp(value, lower, upper) : 0f;
    }

    private void ConstrainSide(BigBirdLeg leg, float height, ref float lower, ref float upper)
    {
        if (leg.State != BigBirdLeg.MotionState.Planted ||
            !leg.TryGetReach(out Vector2 center, out _, out float reach))
            return;
        Vector2 delta = center - leg.LandingPoint;
        float y = delta.y - AppliedOffset + height;
        float radius = Mathf.Max(.001f, reach - reachMargin);
        float span = Mathf.Sqrt(Mathf.Max(0f, radius * radius - y * y));
        float x = delta.x - appliedSide;
        lower = Mathf.Max(lower, -span - x);
        upper = Mathf.Min(upper, span - x);
    }

    public void ApplyVisual(float interpolation)
    {
        AppliedOffset = LimitOffset(Mathf.Lerp(previous, offset, interpolation));
        appliedSide = LimitSide(Mathf.Lerp(previousSide, side, interpolation), AppliedOffset);
        pose.BodyAssembly.localPosition = anchor + new Vector3(appliedSide, AppliedOffset, 0f);
    }

    public Vector2 SquashScale
    {
        get
        {
            float squeeze = maximumSquash * Mathf.Clamp01(-AppliedOffset / Mathf.Max(.01f, maximumSink));
            return new Vector2(1f + squeeze * .6f, 1f - squeeze);
        }
    }

    private void OnDisable()
    {
        if (pose != null)
            pose.BodyAssembly.localPosition = anchor;
        InteractionLean = interactionAngularVelocity = 0f;
        AppliedOffset = 0f;
        appliedSide = 0f;
    }
}
