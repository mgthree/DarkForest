using UnityEngine;

public sealed class RoomArea : MonoBehaviour
{
    [SerializeField] private RoomData definition;
    [SerializeField] private Transform cameraAnchor;
    [SerializeField] private Transform playerSpawn;
    [SerializeField] private Color outsideColor = new Color(.055f, .07f, .10f);
    [SerializeField] private Rigidbody2D[] residents;
    private Vector2[] savedVelocity;
    private float[] savedAngularVelocity;
    private Vector2[] savedPosition;
    private float[] savedRotation;

    public RoomData Definition => definition;
    public Transform CameraAnchor => cameraAnchor;
    public Transform PlayerSpawn => playerSpawn;
    public Color OutsideColor => outsideColor;

    internal void SetLoaded(bool load)
    {
        if (gameObject.activeSelf == load)
            return;
        if (!load)
        {
            savedVelocity = new Vector2[residents.Length];
            savedAngularVelocity = new float[residents.Length];
            savedPosition = new Vector2[residents.Length];
            savedRotation = new float[residents.Length];
            for (int i = 0; i < residents.Length; i++)
            {
                if (residents[i] == null) continue;
                savedVelocity[i] = residents[i].velocity;
                savedAngularVelocity[i] = residents[i].angularVelocity;
                savedPosition[i] = residents[i].position;
                savedRotation[i] = residents[i].rotation;
            }
        }
        gameObject.SetActive(load);
        if (load && savedVelocity != null)
            for (int i = 0; i < residents.Length; i++)
            {
                if (residents[i] == null) continue;
                residents[i].position = savedPosition[i];
                residents[i].rotation = savedRotation[i];
                residents[i].velocity = savedVelocity[i];
                residents[i].angularVelocity = savedAngularVelocity[i];
            }
    }
}
