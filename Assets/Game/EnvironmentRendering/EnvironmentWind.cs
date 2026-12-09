using UnityEngine;

namespace Game.EnvironmentRendering
{
    public interface IFlexibleProp
    {
        void BindWind(EnvironmentWind field);
    }

    public sealed class EnvironmentWind : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float strength = 1.7f;
        [SerializeField, Min(.01f)] private float speed = .65f;

        public Vector2 Sample(Vector2 position, float time)
        {
            float phase = time * speed + position.x * .37f + position.y * .11f;
            float broad = Mathf.Sin(phase);
            float gust = Mathf.Sin(phase * 1.67f + position.y * .41f) * .35f;
            return Vector2.right * ((broad + gust) * strength);
        }
    }
}
