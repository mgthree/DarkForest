using System;
using UnityEngine;

internal sealed class BigBirdClawSkin : IDisposable
{
    private const int GridSpacing = 3;

    private struct VertexBinding
    {
        public int first, second;
        public float blend;
        public Vector2 firstOffset, secondOffset;
    }

    private readonly Mesh mesh;
    private readonly Material material;
    private readonly VertexBinding[] bindings;
    private readonly Vector3[] positions;
    private readonly Vector2[] rest;
    private readonly Vector2[] restDirections;
    private readonly float[] restLengths;
    private readonly Vector2[] along, across;

    public BigBirdClawSkin(GameObject owner, Sprite sprite, Vector2 pivot, float unitsPerPixel,
        Vector2[] centerline, int order)
    {
        rest = centerline;
        int segments = rest.Length - 1;
        restDirections = new Vector2[segments];
        restLengths = new float[segments];
        along = new Vector2[segments];
        across = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            Vector2 delta = rest[i + 1] - rest[i];
            restLengths[i] = delta.magnitude;
            restDirections[i] = delta / restLengths[i];
        }

        Rect rect = sprite.textureRect;
        int columns = Mathf.CeilToInt(rect.width / GridSpacing);
        int rows = Mathf.CeilToInt(rect.height / GridSpacing);
        int stride = columns + 1;
        positions = new Vector3[stride * (rows + 1)];
        bindings = new VertexBinding[positions.Length];
        var uv = new Vector2[positions.Length];
        var colors = new Color32[positions.Length];
        var triangles = new int[columns * rows * 6];
        int next = 0;
        for (int y = 0; y <= rows; y++)
        for (int x = 0; x <= columns; x++)
        {
            int index = y * stride + x;
            Vector2 pixel = new Vector2(rect.width * x / columns, rect.height * y / rows);
            positions[index] = pivot + (pixel - sprite.pivot) * unitsPerPixel;
            bindings[index] = Bind(positions[index]);
            uv[index] = new Vector2((rect.x + pixel.x) / sprite.texture.width, (rect.y + pixel.y) / sprite.texture.height);
            colors[index] = new Color32(255, 255, 255, 255);
            if (x == columns || y == rows) continue;
            triangles[next++] = index;
            triangles[next++] = index + stride;
            triangles[next++] = index + 1;
            triangles[next++] = index + 1;
            triangles[next++] = index + stride;
            triangles[next++] = index + stride + 1;
        }

        mesh = new Mesh { name = sprite.name + " skin", vertices = positions, uv = uv, colors32 = colors, triangles = triangles };
        mesh.MarkDynamic();
        owner.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = owner.AddComponent<MeshRenderer>();
        material = new Material(Shader.Find("Sprites/Default")) { mainTexture = sprite.texture };
        renderer.sharedMaterial = material;
        renderer.sortingOrder = order;
    }

    private VertexBinding Bind(Vector2 point)
    {
        int closest = 0;
        float distance = float.PositiveInfinity;
        float segmentPosition = 0f;
        for (int i = 0; i < restDirections.Length; i++)
        {
            float projection = Mathf.Clamp01(Vector2.Dot(point - rest[i], restDirections[i]) / restLengths[i]);
            float error = (point - Vector2.Lerp(rest[i], rest[i + 1], projection)).sqrMagnitude;
            if (error >= distance) continue;
            closest = i;
            distance = error;
            segmentPosition = projection;
        }

        float betweenCenters = Mathf.Clamp(closest + segmentPosition - .5f, 0f, restDirections.Length - 1);
        int first = Mathf.FloorToInt(betweenCenters);
        int second = Mathf.Min(first + 1, restDirections.Length - 1);
        return new VertexBinding
        {
            first = first,
            second = second,
            blend = betweenCenters - first,
            firstOffset = SegmentCoordinates(point, first),
            secondOffset = SegmentCoordinates(point, second)
        };
    }

    private Vector2 SegmentCoordinates(Vector2 point, int segment)
    {
        Vector2 offset = point - rest[segment];
        Vector2 direction = restDirections[segment];
        return new Vector2(Vector2.Dot(offset, direction) / restLengths[segment],
            Vector2.Dot(offset, Vector2.Perpendicular(direction)));
    }

    public void Deform(Vector2[] nodes)
    {
        for (int i = 0; i < along.Length; i++)
        {
            along[i] = nodes[i + 1] - nodes[i];
            across[i] = along[i].sqrMagnitude > .00000001f
                ? Vector2.Perpendicular(along[i].normalized)
                : Vector2.Perpendicular(restDirections[i]);
        }

        for (int i = 0; i < positions.Length; i++)
        {
            VertexBinding binding = bindings[i];
            positions[i] = Vector2.Lerp(
                DeformPoint(nodes, binding.first, binding.firstOffset),
                DeformPoint(nodes, binding.second, binding.secondOffset), binding.blend);
        }
        mesh.vertices = positions;
        mesh.RecalculateBounds();
    }

    private Vector2 DeformPoint(Vector2[] nodes, int segment, Vector2 offset)
        => nodes[segment] + along[segment] * offset.x + across[segment] * offset.y;

    public void Dispose()
    {
        UnityEngine.Object.Destroy(mesh);
        UnityEngine.Object.Destroy(material);
    }
}
