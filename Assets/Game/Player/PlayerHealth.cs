using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField, Min(0)] private int initialHealth = 100;

        public int MaxHealth => Mathf.Max(1, maxHealth);
        public int CurrentHealth { get; private set; }

        private void Awake()
        {
            CurrentHealth = Mathf.Clamp(initialHealth, 0, MaxHealth);
        }

        public int Restore(int amount)
        {
            int restored = Mathf.Clamp(amount, 0, MaxHealth - CurrentHealth);
            CurrentHealth += restored;
            return restored;
        }

        public int Damage(int amount)
        {
            int lost = Mathf.Clamp(amount, 0, CurrentHealth);
            CurrentHealth -= lost;
            return lost;
        }
    }
}
