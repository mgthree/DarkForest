using Game.Player;
using Game.EnvironmentRendering;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class HangingFruit : MonoBehaviour, IFlexibleProp
{
    [SerializeField, Range(6, 12)] private int nodeCount = 9;
    [SerializeField, Min(.1f)] private float length = 1.8f;
    [SerializeField, Min(.1f)] private float fruitMass = 2f;
    [SerializeField, Range(0f, .08f)] private float loadedStretch = .04f;
    [SerializeField, Min(0f)] private float damping = 2.8f;
    [SerializeField, Min(0f)] private float wind = .28f;
    [SerializeField, Min(0)] private int healing = 25;
    [SerializeField, Min(.05f)] private float fruitRadius = .14f;
    [SerializeField, Min(.05f)] private float pickRange = .32f;
    [SerializeField, Min(.01f)] private float vineWidth = .052f;
    [SerializeField, Range(0, RoomData.DepthCount - 1)] private int depth;
    [SerializeField] private SpriteRenderer fruit;
    [SerializeField] private CapsuleCollider2D player;
    [SerializeField] private Texture2D paintedBranch;
    [SerializeField] private Vector2 paintedFruitOffset;
    [SerializeField] private EnvironmentRoomRenderer paintedCanopy;

    private readonly Color vineColor = new Color(.26f, .46f, .24f);
    private VerletChain chain;
    private Mesh mesh;
    private MeshRenderer meshRenderer;
    private Material vineMaterial;
    private Vector3[] vertices;
    private Color32[] colors;
    private Vector2 previousPlayer;
    private bool hasPlayerSample;
    private float lengthScale;
    private float windTime;
    private EnvironmentWind roomWind;

    public bool HasFruit { get; private set; } = true;
    public Vector2 Tip => chain == null ? (Vector2)transform.position : chain.Position(chain.Count - 1);
    public Vector2 FruitCenter => Tip + paintedFruitOffset;
    public float LengthScale => lengthScale;
    public int ContactCount { get; private set; }
    public int Depth => depth;

    public void ConfigurePlacement(float worldLength, int roomDepth, CapsuleCollider2D actor, SpriteRenderer visual)
    {
        length = Mathf.Max(.1f, worldLength);
        depth = Mathf.Clamp(roomDepth, 0, RoomData.DepthCount - 1);
        player = actor;
        fruit = visual;
    }

    public void BindPaintedBranch(Texture2D texture, float width, Vector2 fruitOffset, float radius, EnvironmentRoomRenderer canopy = null)
    {
        paintedBranch = texture;
        paintedCanopy = canopy;
        vineWidth = width;
        paintedFruitOffset = fruitOffset;
        fruitRadius = radius;
        length /= LoadedLength;
    }

    public void BindWind(EnvironmentWind field) => roomWind = field;

    private void Awake()
    {
        int count = Mathf.Clamp(nodeCount, 6, 12);
        var offsets = new Vector2[count];
        for (int i = 0; i < count; i++)
            offsets[i] = Vector2.down * (length * i / (count - 1));
        chain = new VerletChain(transform.position, offsets);
        lengthScale = LoadedLength;
        windTime = Mathf.Repeat(transform.position.x * .67f, 6.28f);
        CreateMesh(count);
        ApplyAppearance(depth, Color.white, 1f);
    }

    private float LoadedLength => 1f + loadedStretch * fruitMass / (1f + fruitMass);
    private float TipInverseMass => HasFruit ? 1f / (1f + fruitMass) : 1f;

    private void OnEnable() => hasPlayerSample = false;

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        if (player != null && player.enabled) TransferContact(dt);
        windTime += dt;
        lengthScale = Mathf.MoveTowards(lengthScale, HasFruit ? LoadedLength : 1f, dt * .14f);
        Vector2 acceleration = new Vector2(wind * (Mathf.Sin(windTime * .9f) + .35f * Mathf.Sin(windTime * 1.7f)), -9.81f);
        if (roomWind != null) acceleration += roomWind.Sample(transform.position, windTime);
        chain.StepWeighted(transform.position, dt, acceleration, damping, 24, TipInverseMass, lengthScale);
    }

    private void TransferContact(float dt)
    {
        Bounds bounds = player.bounds;
        Vector2 center = bounds.center;
        Vector2 movement = center - previousPlayer;
        Vector2 velocity = player.attachedRigidbody.velocity;
        // Room arrivals and editor placement must not sweep through an entire room.
        Vector2 start = hasPlayerSample && movement.magnitude <= velocity.magnitude * dt + .12f
            ? previousPlayer : center;
        previousPlayer = center;
        hasPlayerSample = true;
        float capRadius = bounds.extents.x;
        float capHeight = Mathf.Max(0f, bounds.extents.y - capRadius);
        int tip = chain.Count - 1;
        float bestScore = 1f;
        int bestLink = -1;
        float bestT = 0f;
        for (int i = 0; i < tip; i++)
        {
            float score = SweepScore(start, center, capHeight, chain.Position(i), chain.Position(i + 1),
                capRadius + vineWidth * .5f, out float t);
            if (score >= bestScore) continue;
            bestScore = score;
            bestLink = i;
            bestT = t;
        }
        if (HasFruit && SweepScore(start, center, capHeight, FruitCenter, FruitCenter, capRadius + fruitRadius, out _) < bestScore)
        {
            bestLink = tip - 1;
            bestT = 1f;
        }
        if (bestLink < 0) return;

        Vector2 vineVelocity = Vector2.Lerp(chain.Velocity(bestLink, dt), chain.Velocity(bestLink + 1, dt), bestT);
        Vector2 relative = velocity - vineVelocity;
        if (relative.sqrMagnitude < .01f) return;
        Vector2 impulse = Vector2.ClampMagnitude(relative * (8f * dt), .65f);
        chain.AddVelocity(bestLink, impulse * (1f - bestT), dt);
        chain.AddVelocity(bestLink + 1, impulse * bestT * (bestLink + 1 == tip ? TipInverseMass : 1f), dt);
        ContactCount++;
    }

    private static float SweepScore(Vector2 start, Vector2 end, float halfHeight, Vector2 a, Vector2 b,
        float radius, out float bestT)
    {
        // The swept vertical spine is a parallelogram. Search all edges, or detect a spine hit inside it.
        Vector2 vertical = Vector2.up * halfHeight;
        Vector2 from = start - vertical;
        Vector2 across = end - start;
        float determinant = Cross(across, vertical * 2f);
        if (Mathf.Abs(determinant) > .000001f)
        {
            Vector2 offset = a - from;
            float u = Cross(offset, vertical * 2f) / determinant;
            float v = Cross(across, offset) / determinant;
            if (u >= 0f && u <= 1f && v >= 0f && v <= 1f) { bestT = 0f; return 0f; }
        }

        float distance = SegmentDistance(a, b, start - vertical, start + vertical, out bestT);
        KeepCloser(a, b, end - vertical, end + vertical, ref distance, ref bestT);
        KeepCloser(a, b, start - vertical, end - vertical, ref distance, ref bestT);
        KeepCloser(a, b, start + vertical, end + vertical, ref distance, ref bestT);
        return distance / (radius * radius);
    }

    private static void KeepCloser(Vector2 a, Vector2 b, Vector2 c, Vector2 d, ref float distance, ref float t)
    {
        float candidate = SegmentDistance(a, b, c, d, out float parameter);
        if (candidate >= distance) return;
        distance = candidate;
        t = parameter;
    }

    private static float SegmentDistance(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float t)
    {
        Vector2 ab = b - a, cd = d - c;
        float cross = Cross(ab, cd);
        if (Mathf.Abs(cross) > .000001f)
        {
            float alongAB = Cross(c - a, cd) / cross;
            float alongCD = Cross(c - a, ab) / cross;
            if (alongAB >= 0f && alongAB <= 1f && alongCD >= 0f && alongCD <= 1f)
            { t = alongAB; return 0f; }
        }
        t = 0f;
        float best = (a - Vector2.Lerp(c, d, Projection(a, c, d))).sqrMagnitude;
        float last = (b - Vector2.Lerp(c, d, Projection(b, c, d))).sqrMagnitude;
        if (last < best) { best = last; t = 1f; }
        float tc = Projection(c, a, b), td = Projection(d, a, b);
        float fromC = (c - Vector2.Lerp(a, b, tc)).sqrMagnitude;
        if (fromC < best) { best = fromC; t = tc; }
        float fromD = (d - Vector2.Lerp(a, b, td)).sqrMagnitude;
        if (fromD < best) { best = fromD; t = td; }
        return best;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    private static float Projection(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 delta = b - a;
        return delta.sqrMagnitude > .000001f ? Mathf.Clamp01(Vector2.Dot(p - a, delta) / delta.sqrMagnitude) : 0f;
    }

    public float PickDistance(Collider2D picker)
    {
        if (!isActiveAndEnabled || !HasFruit || picker == null || picker != player) return float.PositiveInfinity;
        float distance = Vector2.Distance(picker.ClosestPoint(FruitCenter), FruitCenter);
        return distance <= pickRange + fruitRadius ? distance : float.PositiveInfinity;
    }

    public bool TryPick(Collider2D picker, PlayerHealth health)
    {
        if (health == null || health.gameObject != picker?.gameObject || float.IsInfinity(PickDistance(picker)))
            return false;
        HasFruit = false;
        if (fruit != null) fruit.enabled = false;
        health.Restore(healing);
        return true;
    }

    public void ApplyAppearance(int depthIndex, Color paletteTint, float visibility)
    {
        depth = Mathf.Clamp(depthIndex, 0, RoomData.DepthCount - 1);
        if (meshRenderer == null) return;
        Color tint = paletteTint;
        tint.a *= Mathf.Clamp01(visibility);
        meshRenderer.sortingOrder = -depth;
        vineMaterial.color = paintedBranch != null ? tint : vineColor * tint;
        if (fruit != null)
        {
            fruit.sortingOrder = 1 - depth;
            fruit.color = tint;
        }
    }

    private void CreateMesh(int count)
    {
        mesh = new Mesh { name = "Hanging vine ribbon" };
        mesh.MarkDynamic();
        vertices = new Vector3[count * 2];
        colors = new Color32[vertices.Length];
        var uv = new Vector2[vertices.Length];
        var indices = new int[(count - 1) * 6];
        for (int i = 0; i < count; i++)
        {
            int v = i * 2;
            colors[v] = colors[v + 1] = Color.white;
            float along = (float)i / (count - 1);
            uv[v] = new Vector2(0f, paintedBranch != null ? 1f - along : along);
            uv[v + 1] = new Vector2(1f, uv[v].y);
            if (i == count - 1) continue;
            int start = i * 6;
            indices[start] = v; indices[start + 1] = v + 2; indices[start + 2] = v + 1;
            indices[start + 3] = v + 1; indices[start + 4] = v + 2; indices[start + 5] = v + 3;
        }
        mesh.vertices = vertices;
        mesh.colors32 = colors;
        mesh.uv = uv;
        mesh.triangles = indices;
        GetComponent<MeshFilter>().sharedMesh = mesh;
        meshRenderer = GetComponent<MeshRenderer>();
        vineMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = paintedBranch != null ? paintedBranch : Texture2D.whiteTexture };
        meshRenderer.sharedMaterial = vineMaterial;
    }

    private void LateUpdate()
    {
        float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        int last = chain.Count - 1;
        Vector2 canopyOffset = paintedCanopy != null ? paintedCanopy.VisibleParallaxOffset(depth) : Vector2.zero;
        for (int i = 0; i <= last; i++)
        {
            Vector2 position = chain.Interpolated(i, alpha) + canopyOffset * (1f - (float)i / last);
            Vector2 tangent = chain.Interpolated(Mathf.Min(i + 1, last), alpha)
                - chain.Interpolated(Mathf.Max(i - 1, 0), alpha);
            Vector2 side = Vector2.Perpendicular(tangent.normalized) * (vineWidth * .5f);
            vertices[i * 2] = transform.InverseTransformPoint(position - side);
            vertices[i * 2 + 1] = transform.InverseTransformPoint(position + side);
        }
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
        if (fruit != null) fruit.transform.position = chain.Interpolated(last, alpha) + paintedFruitOffset;
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (vineMaterial != null) Destroy(vineMaterial);
    }
}
