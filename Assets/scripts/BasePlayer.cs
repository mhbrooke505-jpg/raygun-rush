using UnityEngine;

/// <summary>Glue for a class prefab: finds the components and applies the ClassStats asset.</summary>
public class BasePlayer : MonoBehaviour
{
    public ClassStats stats;

    public playerMotor motor;
    public playerLook look;
    public HeroLoadout loadout;
    public Health health;

    void Awake()
    {
        motor = GetComponent<playerMotor>();
        look = GetComponent<playerLook>();
        loadout = GetComponent<HeroLoadout>();
        health = GetComponent<Health>();
        ApplyStats();
    }

    public void ApplyStats()
    {
        if (stats == null) return;

        if (motor != null)
        {
            motor.speedMultiplier = stats.speedMultiplier;
            motor.mass = stats.mass;
            motor.bhopGainPerHop = stats.bhopGainPerHop;
        }
        if (health != null)
        {
            health.SetMaxHealth(stats.maxHealth, true);
            health.impactDamageMultiplier = stats.impactDamageMultiplier;
            health.explosionDamageMultiplier = stats.explosionDamageMultiplier;
            health.gasDamageMultiplier = stats.gasDamageMultiplier;
        }
    }
}
