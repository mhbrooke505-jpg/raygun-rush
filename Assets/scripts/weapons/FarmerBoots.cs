using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Farmer mobility passive. Instantly accelerates to fatal velocity in the look direction
/// (including upward) for a few seconds. At first the direction is locked and the camera speed capped; after that
/// the charge follows the view, and jumping hops out of it with all the speed kept (bunny hops carry on from there).
/// Head-on wall hits stop the charge and hurt; glancing hits and ramps slide.
/// </summary>
public class FarmerBoots : MonoBehaviour
{
    [Header("Activation")]
    [Tooltip("Only used when the player has no InputManagement; otherwise the rebindable ABILITY key (Settings > Controls) is used.")]
    public Key activationKey = Key.LeftShift;

    [Header("Charge")]
    public float duration = 3f;
    public float cooldown = 15f;
    [Tooltip("Camera speed while the direction is locked.")]
    [Range(0f, 1f)] public float lookSensitivityScale = 0.1f;
    [Tooltip("Seconds at the start with the direction locked and no jumping out.")]
    public float lockTime = 0.6f;
    [Tooltip("How fast the charge turns to where you look after that (degrees per second).")]
    public float turnRate = 150f;

    [Header("Walls")]
    [Tooltip("A wall hit with at least this fraction of the charge speed going into it ends the charge.")]
    [Range(0.1f, 1f)] public float wallStopFraction = 0.6f;
    [Tooltip("Impact damage multiplier while charging. A head-on hit at charge speed deals 300 x this " +
             "(0.4 = 120, survivable at the Farmer's 180 HP; 0.6 = 180 would kill outright).")]
    public float wallImpactScale = 0.4f;

    private playerMotor motor;
    private playerLook look;
    private InputManagement input;
    private bool charging;
    private float chargeEnd;
    private float cooldownEnd;
    private float chargeSpeed;
    private float lockEnd;
    private bool locked;

    public bool IsCharging { get { return charging; } }
    /// <summary>The first part of a charge, when you can't change direction yet.</summary>
    public bool IsLocked { get { return charging && locked; } }
    public float CooldownRemaining { get { return Mathf.Max(0f, cooldownEnd - Time.time); } }

    void Awake()
    {
        motor = GetComponentInParent<playerMotor>();
        look = GetComponentInParent<playerLook>();
        input = GetComponentInParent<InputManagement>();
    }

    void OnEnable()
    {
        if (motor != null) motor.WallHit += OnWallHit;
    }

    void OnDisable()
    {
        if (motor != null) motor.WallHit -= OnWallHit;
        if (charging) EndCharge(false);
    }

    void Update()
    {
        bool pressed = input != null
            ? input.AbilityPressedThisFrame
            : Keyboard.current != null && Keyboard.current[activationKey].wasPressedThisFrame;
        if (pressed) TryCharge();

        if (!charging) return;
        if (!motor.InForcedMotion) StopCharge();            // jumped out of it
        else if (Time.time >= chargeEnd) EndCharge(true);
        else if (locked && Time.time >= lockEnd)
        {
            locked = false;
            motor.FreeForcedMotion(turnRate);
            if (look != null) look.sensitivityScale = 1f;
        }
    }

    public void TryCharge()
    {
        if (motor == null || charging || Time.time < cooldownEnd) return;

        Transform aim = motor.cameraTransform != null ? motor.cameraTransform : motor.transform;
        Vector3 dir = aim.forward.normalized;

        chargeSpeed = MomentumUtil.FatalSpeed(motor.mass);
        bool upward = dir.y > 0.1f;
        motor.BeginForcedMotion(dir * chargeSpeed, upward);
        motor.impactScale = wallImpactScale;
        if (look != null) look.sensitivityScale = lookSensitivityScale;

        charging = true;
        locked = true;
        lockEnd = Time.time + lockTime;
        chargeEnd = Time.time + duration;
        cooldownEnd = Time.time + cooldown; // counted from activation
        Sfx.Local(SfxId.Charge, 0.9f);
    }

    private void EndCharge(bool keepMomentum)
    {
        if (motor != null) motor.EndForcedMotion(keepMomentum);
        StopCharge();
    }

    private void StopCharge()
    {
        charging = false;
        if (motor != null) motor.impactScale = 1f;
        if (look != null) look.sensitivityScale = 1f;
    }

    private void OnWallHit(float intoSpeed, Vector3 normal)
    {
        if (charging && intoSpeed >= wallStopFraction * chargeSpeed)
            EndCharge(false);
    }
}
