using UnityEngine;

/// <summary>
/// Flapper's secondary. Left click: throw it straight (45 dmg, leaves a 4 ft speed cloud for teammates).
/// Right click: smoke it for yourself. 20 s cooldown, 15 s if the thrown one hits an enemy.
/// </summary>
public class CigaretteWeapon : Weapon
{
    [Header("Cooldown")]
    public float cooldown = 20f;
    public float cooldownOnEnemyHit = 15f;

    [Header("Throw")]
    [Tooltip("Flies along its +Z, ember first. Empty: a plain stick.")]
    public GameObject cigarettePrefab;
    public float throwSpeed = 38f;
    [Tooltip("Impact explosion radius. Was 1.2 m (~4 ft), raised to 6 ft.")]
    public float explosionRadius = GameConstants.FT * 6f;

    [Header("Speed buff")]
    [Range(0f, 1f)] public float speedBonus = 0.15f;
    [Tooltip("Smoking: how long the buff lasts. Cloud: how long it lingers after leaving the cloud.")]
    public float buffDuration = 10f;
    [Tooltip("Extra speed gained per bunny hop while buffed (my reading of 'gain speed while b-hopping').")]
    public float buffBhopGain = 0.05f;

    [Header("Cloud. Radius was 4 ft (doc), raised to 7 ft.")]
    public float cloudRadius = GameConstants.FT * 7f;
    public float cloudDuration = 8f;

    [Header("Smoking (right click)")]
    [Tooltip("The cigarette at the bottom of your view while the buff lasts. Optional.")]
    public SmokedCigarette smoked;

    [Tooltip("From pressing fire to letting go: as long as the arm takes to swing (s).")]
    public float releaseDelay = 0.19f;

    private float letGo = -1f;          // when the one being thrown leaves the hand (negative: none is)
    private float cooldownEnd;
    private float lastThrowTime;

    protected override bool IsReady { get { return Time.time >= cooldownEnd; } }

    public override string AmmoLabel
    {
        get { return IsReady ? "ready" : Mathf.CeilToInt(cooldownEnd - Time.time) + "s"; }
    }

    private void Reset()
    {
        weaponName = "Cigarette";
        damage = 45f;
        fireRate = 0f;
        canAltFire = true;
    }

    protected override void Awake()
    {
        base.Awake();
        canAltFire = true; // right click = smoke
    }

    protected override bool OnFire()
    {
        letGo = Time.time + releaseDelay;
        lastThrowTime = Time.time;
        cooldownEnd = Time.time + cooldown;
        return true;
    }

    void Update()
    {
        if (letGo >= 0f && Time.time >= letGo) LetGo();
    }

    /// <summary>Switching away in the middle of a throw lets go at once: it is spent.</summary>
    protected override void OnHolstered() { if (letGo >= 0f) LetGo(); }

    void OnDisable() { letGo = -1f; }

    private void LetGo()
    {
        letGo = -1f;
        Health h = Owner != null ? Owner.GetComponent<Health>() : null;
        if (h == null || h.currentHealth > 0f) Throw();         // dropped by dying
    }

    private void Throw()
    {
        Transform aim = AimTransform;
        Vector3 dir = aim.forward;

        GameObject go;
        if (cigarettePrefab != null)
            go = Instantiate(cigarettePrefab, MuzzlePosition, Quaternion.LookRotation(dir));
        else
        {
            go = FxUtil.Primitive(PrimitiveType.Cylinder, new Vector3(0.06f, 0.25f, 0.06f), new Color(0.95f, 0.9f, 0.8f));
            go.transform.position = MuzzlePosition;
            go.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
        }

        Rigidbody rb = FxUtil.GetOrAdd<Rigidbody>(go);
        rb.useGravity = false; // flies straight
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = dir * throwSpeed;

        DamageUtil.IgnoreCollisions(go, Owner);

        CigaretteProjectile p = FxUtil.GetOrAdd<CigaretteProjectile>(go);
        p.owner = Owner;
        p.source = this;
        p.damage = damage;
        p.explosionRadius = explosionRadius;
        p.cloudRadius = cloudRadius;
        p.cloudDuration = cloudDuration;
        p.speedBonus = speedBonus;
        p.buffDuration = buffDuration;
        p.buffBhopGain = buffBhopGain;
        Destroy(go, 8f);
    }

    protected override bool OnAltFire()
    {
        playerMotor m = OwnerMotor;
        if (m == null) return false;
        m.ApplySpeedBonus("cigarette", speedBonus, buffDuration, buffBhopGain);
        if (smoked != null && !isReplica) smoked.Light(m, "cigarette", buffDuration);
        cooldownEnd = Time.time + cooldown;
        return true;
    }

    public override bool GetAmmoDisplay(out int current, out int max, out string status)
    {
        bool ready = IsReady;
        current = ready ? 1 : 0;
        max = 1;
        status = ready ? "READY" : Mathf.CeilToInt(cooldownEnd - Time.time) + "s";
        return true;
    }

    protected override void OnNotReady()
    {
        // Throwing and smoking share one cooldown, so say why nothing happened
        Debug.Log("[Cigarette] On cooldown: " + (cooldownEnd - Time.time).ToString("F1") +
                  " s left (throwing and smoking share the same cigarette).", this);
    }

    /// <summary>Called by the thrown cigarette when it hits an enemy player.</summary>
    public void NotifyHitEnemy()
    {
        cooldownEnd = Mathf.Min(cooldownEnd, lastThrowTime + cooldownOnEnemyHit);
    }
}
