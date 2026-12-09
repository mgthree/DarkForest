using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DefaultExecutionOrder(60)]
[RequireComponent(typeof(Rigidbody2D))]
public sealed class TerrainPerception : MonoBehaviour
{
    public readonly struct Observation
    {
        public readonly Vector2 Position;
        public readonly Vector2 Normal;
        public readonly Collider2D Surface;
        public readonly float Confidence;

        public Observation(Vector2 position, Vector2 normal, Collider2D surface, float confidence)
        {
            Position = position;
            Normal = normal;
            Surface = surface;
            Confidence = confidence;
        }
    }

    [SerializeField] private BigBirdLeg leftLeg;
    [SerializeField] private BigBirdLeg rightLeg;
    [SerializeField] private LayerMask groundLayers = Physics2D.DefaultRaycastLayers;
    [SerializeField, Min(0.05f)] private float sampleSpacing = 0.14f;
    [SerializeField, Min(0.01f)] private float halfFootWidth = 0.06f;
    [SerializeField, Range(0.1f, 1f)] private float minimumNormalY = 0.75f;
    [SerializeField, Min(0.02f)] private float sampleInterval = 0.12f;
    [SerializeField, Min(0f)] private float ghostLifetime = 0.30f;
    [SerializeField] private bool showGizmos = true;

    private readonly FootstepTracker left = new FootstepTracker();
    private readonly FootstepTracker right = new FootstepTracker();
    private readonly List<Observation> observations = new List<Observation>();
    private readonly RaycastHit2D[] hits = new RaycastHit2D[16];
    private Rigidbody2D ownBody;
    private double lastSample;

    public IReadOnlyList<FootstepGhost> LeftGhosts => left.Ghosts;
    public IReadOnlyList<FootstepGhost> RightGhosts => right.Ghosts;
    public LocomotionUtility Utility => default;

    private void OnEnable()
    {
        ownBody = GetComponent<Rigidbody2D>();
        lastSample = double.NegativeInfinity;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update += SampleInEditMode;
#endif
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= SampleInEditMode;
#endif
        left.Clear();
        right.Clear();
    }

    private void LateUpdate()
    {
        if (Application.IsPlaying(gameObject))
            SampleWhenDue();
    }

#if UNITY_EDITOR
    private void SampleInEditMode()
    {
        if (this == null)
        {
            UnityEditor.EditorApplication.update -= SampleInEditMode;
            return;
        }
        if (!Application.IsPlaying(gameObject) && SampleWhenDue() && showGizmos)
            UnityEditor.SceneView.lastActiveSceneView?.Repaint();
    }
#endif

    private bool SampleWhenDue()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        if (now - lastSample < sampleInterval)
            return false;

