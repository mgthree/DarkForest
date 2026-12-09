using UnityEngine;

namespace Game.EnvironmentRendering
{
    [DefaultExecutionOrder(50)]
    public sealed class EnvironmentTestCamera : MonoBehaviour
    {
        [SerializeField] private Camera cameraToMove;
        [SerializeField] private Transform manualLight;
        [SerializeField] private Transform trackedLight;
        [SerializeField] private Transform playerToFollow;
        [SerializeField] private RoomWorld traversal;
        [SerializeField] private bool playerCamera;
        [SerializeField] private float firstCenter = 6.4f;
        [SerializeField] private float roomWidth = 38.4f;
        [SerializeField] private float centerY = 3.6f;
        private float manualX;
        private RoomArea cameraRoom;

        private void Start()
        {
            manualX = cameraToMove.transform.position.x;
            cameraRoom = traversal != null ? traversal.CurrentRoom : null;
        }

        private void LateUpdate()
        {
            if (Input.GetKeyDown(KeyCode.Tab)) playerCamera = !playerCamera;
            if (traversal != null && traversal.CurrentRoom != null && cameraRoom != traversal.CurrentRoom)
            {
                cameraRoom = traversal.CurrentRoom;
                manualX = cameraRoom.CameraAnchor.position.x;
            }
            float direction = (Input.GetKey(KeyCode.PageDown) ? 1f : 0f) -
                (Input.GetKey(KeyCode.PageUp) ? 1f : 0f);
            float target = playerCamera && playerToFollow != null ? playerToFollow.position.x : manualX;
            manualX = Mathf.Clamp(target + direction * Time.deltaTime * 7f, firstCenter, roomWidth - firstCenter);
            Vector3 position = cameraToMove.transform.position;
            position.x = Mathf.Round(manualX * 100f) / 100f;
            position.y = centerY;
            cameraToMove.transform.position = position;
            if (manualLight != null && trackedLight != null) manualLight.position = trackedLight.position;
        }

        public void SetCenter(float x) => manualX = x;
    }
}
