using UnityEngine;

[RequireComponent(typeof(BodyChunk))]
public sealed class BigBirdController : MonoBehaviour
{
    [Header("视觉反馈")]
    [SerializeField, Range(0f, 0.1f)] private float breathingAmount = 0.004f;
    [SerializeField, Min(0f)] private float breathsPerSecond = 0.65f;
    [SerializeField, Range(0f, 10f)] private float travelTilt = .72f;
    [SerializeField, Range(0f, 10f)] private float inertiaTilt = .9f;
    [SerializeField, Range(.5f, 1.5f)] private float maxBodyTilt = 1.2f;
    [SerializeField, Min(0f)] private float visualResponse = 5f;
    [SerializeField] private bool acceptManualInput = true;

    private BodyChunk chunk;
    private BigBirdGait gait;
    private BigBirdBodySpring bodySpring;
    private BigBirdUtilityAI behavior;
    private BigBirdTestPose pose;
    private Vector3 restScale;
    private Vector3 restPosition;
    private Quaternion restRotation;
    private float moveInput;
    private float breathingPhase;
    private float filteredSpeed;
    private float tilt;

    private void Awake()
    {
        chunk = GetComponent<BodyChunk>();
        gait = GetComponent<BigBirdGait>();
        bodySpring = GetComponent<BigBirdBodySpring>();
        behavior = GetComponent<BigBirdUtilityAI>();
        pose = GetComponent<BigBirdTestPose>();
        restScale = pose.BodySprite.localScale;
        restPosition = pose.BodySprite.localPosition;
        restRotation = pose.BodyAssembly.localRotation;
    }

    private void Update()
    {
        bool left = acceptManualInput && (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow));
        bool right = acceptManualInput && (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow));
        moveInput = (right ? 1f : 0f) - (left ? 1f : 0f);
        if (!left && !right && behavior != null && behavior.isActiveAndEnabled && behavior.Autonomous)
            moveInput = behavior.MoveIntent;
    }

    private void FixedUpdate()
    {
        float deltaTime = Time.fixedDeltaTime;
        float input = gait != null && gait.isActiveAndEnabled ? gait.LimitMoveInput(moveInput, deltaTime) : moveInput;
        chunk.Step(input, deltaTime);
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        breathingPhase = Mathf.Repeat(breathingPhase + dt * breathsPerSecond, 1f);
        float breath = Mathf.Sin(breathingPhase * 2f * Mathf.PI) * breathingAmount;
        bool springActive = bodySpring != null && bodySpring.isActiveAndEnabled;
        float speed = pose.MaxMoveSpeed > 0f ? Mathf.Clamp(chunk.Velocity.x / pose.MaxMoveSpeed, -1f, 1f) : 0f;
        float blend = 1f - Mathf.Exp(-visualResponse * dt);
        filteredSpeed = Mathf.Lerp(filteredSpeed, speed, blend);
        float lean = -filteredSpeed * travelTilt - (speed - filteredSpeed) * inertiaTilt;
        tilt = Mathf.Lerp(tilt, lean, blend);
        pose.BodyAssembly.localRotation = restRotation * Quaternion.Euler(0f, 0f,
            Mathf.Clamp(tilt + (springActive ? bodySpring.VisualTilt : 0f), -maxBodyTilt, maxBodyTilt)
            + (springActive ? bodySpring.InteractionLean : 0f));
        if (springActive)
        {
            float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            bodySpring.ApplyVisual(alpha);
        }

        Vector2 squash = springActive ? bodySpring.SquashScale : Vector2.one;
        Vector3 size = new Vector3(restScale.x * (1f - breath * 0.5f) * squash.x,
            restScale.y * (1f + breath) * squash.y, restScale.z);
        pose.BodySprite.localScale = size;
        pose.BodySprite.localPosition = restPosition + Vector3.up * ((size.y - restScale.y) * 0.5f);
    }

    private void OnDisable()
    {
        if (pose == null)
            return;

        pose.BodySprite.localScale = restScale;
        pose.BodySprite.localPosition = restPosition;
        pose.BodyAssembly.localRotation = restRotation;
    }
}
