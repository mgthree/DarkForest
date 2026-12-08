using UnityEngine;

[DefaultExecutionOrder(-100)]
public sealed class RoomWorld : MonoBehaviour
{
    private const float Aspect = 16f / 9f;
    [SerializeField] private RoomArea[] rooms;
    [SerializeField] private RoomArea startingRoom;
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Camera roomCamera;
    private RoomExit pending;

    public RoomArea CurrentRoom { get; private set; }

    private void Start()
    {
        foreach (RoomArea area in rooms)
            area.SetLoaded(area == startingRoom);
        CurrentRoom = startingRoom;
        PlacePlayer(startingRoom.PlayerSpawn.position);
        FrameRoom();
        Physics2D.SyncTransforms();
    }

    public bool RequestTraversal(RoomExit source, Rigidbody2D entrant)
    {
        if (pending != null || entrant == null || entrant != player || source == null ||
            source.Room != CurrentRoom || source.Destination == null ||
            source.Destination.Arrival == null || source.Destination.Room == null ||
            source.Destination.Room == CurrentRoom)
            return false;

        pending = source;
        return true;
    }

    private void LateUpdate()
    {
        if (pending != null)
        {
            RoomExit destination = pending.Destination;
            pending = null;
            Vector2 velocity = player.velocity;
            CurrentRoom.SetLoaded(false);
            CurrentRoom = destination.Room;
            PlacePlayer(destination.Arrival.position);
            player.velocity = velocity;
            CurrentRoom.SetLoaded(true);
            FrameRoom();
            Physics2D.SyncTransforms();
        }
        if (Screen.width <= 0 || Screen.height <= 0)
            return;
        float ratio = (float)Screen.width / Screen.height / Aspect;
        roomCamera.rect = ratio >= 1f
            ? new Rect((1f - 1f / ratio) * .5f, 0f, 1f / ratio, 1f)
            : new Rect(0f, (1f - ratio) * .5f, 1f, ratio);
    }

    private void FrameRoom()
    {
        roomCamera.transform.SetPositionAndRotation(CurrentRoom.CameraAnchor.position, CurrentRoom.CameraAnchor.rotation);
        roomCamera.backgroundColor = CurrentRoom.OutsideColor;
        roomCamera.aspect = Aspect;
    }

    private void PlacePlayer(Vector3 position)
    {
        // Update the visible transform as well as the physics pose for the first rendered frame.
        player.transform.position = position;
        player.position = position;
    }
}
