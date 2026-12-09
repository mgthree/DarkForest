using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(75)]
[RequireComponent(typeof(VisionSensor))]
public sealed class BigBirdVisionFan : MonoBehaviour
{
    [Header("视野显示 · 角度和距离由 VisionSensor 共用")]
    [SerializeField] private bool showFan = true;
    [SerializeField, Range(0f, .5f)] private float opacity = .20f;
    [SerializeField, Range(12, 80)] private int raySegments = 48;
    [SerializeField] private Color tint = new Color(1f, .76f, .19f);
    [SerializeField] private Material material;

    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();
    private VisionSensor sensor;
    private Mesh mesh;
    private MeshRenderer meshRenderer;

    public int DrawnEyes { get; private set; }
    public int ClippedRays { get; private set; }

    private void Awake()
    {
        sensor = GetComponent<VisionSensor>();
        var fan = new GameObject("Visible gaze sectors", typeof(MeshFilter), typeof(MeshRenderer));
        fan.transform.SetParent(transform, false);
        mesh = new Mesh { name = "BigBird vision fan" };
        mesh.MarkDynamic();
        fan.GetComponent<MeshFilter>().sharedMesh = mesh;
        meshRenderer = fan.GetComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.sortingOrder = 90;
        meshRenderer.enabled = false;
    }

    private void LateUpdate()
    {
        meshRenderer.enabled = showFan && sensor.isActiveAndEnabled && opacity > 0f;
        if (!meshRenderer.enabled) return;

        vertices.Clear();
        colors.Clear();
        triangles.Clear();
        DrawnEyes = ClippedRays = 0;
        foreach (BigBirdEye eye in sensor.MainEyes)
            if (eye != null && eye.isActiveAndEnabled)
                AddSector(eye);

        mesh.Clear(false);
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
    }

    private void AddSector(BigBirdEye eye)
    {
        DrawnEyes++;
        Vector2 origin = eye.transform.position;
        Vector2 forward = sensor.DirectionOf(eye);
        float half = sensor.ViewAngle * .5f;
        int centerIndex = vertices.Count;
        AddPoint(origin, .26f);
        for (int i = 0; i <= raySegments; i++)
        {
            float t = (float)i / raySegments;
            Vector2 cast = Quaternion.Euler(0f, 0f, Mathf.Lerp(-half, half, t)) * forward;
            Vector2 full = origin + cast * sensor.ViewDistance;
            Vector2 end = sensor.ClipViewRay(origin, full);
            if ((end - full).sqrMagnitude > .00001f) ClippedRays++;

            float angularFade = Mathf.Clamp01(Mathf.Min(t, 1f - t) * 8f);
            float reached = Vector2.Distance(origin, end);
            float strength = Mathf.Clamp01(1f - (reached / sensor.ViewDistance) * .72f);
            AddPoint(Vector2.Lerp(origin, end, .42f), angularFade * .61f);
            AddPoint(end, angularFade * .16f * strength);
            if (i == 0) continue;

            int right = centerIndex + 1 + i * 2;
            int left = right - 2;
            AddTriangle(centerIndex, left, right);
            AddTriangle(left, left + 1, right);
            AddTriangle(right, left + 1, right + 1);
        }
    }

    private void AddPoint(Vector2 world, float alpha)
    {
        vertices.Add(transform.InverseTransformPoint(world));
        var color = tint;
        color.a = opacity * alpha;
        colors.Add(color);
    }

    private void AddTriangle(int a, int b, int c)
    {
        triangles.Add(a);
        triangles.Add(b);
        triangles.Add(c);
    }

    private void OnDisable()
    {
        if (meshRenderer != null) meshRenderer.enabled = false;
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
