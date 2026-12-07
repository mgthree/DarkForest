using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public sealed class PlayerController2D : MonoBehaviour
    {
        [Header("水平移动")]
        [SerializeField, Min(0f)] private float maxSpeed = 7f;
        [SerializeField, Min(0f)] private float acceleration = 65f;
        [SerializeField, Min(0f)] private float deceleration = 80f;
        [SerializeField, Range(0f, 1f)] private float airControl = 0.65f;

        [Header("跳跃")]
        [SerializeField, Min(0f)] private float jumpSpeed = 11f;
        [SerializeField, Min(0f)] private float coyoteTime = 0.10f;
        [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;
        [SerializeField, Range(0f, 1f)] private float jumpReleaseMultiplier = 0.45f;

        [Header("地面检测")]
        [SerializeField] private LayerMask groundLayers;
        [SerializeField, Min(0.001f)] private float groundProbeDistance = 0.06f;
        [SerializeField, Range(0f, 89f)] private float maxGroundAngle = 50f;

        private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
        private Rigidbody2D body;
        private CapsuleCollider2D capsule;
        private float moveInput;
        private bool jumpHeld;
        private bool jumpPressed;
        private float jumpExpiresAt = float.NegativeInfinity;
        private float lastGroundedAt = float.NegativeInfinity;
        private bool canCutJump;

        public bool IsGrounded { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();
        }

        private void OnDisable()
        {
            moveInput = 0f;
            jumpHeld = false;
            jumpPressed = false;
            jumpExpiresAt = float.NegativeInfinity;
            lastGroundedAt = float.NegativeInfinity;
            canCutJump = false;
            IsGrounded = false;
        }

        private void Update()
        {
            moveInput = Input.GetAxisRaw("Horizontal");
            if (Input.GetButtonDown("Jump"))
                jumpPressed = true;

            jumpHeld = Input.GetButton("Jump");
        }

        private void FixedUpdate()
        {
            Step(Time.fixedTime, Time.fixedDeltaTime);
        }

        private void Step(float now, float deltaTime)
        {
            Vector2 velocity = body.velocity;

            IsGrounded = velocity.y <= 0.01f && HasGroundBelow();
            if (IsGrounded)
                lastGroundedAt = now;

            float targetSpeed = moveInput * maxSpeed;
            float rate = Mathf.Approximately(moveInput, 0f) ? deceleration : acceleration;
            if (!IsGrounded)
                rate *= airControl;

            velocity.x = Mathf.MoveTowards(velocity.x, targetSpeed, rate * deltaTime);

            if (jumpPressed)
            {
                jumpExpiresAt = now + jumpBufferTime;
                jumpPressed = false;
            }

            if (now <= jumpExpiresAt && now - lastGroundedAt <= coyoteTime)
            {
                velocity.y = jumpSpeed;
                jumpExpiresAt = float.NegativeInfinity;
                lastGroundedAt = float.NegativeInfinity;
                IsGrounded = false;
                canCutJump = true;
            }

            if (canCutJump && (velocity.y <= 0f || !jumpHeld))
            {
                if (velocity.y > 0f)
                    velocity.y *= jumpReleaseMultiplier;

                canCutJump = false;
            }

            body.velocity = velocity;
        }

        private bool HasGroundBelow()
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(groundLayers);
            filter.SetNormalAngle(90f - maxGroundAngle, 90f + maxGroundAngle);
            return capsule.Cast(Vector2.down, filter, groundHits, groundProbeDistance) > 0;
        }
    }
}
