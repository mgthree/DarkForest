using UnityEngine;

[DefaultExecutionOrder(20)]
public sealed class BigBirdArm : MonoBehaviour
{
    public const int NodeCount = 9;

    [SerializeField] private Rigidbody2D body;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private Transform[] markers;
    [SerializeField] private Transform[] segments;
    [SerializeField, Range(0f, 4f)] private float gravity = 0.45f;
    [SerializeField, Range(0f, 20f)] private float damping = 6f;
    [SerializeField, Range(0f, 100f)] private float restStiffness = 34f;
    [SerializeField, Range(0f, 1f)] private float bendStiffness = 0.7f;
    [SerializeField, Range(1, 40)] private int solverIterations = 24;

    private Vector2 bodyOffset;
    private Vector2 visualAnchorLocal;
    private VerletChain chain;
    private BigBirdBodySpring bodySpring;

    public Vector2 Tip => chain == null ? (Vector2)markers[NodeCount - 1].position : chain.Position(NodeCount - 1);
    public Vector2 DisplayTip => markers[NodeCount - 1].position;
    public float MaxDistanceError => chain != null ? chain.MaxDistanceError : 0f;

    public Vector2 NodePosition(int index) => chain.Position(index);

    internal void ReflectFacing(float axis)
    {
        bodyOffset.x = -bodyOffset.x;
        chain?.ReflectX(axis);
    }

    private void Awake()
    {
        Vector2 root = markers[0].position;
        bodyOffset = root - body.position;
        visualAnchorLocal = visualRoot.InverseTransformPoint(root);
        var offsets = new Vector2[NodeCount];
        for (int i = 0; i < NodeCount; i++)
            offsets[i] = (Vector2)markers[i].position - root;
        chain = new VerletChain(root, offsets);
        bodySpring = body.GetComponent<BigBirdBodySpring>();
    }

    private void FixedUpdate() => Step(Time.fixedDeltaTime);

    public void Step(float dt)
    {
        Vector2 motion = bodySpring != null && bodySpring.isActiveAndEnabled ? bodySpring.MotionOffset : Vector2.zero;
        chain.Step(body.position + bodyOffset + motion, dt, Vector2.down * gravity,
            damping, restStiffness, bendStiffness, solverIterations);
    }

    private void LateUpdate()
    {
        float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        Vector2 root = visualRoot.TransformPoint(visualAnchorLocal);
        Vector2 correction = root - chain.Interpolated(0, alpha);
        for (int i = 0; i < NodeCount; i++)
            markers[i].position = chain.Interpolated(i, alpha) + correction;
        for (int i = 0; i < NodeCount - 1; i++)
            AlignSegment(segments[i], markers[i].position, markers[i + 1].position);
    }

    internal static void AlignSegment(Transform segment, Vector3 start, Vector3 end)
    {
        Vector3 localStart = segment.parent.InverseTransformPoint(start);
        Vector3 localEnd = segment.parent.InverseTransformPoint(end);
        Vector3 delta = localEnd - localStart;
        segment.localPosition = (localStart + localEnd) * 0.5f;
        segment.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        Vector3 scale = segment.localScale;
        scale.x = delta.magnitude;
        segment.localScale = scale;
    }
}
