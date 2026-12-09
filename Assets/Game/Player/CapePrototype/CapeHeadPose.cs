using UnityEngine;

namespace Game.Player.CapePrototype
{
    [DefaultExecutionOrder(20)]
    [RequireComponent(typeof(CapePlayerMotion), typeof(CapeLandingFeedback))]
    public sealed class CapeHeadPose : MonoBehaviour
    {
        [Header("正式美术")]
        [SerializeField] private SpriteRenderer head;
        [SerializeField] private Sprite headSprite;
        [SerializeField, Range(.5f, 2f)] private float artScale = 1.4f;
        [Header("姿态")]
        [SerializeField, Min(0f)] private float poseResponse = 18f;
        [SerializeField, Range(0f, 25f)] private float maxTilt = 14f;
        [SerializeField, Min(0f)] private float rootBelowHead = .065f;

        [SerializeField] private float standingHeadHeight = .225f;
        [SerializeField] private float crouchingHeadHeight = -.055f;

        private Rigidbody2D body;
        private CapsuleCollider2D capsule;
        private Vector3 originalHeadScale;
        private CapePlayerMotion motion;
        private CapeLandingFeedback landing;
        private Vector2 offset = new Vector2(0f, .225f);
        private float angle;
        private float facing = 1f;
        private Vector2 previousVelocity;
        public Vector2 Acceleration { get; private set; }
        public float ArtScale { get; private set; } = 1f;
        private Vector2 DrawOffset
        {
            get
            {
                float feetY = capsule.offset.y - capsule.size.y * .5f;
                float rise = Mathf.Max(0f, offset.y - feetY) * (ArtScale - 1f);
                return offset + Vector2.up * (rise + (motion.UsesNewProfile ? landing.Displacement : 0f));
            }
        }
        public Vector2 Root => body.position + DrawOffset - Vector2.up * (rootBelowHead * ArtScale);
        public Vector2 RenderRoot => (Vector2)transform.position + DrawOffset - Vector2.up * (rootBelowHead * ArtScale);
        public Vector2 RenderRight => Quaternion.Euler(0f, 0f, angle) * Vector3.right;
        public Vector2 Velocity => body.velocity;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();
            originalHeadScale = head.transform.localScale;
            ArtScale = artScale;
            motion = GetComponent<CapePlayerMotion>();
            landing = GetComponent<CapeLandingFeedback>();
            previousVelocity = body.velocity;
            offset.y = standingHeadHeight;
            if (headSprite != null)
                head.sprite = headSprite;
        }

        private void FixedUpdate()
        {
            Vector2 velocity = body.velocity;
            float dt = Time.fixedDeltaTime;
            Acceleration = (velocity - previousVelocity) / dt;
            previousVelocity = velocity;
            if (Mathf.Abs(velocity.x) > .12f)
                facing = Mathf.Sign(velocity.x);

            float lean = Mathf.Clamp(velocity.x / 4.5f, -1f, 1f);
            float inertia = Mathf.Clamp(Acceleration.x * .0012f, -.045f, .045f);
            Vector2 goal = new Vector2(lean * .065f - inertia, motion.IsCrouching ? crouchingHeadHeight : standingHeadHeight);
            goal.y += Mathf.Clamp(velocity.y * .003f, -.02f, .023f);
            if (motion.IsCrouching)
                goal.x += facing * .052f;

            float blend = 1f - Mathf.Exp(-poseResponse * dt);
            bool lowCeiling = artScale > 1f && motion.IsCrouching && !motion.CanExtendUpward();
            ArtScale = lowCeiling ? 1f : Mathf.Lerp(ArtScale, artScale, blend);
            offset = Vector2.Lerp(offset, goal, blend);
            if (motion.IsCrouching)
                offset.y = Mathf.Min(offset.y, crouchingHeadHeight + .022f);
            float pitch = -lean * maxTilt + facing * Mathf.Clamp(velocity.y * 1.3f, -8f, 8f);
            angle = Mathf.LerpAngle(angle, pitch, blend);
        }

        private void LateUpdate()
        {
            head.transform.localScale = originalHeadScale * ArtScale;
            head.transform.localPosition = DrawOffset;
            head.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            head.flipX = facing < 0f;
        }
    }
}
