using UnityEngine;

public class KunaiProjectile : MonoBehaviour
{
    [HideInInspector] public GameObject owner;
    [HideInInspector] public float damage = 30f;
    [HideInInspector] public float gravity = 25f;
    [HideInInspector] public float zoneRadius = 0.46f;
    [HideInInspector] public float zoneDuration = 10f;
    [HideInInspector] public float lifestealFraction = 0.2f;

    private Rigidbody rb;
    private bool stuck;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        if (stuck || rb == null) return;
        rb.AddForce(Vector3.down * gravity, ForceMode.Acceleration);
        if (rb.linearVelocity.sqrMagnitude > 0.5f)
            transform.rotation = Quaternion.LookRotation(rb.linearVelocity.normalized);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (stuck) return;
        stuck = true;

        ContactPoint contact = collision.GetContact(0);
        Vector3 point = contact.point;

        Health h = collision.collider.GetComponentInParent<Health>();
        Transform follow = null;
        Sfx.At(h != null ? SfxId.KunaiFlesh : SfxId.KunaiThunk, point);

        if (h != null && DamageUtil.IsEnemy(owner, h))
        {
            h.TakeDamage(new DamageInfo(damage, owner, DamageType.Projectile, point, "Kunai"));
            follow = h.transform; // zone rides on the player it hit
        }

        rb.linearVelocity = Vector3.zero;
        rb.isKinematic = true;

        // A stuck kunai is decoration only: its collider must not block, bump or
        // cause impact damage to the player it is stuck in (or anyone else).
        Collider[] cols = GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;

        if (follow != null) transform.SetParent(follow, true);

        KunaiZone.Spawn(point, follow, zoneRadius, zoneDuration, owner, lifestealFraction);
        Destroy(gameObject, zoneDuration);
    }
}
