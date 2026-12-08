using System.Collections.Generic;
using UnityEngine;

public sealed class CreatureTracker : MonoBehaviour
{
    [SerializeField, Min(.1f)] private float confidenceHalfLife = 1.5f;
    [SerializeField, Min(.1f)] private float retention = 7f;
    private readonly Dictionary<int, CreatureGhost> memories = new Dictionary<int, CreatureGhost>();
    private readonly List<int> keys = new List<int>();
    public IReadOnlyDictionary<int, CreatureGhost> Memories => memories;

    public void UpdateMemory(IReadOnlyDictionary<int, VisionObservation> visible, float now)
    {
        foreach (var item in visible)
        {
            VisionObservation sample = item.Value;
            Vector2 velocity = Vector2.zero;
            if (memories.TryGetValue(item.Key, out CreatureGhost previous))
            {
                float dt = sample.Time - previous.LastObservation.Time;
                velocity = dt > .0001f ? (sample.Position - previous.LastObservation.Position) / dt :
                    previous.EstimatedVelocity;
            }
            memories[item.Key] = new CreatureGhost(sample, velocity, 1f);
        }

        keys.Clear();
        keys.AddRange(memories.Keys);
        foreach (int key in keys)
        {
            if (visible.ContainsKey(key)) continue;
            CreatureGhost ghost = memories[key];
            float age = now - ghost.LastObservation.Time;
            if (age > retention) memories.Remove(key);
            else memories[key] = new CreatureGhost(ghost.LastObservation, ghost.EstimatedVelocity,
                Mathf.Pow(.5f, Mathf.Max(0f, age) / Mathf.Max(.1f, confidenceHalfLife)));
        }
    }
}
