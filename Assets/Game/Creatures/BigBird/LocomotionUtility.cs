// Readout contract for the decision stage. Null means no evaluation has been made.
public readonly struct LocomotionUtility
{
    public float? LeftUrgency { get; }
    public float? RightUrgency { get; }
    public FootstepGhost SelectedTarget { get; }

    public LocomotionUtility(float? leftUrgency, float? rightUrgency, FootstepGhost selectedTarget)
    {
        LeftUrgency = leftUrgency;
        RightUrgency = rightUrgency;
        SelectedTarget = selectedTarget;
    }
}
