using UnityEngine;

[DefaultExecutionOrder(30)]
public sealed class LanternPendulum : MonoBehaviour
{
    [SerializeField] private BigBirdArm arm;
    [SerializeField] private Transform hanger;
    [SerializeField] private Transform lanternVisual;
    [SerializeField, Min(0.05f)] private float length = 0.12f;
    [SerializeField, Min(0.1f)] private float gravity = 9.81f;
    [SerializeField, Min(0f)] private float damping = 3f;
    [SerializeField, Range(0f, 8f)] private float inertiaGain = 1.9f;
    [SerializeField, Min(.1f)] private float angularInertia = 1.25f;
    [SerializeField, Range(0f, 80f)] private float maxAngle = 30f;
    [SerializeField, Min(0f)] private float accelerationResponse = 12f;

    private Vector2 lastAnchor;
    private Vector2 lastVelocity;
    private Vector2 acceleration;
    private float previousAngle;
    private float angle;
    private float angularVelocity;
    private bool hasSample;

    public float AngleDegrees => angle * Mathf.Rad2Deg;
    public float AngularSpeedDegrees => angularVelocity * Mathf.Rad2Deg;

    internal void ReflectFacing(float axis)
    {
        lastAnchor.x = 2f * axis - lastAnchor.x;
        lastVelocity.x = -lastVelocity.x;
        acceleration.x = -acceleration.x;
        previousAngle = -previousAngle;
        angle = -angle;
        angularVelocity = -angularVelocity;
    }

    internal void AddAngularImpulse(float radiansPerSecond) => angularVelocity += radiansPerSecond;

    private void FixedUpdate() => Step(Time.fixedDeltaTime);

    public void Step(float dt)
    {
        if (dt <= 0f)
            return;
        Vector2 anchor = arm.Tip;
        if (!hasSample)
        {
            hasSample = true;
            lastAnchor = anchor;
            return;
        }

        Vector2 velocity = (anchor - lastAnchor) / dt;
        Vector2 rawAcceleration = (velocity - lastVelocity) / dt;
        acceleration = Vector2.Lerp(acceleration, rawAcceleration, 1f - Mathf.Exp(-accelerationResponse * dt));
        lastAnchor = anchor;
        lastVelocity = velocity;
        previousAngle = angle;

        Vector2 tangent = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        Vector2 force = Vector2.down * gravity - acceleration * inertiaGain;
        angularVelocity += Vector2.Dot(force, tangent) / (Mathf.Max(0.05f, length) * Mathf.Max(.1f, angularInertia)) * dt;
        angularVelocity *= Mathf.Exp(-damping * dt);
        float next = angle + angularVelocity * dt;
        float limit = maxAngle * Mathf.Deg2Rad;
        angle = Mathf.Clamp(next, -limit, limit);
        if (next != angle)
            angularVelocity = 0f;
    }

    private void LateUpdate()
    {
        float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        float visibleAngle = Mathf.Lerp(previousAngle, angle, alpha);
        Vector2 anchor = arm.DisplayTip;
        Vector2 bob = anchor + new Vector2(Mathf.Sin(visibleAngle), -Mathf.Cos(visibleAngle)) * Mathf.Max(0.05f, length);
        lanternVisual.position = bob;
        lanternVisual.rotation = Quaternion.Euler(0f, 0f, visibleAngle * Mathf.Rad2Deg);
        BigBirdArm.AlignSegment(hanger, anchor, bob);
    }
}
