using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class PaintedButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        private RectTransform artwork;
        private RawImage glow;
        private float amount, maxScale, duration, normalGlow, focusedGlow;
        private bool hovered, selected;

        public void Configure(RectTransform visual, RawImage halo, float scale, float time, float normal, float active)
        {
            artwork = visual;
            glow = halo;
            maxScale = scale;
            duration = time;
            normalGlow = normal;
            focusedGlow = active;
        }

        public void OnPointerEnter(PointerEventData eventData) => hovered = true;
        public void OnPointerExit(PointerEventData eventData) => hovered = false;
        public void OnSelect(BaseEventData eventData) => selected = true;
        public void OnDeselect(BaseEventData eventData) => selected = false;

        private void Update()
        {
            amount = Mathf.MoveTowards(amount, hovered || selected ? 1f : 0f,
                Time.unscaledDeltaTime / Mathf.Max(.01f, duration));
            float eased = Mathf.SmoothStep(0f, 1f, amount);
            artwork.localScale = Vector3.one * Mathf.Lerp(1f, maxScale, eased);
            if (glow == null) return;
            Color color = glow.color;
            color.a = Mathf.Lerp(normalGlow, focusedGlow, eased);
            glow.color = color;
        }
    }
}
