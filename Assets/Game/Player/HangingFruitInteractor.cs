using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerHealth), typeof(CapsuleCollider2D))]
    public sealed class HangingFruitInteractor : MonoBehaviour
    {
        [SerializeField] private HangingFruit[] plants = System.Array.Empty<HangingFruit>();
        [SerializeField] private KeyCode pickKey = KeyCode.E;
        private CapsuleCollider2D capsule;
        private PlayerHealth health;
        private readonly System.Collections.Generic.List<HangingFruit> spawned = new System.Collections.Generic.List<HangingFruit>();

        public void Register(HangingFruit plant) => spawned.Add(plant);
        public void Unregister(HangingFruit plant) => spawned.Remove(plant);

        private void Awake()
        {
            capsule = GetComponent<CapsuleCollider2D>();
            health = GetComponent<PlayerHealth>();
        }

        private void Update()
        {
            if (Input.GetKeyDown(pickKey)) TryPickNearest();
        }

        public bool TryPickNearest()
        {
            HangingFruit nearest = null;
            float distance = float.PositiveInfinity;
            foreach (HangingFruit plant in plants) Check(plant);
            foreach (HangingFruit plant in spawned) Check(plant);
            return nearest != null && nearest.TryPick(capsule, health);

            void Check(HangingFruit plant)
            {
                if (plant == null) return;
                float candidate = plant.PickDistance(capsule);
                if (candidate >= distance) return;
                distance = candidate;
                nearest = plant;
            }
        }
    }
}
