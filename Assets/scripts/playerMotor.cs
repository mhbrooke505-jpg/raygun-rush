using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class playerMotor : MonoBehaviour
{
    [Header("Movement")]
    public Vector3 playerVelocity;
    [Tooltip("Average (100%) speed in m/s. Class speed is speedMultiplier on top of this. " +
             "Keep at GameConstants.BaseMoveSpeed so fatal speed stays proportional.")]
    public float speed = GameConstants.BaseMoveSpeed;
    public float speedMultiplier = 1f;
    public Transform cameraTransform;

    public float gravity = -9.8f;
    public float jumpHeight = 1f;
    public float fallMultiplier = 2.5f;   // kept so old serialized values survive (unused)
    public float lowJumpMultiplier = 2f;  // kept so old serialized values survive (unused)
    public float airAcceleration = 2f;

    [Header("Bunny hop")]
    [Tooltip("Extra speed gained each hop, 0.08 = +8% per hop (Master). 0 = just keep speed.")]
    public float bhopGainPerHop = 0f;
    [Tooltip("Hop gain stops at this multiple of the class's normal speed.")]
    public float bhopMaxSpeedMultiplier = 3f;

    [Header("Mass & impacts")]
    public float mass = GameConstants.MassMedium;
    [Tooltip("Multiplier on wall-impact damage taken (e.g. Farmer charge sets this temporarily).")]
    public float impactScale = 1f;

    /// <summary>(speed into the surface, surface normal). Raised after impact damage is applied.</summary>
    public event System.Action<float, Vector3> WallHit;

    private CharacterController controller;
    private bool isGrounded;
    private Vector3 currentGroundVelocity;
    private float lastJumpTime = -10f;
    private float airborneUntil;
    private Vector3 groundNormal = Vector3.up;
    private float lastImpactTime = -10f;

    // forced motion (Farmer charge)
    private bool forcedMotion;
    private Vector3 forcedVelocity;
    private bool forcedHoldVertical;
    private bool forcedFree;          // the locked part is over: it follows the view, and a jump hops out of it
    private float forcedTurnRate;
    private float coastUntil;
    /// <summary>After forced motion runs out on the ground, this long to jump before you slow to a walk (s).</summary>
    private const float CoastTime = 0.25f;

    // timed speed buffs
    private class Buff { public float bonus; public float bhopGain; public float expiry; }
    private readonly Dictionary<string, Buff> buffs = new Dictionary<string, Buff>();
    private readonly List<string> expiredKeys = new List<string>();
    private float buffSpeedBonus;
    private float buffBhopGain;

    // ---------------------------------------------------------------- properties
    public float EffectiveSpeed { get { return speed * speedMultiplier * (1f + buffSpeedBonus); } }
    public bool IsGrounded { get { return controller != null && controller.isGrounded; } }
    public bool InForcedMotion { get { return forcedMotion; } }
    public float FatalSpeed { get { return MomentumUtil.FatalSpeed(mass); } }
    /// <summary>Total active timed speed bonus (0.15 = +15%).</summary>
    public float SpeedBonus { get { return buffSpeedBonus; } }

    /// <summary>Current speed in m/s (ignores the small downward stick-to-ground velocity).</summary>
    public float CurrentSpeed
    {
        get
        {
            Vector3 v = playerVelocity;
            if (controller != null && controller.isGrounded && v.y < 0f) v.y = 0f;
            return v.magnitude;
        }
    }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    // ---------------------------------------------------------------- movement
    public void ProcessMove(Vector2 input, bool jumpHeld)
    {
        if (!controller.enabled) return;   // dead (collision is switched off while hidden)
        float dt = Time.deltaTime;
        TickBuffs();

        isGrounded = controller.isGrounded && Time.time >= airborneUntil;

        if (forcedMotion && forcedFree && jumpHeld) EndForcedMotion(true);    // hop out of it, below
        if (forcedMotion)
        {
            ApplyForced(dt);
            return;
        }

        Vector3 inputDirection = new Vector3(input.x, 0, input.y);
        Vector3 moveDir = transform.TransformDirection(inputDirection).normalized;
        float spd = EffectiveSpeed;

        if (isGrounded)
        {
            if (!jumpHeld && Time.time >= coastUntil)
            {
                // Normal ground movement - snap to walking speed (no penalty for choosing to stop hopping)
                Vector3 move = moveDir * spd;
                currentGroundVelocity = move;
                playerVelocity.x = move.x;
                playerVelocity.z = move.z;
            }
            else
            {
                // Hopping (or about to, right after a charge): keep existing horizontal momentum
                currentGroundVelocity = moveDir * spd;
            }

            if (playerVelocity.y < 0f) playerVelocity.y = -2f;

            if (jumpHeld) BasicJump();
        }
        else
        {
            AirMove(moveDir, dt);
        }

        playerVelocity.y += gravity * dt;

        // One Move per tick (the old version moved twice on the ground = double speed)
        controller.Move(playerVelocity * dt);
    }

    public void BasicJump()
    {
        if (forcedMotion)
        {
            if (!forcedFree) return;
            EndForcedMotion(true);
        }
        if (!isGrounded) return;
        if (Time.time - lastJumpTime < 0.15f) return; // press event + held-jump in the same tick must not double up
        lastJumpTime = Time.time;

        playerVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

        // Current horizontal momentum (or walking velocity if we have almost none)
        Vector3 horizontal = new Vector3(playerVelocity.x, 0f, playerVelocity.z);
        if (horizontal.magnitude < 0.1f)
            horizontal = new Vector3(currentGroundVelocity.x, 0f, currentGroundVelocity.z);

        float mag = horizontal.magnitude;

        // Per-hop speed gain (Master passive, cigarette buff)
        float gain = bhopGainPerHop + buffBhopGain;
        if (gain > 0f && mag > 0.1f)
        {
            float cap = EffectiveSpeed * bhopMaxSpeedMultiplier;
            mag = Mathf.Max(mag, Mathf.Min(mag * (1f + gain), cap));
        }

        // Rotate velocity to face where the camera is looking
        Vector3 dir = cameraTransform != null ? cameraTransform.forward : transform.forward;
        dir.y = 0f;
        dir.Normalize();

        playerVelocity.x = dir.x * mag;
        playerVelocity.z = dir.z * mag;
    }

    public void ApplyKnockback(Vector3 force)
    {
        // Multiplayer: only the machine that moves this player applies pushes to it (see NetAuthority)
        if (!NetAuthority.IsLocallyControlled(gameObject)) return;
        playerVelocity += force;
        // A launch must not be flattened by the ground-movement code on the next tick
        if (force.y > 1f) airborneUntil = Time.time + 0.12f;
    }

    /// <summary>
    /// Throw the player with this vertical speed plus a horizontal push (jump pads). Unlike knockback the
    /// vertical speed replaces the current one, so a pad launches the same height however you arrive.
    /// safeLanding: the next landing on the floor deals no fall damage (walls still hurt).
    /// </summary>
    public void Launch(float upwardSpeed, Vector3 horizontalPush, bool keepHorizontalMomentum, bool safeLanding)
    {
        if (!NetAuthority.IsLocallyControlled(gameObject) || forcedMotion) return;
        if (!keepHorizontalMomentum) { playerVelocity.x = 0f; playerVelocity.z = 0f; }
        playerVelocity.x += horizontalPush.x;
        playerVelocity.z += horizontalPush.z;
        playerVelocity.y = upwardSpeed;
        airborneUntil = Time.time + 0.15f;   // don't let ground movement flatten the launch on the next tick
        if (safeLanding) landingIsSafe = true;
    }

    private bool landingIsSafe;

    private void AirMove(Vector3 inputDir, float dt)
    {
        if (inputDir.magnitude > 1f) inputDir.Normalize();

        Vector3 horizontalVelocity = new Vector3(playerVelocity.x, 0f, playerVelocity.z);
        float currentSpeedInDir = Vector3.Dot(horizontalVelocity, inputDir);

        float addSpeed = airAcceleration * dt;
        float spd = EffectiveSpeed;

        // Only add speed if we're not already moving faster than this in the wish direction
        if (currentSpeedInDir + addSpeed > spd)
            addSpeed = Mathf.Max(0f, spd - currentSpeedInDir);

        playerVelocity.x += inputDir.x * addSpeed;
        playerVelocity.z += inputDir.z * addSpeed;
    }

    // ---------------------------------------------------------------- forced motion (charge)
    /// <summary>Take over movement with a fixed velocity (used by the Farmer's boots).</summary>
    public void BeginForcedMotion(Vector3 velocity, bool holdVertical)
    {
        forcedMotion = true;
        forcedVelocity = velocity;
        forcedHoldVertical = holdVertical;
        forcedFree = false;
        playerVelocity = velocity;
    }

    /// <summary>
    /// The locked part is over: the motion now turns toward where the player looks (degrees per second), and
    /// jumping ends it with all its speed kept, so it carries on as bunny hops.
    /// </summary>
    public void FreeForcedMotion(float turnRate)
    {
        forcedFree = true;
        forcedTurnRate = turnRate;
    }

    public void EndForcedMotion(bool keepMomentum)
    {
        forcedMotion = false;
        if (keepMomentum) coastUntil = Time.time + CoastTime;
        else playerVelocity = Vector3.zero;
    }

    private void ApplyForced(float dt)
    {
        Vector3 gn = groundNormal;       // from the previous Move
        groundNormal = Vector3.up;       // the collision callback below will overwrite if we touch a slope

        Vector3 horizontal = new Vector3(forcedVelocity.x, 0f, forcedVelocity.z);
        if (forcedFree && horizontal.sqrMagnitude > 0.01f)
        {
            float heading = Mathf.Atan2(horizontal.x, horizontal.z) * Mathf.Rad2Deg;
            heading = Mathf.MoveTowardsAngle(heading, transform.eulerAngles.y, forcedTurnRate * dt);
            horizontal = Quaternion.Euler(0f, heading, 0f) * Vector3.forward * horizontal.magnitude;
            forcedVelocity.x = horizontal.x;
            forcedVelocity.z = horizontal.z;
        }

        if (forcedHoldVertical)
        {
            // Charging upward: straight line, no gravity
            playerVelocity = new Vector3(horizontal.x, forcedVelocity.y, horizontal.z);
        }
        else if (controller.isGrounded)
        {
            // Follow the ground so ramps convert the charge into an upward launch
            Vector3 along = Vector3.ProjectOnPlane(horizontal, gn);
            if (along.sqrMagnitude > 0.0001f) along = along.normalized * horizontal.magnitude;
            playerVelocity = along;
            playerVelocity.y += -2f;
        }
        else
        {
            playerVelocity.x = horizontal.x;
            playerVelocity.z = horizontal.z;
            playerVelocity.y += gravity * dt;
        }

        controller.Move(playerVelocity * dt);
    }

    // ---------------------------------------------------------------- impacts
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        Vector3 n = hit.normal;
        float into = -Vector3.Dot(playerVelocity, n);

        if (n.y > 0.5f)
        {
            // Floor or walkable slope. Landing hard = fall damage, using the same curve as walls.
            // (The normal -2 m/s ground-stick speed is far below the safe threshold.)
            groundNormal = n;
            if (landingIsSafe)
            {
                // A jump pad's landing; the pad itself (still rising) is not a landing
                if (playerVelocity.y <= 0f) landingIsSafe = false;
                return;
            }
            if (into > 0.01f) TryImpactDamage(into, hit.point, "Fall");
            return;
        }

        if (into <= 0.01f) return;

        // Stop moving into the surface (this is what makes a wall actually stop you)
        playerVelocity += n * into;

        TryImpactDamage(into, hit.point, n.y < -0.5f ? "Ceiling impact" : "Wall impact");

        if (WallHit != null) WallHit(into, n);
    }

    private void TryImpactDamage(float intoSpeed, Vector3 point, string source)
    {
        float dmg = MomentumUtil.ImpactDamage(mass, intoSpeed) * impactScale;
        if (dmg < 0.5f || Time.time - lastImpactTime <= 0.1f) return;
        lastImpactTime = Time.time;

        Health health = GetComponent<Health>();
        if (health != null)
            health.TakeDamage(new DamageInfo(dmg, gameObject, DamageType.Impact, point,
                source + " at " + intoSpeed.ToString("F1") + " m/s"));
    }

    // ---------------------------------------------------------------- buffs
    /// <summary>
    /// Timed speed bonus. Same key refreshes instead of stacking. bonus 0.15 = +15% speed.
    /// New buffs also scale current horizontal momentum so the boost is instant.
    /// </summary>
    public void ApplySpeedBonus(string key, float bonus, float duration, float extraBhopGain = 0f)
    {
        if (!NetAuthority.IsLocallyControlled(gameObject)) return;
        Buff b;
        bool isNew = !buffs.TryGetValue(key, out b) || Time.time >= b.expiry;
        if (b == null)
        {
            b = new Buff();
            buffs[key] = b;
        }
        b.bonus = bonus;
        b.bhopGain = extraBhopGain;
        b.expiry = Time.time + duration;

        if (isNew)
        {
            playerVelocity.x *= 1f + bonus;
            playerVelocity.z *= 1f + bonus;
            Debug.Log("[Buff] " + name + " gained +" + (bonus * 100f).ToString("F0") + "% speed (" + key +
                      ", " + duration.ToString("F0") + " s" +
                      (extraBhopGain > 0f ? ", +" + (extraBhopGain * 100f).ToString("F0") + "% per hop" : "") + ")", this);
        }
        RecalcBuffs();
    }

    /// <summary>Seconds left of a timed speed bonus (0: not active).</summary>
    public float SpeedBonusRemaining(string key)
    {
        Buff b;
        return buffs.TryGetValue(key, out b) ? Mathf.Max(0f, b.expiry - Time.time) : 0f;
    }

    private void TickBuffs()
    {
        if (buffs.Count == 0) return;
        expiredKeys.Clear();
        foreach (KeyValuePair<string, Buff> kv in buffs)
            if (Time.time >= kv.Value.expiry) expiredKeys.Add(kv.Key);
        if (expiredKeys.Count == 0) return;
        for (int i = 0; i < expiredKeys.Count; i++)
        {
            buffs.Remove(expiredKeys[i]);
            Debug.Log("[Buff] " + name + "'s " + expiredKeys[i] + " speed buff ended", this);
        }
        RecalcBuffs();
    }

    private void RecalcBuffs()
    {
        buffSpeedBonus = 0f;
        buffBhopGain = 0f;
        foreach (KeyValuePair<string, Buff> kv in buffs)
        {
            buffSpeedBonus += kv.Value.bonus;
            buffBhopGain += kv.Value.bhopGain;
        }
    }

    /// <summary>Called on respawn.</summary>
    public void ResetVelocity()
    {
        playerVelocity = Vector3.zero;
        forcedMotion = false;
        coastUntil = 0f;
        airborneUntil = 0f;
        landingIsSafe = false;
        buffs.Clear();
        RecalcBuffs();
    }
}