        float dt = double.IsNegativeInfinity(lastSample) ? 0f : (float)(now - lastSample);
        lastSample = now;
        Sample(dt);
        return true;
    }

    public void Sample(float dt)
    {
        if (!Application.IsPlaying(gameObject))
            Physics2D.SyncTransforms();

        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(groundLayers);
        SampleLeg(leftLeg, left, filter, dt);
        SampleLeg(rightLeg, right, filter, dt);
    }

    private void SampleLeg(BigBirdLeg leg, FootstepTracker tracker, ContactFilter2D filter, float dt)
    {
        if (leg == null || !leg.TryGetReach(out Vector2 center, out float minimum, out float maximum))
        {
            tracker.Clear();
            return;
        }

        observations.Clear();
        float spacing = Mathf.Max(0.05f, sampleSpacing);
        int first = Mathf.CeilToInt((center.x - maximum) / spacing);
        int last = Mathf.FloorToInt((center.x + maximum) / spacing);
        for (int column = first; column <= last; column++)
        {
            if (TryObserve(column * spacing, leg.Hip.y, center, minimum, maximum, filter, out Observation hit))
                observations.Add(hit);
        }

        tracker.Update(observations, dt, spacing * 0.35f, ghostLifetime, ghost =>
            TryObserve(ghost.Position.x, leg.Hip.y, center, minimum, maximum, filter, out Observation refreshed)
            && ghost.Surface == refreshed.Surface && Mathf.Abs(ghost.Position.y - refreshed.Position.y) < 0.015f);
    }

    private bool TryObserve(float x, float startY, Vector2 center, float minimum, float maximum,
        ContactFilter2D filter, out Observation observation)
    {
        observation = default;
        float length = startY - (center.y - maximum);
        if (!Probe(x, startY, length, filter, out RaycastHit2D hit))
            return false;

        float distance = Vector2.Distance(center, hit.point);
        if (distance < minimum || distance > maximum)
            return false;

        bool leftSupport = HasSideSupport(x - halfFootWidth, startY, length, filter, hit.point.y);
        bool rightSupport = HasSideSupport(x + halfFootWidth, startY, length, filter, hit.point.y);
        if (!leftSupport && !rightSupport)
            return false;

        float confidence = (leftSupport && rightSupport ? 1f : 0.5f) * hit.normal.y;
        observation = new Observation(hit.point, hit.normal, hit.collider, confidence);
        return true;
    }

    private bool HasSideSupport(float x, float y, float length, ContactFilter2D filter, float surfaceY)
    {
        return Probe(x, y, length, filter, out RaycastHit2D hit)
            && Mathf.Abs(hit.point.y - surfaceY) <= halfFootWidth;
    }

    private bool Probe(float x, float y, float length, ContactFilter2D filter, out RaycastHit2D nearest)
    {
        nearest = default;
        int count = Physics2D.Raycast(new Vector2(x, y), Vector2.down, filter, hits, length);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = hits[i];
            if (hit.distance <= 0f || hit.rigidbody == ownBody || hit.normal.y < minimumNormalY)
                continue;
            if (nearest.collider == null || hit.distance < nearest.distance)
                nearest = hit;
        }
        return nearest.collider != null;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!showGizmos || leftLeg == null || rightLeg == null)
            return;

        Color previous = UnityEditor.Handles.color;
        DrawLeg(leftLeg, left.Ghosts, new Color(0.27f, 1f, 0.89f));
        DrawLeg(rightLeg, right.Ghosts, new Color(1f, 0.77f, 0.36f));
        UnityEditor.Handles.color = Color.white;
        string selected = Utility.SelectedTarget == null ? "—" : Utility.SelectedTarget.Position.ToString("F2");
        Vector3 label = (Vector3)(leftLeg.Hip + rightLeg.Hip) * 0.5f + new Vector3(-0.9f, 2.42f, 0f);
        UnityEditor.Handles.Label(label,
            $"Footstep ghosts  L {left.Ghosts.Count} / R {right.Ghosts.Count}\n" +
            $"Urgency  L {Format(Utility.LeftUrgency)} / R {Format(Utility.RightUrgency)}\n" +
            $"Selected  {selected}\nCyan: left   Amber: right\nLabel: Confidence / Utility", LabelStyle(Color.white));
        UnityEditor.Handles.color = previous;
    }

    private void DrawLeg(BigBirdLeg leg, IReadOnlyList<FootstepGhost> ghosts, Color color)
    {
        if (leg.TryGetReach(out Vector2 center, out float minimum, out float maximum))
        {
            UnityEditor.Handles.color = new Color(color.r, color.g, color.b, 0.35f);
            UnityEditor.Handles.DrawWireArc(center, Vector3.forward, Vector3.left, 180f, maximum);
            if (minimum > 0.02f)
                UnityEditor.Handles.DrawWireDisc(center, Vector3.forward, minimum);
        }

        var style = LabelStyle(color);
        foreach (FootstepGhost ghost in ghosts)
        {
            bool selected = ghost == Utility.SelectedTarget;
            UnityEditor.Handles.color = selected ? Color.white : Color.Lerp(Color.gray, color, ghost.Confidence);
            Vector3 point = ghost.Position;
            UnityEditor.Handles.DrawWireDisc(point, Vector3.forward, selected ? 0.055f : 0.032f);
            UnityEditor.Handles.DrawLine(point, point + (Vector3)ghost.Normal * 0.10f);
            int column = Mathf.RoundToInt(point.x / Mathf.Max(0.05f, sampleSpacing));
            int tier = (column % 5 + 5) % 5;
            Vector3 label = point + Vector3.down * (0.14f + 0.16f * tier);
            UnityEditor.Handles.DrawLine(point + Vector3.down * 0.035f, label);
            UnityEditor.Handles.Label(label + Vector3.left * 0.065f,
                $"{Format(ghost.Confidence)} / {Format(ghost.Score)}", style);
        }
    }

    private static string Format(float? value) => value.HasValue ? value.Value.ToString("F2") : "—";

    private static GUIStyle LabelStyle(Color color) =>
        new GUIStyle(UnityEditor.EditorStyles.miniBoldLabel)
        {
            fontSize = 10,
            normal = { textColor = color }
        };
#endif
}
