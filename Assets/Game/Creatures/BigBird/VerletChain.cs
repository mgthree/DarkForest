using UnityEngine;

public sealed class VerletChain
{
    private readonly VerletNode[] nodes;
    private readonly Vector2[] restOffsets;
    private readonly Vector2[] previousSolved;
    private readonly float[] lengths;
    private readonly float[] bendLengths;

    public int Count => nodes.Length;

    public VerletChain(Vector2 root, Vector2[] offsets)
    {
        restOffsets = (Vector2[])offsets.Clone();
        nodes = new VerletNode[offsets.Length];
        previousSolved = new Vector2[offsets.Length];
        lengths = new float[Mathf.Max(0, offsets.Length - 1)];
        bendLengths = new float[Mathf.Max(0, offsets.Length - 2)];
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector2 position = root + offsets[i];
            nodes[i] = new VerletNode(position);
            previousSolved[i] = position;
            if (i > 0) lengths[i - 1] = Vector2.Distance(offsets[i - 1], offsets[i]);
            if (i > 1) bendLengths[i - 2] = Vector2.Distance(offsets[i - 2], offsets[i]);
        }
    }

    public void ReflectX(float axis)
    {
        for (int i = 0; i < nodes.Length; i++)
        {
            Vector2 point = nodes[i].Position;
            Vector2 previous = nodes[i].PreviousPosition;
            point.x = 2f * axis - point.x;
            previous.x = 2f * axis - previous.x;
            nodes[i] = new VerletNode(point);
            nodes[i].AddDisplacement(point - previous);
            previousSolved[i].x = 2f * axis - previousSolved[i].x;
            restOffsets[i].x = -restOffsets[i].x;
        }
    }

    public void Step(Vector2 root, float dt, Vector2 gravity, float damping, float restStiffness,
        float bendStiffness, int iterations)
        => Solve(root, dt, gravity, damping, restStiffness, bendStiffness, iterations, 1f, 1f);

    public void StepWeighted(Vector2 root, float dt, Vector2 acceleration, float damping,
        int iterations, float tipInverseMass, float lengthScale)
        => Solve(root, dt, acceleration, damping, 0f, 0f, iterations,
            Mathf.Max(.001f, tipInverseMass), Mathf.Max(.01f, lengthScale));

    private void Solve(Vector2 root, float dt, Vector2 gravity, float damping, float restStiffness,
        float bendStiffness, int iterations, float tipInverseMass, float lengthScale)
    {
        if (Count == 0 || dt <= 0f)
            return;

        float retention = Mathf.Exp(-damping * dt);
        for (int i = 0; i < Count; i++)
        {
            previousSolved[i] = nodes[i].Position;
            if (i == 0)
                continue;
            Vector2 rest = root + restOffsets[i];
            Vector2 acceleration = (rest - nodes[i].Position) * restStiffness + gravity;
            nodes[i].Integrate(acceleration, dt * dt, retention);
        }

        nodes[0] = new VerletNode(root + restOffsets[0]);
        iterations = Mathf.Max(1, iterations);
        float bendCorrection = 1f - Mathf.Pow(1f - Mathf.Clamp01(bendStiffness), 1f / iterations);
        for (int pass = 0; pass < iterations; pass++)
        {
            if (bendCorrection != 0f)
                for (int i = 0; i < bendLengths.Length; i++)
                    Constrain(i, i + 2, bendLengths[i], bendCorrection);
            for (int i = 0; i < lengths.Length; i++)
                Constrain(i, i + 1, lengths[i] * lengthScale, 1f,
                    i + 1 == Count - 1 ? tipInverseMass : 1f);
        }
    }

    public Vector2 Position(int index) => nodes[index].Position;
    public Vector2 Velocity(int index, float dt) => dt > 0f
        ? (nodes[index].Position - nodes[index].PreviousPosition) / dt : Vector2.zero;

    public void AddVelocity(int index, Vector2 change, float dt)
    {
        if (index > 0 && dt > 0f)
            nodes[index].AddDisplacement(change * dt);
    }

    public Vector2 Interpolated(int index, float alpha) =>
        Vector2.Lerp(previousSolved[index], nodes[index].Position, alpha);

    public float MaxDistanceError
    {
        get
        {
            float error = 0f;
            for (int i = 0; i < lengths.Length; i++)
                error = Mathf.Max(error, Mathf.Abs(Vector2.Distance(Position(i), Position(i + 1)) - lengths[i]));
            return error;
        }
    }

    private void Constrain(int first, int second, float length, float stiffness, float secondWeight = 1f)
    {
        Vector2 delta = nodes[second].Position - nodes[first].Position;
        float currentLength = delta.magnitude;
        Vector2 direction = currentLength > 0.000001f ? delta / currentLength :
            (restOffsets[second] - restOffsets[first]).normalized;
        Vector2 correction = direction * ((currentLength - length) * stiffness);
        if (first == 0)
        {
            nodes[second].Position -= correction;
            return;
        }
        float share = 1f / (1f + secondWeight);
        nodes[first].Position += correction * share;
        nodes[second].Position -= correction * (secondWeight * share);
    }
}
