using UnityEngine;

public sealed class BigBirdLeg : MonoBehaviour
{
    public enum MotionState { Unplanted, Planted, Swinging }
    public enum SwingPhase { Drag, Retract, Extend, Land }

    [SerializeField] private Transform hip;
    [SerializeField] private Transform knee;
    [SerializeField] private Transform ankle;
    [SerializeField] private Transform toe;
    [SerializeField] private Transform upperSegment;
    [SerializeField] private Transform lowerSegment;
    [SerializeField] private Transform footSegment;
    [SerializeField, Min(0f)] private float soleOffset = 0.13f;
    [SerializeField] private bool bendNegative;

    public float UpperLength { get; private set; }
    public float LowerLength { get; private set; }
    public Vector2 Hip => hip.position;
    public Vector2 Foot => (Vector2)ankle.position + Vector2.down * soleOffset;
    public Vector2 LandingPoint { get; private set; }
    public MotionState State { get; private set; }
    public Vector2 RestFoot => Hip + restFootOffset;
    public float MaxReach => UpperLength + LowerLength;
    public SwingPhase Phase { get; private set; }

    private Vector2 restFootOffset;
    private Vector2 toeOffset;
    private Rigidbody2D ownBody;
    private readonly RaycastHit2D[] footHits = new RaycastHit2D[12];
    private float facing = 1f;
    private int rigFacing = 1;
    private bool useRigFacing;
    private float toeAngle;
    [SerializeField, Min(0f)] private float footTurnSpeed = 230f;
    private Vector2 swingStart;
    private float elapsed;
    private float duration;
    private float lift;
    private float fold;
    private float footPitch;
    private Vector4 phaseTimes;
    private BigBirdStepProfile profile;

    private void Awake()
    {
        UpperLength = Vector2.Distance(hip.position, knee.position);
        LowerLength = Vector2.Distance(knee.position, ankle.position);
        restFootOffset = Foot - Hip;
        toeOffset = (Vector2)(toe.position - ankle.position);
        toeAngle = Mathf.Atan2(toeOffset.y, toeOffset.x) * Mathf.Rad2Deg;
        ownBody = GetComponentInParent<Rigidbody2D>();
    }

    internal void SetRigFacing(int direction)
    {
        useRigFacing = true;
        if (rigFacing == direction) return;
        rigFacing = direction;
        restFootOffset.x = -restFootOffset.x;
        facing = direction;
    }

    public bool CanReach(Vector2 foot, Vector2 fromHip)
    {
        Vector2 delta = foot + Vector2.up * soleOffset - fromHip;
        float distance = delta.magnitude;
        return distance >= Mathf.Abs(UpperLength - LowerLength) && distance <= MaxReach;
    }

    public bool TryGetReach(out Vector2 center, out float minimum, out float maximum)
    {
        center = default;
        minimum = maximum = 0f;
        if (hip == null || knee == null || ankle == null)
            return false;

        // The sole is below the IK endpoint. Translate the ankle's reach to sole space.
        center = Hip + Vector2.down * soleOffset;
        float upper = Application.IsPlaying(gameObject) ? UpperLength : Vector2.Distance(hip.position, knee.position);
        float lower = Application.IsPlaying(gameObject) ? LowerLength : Vector2.Distance(knee.position, ankle.position);
        minimum = Mathf.Abs(upper - lower);
        maximum = upper + lower;
        return maximum > 0f;
    }

    public void Plant(Vector2 point)
    {
        LandingPoint = point;
        State = MotionState.Planted;
    }

    public void Release() => State = MotionState.Unplanted;

    public void BeginSwing(Vector2 point, BigBirdStepProfile stepProfile, Vector4 durations, float height, float foldAmount, float direction)
    {
        swingStart = Foot;
        LandingPoint = point;
        profile = stepProfile;
        phaseTimes = durations;
        duration = durations.x + durations.y + durations.z + durations.w;
        lift = Mathf.Min(height, LowerLength);
        fold = foldAmount;
        if (!useRigFacing && direction != 0f)
            facing = direction;
        elapsed = 0f;
        State = MotionState.Swinging;
    }

