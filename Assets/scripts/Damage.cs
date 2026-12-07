using System.Collections.Generic;
using UnityEngine;

public enum DamageType { Generic, Bullet, Melee, Explosion, Gas, Impact, Projectile }

/// <summary>Everything Health needs to know about a hit, including who dealt it.</summary>
public struct DamageInfo
{
    public float amount;
    public GameObject attacker;
    public DamageType type;
    public Vector3 point;
    /// <summary>What dealt it, for logs/UI (weapon name, "Gas Cloud", "Fall"...). May be null.</summary>
    public string source;

    public DamageInfo(float amount, GameObject attacker, DamageType type, Vector3 point = default(Vector3),
        string source = null)
    {
        this.amount = amount;
        this.attacker = attacker;
        this.type = type;
        this.point = point;
        this.source = source;
    }
}

public static class DamageUtil
{
    // ------------------------------------------------------------------
    // The one distance falloff function (doc: up to +25% close, up to -50% far,
    // base damage at ~12 ft, parabolic so 9-15 ft is nearly base).
    // distance is in Unity units (meters).
    // ------------------------------------------------------------------
    public static float RangeMultiplier(float distance,
        float baseFt = GameConstants.FalloffBaseFt, float farMaxFt = GameConstants.FalloffFarMaxFt)
    {
        float baseD = GameConstants.Ft(baseFt);
        float farD = GameConstants.Ft(farMaxFt);
        if (distance <= baseD)
        {
            float t = Mathf.Clamp01((baseD - distance) / Mathf.Max(baseD, 0.01f));
            return 1f + GameConstants.RampUpMax * t * t;
        }
        else
        {
            float t = Mathf.Clamp01((distance - baseD) / Mathf.Max(farD - baseD, 0.01f));
            return 1f - GameConstants.FalloffMax * t * t;
        }
    }

    public static Health GetHealth(GameObject go)
    {
        return go != null ? go.GetComponentInParent<Health>() : null;
    }

    /// <summary>True if victim is a valid target for attacker (not self, not on the attacker's team).</summary>
    public static bool IsEnemy(GameObject attacker, Health victim)
    {
        if (victim == null) return false;
        if (attacker == null) return true;
        if (attacker.GetComponentInParent<Health>() == victim) return false;
        return !TeamMember.AreAllies(attacker, victim.gameObject);
    }

