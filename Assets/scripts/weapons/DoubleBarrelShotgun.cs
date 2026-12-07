using UnityEngine;

/// <summary>
/// Master's primary. 2-shot clip, both reloaded at once. 11 pellets x 10 dmg (falloff applies per pellet).
/// Firing kicks the user backward along the aim direction (aim down to launch upward).
/// </summary>
public class DoubleBarrelShotgun : HitScan
{
    [Header("Recoil")]
    [Tooltip("Speed (m/s) added opposite to the aim direction per shot.")]
    public float recoilSpeed = 14f;

    private void Reset()
    {
        weaponName = "Double Barrel";
        damage = 10f;
        pellets = 11;
        spreadAngle = 4.5f;
        fireRate = 2f;
        clipSize = 2;
        reloadTime = 2.2f;
        maxRange = 60f;
    }

    protected override bool OnFire()
    {
        Transform aim = AimTransform;
        Shoot(aim);

        playerMotor m = OwnerMotor;
        if (m != null) m.ApplyKnockback(-aim.forward * recoilSpeed);
        return true;
    }
}
