using UnityEngine;

public struct VerletNode
{
    public Vector2 Position { get; internal set; }
    public Vector2 PreviousPosition { get; private set; }

    public VerletNode(Vector2 position)
    {
        Position = position;
        PreviousPosition = position;
    }

    internal void AddDisplacement(Vector2 displacement) => PreviousPosition -= displacement;

    internal void Integrate(Vector2 acceleration, float dtSquared, float retention)
    {
        Vector2 current = Position;
        Position += (Position - PreviousPosition) * retention + acceleration * dtSquared;
        PreviousPosition = current;
    }
}
