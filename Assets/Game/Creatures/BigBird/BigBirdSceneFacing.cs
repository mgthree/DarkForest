using UnityEngine;

[DefaultExecutionOrder(-5)]
[RequireComponent(typeof(BigBirdUtilityAI), typeof(CapsuleCollider2D))]
public sealed class BigBirdSceneFacing : MonoBehaviour
{
    [SerializeField] private Collider2D playerCollider;
    private BigBirdUtilityAI behavior;
    private CapsuleCollider2D bodyCollider;
    private BigBirdArm arm;
    private LanternPendulum pendulum;
    private BigBirdLeg[] legs;
    private int facing = 1;
    private bool ignoredBefore;

    public int Facing => facing;

    private void Awake()
    {
        behavior = GetComponent<BigBirdUtilityAI>();
        bodyCollider = GetComponent<CapsuleCollider2D>();
        arm = GetComponentInChildren<BigBirdArm>();
        pendulum = GetComponentInChildren<LanternPendulum>();
        legs = GetComponentsInChildren<BigBirdLeg>();
    }

    private void OnEnable()
    {
        if (playerCollider == null) return;
        ignoredBefore = Physics2D.GetIgnoreCollision(bodyCollider, playerCollider);
        Physics2D.IgnoreCollision(bodyCollider, playerCollider);
    }

    private void OnDisable()
    {
        if (playerCollider != null && bodyCollider != null && !ignoredBefore)
            Physics2D.IgnoreCollision(bodyCollider, playerCollider, false);
    }

    private void Start()
    {
        foreach (BigBirdLeg leg in legs) leg.SetRigFacing(facing);
    }

    private void Update()
    {
        int desired = behavior.PatrolDirection;
        if (desired == facing) return;

        float axis = transform.position.x;
        Vector3 scale = transform.localScale;
        scale.x = -scale.x;
        transform.localScale = scale;
        arm?.ReflectFacing(axis);
        pendulum?.ReflectFacing(axis);
        foreach (BigBirdLeg leg in legs)
            leg.SetRigFacing(desired);
        facing = desired;
    }
}
