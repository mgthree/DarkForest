using UnityEngine;

public readonly struct VisionObservation
{
    public readonly int Id;
    public readonly Vector2 Position;
    public readonly float Time;
    public VisionObservation(int id, Vector2 position, float time)
    {
        Id = id;
        Position = position;
        Time = time;
    }
}

public readonly struct CreatureGhost
{
    public readonly VisionObservation LastObservation;
    public readonly Vector2 EstimatedVelocity;
    public readonly float Confidence;
    public CreatureGhost(VisionObservation observation, Vector2 velocity, float confidence)
    {
        LastObservation = observation;
        EstimatedVelocity = velocity;
        Confidence = confidence;
    }
}
