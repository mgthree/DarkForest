using System.Collections.Generic;
using Game.Player;
using UnityEngine;

namespace Game.EnvironmentRendering
{
    // Lives under a room instance. Awake creates once, so RoomArea loading only pauses the same plants.
    public sealed class EnvironmentFruitSpawner : MonoBehaviour
    {
        [SerializeField] private RoomData layout;
        [SerializeField] private HangingFruitInteractor interactor;
        [SerializeField] private EnvironmentRoomRenderer room;
        [SerializeField] private EnvironmentWind wind;
        [SerializeField] private Sprite fruitSprite;
        [SerializeField] private Color fruitColor = new Color(.97f, .58f, .28f);
        private readonly List<HangingFruit> plants = new List<HangingFruit>();

        public IReadOnlyList<HangingFruit> Plants => plants;

        private void Awake()
        {
            if (layout == null || interactor == null || room == null || fruitSprite == null) return;
            CapsuleCollider2D player = interactor.GetComponent<CapsuleCollider2D>();
            foreach (var placement in layout.HangingFruit)
            {
                var root = new GameObject("Room data hanging fruit");
                root.SetActive(false);
                root.transform.SetParent(transform, false);
                root.transform.localPosition = placement.anchorInCells * .04f;
                var fruit = new GameObject("Fruit");
                fruit.transform.SetParent(root.transform, false);
                var renderer = fruit.AddComponent<SpriteRenderer>();
                renderer.sprite = fruitSprite;
                fruit.transform.localScale = Vector3.one * (.28f / fruitSprite.bounds.size.x);
                var plant = root.AddComponent<HangingFruit>();
                plant.ConfigurePlacement(placement.hangingLengthInCells * .04f, placement.depth, player, renderer);
                plant.BindWind(wind);
                root.AddComponent<EnvironmentActorDepth>().Configure(room, placement.depth);
                root.SetActive(true);
                plant.ApplyAppearance(placement.depth, fruitColor, 1f);
                interactor.Register(plant);
                plants.Add(plant);
            }
        }

        private void OnDestroy()
        {
            if (interactor == null) return;
            foreach (var plant in plants) interactor.Unregister(plant);
        }
    }
}
