using Game.Player;
using UnityEngine;

[DefaultExecutionOrder(-7)]
[RequireComponent(typeof(BigBirdAtmosphereController), typeof(BigBirdBodySpring), typeof(BigBirdArtPreview))]
public sealed class BigBirdPlayerEncounter : MonoBehaviour
{
    [SerializeField] private PlayerController2D player;
    [SerializeField, Range(0f, 1f)] private float charmedSpeed = .25f;
    [SerializeField, Min(.5f)] private float escapeBodyWidths = 1.5f;
    [SerializeField, Min(0f)] private float interactionRange = .55f;
    [SerializeField, Min(.02f)] private float flashSeconds = .20f;
    [SerializeField] private Color flashColor = new Color(1f, .12f, .12f);

    private VisionTarget target;
    private BigBirdAtmosphereController atmosphere;
    private BigBirdBodySpring spring;
    private LanternPendulum lantern;
    private BigBirdArtPreview art;
    private Collider2D bodyCollider;
    private Collider2D playerCollider;
    private PhysicsMaterial2D normalContact;
    private PhysicsMaterial2D charmedContact;
    private PlayerHealth health;
    private bool reactedThisApproach;
    private int entrySide;
    private BigBirdTestPose pose;
    public bool Escaped { get; private set; }
    private float flashUntil;
    private bool flashing;
    public bool Charmed { get; private set; }

    private void Awake()
    {
        atmosphere = GetComponent<BigBirdAtmosphereController>();
        spring = GetComponent<BigBirdBodySpring>();
        pose = GetComponent<BigBirdTestPose>();
        art = GetComponent<BigBirdArtPreview>();
        lantern = GetComponentInChildren<LanternPendulum>();
        bodyCollider = GetComponent<Collider2D>();
        if (player == null) return;
        target = player.GetComponent<VisionTarget>();
        health = player.GetComponent<PlayerHealth>();
        playerCollider = player.GetComponent<Collider2D>();
        if (playerCollider != null)
        {
            normalContact = playerCollider.sharedMaterial;
            charmedContact = new PhysicsMaterial2D("Low-speed charm contact")
            {
                friction = 0f,
                bounciness = normalContact != null ? normalContact.bounciness : 0f
            };
        }
    }

    private void Update()
    {
        if (player == null || Time.timeScale == 0f) return;
        bool visible = atmosphere.Confirms(target);
        float sideDistance = player.transform.position.x - bodyCollider.bounds.center.x;
        float escapeDistance = (pose != null ? pose.BodySize.x : bodyCollider.bounds.size.x) * escapeBodyWidths;
        bool outside = Mathf.Abs(sideDistance) >= escapeDistance && atmosphere.IsOutsideLantern(player.transform.position);
        int side = sideDistance < 0f ? -1 : 1;
        if (Escaped)
        {
            if (!visible && outside) { Escaped = false; entrySide = 0; }
        }
        else if (entrySide != 0 && side != entrySide && outside)
            Escaped = true;
        else if (visible && entrySide == 0)
            entrySide = side;
        else if (!visible && outside)
            entrySide = 0;

        bool charmed = visible && !Escaped;
        if (charmed != Charmed && playerCollider != null)
            playerCollider.sharedMaterial = charmed ? charmedContact : normalContact;
        Charmed = charmed;
        atmosphere.SuppressEncounter(Escaped);
        player.SetMovementRestriction(Charmed ? charmedSpeed : 1f, Charmed);
        if (flashing && Time.time >= flashUntil)
        {
            flashing = false;
            ApplyTint(null);
        }

        TryInteract();
    }

    public bool TryInteract()
    {
        if (playerCollider == null || bodyCollider.Distance(playerCollider).distance > interactionRange)
        {
            reactedThisApproach = false;
            return false;
        }
        if (reactedThisApproach || flashing || !atmosphere.Confirms(target) || health == null || health.Damage() == 0)
            return false;

        reactedThisApproach = true;

        flashing = true;
        flashUntil = Time.time + flashSeconds;
        ApplyTint(flashColor);
        spring.KickInteraction(-24f);
        if (lantern != null)
            lantern.AddAngularImpulse(Mathf.Sign(transform.lossyScale.x) * 1.4f);
        return true;
    }

    private void ApplyTint(Color? color)
    {
        art.SetInteractionTint(color);
        atmosphere.SetLanternTint(color);
    }

    private void OnDisable()
    {
        if (Charmed && playerCollider != null) playerCollider.sharedMaterial = normalContact;
        Escaped = Charmed = false;
        entrySide = 0;
        if (atmosphere != null) atmosphere.SuppressEncounter(false);
        if (player != null) player.SetMovementRestriction(1f, false);
        if (flashing && art != null) ApplyTint(null);
        flashing = false;
    }

    private void OnDestroy()
    {
        if (charmedContact != null) Destroy(charmedContact);
    }
}
