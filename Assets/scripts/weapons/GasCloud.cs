using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lingering cloud. Enemies take damage-over-time (clouds never stack on the same target);
/// allies and the owner get a timed speed bonus. Used by the gas grenade and the cigarette.
/// Shape is either a sphere, or a column: a vertical cylinder from just below the spawn point
/// straight up until it hits terrain (capped at maxColumnHeight under open sky).
/// </summary>
public class GasCloud : MonoBehaviour
{
    public float radius = 0.3f;
    public float duration = 6f;
    public float damagePerSecond = 0f;
    public float tickInterval = 0.25f;
    [Tooltip("Name shown in damage logs.")]
    public string sourceName = "Gas Cloud";

    [Header("Shape")]
    public bool column = false;
    [Tooltip("Column only: total height, measured once at spawn.")]
    public float columnHeight = 0f;

    [Header("Ally speed buff")]
    public float speedBonus = 0f;
    public float buffDuration = 10f;
    public float buffBhopGain = 0f;
    public string buffKey = "cloud";

    /// <summary>A column starts this far below the spawn point so a grenade resting on the floor covers feet.</summary>
    public const float ColumnBaseDrop = 0.3f;
    /// <summary>Default column height under open sky (nothing above to stop it).</summary>
    public const float DefaultMaxColumnHeight = 30f;

    private GameObject owner;
    private float endTime;
    private float nextTick;
    private Vector3 columnBase;

    // Shared across all clouds so overlapping clouds don't double-damage
    private static readonly Dictionary<Health, float> lastGasDamage = new Dictionary<Health, float>();

    public static GasCloud Spawn(Vector3 position, float radius, float duration, GameObject owner,
        float dps, float speedBonus, float buffDuration, float bhopGain, string buffKey,
        bool column = false, float maxColumnHeight = DefaultMaxColumnHeight)
    {
        // The hitbox itself is invisible: the smoke inside it shows where it is
        GameObject go = new GameObject(column ? "GasColumn" : "GasCloud");
        Vector3 basePoint = position - Vector3.up * ColumnBaseDrop;
        float height = 0f;

        if (column)
        {
            height = MeasureColumnHeight(position, maxColumnHeight);
            go.transform.position = basePoint + Vector3.up * (height * 0.5f);
            GasSmoke.Spawn(basePoint, radius, height, duration);
        }
        else
        {
            go.transform.position = position;
            GasSmoke.SpawnBall(position, radius, duration);
        }

        GasCloud c = go.AddComponent<GasCloud>();
        c.radius = radius;
        c.duration = duration;
        c.owner = owner;
        c.damagePerSecond = dps;
        c.speedBonus = speedBonus;
        c.buffDuration = buffDuration;
        c.buffBhopGain = bhopGain;
        c.buffKey = buffKey;
        c.column = column;
        c.columnHeight = height;
        c.columnBase = basePoint;
        c.endTime = Time.time + duration;
        c.nextTick = Time.time;
        return c;
    }

    /// <summary>
    /// Height of a column spawned at 'from': distance straight up to the first terrain surface
    /// (anything that is not a player/dummy, a trigger, or a moving physics object), plus the base drop.
    /// </summary>
    public static float MeasureColumnHeight(Vector3 from, float maxHeight)
    {
        float best = maxHeight;
        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.up, maxHeight, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col.GetComponentInParent<Health>() != null) continue;              // players, dummies
            Rigidbody rb = col.attachedRigidbody;
            if (rb != null && !rb.isKinematic) continue;                          // projectiles, props
            if (hits[i].distance < best) best = hits[i].distance;
        }
        return best + ColumnBaseDrop;
    }

    /// <summary>True if any part of the bounds is inside the vertical cylinder (base point, radius, height).</summary>
    public static bool BoundsInColumn(Bounds b, Vector3 basePoint, float radius, float height)
    {
        float top = basePoint.y + height;
        if (b.max.y < basePoint.y || b.min.y > top) return false;

        // Closest point of the bounds to the column's axis, in the horizontal plane
        float cx = Mathf.Clamp(basePoint.x, b.min.x, b.max.x);
        float cz = Mathf.Clamp(basePoint.z, b.min.z, b.max.z);
        float dx = cx - basePoint.x;
        float dz = cz - basePoint.z;
        return dx * dx + dz * dz <= radius * radius;
    }

    void Update()
    {
        if (Time.time >= endTime)
        {
            Destroy(gameObject);
            return;
        }
        if (Time.time < nextTick) return;
        nextTick = Time.time + tickInterval;
        Tick();
    }

    private Collider[] Gather()
    {
        if (!column)
            return Physics.OverlapSphere(transform.position, radius, ~0, QueryTriggerInteraction.Ignore);

        Vector3 center = columnBase + Vector3.up * (columnHeight * 0.5f);
        Vector3 half = new Vector3(radius, columnHeight * 0.5f, radius);
        return Physics.OverlapBox(center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
    }

    private void Tick()
    {
        Collider[] cols = Gather();
        HashSet<Health> seen = new HashSet<Health>();

        for (int i = 0; i < cols.Length; i++)
        {
            // The box overlap is the column's bounding box: trim its corners to the real cylinder
            if (column && !BoundsInColumn(cols[i].bounds, columnBase, radius, columnHeight)) continue;

            Health h = cols[i].GetComponentInParent<Health>();
            if (h == null || !seen.Add(h)) continue;

            if (DamageUtil.IsEnemy(owner, h))
            {
                if (damagePerSecond > 0f && !RecentlyGassed(h))
                    h.TakeDamage(new DamageInfo(damagePerSecond * tickInterval, owner, DamageType.Gas, transform.position, sourceName));
            }
            else if (speedBonus > 0f)
            {
                // Owner or teammate
                playerMotor m = h.GetComponent<playerMotor>();
                if (m != null) m.ApplySpeedBonus(buffKey, speedBonus, buffDuration, buffBhopGain);
            }
        }
    }

    private bool RecentlyGassed(Health h)
    {
        float last;
        if (lastGasDamage.TryGetValue(h, out last) && Time.time - last < tickInterval * 0.9f)
            return true;

        if (lastGasDamage.Count > 64) PruneOld();
        lastGasDamage[h] = Time.time;
        return false;
    }

    private static void PruneOld()
    {
        List<Health> old = new List<Health>();
        foreach (KeyValuePair<Health, float> kv in lastGasDamage)
            if (kv.Key == null || Time.time - kv.Value > 5f) old.Add(kv.Key);
        for (int i = 0; i < old.Count; i++) lastGasDamage.Remove(old[i]);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.55f, 0.8f, 0.2f, 0.8f);
        if (!column) { Gizmos.DrawWireSphere(transform.position, radius); return; }
        Vector3 c = columnBase + Vector3.up * (columnHeight * 0.5f);
        Gizmos.DrawWireCube(c, new Vector3(radius * 2f, columnHeight, radius * 2f));
    }
}