    public void AdvanceSwing(float deltaTime)
    {
        elapsed += deltaTime;
        if (elapsed >= duration)
            State = CanReach(LandingPoint, Hip) ? MotionState.Planted : MotionState.Unplanted;
    }

    private Vector2 SwingPoint(float t, out SwingPhase phase, out float pitch)
    {
        Vector2 dragEnd = new Vector2(Mathf.Lerp(swingStart.x, LandingPoint.x, profile.dragProgress), swingStart.y);
        Vector2 tuck = Vector2.Lerp(swingStart, LandingPoint, Mathf.Max(profile.dragProgress, profile.retractProgress * fold))
            + Vector2.up * (lift * fold);
        Vector2 stretch = Vector2.Lerp(swingStart, LandingPoint, profile.extendProgress) + Vector2.up * (lift * .48f);
        float time = Mathf.Clamp01(t) * duration;
        if (time < phaseTimes.x)
        {
            phase = SwingPhase.Drag;
            pitch = 0f;
            return Vector2.Lerp(swingStart, dragEnd, Evaluate(profile.drag, time / phaseTimes.x));
        }

        time -= phaseTimes.x;
        if (time < phaseTimes.y)
        {
            phase = SwingPhase.Retract;
            float progress = Evaluate(profile.retract, time / phaseTimes.y);
            pitch = profile.retractFootPitch * progress;
            return Vector2.Lerp(dragEnd, tuck, progress);
        }

        time -= phaseTimes.y;
        if (time < phaseTimes.z)
        {
            phase = SwingPhase.Extend;
            float progress = Evaluate(profile.extend, time / phaseTimes.z);
            pitch = Mathf.Lerp(profile.retractFootPitch, profile.extendFootPitch, progress);
            return Vector2.Lerp(tuck, stretch, progress);
        }

        phase = SwingPhase.Land;
        float landing = Evaluate(profile.land, (time - phaseTimes.z) / phaseTimes.w);
        pitch = profile.extendFootPitch * (1f - landing);
        return Vector2.Lerp(stretch, LandingPoint, landing);
    }

    private static float Evaluate(AnimationCurve curve, float progress)
    {
        progress = Mathf.Clamp01(progress);
        if (curve == null)
            return progress;
        float start = curve.Evaluate(0f);
        float end = curve.Evaluate(1f);
        return Mathf.Abs(end - start) < 0.0001f ? progress :
            Mathf.Clamp01((curve.Evaluate(progress) - start) / (end - start));
    }

    public void ApplyPose(LayerMask groundLayers, float deltaTime)
    {
        Vector2 target = RestFoot;
        footPitch = 0f;
        if (State == MotionState.Planted)
            target = LandingPoint;
        else if (State == MotionState.Swinging)
        {
            target = SwingPoint(elapsed / duration, out SwingPhase phase, out footPitch);
            Phase = phase;
        }

        TwoBoneIK.Solve(Hip, target + Vector2.up * soleOffset, UpperLength, LowerLength,
            (bendNegative ? -1 : 1) * rigFacing, out Vector2 kneePoint, out Vector2 anklePoint);
        SetMarker(knee, kneePoint);
        SetMarker(ankle, anklePoint);
        SetMarker(toe, PlaceFoot(anklePoint, groundLayers, deltaTime));
        AlignSegment(upperSegment, hip, knee);
        AlignSegment(lowerSegment, knee, ankle);
        AlignSegment(footSegment, ankle, toe);
    }

