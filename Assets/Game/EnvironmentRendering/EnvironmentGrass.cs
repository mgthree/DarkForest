using UnityEngine;

namespace Game.EnvironmentRendering
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class EnvironmentGrass : MonoBehaviour, IFlexibleProp
    {
        [SerializeField] private EnvironmentRoomRenderer room;
        [SerializeField] private EnvironmentWind wind;
        [SerializeField, Min(.10f)] private float span = 2.5f;
        [SerializeField, Range(0, 29)] private int depth = 12;
        [SerializeField, Range(4, 30)] private int blades = 18;
        [SerializeField] private int seed = 23;
        private Mesh mesh;
        private Material material;
        private Vector3[] vertices;
        private float[] heights;
        private Vector2[] roots;
        private const int Slices = 4;

        public void BindWind(EnvironmentWind field) => wind = field;

        private void Awake()
        {
            if (room == null) return;
            var random = new System.Random(seed);
            roots = new Vector2[blades];
            heights = new float[blades];
            int stride = (Slices + 1) * 2;
            vertices = new Vector3[blades * stride];
            var colors = new Color32[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[blades * Slices * 6];
            for (int i = 0; i < blades; i++)
            {
                roots[i] = new Vector2((i + (float)random.NextDouble() * .9f) * span / blades, 0f);
                heights[i] = .15f + (float)random.NextDouble() * .43f;
                Color baseColor = Color.Lerp(new Color(.20f, .33f, .23f), new Color(.43f, .52f, .27f), (float)random.NextDouble());
                for (int step = 0; step <= Slices; step++)
                {
                    int v = i * stride + step * 2;
                    colors[v] = colors[v + 1] = baseColor * Mathf.Lerp(.76f, 1.2f, step / (float)Slices);
                    colors[v].a = colors[v + 1].a = 255;
                    if (step == Slices) continue;
                    int t = (i * Slices + step) * 6;
                    triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                    triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
                }
            }
            mesh = new Mesh { name = "Flexible grass blades", vertices = vertices, colors32 = colors, uv = uv, triangles = triangles };
            mesh.MarkDynamic();
            mesh.bounds = new Bounds(new Vector3(span * .5f, .28f, 0f), new Vector3(span + 1.2f, 1f, .1f));
            GetComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(room.SurfaceShader);
            material.SetFloat("_Depth", depth);
            GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void LateUpdate()
        {
            if (mesh == null) return;
            int stride = (Slices + 1) * 2;
            for (int i = 0; i < blades; i++)
            {
                Vector2 world = transform.TransformPoint(roots[i]);
                float gust = wind != null ? wind.Sample(world, Time.time).x : 0f;
                float bend = Mathf.Clamp(gust * .11f, -.42f, .42f);
                for (int step = 0; step <= Slices; step++)
                {
                    float t = step / (float)Slices;
                    float half = Mathf.Lerp(.032f, .001f, t);
                    Vector2 center = roots[i] + new Vector2(bend * t * t, heights[i] * t);
                    int v = i * stride + step * 2;
                    vertices[v] = center - Vector2.right * half;
                    vertices[v + 1] = center + Vector2.right * half;
                }
            }
            mesh.SetVertices(vertices, 0, vertices.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
        }
    }
}
