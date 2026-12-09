using Game.Player.CapePrototype;
using UnityEngine;

namespace Game.Player
{
    [RequireComponent(typeof(PlayerHealth))]
    public sealed class PlayerHitVisual : MonoBehaviour
    {
        [SerializeField, Min(.02f)] private float duration = .8f;
        [SerializeField, Range(0f, 1f)] private float strength = .62f;
        [SerializeField, Range(.1f, 2f)] private float pulseHz = 1.5f;
        private static readonly int Feedback = Shader.PropertyToID("_FeedbackColor");
        private PlayerHealth health;
        private Renderer head, cloak;
        private MaterialPropertyBlock block;
        private float started = float.NegativeInfinity;
        private bool applied;

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
            head = GetComponentInChildren<SpriteRenderer>();
            cloak = GetComponentInChildren<CapeRibbon>().GetComponent<MeshRenderer>();
            block = new MaterialPropertyBlock();
        }

        private void OnEnable() => health.Hit += Begin;
        private void Begin(int amount) => started = Time.time;

        private void LateUpdate()
        {
            float t = Time.time - started;
            if (t >= duration && !applied) return;
            float alpha = t < duration ? strength * (1f - t / duration) *
                (.72f + .28f * Mathf.Cos(t * pulseHz * Mathf.PI * 2f)) : 0f;
            Set(head, alpha);
            Set(cloak, alpha);
            applied = alpha > 0f;
        }

        private void Set(Renderer renderer, float alpha)
        {
            renderer.GetPropertyBlock(block);
            block.SetColor(Feedback, new Color(1f, .08f, .06f, alpha));
            renderer.SetPropertyBlock(block);
        }

        private void OnDisable()
        {
            health.Hit -= Begin;
            if (!applied) return;
            Set(head, 0f);
            Set(cloak, 0f);
            applied = false;
        }
    }
}
