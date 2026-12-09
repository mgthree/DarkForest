using UnityEngine;

namespace Game.Player.CapePrototype
{
    [DefaultExecutionOrder(40)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class CapeRibbon : MonoBehaviour
    {
        [SerializeField] private CapeCloth cloth;
        [SerializeField] private CapeHeadPose head;
        [Header("正式美术与布宽")]
        [SerializeField] private Texture2D cloakTexture;
        [SerializeField] private Color tint = new Color(.74f, .27f, .34f, 1f);
        [SerializeField] private AnimationCurve width = new AnimationCurve(
            new Keyframe(0f, .15f), new Keyframe(.32f, .29f), new Keyframe(.83f, .35f), new Keyframe(1f, .30f));
        [SerializeField, Range(0f, 1f)] private float neckU = .5f;
        [SerializeField] private bool pinNeckWidth;
        [Header("调试")]
        [SerializeField] private bool showNodes;
        [SerializeField] private LineRenderer centerLine;
        private Mesh mesh;
        private Vector3[] vertices;
        private Vector3[] centers;
        private Renderer meshRenderer;
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int ColorTint = Shader.PropertyToID("_Color");

        private void Awake()
        {
            mesh = new Mesh { name = "Cape ribbon (runtime)" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = GetComponent<MeshRenderer>();
            var properties = new MaterialPropertyBlock();
            meshRenderer.GetPropertyBlock(properties);
            properties.SetColor(ColorTint, tint);
            properties.SetTexture(MainTex, cloakTexture ? cloakTexture : Texture2D.whiteTexture);
            meshRenderer.SetPropertyBlock(properties);
        }

        private void OnDestroy()
        {
            if (mesh != null)
                Destroy(mesh);
        }

        private void LateUpdate()
        {
            int count = cloth.Count;
            if (count < 2)
                return;
            if (centerLine != null && Input.GetKeyDown(KeyCode.F3))
                showNodes = !showNodes;
            if (vertices == null || vertices.Length != count * 2)
                BuildTopology(count);

            for (int i = 0; i < count; i++)
                centers[i] = cloth.Position(i);
            centers[0] = pinNeckWidth ? head.RenderRoot : cloth.Position(0) + Vector2.ClampMagnitude(head.RenderRoot - cloth.Position(0), .04f);

            Vector2 lastNormal = Vector2.right;
            for (int i = 0; i < count; i++)
            {
                Vector2 incoming = (Vector2)(centers[i] - centers[Mathf.Max(0, i - 1)]);
                Vector2 outgoing = (Vector2)(centers[Mathf.Min(count - 1, i + 1)] - centers[i]);
                Vector2 tangent = incoming.normalized + outgoing.normalized;
                Vector2 normal = tangent.sqrMagnitude > .02f
                    ? new Vector2(-tangent.y, tangent.x).normalized
                    : lastNormal;
                if (i == 0 && pinNeckWidth)
                    normal = head.RenderRight;
                if (i > 0 && Vector2.Dot(normal, lastNormal) < 0f)
                    normal = -normal;

                float half = Mathf.Max(.001f, width.Evaluate((float)i / (count - 1)) * head.ArtScale * .5f);
                if (i > 0 && i < count - 1)
                {
                    float alignment = Vector2.Dot(incoming.normalized, outgoing.normalized);
                    half *= Mathf.Lerp(.15f, 1f, Mathf.InverseLerp(-.75f, .35f, alignment));
                }

                Vector2 center = centers[i];
                vertices[i * 2] = transform.InverseTransformPoint(TrimEdge(center, -normal, half * (2f * neckU)));
                vertices[i * 2 + 1] = transform.InverseTransformPoint(TrimEdge(center, normal, half * (2f * (1f - neckU))));
                lastNormal = normal;
            }

            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            if (centerLine != null)
            {
                centerLine.enabled = showNodes;
                if (showNodes)
                    centerLine.SetPositions(centers);
            }
        }

        private Vector2 TrimEdge(Vector2 center, Vector2 direction, float halfWidth)
        {
            RaycastHit2D hit = cloth.CastTerrain(center, .006f, direction, halfWidth);
            return center + direction * (hit.collider ? Mathf.Max(0f, hit.distance - .003f) : halfWidth);
        }

        private void BuildTopology(int count)
        {
            centers = new Vector3[count];
            vertices = new Vector3[count * 2];
            var uv = new Vector2[vertices.Length];
            var colors = new Color32[vertices.Length];
            var triangles = new int[(count - 1) * 6];
            for (int i = 0; i < count; i++)
            {
                float v = 1f - (float)i / (count - 1);
                int start = i * 2;
                colors[start] = colors[start + 1] = new Color32(255, 255, 255, 255);
                uv[start] = new Vector2(0f, v);
                uv[start + 1] = new Vector2(1f, v);
                if (i == count - 1)
                    break;

                int t = i * 6;
                triangles[t] = start;
                triangles[t + 1] = start + 1;
                triangles[t + 2] = start + 2;
                triangles[t + 3] = start + 1;
                triangles[t + 4] = start + 3;
                triangles[t + 5] = start + 2;
            }

            mesh.Clear();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.colors32 = colors;
            mesh.triangles = triangles;
            if (centerLine != null)
                centerLine.positionCount = count;
        }

        private void OnGUI()
        {
            if (!showNodes || centers == null || Camera.main == null)
                return;
            Color original = GUI.color;
            GUI.color = new Color(1f, .85f, .46f);
            foreach (Vector3 p in centers)
            {
                Vector3 screen = Camera.main.WorldToScreenPoint(p);
                if (screen.z > 0f)
                    GUI.DrawTexture(new Rect(screen.x - 3f, Screen.height - screen.y - 3f, 6f, 6f), Texture2D.whiteTexture);
            }
            GUI.color = original;
        }

        private void OnDrawGizmosSelected()
        {
            if (centers == null)
                return;
            Gizmos.color = Color.yellow;
            for (int i = 0; i < centers.Length; i++)
            {
                Gizmos.DrawWireSphere(centers[i], .026f);
                if (i > 0)
                    Gizmos.DrawLine(centers[i - 1], centers[i]);
            }
        }
    }
}
