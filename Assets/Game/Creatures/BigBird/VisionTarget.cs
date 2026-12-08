using UnityEngine;

public sealed class VisionTarget : MonoBehaviour
{
    [SerializeField] private Transform sightPoint;
    public Vector2 SightPoint => sightPoint != null ? (Vector2)sightPoint.position : (Vector2)transform.position;
}
