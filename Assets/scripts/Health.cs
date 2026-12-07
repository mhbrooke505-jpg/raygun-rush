using UnityEngine;
using TMPro;

public class Health : MonoBehaviour
{
    public float maxHealth = 175f;
    public float currentHealth;

    [Tooltip("Optional. If empty, respawns where it started (players use the scene's spawn points in multiplayer).")]
    public Transform spawnPoint;
    public float respawnDelay = 3f;

    // UI Reference for debugging
    public TextMeshProUGUI healthText;

    [Header("Damage multipliers (1 = normal, 0.6 = 40% resistance)")]
    public float explosionDamageMultiplier = 1f;
    public float gasDamageMultiplier = 1f;
    public float impactDamageMultiplier = 1f;

    /// <summary>(victim, info, amountActuallyRemoved)</summary>
    public static event System.Action<Health, DamageInfo, float> AnyDamaged;
    public static event System.Action<Health, DamageInfo> AnyDied;
    public event System.Action<DamageInfo, float> Damaged;
    public event System.Action<DamageInfo> Died;

    [Tooltip("Print every hit to the Console (shared by all Health components).")]
    public static bool logDamage = true;

    public bool IsDead { get; private set; }
    public GameObject LastAttacker { get; private set; }
    /// <summary>During the damage events: true if this hit is the one that kills.</summary>
    public bool LastHitWasFatal { get; private set; }

    private Vector3 startPosition;
    private Quaternion startRotation;
    private NetHealth net;

    /// <summary>True when this health is replicated and the host owns the real value.</summary>
    private bool Networked { get { return net != null && net.IsSpawned; } }

    void Awake()
    {
        startPosition = transform.position;
        startRotation = transform.rotation;
        currentHealth = maxHealth;
        net = GetComponent<NetHealth>();
    }

    void Start()
    {
        UpdateHealthUI();
    }

    /// <summary>Legacy overload: anonymous damage.</summary>
    public void TakeDamage(float amount)
    {
        TakeDamage(new DamageInfo(amount, null, DamageType.Generic));
    }

    /// <summary>
    /// Returns the health actually removed (after resistances, capped at remaining health).
    /// In multiplayer only the machine that decides the hit acts on it (see NetAuthority); a client
    /// reports it to the host, which owns everyone's health.
    /// </summary>
    public float TakeDamage(DamageInfo info)
    {
        if (IsDead || info.amount <= 0f) return 0f;
        if (!NetAuthority.ShouldApplyDamage(info.attacker, this)) return 0f;

        if (Networked && !net.IsServer)
        {
            // Client: show/log/notify locally right away, the host applies it for real
            float amount = Resisted(info);
            float applied = Mathf.Min(amount, Mathf.Max(0f, currentHealth));
            LastHitWasFatal = amount >= currentHealth;
            if (logDamage) LogDamage(info, amount, currentHealth - amount, " (sent to host)");
            if (Damaged != null) Damaged(info, applied);
            if (AnyDamaged != null) AnyDamaged(this, info, applied);
            net.SubmitDamage(info);
            return applied;
        }
        return ApplyDamage(info, true);
    }

    /// <summary>Host only: a client reported this hit. Its machine already raised the hit events.</summary>
    public float ApplyFromNetwork(DamageInfo info)
    {
        if (IsDead || info.amount <= 0f) return 0f;
        return ApplyDamage(info, false);
    }

    private float Resisted(DamageInfo info)
    {
        float amount = info.amount;
        switch (info.type)
        {
            case DamageType.Explosion: amount *= explosionDamageMultiplier; break;
            case DamageType.Gas: amount *= gasDamageMultiplier; break;
            case DamageType.Impact: amount *= impactDamageMultiplier; break;
        }
        return amount;
    }

    private float ApplyDamage(DamageInfo info, bool raiseHitEvents)
    {
        float amount = Resisted(info);
        float applied = Mathf.Min(amount, currentHealth);
        currentHealth -= amount;
        LastAttacker = info.attacker;
        LastHitWasFatal = currentHealth <= 0f;
        UpdateHealthUI();

        if (logDamage) LogDamage(info, amount, currentHealth, "");

        if (raiseHitEvents)
        {
            if (Damaged != null) Damaged(info, applied);
            if (AnyDamaged != null) AnyDamaged(this, info, applied);
        }

        if (currentHealth <= 0f) Die(info);
        return applied;
    }

