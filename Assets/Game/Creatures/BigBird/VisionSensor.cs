using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-20)]
[RequireComponent(typeof(CreatureTracker))]
public sealed class VisionSensor : MonoBehaviour
{
    [SerializeField] private BigBirdDebugEyes eyes;
    [SerializeField, Range(0f, 180f)] private float fieldOfView = 100f;
    [SerializeField, Min(.01f)] private float distance = 5f;
    [SerializeField, Min(.02f)] private float interval = .18f;
    [SerializeField] private LayerMask targetLayers = Physics2D.DefaultRaycastLayers;
    [SerializeField] private LayerMask obstacleLayers = Physics2D.DefaultRaycastLayers;
    [SerializeField] private bool showGizmos = true;
    [SerializeField] private bool useAnimatedGaze;
    private readonly Collider2D[] nearby = new Collider2D[64];
    private readonly RaycastHit2D[] hits = new RaycastHit2D[32];
    private readonly Dictionary<int, VisionObservation> visible = new Dictionary<int, VisionObservation>();
    private readonly List<(Vector2 start, Vector2 stop, bool blocked)> rays =
        new List<(Vector2, Vector2, bool)>();
    private CreatureTracker tracker;
    private Rigidbody2D ownBody;
    private float nextScan;

    public IReadOnlyDictionary<int, VisionObservation> Visible => visible;

    public IReadOnlyList<BigBirdEye> MainEyes => eyes != null ? eyes.MainEyes : System.Array.Empty<BigBirdEye>();
    public float ViewAngle => fieldOfView;
    public float ViewDistance => distance;
    public Vector2 DirectionOf(BigBirdEye eye) => useAnimatedGaze ? eye.GazeDirection : eye.Forward;

    public Vector2 ClipViewRay(Vector2 origin, Vector2 end)
    {
        var obstacles = new ContactFilter2D { useTriggers = false };
        obstacles.SetLayerMask(obstacleLayers);
        IsBlocked(origin, end, null, obstacles, out Vector2 stop);
        return stop;
    }

    private void Awake()
    {
        tracker = GetComponent<CreatureTracker>();
        ownBody = GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        if (Time.time < nextScan) return;
        nextScan = Time.time + interval;
        Scan(Time.time);
    }

    private void OnDisable()
    {
        visible.Clear();
        rays.Clear();
    }

    public void Scan(float now)
    {
        visible.Clear();
        rays.Clear();
        var targets = new ContactFilter2D { useTriggers = true };
        targets.SetLayerMask(targetLayers);
        var obstacles = new ContactFilter2D { useTriggers = false };
        obstacles.SetLayerMask(obstacleLayers);
        float cosine = Mathf.Cos(fieldOfView * .5f * Mathf.Deg2Rad);

        if (eyes != null)
        foreach (BigBirdEye eye in eyes.MainEyes)
        {
            if (eye == null || !eye.isActiveAndEnabled) continue;
            Vector2 origin = eye.transform.position;
            int count = Physics2D.OverlapCircle(origin, distance, targets, nearby);
            for (int i = 0; i < count; i++)
            {
                VisionTarget target = nearby[i].GetComponentInParent<VisionTarget>();
                if (target == null || !target.isActiveAndEnabled) continue;
                int id = target.GetInstanceID();
                if (visible.ContainsKey(id)) continue;
                Vector2 point = target.SightPoint;
                Vector2 delta = point - origin;
                if (delta.sqrMagnitude > distance * distance ||
                    (delta.sqrMagnitude > 0f && Vector2.Dot(DirectionOf(eye), delta.normalized) < cosine))
                    continue;

                bool blocked = IsBlocked(origin, point, target, obstacles, out Vector2 stop);
                rays.Add((origin, stop, blocked));
                if (!blocked) visible[id] = new VisionObservation(id, point, now);
            }
        }
        tracker.UpdateMemory(visible, now);
    }

    private bool IsBlocked(Vector2 origin, Vector2 point, VisionTarget target,
        ContactFilter2D filter, out Vector2 stop)
    {
        stop = point;
        float nearest = float.PositiveInfinity;
        int count = Physics2D.Linecast(origin, point, filter, hits);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = hits[i];
            VisionTarget hitTarget = hit.collider.GetComponentInParent<VisionTarget>();
            if ((ownBody != null && hit.rigidbody == ownBody) ||
                (hitTarget != null && (target == null || hitTarget == target)) || hit.distance >= nearest)
                continue;
            nearest = hit.distance;
            stop = hit.point;
        }
        return !float.IsPositiveInfinity(nearest);
    }

    private void OnDrawGizmos()
    {
        if (!showGizmos || eyes == null) return;
        foreach (BigBirdEye eye in eyes.MainEyes)
        {
            if (eye == null || !eye.isActiveAndEnabled) continue;
            Gizmos.color = new Color(.3f, .75f, 1f, .45f);
            Vector3 origin = eye.transform.position;
            Vector2 forward = DirectionOf(eye);
            Vector3 previous = origin;
            for (int i = 0; i <= 12; i++)
            {
                float angle = Mathf.Lerp(-fieldOfView / 2f, fieldOfView / 2f, i / 12f);
                Vector3 edge = origin + Quaternion.Euler(0f, 0f, angle) * (Vector3)forward * distance;
                Gizmos.DrawLine(previous, edge);
                previous = edge;
            }
            Gizmos.DrawLine(previous, origin);
        }
        foreach (var ray in rays)
        {
            Gizmos.color = ray.blocked ? Color.red : Color.green;
            Gizmos.DrawLine(ray.start, ray.stop);
            Gizmos.DrawWireSphere(ray.stop, .045f);
        }
    }
}
