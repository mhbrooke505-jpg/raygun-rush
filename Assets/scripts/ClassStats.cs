using UnityEngine;

/// <summary>Per-class data. Create via Assets > Create > Raygun Rush > Class Stats (or use the presets menu).</summary>
[CreateAssetMenu(fileName = "NewClassStats", menuName = "Raygun Rush/Class Stats")]
public class ClassStats : ScriptableObject
{
    public string className = "Class";
    public float maxHealth = 175f;

    [Tooltip("1 = average speed, 1.3 = 130%")]
    public float speedMultiplier = 1f;

    [Tooltip("55 very light, 70 light, 80 medium, 110 heavy, 150 very heavy")]
    public float mass = GameConstants.MassMedium;

    [Header("Passives")]
    [Tooltip("Extra speed gained per bunny hop (Master = 0.08)")]
    public float bhopGainPerHop = 0f;
    [Tooltip("1 = normal, 0.7 = takes 30% less impact (wall/stop) damage")]
    public float impactDamageMultiplier = 1f;
    public float explosionDamageMultiplier = 1f;
    public float gasDamageMultiplier = 1f;
}
