using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.EnvironmentRendering
{
    [DefaultExecutionOrder(80)]
    public sealed class EnvironmentLanternBinding : MonoBehaviour
    {
        [SerializeField] private EnvironmentRoomRenderer room;
        [SerializeField] private BigBirdAtmosphereController atmosphere;
        [SerializeField] private Light2D lantern;
        [SerializeField, Min(0f)] private float surfaceStrength = 1f;

        private void LateUpdate()
        {
            if (room == null || atmosphere == null || lantern == null) return;
            room.SetAtmosphere(atmosphere.Intensity, lantern.transform, lantern.color,
                lantern.pointLightOuterRadius, lantern.intensity * surfaceStrength);
        }

        private void OnDisable()
        {
            if (room != null)
                room.SetAtmosphere(0f, null, Color.white, 1f, 0f);
        }
    }
}
