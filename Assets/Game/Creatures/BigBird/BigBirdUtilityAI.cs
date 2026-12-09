using UnityEngine;

[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(VisionSensor), typeof(CreatureTracker))]
public sealed class BigBirdUtilityAI : MonoBehaviour
{
    public enum Activity { Patrol, Pause, Observe, ResumePatrol }

    [SerializeField] private bool autonomous = true;
    [SerializeField, Min(.05f)] private float patrolHalfWidth = .65f;
    [SerializeField, Min(0f)] private float turnPause = .9f;
    [SerializeField, Min(.05f)] private float resumeSeconds = 1.8f;
    [SerializeField, Range(0f, 1f)] private float memoryPauseThreshold = .65f;
    private VisionSensor sensor;
    private CreatureTracker tracker;
    private float center;
    private int direction = 1;
    private float pauseUntil;
    private float movement;

    public Activity State { get; private set; }
    public float MoveIntent => autonomous ? movement * direction : 0f;
    public int PatrolDirection => direction;
    public bool Autonomous => autonomous;
    public Vector2? LookPosition { get; private set; }

    private void Awake()
    {
        sensor = GetComponent<VisionSensor>();
        tracker = GetComponent<CreatureTracker>();
        center = transform.position.x;
    }

    private void Update() => Decide(Time.time, Time.deltaTime);

    public void Decide(float now, float dt)
    {
        LookPosition = null;
        float distance = float.PositiveInfinity;
        foreach (VisionObservation sample in sensor.Visible.Values)
        {
            float candidate = (sample.Position - (Vector2)transform.position).sqrMagnitude;
            if (candidate >= distance) continue;
            distance = candidate;
            LookPosition = sample.Position;
        }

        float confidence = 0f;
        if (!LookPosition.HasValue)
        foreach (CreatureGhost ghost in tracker.Memories.Values)
        {
            if (ghost.Confidence <= confidence) continue;
            confidence = ghost.Confidence;
        }

        if (direction * (transform.position.x - center) >= patrolHalfWidth)
        {
            direction = -direction;
            pauseUntil = now + turnPause;
        }

        // Options consume observations and memory confidence only, with an explicit priority score.
        float patrol = .25f;
        float pause = (now < pauseUntil || confidence > memoryPauseThreshold) ? .65f : 0f;
        float observe = LookPosition.HasValue ? 1f : 0f;
        if (observe > Mathf.Max(pause, patrol))
            State = Activity.Observe;
        else if (pause > patrol)
            State = Activity.Pause;
        else
            State = movement < 1f ? Activity.ResumePatrol : Activity.Patrol;

        if (State == Activity.Observe || State == Activity.Pause)
            movement = 0f;
        else
            movement = Mathf.MoveTowards(movement, 1f, dt / Mathf.Max(.05f, resumeSeconds));
    }
}