    private Vector2 PlaceFoot(Vector2 anklePoint, LayerMask layers, float deltaTime)
    {
        float length = toeOffset.magnitude;
        Vector2 tip = anklePoint + new Vector2(Mathf.Abs(toeOffset.x) * facing, toeOffset.y);
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(layers);

        if (State != MotionState.Unplanted && Probe(tip + Vector2.up * 0.25f, Vector2.down, 0.55f, filter, true, out RaycastHit2D ground))
        {
            Vector2 tangent = new Vector2(ground.normal.y, -ground.normal.x) * facing;
            float soleHeight = anklePoint.y - ground.point.y;
            float tipClearance = Mathf.Abs(toe.lossyScale.y) * 0.5f + 0.002f;
            float down = Mathf.Clamp(tipClearance - soleHeight + tangent.y * length * 0.5f, -length, length);
            float forward = Mathf.Sqrt(Mathf.Max(0f, length * length - down * down));
            tip = anklePoint + new Vector2(forward * facing, down);
        }

        Vector2 delta = tip - anklePoint;
        float pitch = Mathf.Atan2(delta.y, delta.x * facing) + footPitch * Mathf.Deg2Rad;
        // Bend upwards to clear obstacles while retaining the full ankle-to-toe length.
        for (int i = 0; i < 13; i++)
        {
            float testPitch = pitch + i * 10f * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(testPitch) * facing, Mathf.Sin(testPitch));
            if (Probe(anklePoint, direction, length, filter, false, out _))
                continue;
            float desired = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            // Turn on the swing, while terrain contact can lift the toe out of an obstruction.
            float turn = Mathf.DeltaAngle(toeAngle, desired);
            if (Mathf.Abs(turn) > 90f)
                turn = -facing * (360f - Mathf.Abs(turn));
            float nextAngle = toeAngle + Mathf.Clamp(turn, -footTurnSpeed * deltaTime, footTurnSpeed * deltaTime);
            float angle = nextAngle * Mathf.Deg2Rad;
            Vector2 rotated = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            if (State == MotionState.Swinging && !Probe(anklePoint, rotated, length, filter, false, out _))
            {
                toeAngle = Mathf.DeltaAngle(0f, nextAngle);
                return anklePoint + rotated * length;
            }
            toeAngle = desired;
            return anklePoint + direction * length;
        }
        return anklePoint + Vector2.up * length;
    }

    private bool Probe(Vector2 origin, Vector2 direction, float distance, ContactFilter2D filter,
        bool upwardSurfaceOnly, out RaycastHit2D nearest)
    {
        nearest = default;
        int count = Physics2D.Raycast(origin, direction, filter, footHits, distance);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = footHits[i];
            if (hit.rigidbody == ownBody || hit.distance <= 0f || (upwardSurfaceOnly && hit.normal.y < 0.35f))
                continue;
            if (nearest.collider == null || hit.distance < nearest.distance)
                nearest = hit;
        }
        return nearest.collider != null;
    }

    private static void SetMarker(Transform marker, Vector2 point)
    {
        marker.position = new Vector3(point.x, point.y, marker.position.z);
    }

    private static void AlignSegment(Transform segment, Transform from, Transform to)
    {
        Vector3 start = segment.parent.InverseTransformPoint(from.position);
        Vector3 end = segment.parent.InverseTransformPoint(to.position);
        Vector3 delta = end - start;
        segment.localPosition = (start + end) * 0.5f;
        segment.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        Vector3 scale = segment.localScale;
        scale.x = delta.magnitude;
        segment.localScale = scale;
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying || hip == null || knee == null || ankle == null)
            return;

        Gizmos.color = State == MotionState.Planted ? Color.green :
            State == MotionState.Swinging ? Color.cyan : new Color(1f, 0.55f, 0f);
        Gizmos.DrawWireSphere(hip.position, 0.07f);
        Gizmos.DrawWireSphere(knee.position, 0.07f);
        Gizmos.DrawWireSphere(ankle.position, 0.06f);
        Gizmos.DrawSphere(Foot, 0.035f);
        if (State != MotionState.Unplanted)
            Gizmos.DrawWireSphere(LandingPoint, 0.055f);
        if (State == MotionState.Swinging)
        {
            for (int i = 0; i < 12; i++)
                Gizmos.DrawLine(SwingPoint(i / 12f, out _, out _), SwingPoint((i + 1) / 12f, out _, out _));
        }
#if UNITY_EDITOR
        string label = State == MotionState.Swinging ? Phase.ToString() : State.ToString();
        UnityEditor.Handles.Label((Vector3)Foot + Vector3.down * 0.1f, label);
#endif
    }
}
