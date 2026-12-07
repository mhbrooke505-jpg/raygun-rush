using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generic hitscan weapon. 'damage' is per pellet. Range falloff is applied per pellet,
/// pellets on the same target are summed into one hit. Shotgun and Ray Burster build on this.
/// </summary>
public class HitScan : Weapon
{
    [Header("Hitscan")]
    public LayerMask hitLayers = -1;
    public float maxRange = 300f;
    public int pellets = 1;
    [Tooltip("Half-angle of the spread cone in degrees.")]
    public float spreadAngle = 0f;
    public bool showTracer = true;
    public Color tracerColor = new Color(1f, 0.9f, 0.3f);

    /// <summary>Where one pellet or ray of a volley ended up (target is null for walls and ground).</summary>
    public struct ShotImpact
    {
        public Vector3 point, normal;
        public Health target;
    }

    /// <summary>
    /// Every volley (one shotgun blast, one ray of a burst) with the surfaces it hit, on every machine that
    /// shows it. The firing sound of each ray and the impact sounds listen to this.
    /// </summary>
    public static event System.Action<HitScan, List<ShotImpact>> AnyVolley;
    static readonly List<ShotImpact> impacts = new List<ShotImpact>();

    protected override bool OnFire()
    {
        Shoot(AimTransform);
        return true;
    }

    /// <summary>Legacy entry point from the old HitScan.</summary>
    public void spawnBullet(Transform trans)
    {
        Shoot(trans);
    }

    protected void Shoot(Transform aim)
    {
        Vector3 origin = aim.position;
        Vector3 muzzle = MuzzlePosition;

        Dictionary<Health, float> damagePerTarget = new Dictionary<Health, float>();
        Dictionary<Health, Vector3> pointPerTarget = new Dictionary<Health, Vector3>();

        impacts.Clear();
        int count = Mathf.Max(1, pellets);
        for (int i = 0; i < count; i++)
        {
            Vector3 dir = spreadAngle > 0f ? DamageUtil.ApplySpread(aim.forward, spreadAngle) : aim.forward;
            Vector3 end = origin + dir * maxRange;

            RaycastHit hit;
            if (DamageUtil.Raycast(new Ray(origin, dir), maxRange, hitLayers, Owner, out hit))
            {
                end = hit.point;
                Health h = hit.collider.GetComponentInParent<Health>();
                impacts.Add(new ShotImpact { point = hit.point, normal = hit.normal, target = h });
                if (h != null && DamageUtil.IsEnemy(Owner, h))
                {
                    float d = damage * DamageUtil.RangeMultiplier(hit.distance);
                    float current;
                    damagePerTarget.TryGetValue(h, out current);
                    damagePerTarget[h] = current + d;
                    pointPerTarget[h] = hit.point;
                }
            }

            if (showTracer) FxUtil.Tracer(muzzle, end, tracerColor);
        }
        if (AnyVolley != null) AnyVolley(this, impacts);

        foreach (KeyValuePair<Health, float> kv in damagePerTarget)
            kv.Key.TakeDamage(new DamageInfo(kv.Value, Owner, DamageType.Bullet, pointPerTarget[kv.Key], weaponName));
    }
}