using UnityEngine;

namespace Game.Player.CapePrototype
{
    [DefaultExecutionOrder(60)]
    public sealed class CapeTestView : MonoBehaviour
    {
        [SerializeField] private CapePlayerMotion player;
        [SerializeField] private LineRenderer capsuleOutline;
        [SerializeField] private bool followHorizontally;
        [SerializeField] private bool showDebug = true;
        [SerializeField] private CompositeCollider2D terrain;
        [SerializeField] private Mesh sourceOutline;
        private Mesh runtimeOutline;
        private MeshRenderer sourceRenderer;
        private MeshRenderer collisionRenderer;
        private CapsuleCollider2D capsule;
        private CapeLandingFeedback landing;
        private CapeCloth cloth;
        private readonly Vector3[] outline = new Vector3[38];
        private GUIStyle hud;
        private void Awake()
        {
            capsule = player.GetComponent<CapsuleCollider2D>();
            landing = player.GetComponent<CapeLandingFeedback>();
            cloth = player.GetComponent<CapeCloth>();
            capsuleOutline.positionCount = outline.Length;
            if (terrain != null && sourceOutline != null)
                BuildTerrainOverlay();
        }

        private void LateUpdate()
        {
            if (Input.GetKeyDown(KeyCode.F3))
                showDebug = !showDebug;
            capsuleOutline.enabled = showDebug;
            if (sourceRenderer != null) sourceRenderer.enabled = showDebug;
            if (collisionRenderer != null) collisionRenderer.enabled = showDebug;
            float r = capsule.size.x * .5f;
            float segment = capsule.size.y * .5f - r;
            for (int i = 0; i < outline.Length; i++)
            {
                bool upper = i < 19;
                float angle = (i % 19) * Mathf.PI / 18f + (upper ? 0f : Mathf.PI);
                Vector2 p = capsule.offset + new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r + (upper ? segment : -segment));
                outline[i] = capsule.transform.TransformPoint(p);
            }
            capsuleOutline.SetPositions(outline);

            if (followHorizontally)
            {
                Vector3 p = transform.position;
                p.x = player.transform.position.x;
                transform.position = p;
            }
        }

        private void BuildTerrainOverlay()
        {
            var points = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < terrain.pathCount; i++)
            {
                var path = new Vector2[terrain.GetPathPointCount(i)];
                terrain.GetPath(i, path);
                for (int j = 0; j < path.Length; j++)
                {
                    points.Add(path[j]);
                    points.Add(path[(j + 1) % path.Length]);
                }
            }

            runtimeOutline = new Mesh { name = "Actual Layer 3 collider outline" };
            runtimeOutline.SetVertices(points);
            var indices = new int[points.Count];
            var colors = new Color32[points.Count];
            for (int i = 0; i < indices.Length; i++)
            {
                indices[i] = i;
                colors[i] = new Color32(61, 222, 255, 255);
            }

            runtimeOutline.colors32 = colors;
            runtimeOutline.SetIndices(indices, MeshTopology.Lines, 0);
            sourceRenderer = CreateOverlay("Layer 3 source (yellow)", sourceOutline, 180);
            collisionRenderer = CreateOverlay("Terrain collider (cyan)", runtimeOutline, 181);
        }

        private MeshRenderer CreateOverlay(string objectName, Mesh mesh, int order)
        {
            var overlay = new GameObject(objectName, typeof(MeshFilter), typeof(MeshRenderer));
            overlay.transform.SetParent(terrain.transform, false);
            overlay.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = overlay.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = capsuleOutline.sharedMaterial;
            renderer.sortingOrder = order;
            renderer.enabled = showDebug;
            return renderer;
        }

        private void OnDestroy()
        {
            if (runtimeOutline != null)
                Destroy(runtimeOutline);
        }

        private void OnGUI()
        {
            if (!showDebug)
                return;
            if (hud == null)
                hud = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            if (sourceRenderer != null)
                GUI.Label(new Rect(14f, 58f, 650f, 26f), "Yellow: Layer 3 alpha  |  Cyan: terrain collider  |  Green: player capsule", hud);
            string posture = player.StandBlocked ? "LOW / BLOCKED" : (player.IsCrouching ? "LOW" : "STAND");
            GUI.Label(new Rect(14f, 9f, 650f, 48f),
                $"{(player.UsesNewProfile ? "V2" : "V1 gravity")}  |  {posture}  |  x {player.transform.position.x:F2}  |  nodes {cloth.Count}  |  stretch {cloth.LongestStretchRatio:F2}  |  spring {landing.Displacement:F3}\nA/D Move    S/Down Crouch    Space Jump    Tab Compare    F3 Debug", hud);
        }
    }
}
