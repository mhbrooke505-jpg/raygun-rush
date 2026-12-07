using UnityEngine;

/// <summary>
/// Flapper's primary. Hold fire to cook, release to throw (cooking shortens the fuse).
/// 4 grenades per clip. Cooking too long detonates it in your hand.
/// Direct enemy hit = instant explosion at full damage; otherwise it bounces until the fuse ends.
/// </summary>
public class GasGrenadeLauncher : Weapon
{
    [Header("Grenade")]
    [Tooltip("Empty: a plain ball.")]
    public GameObject grenadePrefab;
    public float fuseTime = 3f;
    public float throwSpeed = 16f;
    public float throwUpBias = 0.2f;
    [Tooltip("Blast radius. Was 5 ft, raised to 8 ft.")]
    public float blastRadius = GameConstants.FT * 8f;
    [Range(0f, 1f)] public float edgeDamageFraction = 0.3f;
    [Tooltip("Share of the blast you take from your own thrown grenade.")]
    public float selfDamageMultiplier = 0.5f;
    [Tooltip("The same, for one that goes off in your hand. Everyone else takes the full blast either way.")]
    public float overcookSelfDamageMultiplier = 0.2f;
    [Tooltip("Knockback speed (m/s) at the center of the blast, fading to 0 at the edge. " +
             "Hits everyone in range, including you when a grenade is overcooked in your hand.")]
    public float knockback = 12f;

    [Header("Gas column (15 dps, no stacking)")]
    [Tooltip("Column radius. Was 1 ft, then 4 ft, now 5 ft.")]
    public float cloudRadius = GameConstants.FT * 5f;
    [Tooltip("The gas rises straight up until it hits terrain; this caps it under open sky (m).")]
    public float cloudMaxHeight = GasCloud.DefaultMaxColumnHeight;
    public float cloudDuration = 6f;
    public float cloudDamagePerSecond = 15f;

    private bool cooking;
    private float cookStart;

    public bool IsCooking { get { return cooking; } }
    /// <summary>0: just lit (or not cooking), 1: about to go off in your hand.</summary>
    public float CookFraction { get { return cooking ? Mathf.Clamp01((Time.time - cookStart) / Mathf.Max(0.01f, fuseTime)) : 0f; } }

    public override string AmmoLabel
    {
        get
        {
            string baseLabel = base.AmmoLabel;
            return cooking ? baseLabel + "  cook " + (Time.time - cookStart).ToString("F1") + "s" : baseLabel;
        }
    }

    public override bool GetAmmoDisplay(out int current, out int max, out string status)
    {
        bool has = base.GetAmmoDisplay(out current, out max, out status);
        if (cooking)
        {
            float left = Mathf.Max(0f, fuseTime - (Time.time - cookStart));
            status = "COOK " + left.ToString("0.0");
        }
        return has;
    }

    private void Reset()
    {
        weaponName = "Gas Grenade";
        damage = 100f;
        fireRate = 1.5f;
        clipSize = 4;
        reloadTime = 3.5f;
    }

    protected override bool OnFire()
    {
        // Pressing fire starts cooking; the shot is registered on release
        if (cooking) return false;
        cooking = true;
        cookStart = Time.time;
        RaiseCue(WeaponCue.Cook);   // pin out, spoon off: heard by everyone nearby
        return false;
    }

    protected override void OnFireReleased()
    {
        if (!cooking) return;
        float cooked = Time.time - cookStart;
        cooking = false;
        Throw(Mathf.Max(0.05f, fuseTime - cooked), 1f);
        RegisterShot(1);
    }

    /// <summary>CustomAction code: the grenade went off in the thrower's hand.</summary>
    public const byte ActionOvercook = 1;

    void Update()
    {
        // A replica waits to be told (its release may simply be arriving late)
        if (cooking && !isReplica && Time.time - cookStart >= fuseTime)
        {
            // Cooked too long: it goes off in your hand
            cooking = false;
            Throw(0.01f, 0f, true);
            RegisterShot(1);
            RaiseCustomAction(ActionOvercook);
        }
    }

    public override void ReplayCustomAction(byte code)
    {
        if (code != ActionOvercook) return;
        cooking = false;
        Throw(0.01f, 0f, true);
    }

    protected override void OnHolstered()
    {
        cooking = false;
    }

    /// <summary>
    /// Where an overcooked grenade goes off: in front of the thrower's chest (body-center height),
    /// so the blast throws them straight backward rather than slamming them down from eye level.
    /// </summary>
    public Vector3 OvercookPosition()
    {
        playerMotor m = OwnerMotor;
        CharacterController cc = m != null ? m.GetComponent<CharacterController>() : null;
        if (cc == null) return MuzzlePosition;

        Vector3 f = AimTransform.forward;
        f.y = 0f;
        f = f.sqrMagnitude < 0.01f ? m.transform.forward : f.normalized;
        return cc.bounds.center + f * (cc.radius + 0.3f);
    }

    private void Throw(float fuse, float speedScale, bool overcooked = false)
    {
        Transform aim = AimTransform;
        Vector3 dir = (aim.forward + aim.up * throwUpBias).normalized;
        Vector3 velocity = dir * (throwSpeed * speedScale);

        playerMotor m = OwnerMotor;
        if (speedScale > 0f && m != null) velocity += m.playerVelocity;

        GameObject go;
        if (grenadePrefab != null)
            go = Instantiate(grenadePrefab, MuzzlePosition, Quaternion.LookRotation(aim.forward, aim.up));
        else
            go = FxUtil.Primitive(PrimitiveType.Sphere, Vector3.one * 0.3f, new Color(0.45f, 0.6f, 0.2f));
        go.transform.position = overcooked ? OvercookPosition() : MuzzlePosition;

        Rigidbody rb = FxUtil.GetOrAdd<Rigidbody>(go);
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = velocity;

        DamageUtil.IgnoreCollisions(go, Owner);

        GasGrenadeProjectile p = FxUtil.GetOrAdd<GasGrenadeProjectile>(go);
        p.owner = Owner;
        p.detonateTime = Time.time + fuse;
        p.damage = damage;
        p.blastRadius = blastRadius;
        p.edgeDamageFraction = edgeDamageFraction;
        p.selfDamageMultiplier = overcooked ? overcookSelfDamageMultiplier : selfDamageMultiplier;
        p.knockback = knockback;
        p.overcooked = overcooked;
        p.cloudRadius = cloudRadius;
        p.cloudDuration = cloudDuration;
        p.cloudDps = cloudDamagePerSecond;
        p.cloudMaxHeight = cloudMaxHeight;
    }
}
