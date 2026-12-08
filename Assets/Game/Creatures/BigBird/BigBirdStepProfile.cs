using System;
using UnityEngine;

[Serializable]
public sealed class BigBirdStepProfile
{
    [Min(0.01f)] public float dragTime = .96f;
    [Min(0.01f)] public float retractTime = .36f;
    [Min(0.01f)] public float extendTime = .40f;
    [Min(0.01f)] public float landTime = .72f;
    public AnimationCurve drag = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    public AnimationCurve retract = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    public AnimationCurve extend = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    public AnimationCurve land = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Range(0f, 60f)] public float retractFootPitch = 35f;
    [Range(0f, 60f)] public float extendFootPitch = 13f;
    [Range(0f, 0.3f)] public float dragProgress = 0.23f;
    [Range(0f, 0.45f)] public float retractProgress = 0.32f;
    [Range(0.5f, 1f)] public float extendProgress = 0.90f;

    public Vector4 Durations => new Vector4(Mathf.Max(.01f, dragTime), Mathf.Max(.01f, retractTime),
        Mathf.Max(.01f, extendTime), Mathf.Max(.01f, landTime));
}
