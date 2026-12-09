using UnityEngine;

namespace Game.Player.CapePrototype
{
    [DefaultExecutionOrder(30)]
    [RequireComponent(typeof(CapeHeadPose), typeof(CapePlayerMotion), typeof(CapeLandingFeedback))]
    public sealed class CapeCloth : MonoBehaviour
    {
        [Header("Verlet")]
        [SerializeField, Range(4, 16)] private int nodeCount = 7;
        [SerializeField, Min(.15f)] private float clothLength = .73f;
        [SerializeField, Min(0f)] private float gravity = 11f;
        [SerializeField, Min(0f)] private float inertia = .24f;
        [SerializeField, Min(0f)] private float damping = 5f;
        [SerializeField, Range(0f, 1f)] private float bendStiffness = .24f;
        [SerializeField, Range(3, 16)] private int iterations = 10;

        [SerializeField, Range(0f, 1f)] private float swayScale = 1f;

        [Header("风与地形")]
        [SerializeField] private Vector2 wind = new Vector2(.33f, .08f);
        [SerializeField, Min(0f)] private float windStrength = 1f;
        [SerializeField, Range(0f, 1f)] private float groundFriction = .4f;
        [SerializeField, Min(.001f)] private float contactRadius = .023f;

        private const float Skin = .004f;
        private readonly RaycastHit2D[] castHits = new RaycastHit2D[16];
        private readonly Collider2D[] overlapHits = new Collider2D[16];
        private ContactFilter2D terrainFilter;
        private Rigidbody2D owner;
        private CapeHeadPose head;
        private CapePlayerMotion motion;
        private CapeLandingFeedback landing;
        private VerletNode[] nodes;
        private Vector2[] beforeStep;
        private Vector2[] contactNormals;
        private Vector2 smoothAcceleration;

        public int Count => nodes?.Length ?? 0;
        public LayerMask Terrain => motion.Terrain;
        public Vector2 Position(int index) => nodes[index].Position;
        public float LongestStretchRatio { get; private set; }

        private void Awake()
        {
            head = GetComponent<CapeHeadPose>();
            motion = GetComponent<CapePlayerMotion>();
            landing = GetComponent<CapeLandingFeedback>();
            owner = GetComponent<Rigidbody2D>();
            terrainFilter = new ContactFilter2D { useTriggers = false };
            terrainFilter.SetLayerMask(Terrain);
        }

        internal RaycastHit2D CastTerrain(Vector2 from, float radius, Vector2 direction, float distance)
        {
            int count = Physics2D.CircleCast(from, radius, direction, terrainFilter, castHits, distance);
            RaycastHit2D nearest = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = castHits[i];
                if (hit.rigidbody != owner && (!nearest.collider || hit.distance < nearest.distance))
                    nearest = hit;
            }
            return nearest;
        }

        private bool OverlapsTerrain(Vector2 center)
        {
            int count = Physics2D.OverlapCircle(center, contactRadius, terrainFilter, overlapHits);
            for (int i = 0; i < count; i++)
                if (overlapHits[i].attachedRigidbody != owner)
                    return true;
            return false;
        }

        private void Initialize(Vector2 root)
        {
            nodes = new VerletNode[nodeCount];
            beforeStep = new Vector2[nodeCount];
            contactNormals = new Vector2[nodeCount];
            for (int i = 0; i < nodeCount; i++)
                nodes[i] = new VerletNode(root - Vector2.up * (clothLength * head.ArtScale * i / (nodeCount - 1)));
        }

