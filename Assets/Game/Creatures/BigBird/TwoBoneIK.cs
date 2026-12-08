using UnityEngine;

public static class TwoBoneIK
{
    public static void Solve(Vector2 hip, Vector2 target, float upperLength, float lowerLength,
        int bendSign, out Vector2 knee, out Vector2 endpoint)
    {
        Vector2 delta = target - hip;
        float distance = delta.magnitude;
        Vector2 direction = distance > 0f ? delta / distance : Vector2.down;
        Vector2 perpendicular = new Vector2(-direction.y, direction.x) * (bendSign < 0 ? -1f : 1f);
        float d = Mathf.Clamp(distance, Mathf.Abs(upperLength - lowerLength), upperLength + lowerLength);
        endpoint = hip + d * direction;

        // 等长双骨完全折叠时，端点就是髋点，膝点取弯曲方向。
        if (d == 0f)
        {
            knee = hip + upperLength * perpendicular;
            return;
        }

        float a = ((upperLength - lowerLength) * (upperLength + lowerLength) + d * d) / (2f * d);
        float h = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - a * a));
        knee = hip + a * direction + h * perpendicular;
    }
}
