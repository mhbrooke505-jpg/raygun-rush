using UnityEngine;

/// <summary>
/// Shared tuning numbers. 1 Unity unit = 1 meter; the design doc is written in feet.
/// </summary>
public static class GameConstants
{
    public const float FT = 0.3048f;
    public static float Ft(float feet) { return feet * FT; }

    // Mass presets (relative feel only - momentum = mass * speed)
    public const float MassVeryLight = 55f;
    public const float MassLight = 70f;
    public const float MassMedium = 80f;
    public const float MassHeavy = 110f;
    public const float MassVeryHeavy = 150f;

    // Speed. BaseMoveSpeed is the 100% ("average") walking speed every class multiplies.
    // FatalMomentum is tied to it so fatal speed stays 2.5x base speed for a medium (80) class.
    // Change BaseMoveSpeed alone and everything speed-related stays proportional.
    public const float BaseMoveSpeed = 10f;     // was 8 on the prefabs (+25%)
    public const float FatalMomentum = BaseMoveSpeed * 2.5f * MassMedium; // 2000 -> medium class = 25 m/s

    // Momentum / melee / impact tuning
    public const float FatalDamage = 300f;      // enough to kill any class
    public const float MomentumExponent = 3f;   // how sharply melee damage ramps up toward fatal
    public const float ImpactSafeRatio = 0.6f;  // wall hits / landings below 60% of fatal momentum do no damage
    public const float ImpactExponent = 2f;     // above that, damage ramps up gently at first, then steeply

    // Range falloff (doc: +25% up close, -50% far, base at ~12 ft, parabolic)
    public const float FalloffBaseFt = 12f;
    public const float FalloffFarMaxFt = 36f;
    public const float RampUpMax = 0.25f;
    public const float FalloffMax = 0.5f;
}

public static class MomentumUtil
{
    public static float FatalSpeed(float mass)
    {
        return GameConstants.FatalMomentum / Mathf.Max(mass, 1f);
    }

    /// <summary>Melee damage for an attacker with this mass and speed. Reaches FatalDamage at fatal momentum.</summary>
    public static float MeleeDamage(float baseDamage, float mass, float speed)
    {
        float ratio = Mathf.Clamp01(mass * speed / GameConstants.FatalMomentum);
        float fatal = Mathf.Max(baseDamage, GameConstants.FatalDamage);
        return Mathf.Lerp(baseDamage, fatal, Mathf.Pow(ratio, GameConstants.MomentumExponent));
    }

    /// <summary>
    /// Damage taken from slamming into a surface (wall, floor, ceiling) at intoSpeed (m/s along the surface normal).
    /// Zero below ImpactSafeRatio of fatal momentum, FatalDamage at fatal momentum, curved in between.
    /// Medium class: safe under 15 m/s, ~75 at 20 m/s, 300 at 25 m/s.
    /// </summary>
    public static float ImpactDamage(float mass, float intoSpeed)
    {
        float ratio = mass * intoSpeed / GameConstants.FatalMomentum;
        float t = Mathf.InverseLerp(GameConstants.ImpactSafeRatio, 1f, ratio);
        return Mathf.Pow(t, GameConstants.ImpactExponent) * GameConstants.FatalDamage;
    }
}
