using UnityEngine;

namespace Game.Player.CapePrototype
{
    [DefaultExecutionOrder(10)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController2D), typeof(CapePlayerMotion))]
    public sealed class CapeLandingFeedback : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float impactGain = .55f;
        [SerializeField, Min(0f)] private float stiffness = 420f;
        [SerializeField, Min(0f)] private float damping = 13f;
        [SerializeField, Range(.08f, .15f)] private float maxCompression = .13f;
        [SerializeField, Range(.03f, .06f)] private float maxRebound = .045f;
        [SerializeField] private bool physicalBounce;
        [SerializeField, Range(0f, .5f)] private float maximumBounceSpeed = .32f;

        private Rigidbody2D body;
        private PlayerController2D controller;
        private CapePlayerMotion motion;
        private bool supported;
        private float springVelocity;
        private float previousIncomingSpeed;

        public float Displacement { get; private set; }
        public float ImpactSpeed { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            controller = GetComponent<PlayerController2D>();
            motion = GetComponent<CapePlayerMotion>();
        }

        private void FixedUpdate()
        {
            ImpactSpeed = 0f;
            if (controller.IsGrounded && !supported && previousIncomingSpeed > .85f)
            {
                ImpactSpeed = previousIncomingSpeed;
                springVelocity -= Mathf.Min(3f, ImpactSpeed * impactGain);
                if (physicalBounce && motion.UsesNewProfile)
                    body.velocity = new Vector2(body.velocity.x, Mathf.Min(maximumBounceSpeed, ImpactSpeed * .04f));
            }

            supported = controller.IsGrounded;
            previousIncomingSpeed = Mathf.Max(0f, -controller.VelocityBeforePhysics.y
                - Physics2D.gravity.y * body.gravityScale * Time.fixedDeltaTime);

            const float standingHeight = .62f;
            int substeps = Mathf.Max(2, Mathf.CeilToInt(Time.fixedDeltaTime * Mathf.Max(Mathf.Sqrt(stiffness), damping) * 2f));
            float dt = Time.fixedDeltaTime / substeps;
            for (int i = 0; i < substeps; i++)
            {
                springVelocity += (-stiffness * Displacement - damping * springVelocity) * dt;
                float next = Displacement + springVelocity * dt;
                Displacement = Mathf.Clamp(next, -standingHeight * maxCompression, standingHeight * maxRebound);
                if (next != Displacement)
                    springVelocity = 0f;
            }
        }
    }
}
