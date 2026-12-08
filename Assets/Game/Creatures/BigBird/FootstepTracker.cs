using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class FootstepTracker
{
    private readonly List<FootstepGhost> ghosts = new List<FootstepGhost>();
    public IReadOnlyList<FootstepGhost> Ghosts => ghosts;

    public void Update(IReadOnlyList<TerrainPerception.Observation> observations, float dt,
        float matchDistance, float lifetime, Predicate<FootstepGhost> stillSupported)
    {
        foreach (FootstepGhost ghost in ghosts)
            ghost.Advance(dt);

        float matchRadiusSquared = matchDistance * matchDistance;
        foreach (TerrainPerception.Observation observation in observations)
        {
            FootstepGhost match = null;
            float nearest = matchRadiusSquared;
            foreach (FootstepGhost ghost in ghosts)
            {
                float distance = (ghost.Position - observation.Position).sqrMagnitude;
                if (!ghost.ObservedThisUpdate && ghost.Surface == observation.Surface && distance <= nearest)
                {
                    match = ghost;
                    nearest = distance;
                }
            }
            if (match == null)
            {
                match = new FootstepGhost();
                ghosts.Add(match);
            }
            match.Observe(observation);
        }

        for (int i = ghosts.Count - 1; i >= 0; i--)
        {
            FootstepGhost ghost = ghosts[i];
            if (!ghost.ObservedThisUpdate && (ghost.TimeSinceSeen > lifetime || !stillSupported(ghost)))
                ghosts.RemoveAt(i);
        }
    }

    public void Clear() => ghosts.Clear();
}
