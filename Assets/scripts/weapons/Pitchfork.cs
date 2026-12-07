using UnityEngine;

/// <summary>Farmer's melee: BasicMelee with longer reach. Damage scales with momentum (70 base, fatal at charge speed).</summary>
public class Pitchfork : BasicMelee
{
    public override SfxId SwingSfx { get { return SfxId.PitchforkSwing; } }
    public override SfxId HitSfx { get { return SfxId.Stab; } }

    private void Reset()
    {
        weaponName = "Pitchfork";
        damage = 70f;
        fireRate = 1.3f;
        // Reaches ~4 m from the eyes (was ~3.1 m), still hits point-blank
        hurtboxDistance = 2.2f;
        hurtboxSize = new Vector3(1.2f, 1.2f, 3.6f);
        knockbackForce = 8f;
    }
}
