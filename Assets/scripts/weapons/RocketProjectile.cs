using UnityEngine;

/// <summary>
/// The launcher pops it out of the tube; it hops along for a moment, then its motor lights and it speeds up until
/// it hits something. The hop ends exactly on the line it was fired along, so it still goes where you aimed.
/// </summary>
public class RocketProjectile : MonoBehaviour
{
    [Header("Flight")]
    [Tooltip("Seconds from leaving the tube to the motor lighting (the launch sound's motor catches at about this time).")]
    public float ignitionDelay = 0.3f;
    [Tooltip("Speed gained per second once the motor burns (m/s). There is no top speed.")]
    public float acceleration = 40f;
    [Tooltip("How hard it arcs during the hop out of the tube (m/s2). 0: it slides straight out.")]
    public float hopGravity = 9.81f;

    [Header("Motor (made by FxBuilder)")]
    [Tooltip("Flame, light and exhaust: switched on when the motor lights.")]
    public GameObject motor;
    public Transform flame;
    public ParticleSystem exhaust;
    [Header("Explosion Settings")]
    [Tooltip("Doc: 4 ft = about 1.22 units.")]
    public float explosionRadius = 5f;
    public float maxKnockbackForce = 15f;
    [Tooltip("Made for a 1 m blast: it is scaled to the explosion radius, and removes itself.")]
    public GameObject explosionEffect;
    public float Damage;
    [Tooltip("Name shown in damage logs. The launcher overwrites this with its weapon name.")]
    public string sourceName = "Rocket";

    [Tooltip("Fraction of damage left at the very edge of the blast (1 at the center).")]
    [Range(0f, 1f)] public float edgeDamageFraction = 0.5f;
    [Tooltip("Also apply the shooter-to-target range falloff curve.")]
    public bool applyRangeFalloff = true;
    public float lifetime = 10f;

    [Header("Self Damage")]
    public float selfDamageMultiplier = 0.5f; // Half damage to shooter

    private bool hasExploded = false;   // guard to prevent multiple explosions
    private GameObject shooter;         // Who fired this rocket
    private Vector3 origin;
    private bool originSet;
    private Rigidbody body;
    private Collider shape;
    private Vector3 heading;
    private float speed, age;
    private bool launched;

    public bool Ignited { get; private set; }
    void Start()
    {
        if (!originSet) origin = transform.position;
        Destroy(gameObject, lifetime);
    }

    /// <summary>Sends it off: straight along direction, popping out of the tube at this speed.</summary>
    public void Launch(Vector3 direction, float popSpeed)
    {
        body = GetComponent<Rigidbody>();
        shape = GetComponent<Collider>();
        heading = direction.normalized;
        speed = popSpeed;
        age = 0f;
        launched = body != null;
    }

    void FixedUpdate()
    {
        if (!launched || hasExploded) return;
        Step(Time.fixedDeltaTime);
        RaycastHit hit;
        if (HitsWithin(Time.fixedDeltaTime, out hit)) Explode(hit.point, hit.normal);
    }

    void Update()
    {
        if (Ignited && flame != null) flame.localScale = new Vector3(1f, Random.Range(0.8f, 1.25f), 1f);
    }

    /// <summary>Sets the velocity for the next dt seconds.</summary>
    public void Step(float dt)
    {
        if (!Ignited && age >= ignitionDelay - 0.001f) Ignite();
        Vector3 v;
        if (Ignited)
        {
            speed += acceleration * dt;
            v = heading * speed;
        }
        else v = heading * speed + Vector3.up * (hopGravity * (ignitionDelay * 0.5f - age - dt * 0.5f));  // up, then down as much
        age += dt;
        body.linearVelocity = v;

        // The nose (+Y) follows the hop
        Quaternion along = Quaternion.FromToRotation(body.rotation * Vector3.up, v) * body.rotation;
        body.MoveRotation(Quaternion.RotateTowards(body.rotation, along, 240f * dt));
    }

    void Ignite()
    {
        Ignited = true;
        if (motor != null) motor.SetActive(true);
        if (Application.isPlaying) Sfx.Attach(gameObject, SfxId.RocketMotor);   // the motor burning as it flies
    }

    /// <summary>
    /// What it runs into in the next dt seconds. It gets fast enough to be in front of a player on one physics step
    /// and behind them on the next, so collisions alone would miss.
    /// </summary>
    public bool HitsWithin(float dt, out RaycastHit best)
    {
        best = default(RaycastHit);
        Vector3 v = body.linearVelocity;
        float nearest = float.MaxValue;
        foreach (RaycastHit h in body.SweepTestAll(v.normalized, v.magnitude * dt, QueryTriggerInteraction.Ignore))
        {
            if (shooter != null && h.collider.transform.IsChildOf(shooter.transform)) continue;
            if (Physics.GetIgnoreLayerCollision(gameObject.layer, h.collider.gameObject.layer)) continue;
            if (shape != null && Physics.GetIgnoreCollision(shape, h.collider)) continue;
            if (h.distance >= nearest) continue;
            nearest = h.distance;
            best = h;
        }
        return nearest < float.MaxValue;
    }
    public void SetShooter(GameObject shooterObject)
    {
        shooter = shooterObject;
        // Never collide with the person who fired it (splash still hurts them)
        DamageUtil.IgnoreCollisions(gameObject, shooter);
    }

    public void SetDamage(float damage)
    {
        Damage = damage;
    }

    public void SetOrigin(Vector3 launchPoint)
    {
        origin = launchPoint;
        originSet = true;
    }

    void OnCollisionEnter(Collision collision)
    {
        ContactPoint contact = collision.GetContact(0);
        Explode(contact.point, contact.normal);
    }

    void Explode(Vector3 point, Vector3 normal)
    {
        if (hasExploded) return;
        hasExploded = true;
        Vector3 center = point + normal * 0.1f;
        if (explosionEffect != null)
            Instantiate(explosionEffect, center, Quaternion.identity).transform.localScale = Vector3.one * explosionRadius;

        DamageUtil.Explode(center, explosionRadius, Damage, shooter,
            edgeDamageFraction, selfDamageMultiplier, maxKnockbackForce,
            applyRangeFalloff, origin, DamageType.Explosion, sourceName);

        if (Ignited) FxUtil.Release(exhaust);   // the smoke it left hangs in the air
        Destroy(gameObject);
    }
}