    private void LogDamage(DamageInfo info, float amount, float hpAfter, string note)
    {
        string from;
        if (info.attacker == null) from = "the world";
        else if (info.attacker.GetComponentInParent<Health>() == this) from = "self";
        else from = info.attacker.name;

        string src = string.IsNullOrEmpty(info.source) ? info.type.ToString() : info.source + ", " + info.type;
        string resisted = Mathf.Abs(amount - info.amount) > 0.05f ? " (" + info.amount.ToString("F1") + " before resistance)" : "";
        string hp = hpAfter <= 0f ? "KILLED" : "HP " + hpAfter.ToString("F0") + "/" + maxHealth.ToString("F0");

        Debug.Log("[Damage] " + name + " took " + amount.ToString("F1") + resisted + " from " + from +
                  " [" + src + "] -> " + hp + note, this);
    }

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;
        if (Networked && !net.IsServer)
        {
            net.RequestHeal(amount);
            return;
        }
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        UpdateHealthUI();
    }

    public void SetMaxHealth(float newMax, bool fillToFull)
    {
        maxHealth = newMax;
        currentHealth = fillToFull ? newMax : Mathf.Min(currentHealth, newMax);
        UpdateHealthUI();
    }

    private void Die(DamageInfo info)
    {
        IsDead = true;
        currentHealth = 0f;
        UpdateHealthUI();

        if (Died != null) Died(info);
        if (AnyDied != null) AnyDied(this, info);

        // The timer lives on a separate object so deactivating us can't cancel it.
        Respawner.Schedule(this, respawnDelay);

        if (Networked)
        {
            // A networked object stays active (deactivating it would cut it off from the network);
            // NetHealth hides it on every machine instead.
            net.ServerOnDied(info);
            return;
        }
        gameObject.SetActive(false);
    }

    public void Respawn()
    {
        if (Networked)
        {
            if (!net.IsServer) return;
            Vector3 p;
            Quaternion r;
            if (GetComponent<NetPlayer>() != null && spawnPoint == null) SpawnPoint.Pick(out p, out r, TeamMember.TeamOf(gameObject), null);
            else
            {
                p = spawnPoint != null ? spawnPoint.position : startPosition;
                r = spawnPoint != null ? spawnPoint.rotation : startRotation;
            }
            RespawnAt(p, r);
            return;
        }
        RespawnAt(spawnPoint != null ? spawnPoint.position : startPosition, spawnPoint != null ? spawnPoint.rotation : startRotation);
    }

    /// <summary>Back to full health at this position (dead or alive). Host/offline only when networked.</summary>
    public void RespawnAt(Vector3 pos, Quaternion rot)
    {
        Respawner.Cancel(this);
        if (Networked)
        {
            if (!net.IsServer) return;
            IsDead = false;
            currentHealth = maxHealth;
            UpdateHealthUI();
            net.ServerRespawned(pos, rot);
            return;
        }

        CharacterController cc = GetComponent<CharacterController>();
        playerMotor motor = GetComponent<playerMotor>();

        // A CharacterController overrides transform changes unless it is disabled first.
        if (cc != null) cc.enabled = false;
        transform.SetPositionAndRotation(pos, rot);
        if (cc != null) cc.enabled = true;

        if (motor != null) motor.ResetVelocity();

        IsDead = false;
        currentHealth = maxHealth;
        UpdateHealthUI();
        gameObject.SetActive(true);
    }

    /// <summary>Clients: mirror the host's values. Death events fire here when the host reports a death.</summary>
    public void NetSync(float hp, float max, bool dead)
    {
        currentHealth = hp;
        maxHealth = max;
        if (dead != IsDead)
        {
            IsDead = dead;
            if (dead)
            {
                DamageInfo info = new DamageInfo(0f, null, DamageType.Generic);
                if (Died != null) Died(info);
                if (AnyDied != null) AnyDied(this, info);
            }
        }
        UpdateHealthUI();
    }

    private void UpdateHealthUI()
    {
        if (healthText != null)
        {
            healthText.text = $"Health: {currentHealth:F0}";
        }
    }
}
