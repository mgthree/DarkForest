using System;
using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField, Min(0)] private int initialHealth = 100;

        [SerializeField, Min(1)] private int defaultDamage = 25;
        [SerializeField, Min(0f)] private float stunSeconds = 1f;
        [SerializeField, Min(0f)] private float protectionSeconds = 2f;

        private float stunUntil;
        private float protectedUntil;
        public bool IsStunned => CurrentHealth == 0 || Time.time < stunUntil;
        public bool IsProtected => Time.time < protectedUntil;
        public event Action<int> Hit;
        public event Action<int, int> HealthChanged;
        public event Action Died;

        public int MaxHealth => Mathf.Max(1, maxHealth);
        public int CurrentHealth { get; private set; }

        private void Awake()
        {
            CurrentHealth = Mathf.Clamp(initialHealth, 0, MaxHealth);
        }

        public int Restore(int amount)
        {
            if (CurrentHealth == 0) return 0;
            int restored = Mathf.Clamp(amount, 0, MaxHealth - CurrentHealth);
            CurrentHealth += restored;
            if (restored > 0) HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            return restored;
        }

        public int Damage() => Damage(defaultDamage);

        public int Damage(int amount)
        {
            if (IsProtected || CurrentHealth == 0 || amount <= 0) return 0;
            int lost = Mathf.Min(amount, CurrentHealth);
            CurrentHealth -= lost;
            stunUntil = Time.time + stunSeconds;
            protectedUntil = Time.time + protectionSeconds;
            Hit?.Invoke(lost);
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            if (CurrentHealth == 0) Died?.Invoke();
            return lost;
        }
    }
}
