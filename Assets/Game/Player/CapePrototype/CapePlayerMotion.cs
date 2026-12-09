using UnityEngine;

namespace Game.Player.CapePrototype
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CapsuleCollider2D), typeof(Rigidbody2D))]
    public sealed class CapePlayerMotion : MonoBehaviour
    {
        [Header("胶囊与爬行")]
        [SerializeField] private LayerMask terrain = 1;
        [SerializeField] private Vector2 standingSize = new Vector2(.32f, .62f);
        [SerializeField, Min(.32f)] private float crouchHeight = .36f;
        [SerializeField, Min(0f)] private float crawlSpeed = 2.2f;

        [Header("新版跳跃 · 相对于旧版重力")]
        [SerializeField] private bool useNewProfile = true;
        [SerializeField, Min(.1f)] private float risingGravity = 1f;
        [SerializeField, Min(.1f)] private float apexGravity = .8f;
        [SerializeField, Min(.1f)] private float fallingGravity = 1.6f;
        [SerializeField, Min(.05f)] private float apexSpeed = 1.15f;
        [SerializeField, Range(0f, 1f)] private float airAcceleration = .65f;
        [SerializeField, Range(0f, 1f)] private float airReversal = .52f;

        private readonly Collider2D[] blockers = new Collider2D[16];
        private CapsuleCollider2D capsule;
        private Rigidbody2D body;
        private Vector2 standingOffset;
        private float baselineGravity;
        private bool crouchRequested;

        public bool IsCrouching { get; private set; }
        public bool StandBlocked { get; private set; }
        public bool UsesNewProfile => useNewProfile;
        public float FeetY => transform.TransformPoint(capsule.offset - Vector2.up * capsule.size.y * .5f).y;
        public LayerMask Terrain => terrain;

        private void Awake()
        {
            capsule = GetComponent<CapsuleCollider2D>();
            body = GetComponent<Rigidbody2D>();
            baselineGravity = body.gravityScale;
            standingOffset = capsule.offset;
            capsule.size = standingSize;
        }

        internal void ReadInput()
        {
            crouchRequested = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
            if (Input.GetKeyDown(KeyCode.Tab))
                useNewProfile = !useNewProfile;
        }

        internal void UpdateCapsule()
        {
            StandBlocked = !crouchRequested && IsCrouching && !CanExtendUpward();
            bool crouch = crouchRequested || StandBlocked;
            if (crouch == IsCrouching)
                return;

            IsCrouching = crouch;
            float height = crouch ? Mathf.Clamp(crouchHeight, standingSize.x, standingSize.y) : standingSize.y;
            capsule.size = new Vector2(standingSize.x, height);
            capsule.offset = standingOffset + Vector2.up * ((height - standingSize.y) * .5f);
        }

        internal bool CanExtendUpward()
        {
            float addedHeight = standingSize.y - capsule.size.y;
            const float sideClearance = .002f;
            Vector2 expansion = new Vector2(standingSize.x - sideClearance * 2f, standingSize.x + addedHeight);
            Vector2 oldTopCap = capsule.offset + Vector2.up * ((capsule.size.y - standingSize.x) * .5f);
            Vector2 center = body.position + (Vector2)transform.TransformVector(oldTopCap + Vector2.up * (addedHeight * .5f));
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(terrain);
            int count = Physics2D.OverlapCapsule(center, expansion, CapsuleDirection2D.Vertical, 0f, filter, blockers);
            for (int i = 0; i < count; i++)
                if (blockers[i].attachedRigidbody != body)
                    return false;
            return count < blockers.Length;
        }

        internal float LimitSpeed(float maxSpeed) => IsCrouching ? Mathf.Min(crawlSpeed, maxSpeed) : maxSpeed;
        internal float AirControl(float original, bool reversing) => useNewProfile
            ? (reversing ? airReversal : airAcceleration)
            : original;

        internal void UpdateGravity(float verticalSpeed)
        {
            float side = verticalSpeed >= 0f ? risingGravity : fallingGravity;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Abs(verticalSpeed) / apexSpeed);
            body.gravityScale = baselineGravity * (useNewProfile ? Mathf.Lerp(apexGravity, side, blend) : 1f);
        }
    }
}
