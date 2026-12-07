using UnityEngine;

public enum ShieldMode { HealthBoost, BlastProofBarrier, None }

/// <summary>
/// Farmer slot 3 passive. HealthBoost: +30 HP (180 -> 210). BlastProofBarrier: no extra HP,
/// 40% less explosion and gas damage. Switch at runtime with SetMode.
/// </summary>
public class FarmerShield : MonoBehaviour
{
    public ShieldMode mode = ShieldMode.HealthBoost;
    public float healthBonus = 30f;
    [Range(0f, 1f)] public float blastBarrierResistance = 0.4f;

    private Health health;
    private float appliedHealth;
    private float appliedResistance;

    void Awake()
    {
        health = GetComponentInParent<Health>();
    }

    void Start()
    {
        Apply();
    }

    public void SetMode(ShieldMode newMode)
    {
        mode = newMode;
        Apply();
    }

    private void Apply()
    {
        if (health == null) return;

        // Undo whatever was applied before
        if (appliedHealth != 0f)
        {
            health.SetMaxHealth(health.maxHealth - appliedHealth, false);
            appliedHealth = 0f;
        }
        if (appliedResistance != 0f)
        {
            health.explosionDamageMultiplier /= (1f - appliedResistance);
            health.gasDamageMultiplier /= (1f - appliedResistance);
            appliedResistance = 0f;
        }

        switch (mode)
        {
            case ShieldMode.HealthBoost:
                health.SetMaxHealth(health.maxHealth + healthBonus, true);
                appliedHealth = healthBonus;
                break;
            case ShieldMode.BlastProofBarrier:
                health.explosionDamageMultiplier *= (1f - blastBarrierResistance);
                health.gasDamageMultiplier *= (1f - blastBarrierResistance);
                appliedResistance = blastBarrierResistance;
                break;
        }
    }
}
