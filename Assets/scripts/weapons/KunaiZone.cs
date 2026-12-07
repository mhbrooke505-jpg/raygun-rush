using UnityEngine;

/// <summary>
/// Lifesteal zone. While it exists, whenever the owner damages an enemy standing inside it,
/// the owner heals for a fraction of the damage dealt.
/// </summary>
public class KunaiZone : MonoBehaviour
{
    private GameObject owner;
    private Health ownerHealth;
    private Health followedHealth;
    private float radius;
    private float fraction;
    private float endTime;

    public static KunaiZone Spawn(Vector3 position, Transform follow, float radius, float duration,
        GameObject owner, float lifestealFraction)
    {
        // Invisible: the kunai stuck in the middle of it shows where it is
        GameObject go = new GameObject("KunaiZone");
        go.transform.position = position;
        if (follow != null) go.transform.SetParent(follow, true);

        KunaiZone z = go.AddComponent<KunaiZone>();
        z.owner = owner;
        z.ownerHealth = owner != null ? owner.GetComponentInParent<Health>() : null;
        z.followedHealth = follow != null ? follow.GetComponentInParent<Health>() : null;
        z.radius = radius;
        z.fraction = lifestealFraction;
        z.endTime = Time.time + duration;
        return z;
    }

    void OnEnable()
    {
        Health.AnyDamaged += OnAnyDamaged;
        Health.AnyDied += OnAnyDied;
    }

    void OnDisable()
    {
        Health.AnyDamaged -= OnAnyDamaged;
        Health.AnyDied -= OnAnyDied;
    }

    void Update()
    {
        if (Time.time >= endTime) Destroy(gameObject);
    }

    private void OnAnyDied(Health victim, DamageInfo info)
    {
        // The zone stuck to a player disappears when that player dies
        if (followedHealth != null && victim == followedHealth) Destroy(gameObject);
    }

    private void OnAnyDamaged(Health victim, DamageInfo info, float applied)
    {
        if (applied <= 0f || ownerHealth == null) return;
        if (info.attacker != owner) return;
        if (victim == ownerHealth) return;
        if (!DamageUtil.IsEnemy(owner, victim)) return;
        if (!Contains(victim)) return;

        ownerHealth.Heal(applied * fraction);
    }

    private bool Contains(Health victim)
    {
        Collider[] cols = Physics.OverlapSphere(transform.position, radius, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cols.Length; i++)
            if (cols[i].GetComponentInParent<Health>() == victim) return true;
        return false;
    }
}
