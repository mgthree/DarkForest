using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class RoomExit : MonoBehaviour
{
    [SerializeField] private RoomWorld world;
    [SerializeField] private RoomArea room;
    [SerializeField] private RoomExit destination;
    [SerializeField] private Transform arrival;

    public RoomArea Room => room;
    public RoomExit Destination => destination;
    public Transform Arrival => arrival;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (world != null)
            world.RequestTraversal(this, other.attachedRigidbody);
    }
}