        private void FixedUpdate()
        {
            Vector2 root = head.Root;
            if (nodes == null || nodes.Length != nodeCount || (nodes[0].Position - root).sqrMagnitude > 2.25f)
                Initialize(root);

            float dt = Time.fixedDeltaTime;
            float rest = clothLength * head.ArtScale / (Count - 1);
            float retention = Mathf.Exp(-damping * dt);
            float bend = 1f - Mathf.Pow(1f - bendStiffness, 1f / iterations);
            smoothAcceleration = Vector2.Lerp(smoothAcceleration, Vector2.ClampMagnitude(head.Acceleration, 45f), 1f - Mathf.Exp(-14f * dt));
            float breeze = Mathf.PerlinNoise(Time.fixedTime * .67f, .4f) * 2f - 1f;
            Vector2 drift = wind * (windStrength * (1f + breeze * .65f));
            Vector2 flow = -head.Velocity * 1.05f;
            flow.y = Mathf.Clamp(-head.Velocity.y * 2.8f, -7f, 19f);
            Vector2 acceleration = Vector2.down * gravity + (drift + flow - smoothAcceleration * inertia) * swayScale;

            nodes[0] = new VerletNode(root);
            for (int i = 1; i < Count; i++)
            {
                beforeStep[i] = nodes[i].Position;
                contactNormals[i] = Vector2.zero;
                nodes[i].AddDisplacement(Vector2.down * (landing.ImpactSpeed * .009f * swayScale * i / (Count - 1)));
                nodes[i].Integrate(acceleration, dt * dt, retention);
                nodes[i].Position = Sweep(beforeStep[i], nodes[i].Position, i);
            }

            for (int pass = 0; pass < iterations; pass++)
            {
                for (int i = 0; i < Count - 2; i++)
                    Constrain(i, i + 2, rest * 1.66f, bend, true);
                for (int i = 0; i < Count - 1; i++)
                    Constrain(i, i + 1, rest, .95f, false);
            }

            LongestStretchRatio = 0f;
            for (int i = 1; i < Count; i++)
            {
                LimitLink(i, rest * 1.17f);
                LongestStretchRatio = Mathf.Max(LongestStretchRatio, Vector2.Distance(nodes[i - 1].Position, nodes[i].Position) / rest);
                Vector2 normal = contactNormals[i];
                if (normal == Vector2.zero)
                    continue;
                Vector2 travel = nodes[i].Position - beforeStep[i];
                float normalTravel = Vector2.Dot(travel, normal);
                Vector2 tangent = travel - normal * normalTravel;
                travel = tangent * (1f - groundFriction) + normal * Mathf.Max(0f, normalTravel);
                Vector2 point = nodes[i].Position;
                nodes[i] = new VerletNode(point);
                nodes[i].AddDisplacement(travel);
            }
        }

        private void LimitLink(int node, float maximumLength)
        {
            Vector2 parent = nodes[node - 1].Position;
            Vector2 delta = nodes[node].Position - parent;
            float length = delta.magnitude;
            if (length < .0001f)
                return;

            Vector2 direction = delta / length;
            float permitted = Mathf.Min(length, maximumLength);
            RaycastHit2D hit = CastTerrain(parent, contactRadius, direction, permitted);
            if (hit.collider)
                permitted = Mathf.Max(0f, hit.distance - Skin);
            if (permitted >= length - .0001f)
                return;

            Vector2 point = parent + direction * permitted;
            Vector2 travel = Vector2.ClampMagnitude(nodes[node].Position - beforeStep[node], permitted);
            nodes[node] = new VerletNode(point);
            if (hit.collider)
            {
                contactNormals[node] = hit.normal;
                beforeStep[node] = point - travel;
            }
            else
                nodes[node].AddDisplacement(travel * .5f);
        }

        private void Constrain(int first, int second, float length, float stiffness, bool bendOnly)
        {
            Vector2 delta = nodes[second].Position - nodes[first].Position;
            float distance = delta.magnitude;
            if (distance < .0001f || (bendOnly && distance >= length))
                return;

            Vector2 correction = delta * ((distance - length) * stiffness / distance);
            float share = first == 0 ? 0f : .5f;
            if (share > 0f)
                nodes[first].Position = Sweep(nodes[first].Position, nodes[first].Position + correction * share, first);
            nodes[second].Position = Sweep(nodes[second].Position, nodes[second].Position - correction * (1f - share), second);
        }

        private Vector2 Sweep(Vector2 from, Vector2 goal, int node)
        {
            Vector2 delta = goal - from;
            float distance = delta.magnitude;
            if (distance < .0001f)
                return from;

            Vector2 direction = delta / distance;
            RaycastHit2D hit = CastTerrain(from, contactRadius, direction, distance);
            if (!hit.collider)
                return goal;

            Vector2 normal = hit.normal;
            if (hit.distance <= .0001f)
            {
                Vector2 edge = hit.collider.ClosestPoint(from);
                Vector2 separation = from - edge;
                if (separation.sqrMagnitude > .000001f)
                    normal = separation.normalized;
                else
                {
                    Vector2 towardParent = nodes[node - 1].Position - from;
                    if (towardParent.sqrMagnitude > .000001f)
                    {
                        Vector2 towardFree = from + Vector2.ClampMagnitude(towardParent, contactRadius);
                        if (!OverlapsTerrain(towardFree))
                            return towardFree;
                    }
                }
            }

            contactNormals[node] = normal;
            if (hit.distance <= .0001f && Vector2.Dot(delta, normal) > .0001f &&
                !OverlapsTerrain(goal))
                return goal;

            Vector2 stopped = from + direction * Mathf.Max(0f, hit.distance - Skin);
            Vector2 remaining = goal - stopped;
            Vector2 tangent = remaining - normal * Vector2.Dot(remaining, normal);
            float length = tangent.magnitude;
            if (length <= .0001f)
                return stopped;

            RaycastHit2D slide = CastTerrain(stopped + normal * Skin, contactRadius, tangent / length, length);
            return stopped + normal * Skin + tangent * (slide.collider ? Mathf.Clamp01((slide.distance - Skin) / length) : 1f);
        }
    }
}
