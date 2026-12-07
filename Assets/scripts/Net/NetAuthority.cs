using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Who is allowed to apply what, in a networked game (everything is allowed when offline).
///
/// The game replays every player's weapon use on every machine so projectiles, clouds and tracers
/// look the same everywhere. That means each hit is simulated several times, so exactly one machine
/// may act on each kind of result:
///  - Damage and healing: the machine that controls the attacker (the shooter decides the hit),
///    which then asks the host to apply it. Damage with no player attacker (falls, walls) is decided
///    by whoever controls the victim; the host for the dummies.
///  - Movement effects (knockback, recoil, speed buffs): the machine that controls the moved player,
///    because only that machine moves it.
/// </summary>
public static class NetAuthority
{
    public static bool IsNetworked
    {
        get
        {
            NetworkManager nm = NetworkManager.Singleton;
            return nm != null && nm.IsListening;
        }
    }

    public static bool IsServer
    {
        get
        {
            NetworkManager nm = NetworkManager.Singleton;
            return nm == null || !nm.IsListening || nm.IsServer;
        }
    }

    static NetworkObject SpawnedObject(GameObject go)
    {
        if (go == null) return null;
        NetworkObject no = go.GetComponentInParent<NetworkObject>();
        return no != null && no.IsSpawned ? no : null;
    }

    /// <summary>True if this machine drives the object (its owner), or if the game is not networked.</summary>
    public static bool IsLocallyControlled(GameObject go)
    {
        if (!IsNetworked) return true;
        NetworkObject no = SpawnedObject(go);
        return no == null || no.IsOwner;
    }

    /// <summary>True if this machine is the one that decides this hit.</summary>
    public static bool ShouldApplyDamage(GameObject attacker, Health victim)
    {
        if (!IsNetworked) return true;

        NetworkObject a = SpawnedObject(attacker);
        if (a != null) return a.IsOwner;

        // No networked attacker: the world hurt the victim (fall, wall, gas with no owner...)
        NetworkObject v = victim != null ? SpawnedObject(victim.gameObject) : null;
        if (v != null) return v.IsOwner;
        return NetworkManager.Singleton.IsServer;
    }
}