    /// <summary>Raycast that skips the shooter's own colliders and triggers. Returns the nearest valid hit.</summary>
    public static bool Raycast(Ray ray, float maxDistance, LayerMask mask, GameObject owner, out RaycastHit best)
    {
        best = default(RaycastHit);
        bool found = false;
        float bestDist = float.MaxValue;
        RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance, mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit h = hits[i];
            if (owner != null && h.collider.transform.IsChildOf(owner.transform)) continue;
            if (h.distance < bestDist)
            {
                bestDist = h.distance;
                best = h;
                found = true;
            }
        }
        return found;
    }

    /// <summary>Random direction inside a cone of halfAngle degrees around forward.</summary>
    public static Vector3 ApplySpread(Vector3 forward, float halfAngleDegrees)
    {
        Vector2 r = Random.insideUnitCircle * Mathf.Tan(halfAngleDegrees * Mathf.Deg2Rad);
        Quaternion rot = Quaternion.LookRotation(forward);
        return (rot * new Vector3(r.x, r.y, 1f)).normalized;
    }

    public static void IgnoreCollisions(GameObject projectile, GameObject owner)
    {
        if (projectile == null || owner == null) return;
        Collider[] pc = projectile.GetComponentsInChildren<Collider>();
        Collider[] oc = owner.GetComponentsInChildren<Collider>();
        for (int i = 0; i < pc.Length; i++)
            for (int j = 0; j < oc.Length; j++)
                if (pc[i] != null && oc[j] != null)
                    Physics.IgnoreCollision(pc[i], oc[j], true);
    }

    /// <summary>(center, radius, attacker, source name) for every explosion, on every machine that shows it.</summary>
    public static event System.Action<Vector3, float, GameObject, string> Exploded;

    /// <summary>Minimum upward component (of a unit direction) for explosion knockback on grounded targets.</summary>
    public const float GroundedKnockbackLift = 0.35f;

    private struct ExplosionTarget
    {
        public Health health;
        public float distance;
        public Vector3 closest;
        public Vector3 center;
    }

    /// <summary>
    /// Radial damage + knockback. Damage goes from baseDamage at the center to
    /// baseDamage * edgeFraction at the edge. Distance is measured to the target's
    /// nearest collider bounds (not its pivot). Knockback applies to everyone
    /// (allies and self included); damage skips allies.
    /// </summary>
    public static void Explode(Vector3 center, float radius, float baseDamage, GameObject attacker,
        float edgeFraction = 0.5f, float selfMultiplier = 0.5f, float maxKnockback = 0f,
        bool useRangeFalloff = false, Vector3 rangeOrigin = default(Vector3),
        DamageType type = DamageType.Explosion, string source = null)
    {
        // Every machine runs its copy of each blast, so sound and shake listen here
        if (Exploded != null) Exploded(center, radius, attacker, source);

        Collider[] cols = Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore);
        Dictionary<Health, ExplosionTarget> targets = new Dictionary<Health, ExplosionTarget>();

        for (int i = 0; i < cols.Length; i++)
        {
            Collider col = cols[i];
            Health h = col.GetComponentInParent<Health>();
            if (h == null) continue;

            Vector3 closest = col.bounds.ClosestPoint(center);
            float d = Vector3.Distance(center, closest);

            ExplosionTarget existing;
            if (!targets.TryGetValue(h, out existing) || d < existing.distance)
            {
                ExplosionTarget t = new ExplosionTarget();
                t.health = h;
                t.distance = d;
                t.closest = closest;
                t.center = col.bounds.center;
                targets[h] = t;
            }
        }

        Health attackerHealth = attacker != null ? attacker.GetComponentInParent<Health>() : null;

        foreach (KeyValuePair<Health, ExplosionTarget> kv in targets)
        {
            ExplosionTarget t = kv.Value;
            Health h = t.health;
            float frac = radius > 0.0001f ? Mathf.Clamp01(t.distance / radius) : 0f;
            bool self = (attackerHealth != null && h == attackerHealth);

            if (maxKnockback > 0f)
            {
                playerMotor m = h.GetComponent<playerMotor>();
                if (m != null)
                {
                    // Push from the blast toward the body's center (the CharacterController), not toward
                    // whichever child collider happened to be closest (e.g. a held weapon model).
                    CharacterController cc = m.GetComponent<CharacterController>();
                    Vector3 body = cc != null ? cc.bounds.center : t.center;
                    Vector3 dir = body - center;
                    float mag = dir.magnitude;
                    dir = mag < 0.1f ? Vector3.up : dir / mag;

                    // A grounded target always gets some lift: purely sideways or downward pushes
                    // would be cancelled by ground movement on the next tick.
                    if (m.IsGrounded && dir.y < GroundedKnockbackLift)
                    {
                        dir.y = GroundedKnockbackLift;
                        dir.Normalize();
                    }
                    m.ApplyKnockback(dir * (maxKnockback * (1f - frac)));
                }
            }

            if (self || IsEnemy(attacker, h))
            {
                float dmg = baseDamage * Mathf.Lerp(1f, edgeFraction, frac);
                if (self) dmg *= selfMultiplier;
                else if (useRangeFalloff) dmg *= RangeMultiplier(Vector3.Distance(rangeOrigin, t.center));
                if (dmg > 0f) h.TakeDamage(new DamageInfo(dmg, attacker, type, t.closest, source));
            }
        }
    }
}
