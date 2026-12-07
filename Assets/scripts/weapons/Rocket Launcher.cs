using UnityEngine;

/// <summary>Ranger's primary: 90 dmg rockets, 4-round clip.</summary>
public class RocketLauncher : Weapon
{
    public GameObject rocketPrefab;
    [Tooltip("How fast the rocket pops out of the tube (m/s). Its motor takes over after that: see Rocket Projectile.")]
    public float fireForce = 10f;

    [Tooltip("Legacy field. Optional - the owner is auto-detected.")]
    public GameObject Player;

    [Header("Where the rocket starts")]
    [Tooltip("Launch from the player's view (just in front of the camera) and fly to whatever the crosshair is on. " +
             "Off: launch from Fire Point, straight along the view.")]
    public bool fireFromView = true;
    [Tooltip("Start point in camera space: right, up, forward (m). Slightly under the crosshair so you see it leave.")]
    public Vector3 viewOffset = new Vector3(0.12f, -0.18f, 0.8f);
    [Tooltip("How far the crosshair is traced to find what you're aiming at.")]
    public float aimRange = 500f;

    private void Reset()
    {
        weaponName = "Rocket Launcher";
        damage = 90f;
        fireRate = 1.2f;
        clipSize = 4;
        reloadTime = 2.2f;
    }

    protected override GameObject FindOwner()
    {
        return Player != null ? Player : base.FindOwner();
    }

    protected override bool OnFire()
    {
        if (rocketPrefab == null)
        {
            Debug.LogWarning("RocketLauncher: no rocketPrefab assigned.", this);
            return false;
        }

        Vector3 shootDirection, spawn;
        GetLaunch(out spawn, out shootDirection);

        // The capsule model is long along its Y axis: point that axis along the flight, nose first
        GameObject rocket = Instantiate(rocketPrefab, spawn, Quaternion.LookRotation(shootDirection) * Quaternion.Euler(90f, 0f, 0f));

        Rigidbody rb = rocket.GetComponent<Rigidbody>();
        // Running or falling after your own shot adds to it, or you would overtake it before the motor lights
        playerMotor m = OwnerMotor;
        float speed = fireForce + (m != null ? Mathf.Max(0f, Vector3.Dot(m.playerVelocity, shootDirection)) : 0f);
        if (rb != null) rb.linearVelocity = shootDirection * speed;

        RocketProjectile proj = rocket.GetComponent<RocketProjectile>();
        if (proj != null)
        {
            proj.Launch(shootDirection, speed);
            proj.SetShooter(Owner);
            proj.SetDamage(damage);
            proj.SetOrigin(spawn);
            if (!string.IsNullOrEmpty(weaponName)) proj.sourceName = weaponName;
        }
        return true;
    }

    /// <summary>
    /// Start point and direction. From the view: start just in front of the camera and fly to the point
    /// under the crosshair, so the rocket goes where you aim. Too close to a wall to fit the start
    /// point in front of it: start right at the wall (it goes off there, never on the far side).
    /// </summary>
    void GetLaunch(out Vector3 spawn, out Vector3 dir)
    {
        Transform aim = AimTransform;
        if (!fireFromView)
        {
            spawn = MuzzlePosition;
            dir = aim.forward;
            return;
        }

        Vector3 eye = aim.position;
        RaycastHit hit;
        bool hitSomething = DamageUtil.Raycast(new Ray(eye, aim.forward), aimRange, ~0, Owner, out hit);
        Vector3 target = hitSomething ? hit.point : eye + aim.forward * aimRange;

        spawn = eye + aim.right * viewOffset.x + aim.up * viewOffset.y + aim.forward * viewOffset.z;
        float ahead = Mathf.Max(0.05f, viewOffset.z);
        if (hitSomething && hit.distance < ahead + 0.3f)
        {
            // Point blank: the start point would be inside or past the wall
            spawn = eye + aim.forward * Mathf.Max(0.05f, hit.distance - 0.15f);
            dir = aim.forward;
            return;
        }
        dir = target - spawn;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : aim.forward;

        // Something (e.g. a ledge) between the camera and the start point: start at the camera instead
        RaycastHit block;
        if (DamageUtil.Raycast(new Ray(eye, spawn - eye), Vector3.Distance(eye, spawn), ~0, Owner, out block))
        {
            spawn = eye + aim.forward * 0.05f;
            dir = aim.forward;
        }
    }
}
