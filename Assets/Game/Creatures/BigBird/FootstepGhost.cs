using UnityEngine;

public sealed class FootstepGhost
{
    public Vector2 Position { get; private set; }
    public Vector2 Normal { get; private set; }
    public Collider2D Surface { get; private set; }
    public float Confidence { get; private set; }
    public float? Score { get; internal set; }
    public float Age { get; private set; }
    public float TimeSinceSeen { get; private set; }
    internal bool ObservedThisUpdate { get; private set; }

    internal void Observe(TerrainPerception.Observation observation)
    {
        Position = observation.Position;
        Normal = observation.Normal;
        Surface = observation.Surface;
        Confidence = observation.Confidence;
        TimeSinceSeen = 0f;
        ObservedThisUpdate = true;
    }

    internal void Advance(float dt)
    {
        Age += dt;
        TimeSinceSeen += dt;
        ObservedThisUpdate = false;
    }
}
