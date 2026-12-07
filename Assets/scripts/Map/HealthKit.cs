using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A health pickup. Walk into it while hurt to heal; it then disappears and comes back after a delay.
/// A player at full health walks past it without taking it.
///
/// Multiplayer: the host decides who gets it (it owns everyone's health and sees every player), so two
/// players can never both take one kit. Every machine shows whether it is there. Works offline too.
/// </summary>
public class HealthKit : NetworkBehaviour
{
    [Header("Healing")]
    [Tooltip("Fraction of the player's max health restored (0.5 = half). Set to 0 to use Heal Amount instead.")]
    [Range(0f, 1f)] public float healFraction = 0.5f;
    [Tooltip("Flat health restored, used only when Heal Fraction is 0.")]
    public float healAmount = 75f;
    [Tooltip("Seconds until it comes back after being taken.")]
    public float respawnTime = 15f;
    [Tooltip("How close (m) a player has to come to take it.")]
    public float pickupRadius = 1.1f;
    [Tooltip("Height of the pickup sphere's center above the kit's pivot (the floor).")]
    public float pickupHeight = 0.8f;

    Vector3 PickupCenter { get { return transform.position + Vector3.up * pickupHeight; } }

    [Header("Visuals")]
    [Tooltip("Hidden while the kit is gone. Spins and bobs while it is there.")]
    public Transform model;
    public float spinSpeed = 90f;
    public float bobHeight = 0.15f;

    /// <summary>(kit, player healed, amount) on the machine that decided it (the host, or offline).</summary>
    public static event System.Action<HealthKit, Health, float> PickedUp;

    readonly NetworkVariable<bool> netAvailable = new NetworkVariable<bool>(true);
    bool available = true;
    float readyAt;
    bool shown = true;
    Vector3 modelBase;
    readonly Collider[] hits = new Collider[16];

    /// <summary>The host (or an offline game) runs the pickup; clients only show it.</summary>
    bool Authority { get { return !NetAuthority.IsNetworked || (IsSpawned && IsServer); } }

    /// <summary>Whether the kit is there to be taken, on any machine.</summary>
    public bool Available { get { return NetAuthority.IsNetworked && IsSpawned && !IsServer ? netAvailable.Value : available; } }

    /// <summary>Seconds until it is back (host/offline only; 0 when it is there).</summary>
    public float SecondsUntilReady { get { return available ? 0f : Mathf.Max(0f, readyAt - Time.time); } }

    void Awake()
    {
        if (model != null) modelBase = model.localPosition;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) netAvailable.Value = available;
    }

    void Update()
    {
        if (Authority) ServerTick();
        Animate();
    }

    void ServerTick()
    {
        if (!available)
        {
            if (Time.time >= readyAt) SetAvailable(true);
            return;
        }

        int n = Physics.OverlapSphereNonAlloc(PickupCenter, pickupRadius, hits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Health h = hits[i].GetComponentInParent<Health>();
            if (h == null || h.IsDead || h.GetComponent<playerMotor>() == null) continue;   // players only
            if (h.currentHealth >= h.maxHealth - 0.01f) continue;                           // full: leave it
            float amount = healFraction > 0f ? h.maxHealth * healFraction : healAmount;
            float before = h.currentHealth;
            h.Heal(amount);
            SetAvailable(false);
            readyAt = Time.time + respawnTime;
            PickedUpClientRpcOrLocal();
            if (PickedUp != null) PickedUp(this, h, h.currentHealth - before);
            return;
        }
    }

    void SetAvailable(bool on)
    {
        available = on;
        if (IsSpawned && IsServer) netAvailable.Value = on;
    }

    void PickedUpClientRpcOrLocal()
    {
        if (IsSpawned && IsServer) PickedUpClientRpc();
        else PlayPickup();
    }

    [ClientRpc]
    void PickedUpClientRpc() { PlayPickup(); }

    void PlayPickup()
    {
        Sfx.At(SfxId.Equip, transform.position, 1f, 1.35f);
    }

    void Animate()
    {
        bool on = Available;
        if (on != shown)
        {
            shown = on;
            if (model != null) model.gameObject.SetActive(on);
            if (on) Sfx.At(SfxId.Cloth, transform.position, 0.6f, 1.2f);
        }
        if (on && model != null)
        {
            model.localRotation = Quaternion.Euler(0f, Time.time * spinSpeed, 0f);
            model.localPosition = modelBase + Vector3.up * (Mathf.Sin(Time.time * 2.2f) * bobHeight);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.6f);
        Gizmos.DrawWireSphere(PickupCenter, pickupRadius);
    }
}
