using System;
using UnityEngine;

[ExecuteAlways]
public sealed class BigBirdTestPose : MonoBehaviour
{
    [Serializable]
    private struct LegMarkers
    {
        public Transform hip;
        public Transform knee;
        public Transform upperSegment;
    }

    [Header("调试比例")]
    [SerializeField, Min(0.1f)] private float bodyWidth = 3f;
    [SerializeField, Min(0.1f)] private float bodyHeight = 2.45f;
    [SerializeField, Range(0f, 0.25f)] private float bellyClearanceRatio = 0.12f;
    [SerializeField, Min(0f)] private float hipSpacing = 0.16f;
    [SerializeField] private float groundHeight = -2.05f;

    [Header("移动参数")]
    [SerializeField, Min(0f), Tooltip("目标速度上限，单位/秒。")]
    private float maxMoveSpeed = 0.12f;
    [SerializeField, Min(0f), Tooltip("启动加速度，单位/秒²。")]
    private float startAcceleration = 0.06f;
    [SerializeField, Min(0f), Tooltip("停止减速度，单位/秒²。")]
    private float stopDeceleration = 0.12f;

    [Header("场景引用")]
    [SerializeField] private Transform bodyAssembly;
    [SerializeField] private Transform body;
    [SerializeField] private LegMarkers leftLeg;
    [SerializeField] private LegMarkers rightLeg;

    public float MaxMoveSpeed => maxMoveSpeed;
    public float StartAcceleration => startAcceleration;
    public float StopDeceleration => stopDeceleration;
    public Vector2 BodySize => new Vector2(bodyWidth, bodyHeight);
    public float BellyClearance => bodyHeight * bellyClearanceRatio;
    public Transform BodyAssembly => bodyAssembly;
    public Transform BodySprite => body;
    public Transform LeftHip => leftLeg.hip;
    public Transform RightHip => rightLeg.hip;

    private bool needsRefresh;

    private void OnEnable()
    {
        if (Application.IsPlaying(gameObject))
            return;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update += RefreshIfNeeded;
#endif
        RefreshPose();
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= RefreshIfNeeded;
#endif
    }

    private void OnValidate() => needsRefresh = true;

    private void Update() => RefreshIfNeeded();

    private void RefreshIfNeeded()
    {
        if (needsRefresh && !Application.IsPlaying(gameObject))
            RefreshPose();
    }

    public void RefreshPose()
    {
        needsRefresh = false;
        if (bodyAssembly == null || body == null)
            return;

        Vector3 center = bodyAssembly.localPosition;
        center.y = groundHeight + bodyHeight * (0.5f + bellyClearanceRatio);
        if (bodyAssembly.localPosition != center)
            bodyAssembly.localPosition = center;
        Vector3 bodySize = new Vector3(bodyWidth, bodyHeight, 1f);
        if (body.localScale != bodySize)
            body.localScale = bodySize;

        RefreshUpperSegment(leftLeg, -1f);
        RefreshUpperSegment(rightLeg, 1f);
    }

    // 仅重新对齐两端标记之间的调试线段。膝、足的位置始终由静态摆放决定。
    private void RefreshUpperSegment(LegMarkers leg, float side)
    {
        if (leg.hip == null || leg.knee == null || leg.upperSegment == null)
            return;

        Vector3 hipMarker = new Vector3(side * hipSpacing * 0.5f, -bodyHeight * 0.34f, 0f);
        if (leg.hip.localPosition != hipMarker)
            leg.hip.localPosition = hipMarker;
        Transform parent = leg.upperSegment.parent;
        Vector3 hip = parent.InverseTransformPoint(leg.hip.position);
        Vector3 knee = parent.InverseTransformPoint(leg.knee.position);
        Vector3 delta = knee - hip;
        Vector3 midpoint = (hip + knee) * 0.5f;
        if (leg.upperSegment.localPosition != midpoint)
            leg.upperSegment.localPosition = midpoint;
        Quaternion rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        if (leg.upperSegment.localRotation != rotation)
            leg.upperSegment.localRotation = rotation;
        Vector3 size = leg.upperSegment.localScale;
        size.x = delta.magnitude;
        if (leg.upperSegment.localScale != size)
            leg.upperSegment.localScale = size;
    }
}
