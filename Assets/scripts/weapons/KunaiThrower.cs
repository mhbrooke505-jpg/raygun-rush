using UnityEngine;

/// <summary>
/// Master's secondary. Holds 2 kunai, each with its own 15 s recharge. Thrown on a steep arc.
/// A hit does 30 dmg and sticks a lifesteal zone to the target; a miss leaves the zone where it lands.
/// </summary>
public class KunaiThrower : Weapon
{
    [Header("Kunai")]
    public GameObject kunaiPrefab;
    public int maxKunai = 2;
    public float cooldown = 15f;
    public float throwSpeed = 20f;
    [Tooltip("Upward lean added to the throw direction (steep arc).")]
    public float throwUpBias = 0.25f;
    [Tooltip("Downward acceleration of the kunai; higher = steeper arc.")]
    public float projectileGravity = 25f;

    [Header("Lifesteal zone (doc: 1.5 ft, 20%, 10 s)")]
    public float zoneRadius = GameConstants.FT * 1.5f;
    public float zoneDuration = 10f;
    [Range(0f, 1f)] public float lifestealFraction = 0.2f;

    [Tooltip("From pressing fire to letting go: as long as the arm takes to swing (s).")]
    public float releaseDelay = 0.23f;

    private float[] readyTime;
    private float letGo = -1f;          // when the one being thrown leaves the hand (negative: none is)

    private void Reset()
    {
        weaponName = "Kunai";
        damage = 30f;
        fireRate = 2.5f;
    }

    private void EnsureArray()
    {
        if (readyTime == null || readyTime.Length != maxKunai)
            readyTime = new float[Mathf.Max(1, maxKunai)];
    }

    public int Available
    {
        get
        {
            EnsureArray();
            int n = 0;
            for (int i = 0; i < readyTime.Length; i++)
                if (Time.time >= readyTime[i]) n++;
            return n;
        }
    }

    public override string AmmoLabel { get { return Available + "/" + maxKunai; } }

    public override bool GetAmmoDisplay(out int current, out int max, out string status)
    {
        EnsureArray();
        current = Available;
        max = maxKunai;
        status = "";
        if (current < max)
        {
            float soonest = float.MaxValue;
            for (int i = 0; i < readyTime.Length; i++)
                if (readyTime[i] > Time.time) soonest = Mathf.Min(soonest, readyTime[i] - Time.time);
            if (soonest < float.MaxValue) status = "NEXT " + Mathf.CeilToInt(soonest) + "s";
        }
        return true;
    }

    protected override bool OnFire()
    {
        EnsureArray();
        for (int i = 0; i < readyTime.Length; i++)
        {
            if (Time.time >= readyTime[i])
            {
                letGo = Time.time + releaseDelay;
                readyTime[i] = Time.time + cooldown;
                return true;
            }
        }
        return false;
    }

    void Update()
    {
        if (letGo >= 0f && Time.time >= letGo) LetGo();
    }

    /// <summary>Switching away in the middle of a throw lets go at once: that kunai is spent.</summary>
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
        Vector3 dir = (aim.forward + aim.up * throwUpBias).normalized;

        GameObject go;
        if (kunaiPrefab != null)
            go = Instantiate(kunaiPrefab, MuzzlePosition, Quaternion.LookRotation(dir));
        else
        {
            go = FxUtil.Primitive(PrimitiveType.Cube, new Vector3(0.06f, 0.06f, 0.45f), new Color(0.75f, 0.78f, 0.85f));
            go.transform.position = MuzzlePosition;
            go.transform.rotation = Quaternion.LookRotation(dir);
        }

        Rigidbody rb = FxUtil.GetOrAdd<Rigidbody>(go);
        rb.useGravity = false; // custom gravity for the steep arc
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = dir * throwSpeed;

        DamageUtil.IgnoreCollisions(go, Owner);

        KunaiProjectile p = FxUtil.GetOrAdd<KunaiProjectile>(go);
        p.owner = Owner;
        p.damage = damage;
        p.gravity = projectileGravity;
        p.zoneRadius = zoneRadius;
        p.zoneDuration = zoneDuration;
        p.lifestealFraction = lifestealFraction;
        Destroy(go, 30f);
    }
}
