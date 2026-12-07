using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hurtbox melee. Damage scales with the attacker's momentum (mass * speed) unless disabled.
/// Palm strikes, oboe, flapper fan, cane etc. are all just this with different numbers.
/// </summary>
public class BasicMelee : Weapon
{
    [Header("Melee")]
    public float knockbackForce = 10f;
    [Tooltip("Delay between pressing fire and the hit landing.")]
    public float windup = 0.1f;
    [Tooltip("Damage = base damage at a standstill, rising to fatal at fatal momentum.")]
    public bool scaleDamageWithMomentum = true;

    [Header("Hurtbox Settings")]
    public Vector3 hurtboxSize = new Vector3(1.5f, 1.5f, 2f); // Width, Height, Depth
    public float hurtboxDistance = 1f;                         // How far in front of player
    public LayerMask hitLayers = -1;                           // What layers can be hit

    [Header("Effects")]
    public GameObject hitEffect;
    public AudioClip swingSound;
    public AudioClip hitSound;

    [Tooltip("Legacy field. Optional - the owner is auto-detected.")]
    public GameObject player;

    private AudioSource audioSource;
    private bool swingPending;
    private float swingTime;

    protected override GameObject FindOwner()
    {
        return player != null ? player : base.FindOwner();
    }

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
    }

    protected override bool OnFire()
    {
        if (swingPending) return false;
        swingPending = true;
        swingTime = Time.time + windup;

        if (swingSound != null && audioSource != null)
            audioSource.PlayOneShot(swingSound);
        return true;
    }

    void Update()
    {
        if (swingPending && Time.time >= swingTime)
        {
            swingPending = false;
            PerformHurtboxCheck();
        }
    }

    protected override void OnHolstered()
    {
        swingPending = false;
    }

    private void PerformHurtboxCheck()
    {
        Transform aim = AimTransform;
        Vector3 origin = (firePoint != null ? firePoint.position : aim.position);
        Vector3 hurtboxCenter = origin + aim.forward * hurtboxDistance;

        Collider[] hits = Physics.OverlapBox(hurtboxCenter, hurtboxSize / 2f, aim.rotation, hitLayers, QueryTriggerInteraction.Ignore);

        HashSet<Health> alreadyHit = new HashSet<Health>();
        for (int i = 0; i < hits.Length; i++)
        {
            Health h = hits[i].GetComponentInParent<Health>();
            if (h == null || !alreadyHit.Add(h)) continue;  // one hit per target per swing
            if (!DamageUtil.IsEnemy(Owner, h)) continue;     // skips self and teammates
            ProcessHit(h, hits[i], origin);
        }
    }

    /// <summary>The swing, when no Swing Sound clip is set (the Flapper's fan snaps open).</summary>
    public virtual SfxId SwingSfx { get { return IsFan ? SfxId.FanSnap : SfxId.Swing; } }

    /// <summary>The hit landing, when no Hit Sound clip is set.</summary>
    public virtual SfxId HitSfx { get { return IsFan ? SfxId.Slap : SfxId.Punch; } }

    bool IsFan { get { return !string.IsNullOrEmpty(weaponName) && weaponName.IndexOf("Fan", System.StringComparison.OrdinalIgnoreCase) >= 0; } }

    protected float ComputeDamage()
    {
        playerMotor motor = OwnerMotor;
        if (scaleDamageWithMomentum && motor != null)
            return MomentumUtil.MeleeDamage(damage, motor.mass, motor.CurrentSpeed);
        return damage;
    }

    private void ProcessHit(Health health, Collider col, Vector3 origin)
    {
        float dmg = ComputeDamage();
        Vector3 hitPoint = col.bounds.ClosestPoint(origin);
        playerMotor ownerMotor = OwnerMotor;
        string src = ownerMotor != null && scaleDamageWithMomentum
            ? weaponName + " at " + ownerMotor.CurrentSpeed.ToString("F1") + " m/s"
            : weaponName;
        health.TakeDamage(new DamageInfo(dmg, Owner, DamageType.Melee, hitPoint, src));

        if (hitSound != null && audioSource != null)
            audioSource.PlayOneShot(hitSound);
        else
            Sfx.At(HitSfx, hitPoint, Mathf.Clamp01(0.55f + dmg / 120f));

        // Knockback (away from attacker, with a little lift)
        playerMotor motor = health.GetComponent<playerMotor>();
        if (motor != null && knockbackForce > 0f)
        {
            Vector3 knockbackDir = (health.transform.position - origin).normalized;
            knockbackDir.y += 0.3f;
            knockbackDir.Normalize();
            motor.ApplyKnockback(knockbackDir * knockbackForce);
        }

        if (hitEffect != null)
        {
            GameObject effect = Instantiate(hitEffect, hitPoint, Quaternion.identity);
            Destroy(effect, 2f);
        }
    }

    // Visual feedback for hurtbox in editor
    private void OnDrawGizmosSelected()
    {
        Transform aim = playerCamera != null ? playerCamera.transform : (Camera.main != null ? Camera.main.transform : null);
        if (aim == null) return;
        Vector3 origin = firePoint != null ? firePoint.position : aim.position;
        Vector3 hurtboxCenter = origin + aim.forward * hurtboxDistance;

        Gizmos.color = Color.red;
        Gizmos.matrix = Matrix4x4.TRS(hurtboxCenter, aim.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, hurtboxSize);
    }
}
