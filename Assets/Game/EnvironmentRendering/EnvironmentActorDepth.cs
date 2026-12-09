using System.Collections.Generic;
using UnityEngine;

namespace Game.EnvironmentRendering
{
    [DefaultExecutionOrder(70)]
    public sealed class EnvironmentActorDepth : MonoBehaviour
    {
        [SerializeField] private EnvironmentRoomRenderer room;
        [SerializeField, Range(0, 29)] private int depth = 12;
        private readonly Dictionary<Renderer, Material> previous = new Dictionary<Renderer, Material>();
        private readonly List<Material> owned = new List<Material>();

        public void Configure(EnvironmentRoomRenderer renderer, int roomDepth)
        {
            room = renderer;
            depth = Mathf.Clamp(roomDepth, 0, 29);
        }

        private void Start()
        {
            if (room == null) return;
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (!(renderer is SpriteRenderer) && !(renderer is MeshRenderer)) continue;
                Material original = renderer.sharedMaterial;
                var replacement = new Material(room.SurfaceShader);
                replacement.SetFloat("_Depth", depth);
                // Keep the main texture on dynamically skinned mesh renderers.
                if (renderer is MeshRenderer && original != null)
                {
                    replacement.mainTexture = original.mainTexture;
                    if (original.HasProperty("_Color")) replacement.SetColor("_AlbedoTint", original.color);
                }
                previous.Add(renderer, original);
                owned.Add(replacement);
                renderer.sharedMaterial = replacement;
            }
        }

        private void OnDestroy()
        {
            foreach (var entry in previous)
                if (entry.Key != null) entry.Key.sharedMaterial = entry.Value;
            foreach (var material in owned) Destroy(material);
        }
    }
}
