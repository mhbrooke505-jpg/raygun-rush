using UnityEngine;

public class CigaretteProjectile : MonoBehaviour
{
    /// <summary>Damage-log name of the blast (sounds tell the explosions apart by it).</summary>
    public const string BlastName = "Cigarette";

    [HideInInspector] public GameObject owner;
    [HideInInspector] public CigaretteWeapon source;
    [HideInInspector] public float damage = 45f;
    [HideInInspector] public float explosionRadius = 1.2f;
    [HideInInspector] public float cloudRadius = 1.2f;
    [HideInInspector] public float cloudDuration = 8f;
    [HideInInspector] public float speedBonus = 0.15f;
    [HideInInspector] public float buffDuration = 10f;
    [HideInInspector] public float buffBhopGain = 0.05f;

    [Tooltip("The wisp of smoke it trails.")]
    public ParticleSystem wisp;

    private bool done;

    void OnCollisionEnter(Collision collision)
    {
        if (done) return;
        done = true;

        Health h = collision.collider.GetComponentInParent<Health>();
        bool hitEnemy = h != null && DamageUtil.IsEnemy(owner, h);

        ContactPoint contact = collision.GetContact(0);
        Vector3 center = contact.point + contact.normal * 0.1f;

        // selfMultiplier 0: your own cigarette never hurts you
        DamageUtil.Explode(center, explosionRadius, damage, owner, 0.5f, 0f, source: BlastName);

        GasSmoke.Pop(center, explosionRadius, GasSmoke.CigarettePopPath);
        GasCloud.Spawn(center, cloudRadius, cloudDuration, owner, 0f, speedBonus, buffDuration, buffBhopGain, "cigarette");

        if (hitEnemy && source != null) source.NotifyHitEnemy();

        FxUtil.Release(wisp);
        Destroy(gameObject);
    }
}
