using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Replicates a Health component. The host is the only writer of health: clients report hits
/// (SubmitDamage) and heals, the host applies them and the values flow back to everyone.
/// Dead objects stay active but are hidden and lose their collision on every machine.
/// </summary>
[RequireComponent(typeof(Health))]
public class NetHealth : NetworkBehaviour
{
    readonly NetworkVariable<float> hp = new NetworkVariable<float>(0f);
    readonly NetworkVariable<float> maxHp = new NetworkVariable<float>(0f);
    readonly NetworkVariable<bool> dead = new NetworkVariable<bool>(false);

    /// <summary>(victim name, killer name or "", what did it, victim is the local player)</summary>
    public static event System.Action<string, string, string, bool> DeathNotice;

    const float MaxReportedDamage = 2000f;

    Health health;
    bool shownDead;
    readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    readonly List<Collider> hiddenColliders = new List<Collider>();

    public Health Health { get { return health; } }
    public bool IsDeadNow { get { return IsServer ? health.IsDead : dead.Value; } }

    void Awake()
    {
        health = GetComponent<Health>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) PushState();
        else health.NetSync(hp.Value, maxHp.Value, dead.Value);
        ApplyDeadVisuals(IsDeadNow);
    }

    public override void OnNetworkDespawn()
    {
        if (shownDead) ApplyDeadVisuals(false);
    }

    void LateUpdate()
    {
        if (!IsSpawned) return;
        if (IsServer) PushState();
        else health.NetSync(hp.Value, maxHp.Value, dead.Value);

        bool isDead = IsDeadNow;
        if (isDead != shownDead) ApplyDeadVisuals(isDead);
    }

    void PushState()
    {
        // NetworkVariable only sends when the value actually changes
        hp.Value = health.currentHealth;
        maxHp.Value = health.maxHealth;
        dead.Value = health.IsDead;
    }

    /// <summary>Hide while dead: renderers off, collision off (shots and players pass through).</summary>
    void ApplyDeadVisuals(bool isDead)
    {
        shownDead = isDead;
        if (isDead)
        {
            hiddenRenderers.Clear();
            hiddenColliders.Clear();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                if (r.enabled) { r.enabled = false; hiddenRenderers.Add(r); }
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
                if (c.enabled) { c.enabled = false; hiddenColliders.Add(c); }
        }
        else
        {
            for (int i = 0; i < hiddenRenderers.Count; i++) if (hiddenRenderers[i] != null) hiddenRenderers[i].enabled = true;
            for (int i = 0; i < hiddenColliders.Count; i++) if (hiddenColliders[i] != null) hiddenColliders[i].enabled = true;
            hiddenRenderers.Clear();
            hiddenColliders.Clear();
        }
    }

    // ---------------------------------------------------------------- client -> host requests
    public void SubmitDamage(DamageInfo info)
    {
        NetworkObject a = info.attacker != null ? info.attacker.GetComponentInParent<NetworkObject>() : null;
        bool hasAttacker = a != null && a.IsSpawned;
        DamageServerRpc(info.amount, (byte)info.type, info.point, hasAttacker, hasAttacker ? a.NetworkObjectId : 0UL,
            ToFixed128(info.source));
    }

    public void RequestHeal(float amount)
    {
        HealServerRpc(amount);
    }

    [ServerRpc(RequireOwnership = false)]
    void DamageServerRpc(float amount, byte type, Vector3 point, bool hasAttacker, ulong attackerId,
        FixedString128Bytes source, ServerRpcParams rpc = default)
    {
        ulong sender = rpc.Receive.SenderClientId;
        if (!(amount > 0f)) return;                         // also rejects NaN
        amount = Mathf.Min(amount, MaxReportedDamage);

        GameObject attacker = null;
        if (hasAttacker)
        {
            NetworkObject a;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(attackerId, out a)) return;
            // A client may only report hits dealt by the player it controls
            if (a.OwnerClientId != sender) return;
            attacker = a.gameObject;
        }
        else if (OwnerClientId != sender)
        {
            return;                                          // world damage: only to your own player
        }

        health.ApplyFromNetwork(new DamageInfo(amount, attacker, (DamageType)type, point, source.ToString()));
    }

    [ServerRpc(RequireOwnership = false)]
    void HealServerRpc(float amount, ServerRpcParams rpc = default)
    {
        if (!(amount > 0f)) return;
        // Lifesteal heals the player who earned it, so only that player's machine may ask
        if (OwnerClientId != rpc.Receive.SenderClientId) return;
        health.Heal(Mathf.Min(amount, MaxReportedDamage));
    }

    // ---------------------------------------------------------------- host side
    /// <summary>Host: someone died. Credit the kill and tell everyone.</summary>
    public void ServerOnDied(DamageInfo info)
    {
        if (!IsServer) return;
        NetPlayer victim = GetComponent<NetPlayer>();
        NetPlayer killer = info.attacker != null ? info.attacker.GetComponentInParent<NetPlayer>() : null;

        GameSession s = GameSession.Instance;
        if (s != null) s.ServerRecordDeath(victim, killer);

        string victimName = DisplayName(gameObject);
        string killerName = info.attacker != null ? DisplayName(info.attacker) : "";
        if (killerName == victimName) killerName = "";      // self-inflicted
        DeathNoticeClientRpc(ToFixed64(victimName), ToFixed64(killerName), ToFixed64(info.source));
    }

    /// <summary>Host: health is restored; move the object back to a spawn point.</summary>
    public void ServerRespawned(Vector3 position, Quaternion rotation)
    {
        if (!IsServer) return;
        PushState();
        NetPlayer p = GetComponent<NetPlayer>();
        if (p != null) p.ServerTeleport(position, rotation);
        else transform.SetPositionAndRotation(position, rotation);
    }

    [ClientRpc]
    void DeathNoticeClientRpc(FixedString64Bytes victim, FixedString64Bytes killer, FixedString64Bytes source)
    {
        NetPlayer me = GetComponent<NetPlayer>();
        bool local = me != null && me.IsOwner;
        if (DeathNotice != null) DeathNotice(victim.ToString(), killer.ToString(), source.ToString(), local);
    }

    // ---------------------------------------------------------------- helpers
    public static string DisplayName(GameObject go)
    {
        if (go == null) return "";
        NetPlayer p = go.GetComponentInParent<NetPlayer>();
        if (p != null) return p.DisplayName;
        Health h = go.GetComponentInParent<Health>();
        return h != null ? h.name : go.name;
    }

    static string Clip(string s, int maxBytes)
    {
        if (string.IsNullOrEmpty(s)) return "";
        // Keep it plain ASCII-ish and short enough for the fixed string (UTF-8 bytes <= capacity)
        System.Text.StringBuilder sb = new System.Text.StringBuilder(s.Length);
        int bytes = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            int n = c < 0x80 ? 1 : c < 0x800 ? 2 : 3;
            if (char.IsSurrogate(c)) continue;
            if (bytes + n > maxBytes) break;
            sb.Append(c);
            bytes += n;
        }
        return sb.ToString();
    }

    public static FixedString64Bytes ToFixed64(string s) { return new FixedString64Bytes(Clip(s, 60)); }
    public static FixedString128Bytes ToFixed128(string s) { return new FixedString128Bytes(Clip(s, 120)); }
}
