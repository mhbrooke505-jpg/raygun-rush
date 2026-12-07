using UnityEngine;

/// <summary>
/// Ranger's secondary (placeholder design): a ray pistol that fires a 3-ray burst per trigger pull.
/// One clip charge = one burst. 22 dmg per ray, hitscan, range falloff applies.
/// </summary>
public class RayBurster : HitScan
{
    [Header("Burst")]
    public int burstCount = 3;
    public float burstInterval = 0.07f;

    private int remaining;
    private float nextRayTime;

    private void Reset()
    {
        weaponName = "Ray Burster";
        damage = 22f;
        fireRate = 1.6f;
        clipSize = 6;
        reloadTime = 2f;
        maxRange = 120f;
        tracerColor = new Color(0.4f, 1f, 0.6f);
    }

    protected override bool OnFire()
    {
        if (remaining > 0) return false;
        Shoot(AimTransform);
        remaining = Mathf.Max(0, burstCount - 1);
        nextRayTime = Time.time + burstInterval;
        return true;
    }

    void Update()
    {
        if (remaining > 0 && Time.time >= nextRayTime)
        {
            Shoot(AimTransform);
            remaining--;
            nextRayTime += burstInterval;
        }
    }

    protected override void OnHolstered()
    {
        remaining = 0;
    }
}
