using UnityEngine;

public class GasGrenadeProjectile : MonoBehaviour
{
    /// <summary>Damage-log names of the blast (sounds tell the explosions apart by these).</summary>
    public const string BlastName = "Gas Grenade blast";
    public const string OvercookName = "Gas Grenade (overcooked)";

    [HideInInspector] public GameObject owner;
    [HideInInspector] public float detonateTime;
    [HideInInspector] public float damage = 100f;
    [HideInInspector] public float blastRadius = 1.5f;
    [HideInInspector] public float edgeDamageFraction = 0.3f;
    [HideInInspector] public float selfDamageMultiplier = 0.5f;
    [HideInInspector] public float knockback = 12f;
    [HideInInspector] public float cloudRadius = 0.3f;
    [HideInInspector] public float cloudDuration = 6f;
    [HideInInspector] public float cloudDps = 15f;
    [HideInInspector] public float cloudMaxHeight = GasCloud.DefaultMaxColumnHeight;

    [HideInInspector] public bool overcooked;

    [Tooltip("Tumbles through the air until the first bounce, then rolls with the ball. Looks only.")]
    public Transform model;
    public float tumble = 420f;

    private bool done;
    private float lastBounce = -1f;
    private bool landed;

    void Update()
    {
        if (!landed && model != null) model.Rotate(tumble * Time.deltaTime, 0f, 0f, Space.Self);
        if (!done && Time.time >= detonateTime) Detonate();
    }

    void OnCollisionEnter(Collision collision)
    {
        landed = true;
        // Direct hit on an enemy: blow up right now (full damage, the target is at the center)
        Health h = collision.collider.GetComponentInParent<Health>();
        if (h != null && DamageUtil.IsEnemy(owner, h)) { Detonate(); return; }

        // The canister clattering along the ground (a roll doesn't rattle on every contact)
        float speed = collision.relativeVelocity.magnitude;
        if (!done && speed > 1.5f && Time.time - lastBounce > 0.08f)
        {
            lastBounce = Time.time;
            Sfx.At(SfxId.GrenadeBounce, transform.position, Mathf.Clamp01(0.2f + speed / 14f));
        }
    }

    private void Detonate()
    {
        if (done) return;
        done = true;

        Vector3 p = transform.position;
        DamageUtil.Explode(p, blastRadius, damage, owner, edgeDamageFraction, selfDamageMultiplier,
            knockback, source: overcooked ? OvercookName : BlastName);
        GasSmoke.Pop(p, blastRadius);
        GasCloud cloud = GasCloud.Spawn(p, cloudRadius, cloudDuration, owner, cloudDps, 0f, 0f, 0f, "gas",
            true, cloudMaxHeight);
        cloud.sourceName = "Gas Cloud";
        Sfx.Attach(cloud.gameObject, SfxId.GasHiss, 1f, cloudDuration);   // the canister emptying

        Destroy(gameObject);
    }
}
