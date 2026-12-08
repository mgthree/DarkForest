using UnityEngine;

[RequireComponent(typeof(BodyChunk))]
public sealed class BigBirdDebugRenderer : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float velocityScale = 1f;

    private void OnDrawGizmos()
    {
        var pose = GetComponent<BigBirdTestPose>();
        var chunk = GetComponent<BodyChunk>();
        var capsule = GetComponent<CapsuleCollider2D>();
        var body = GetComponent<Rigidbody2D>();
        if (pose == null || pose.BodyAssembly == null || chunk == null || capsule == null || body == null)
            return;

        Vector3 center = Application.IsPlaying(gameObject)
            ? (Vector3)body.worldCenterOfMass : pose.BodyAssembly.position;
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(center, 0.12f);

        Gizmos.color = Color.cyan;
        Vector3 velocity = (Vector3)chunk.Velocity * velocityScale;
        if (velocity.sqrMagnitude > 0.001f)
        {
            Vector3 tip = center + velocity;
            Vector3 tail = velocity.normalized * Mathf.Min(0.15f, velocity.magnitude * 0.35f);
            Vector3 side = Vector3.Cross(tail, Vector3.forward) * 0.5f;
            Gizmos.DrawLine(center, tip);
            Gizmos.DrawLine(tip, tip - tail + side);
            Gizmos.DrawLine(tip, tip - tail - side);
        }

        Gizmos.color = Color.yellow;
        if (pose.LeftHip != null) Gizmos.DrawWireSphere(pose.LeftHip.position, 0.13f);
        if (pose.RightHip != null) Gizmos.DrawWireSphere(pose.RightHip.position, 0.13f);

        Vector3 belly = center + Vector3.down * (pose.BodySize.y * 0.5f);
        Gizmos.color = chunk.IsSupported ? Color.green : new Color(1f, 0.55f, 0f);
        Gizmos.DrawLine(belly, belly + Vector3.down * chunk.ProbeDistance);
        if (chunk.IsSupported)
        {
            Vector3 hit = chunk.SupportHit.point;
            Gizmos.DrawSphere(hit, 0.055f);
            Gizmos.DrawLine(hit, hit + (Vector3)chunk.SupportHit.normal * 0.22f);
        }
    }
}
