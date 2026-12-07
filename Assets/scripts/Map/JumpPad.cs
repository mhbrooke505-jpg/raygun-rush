using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Step on it and get thrown up and forward. Each placed pad has its own Vertical Velocity (upward speed,
/// the same however you arrive) and Horizontal Velocity (added along the pad's forward / blue axis, the
/// yellow mark). The landing after a launch deals no fall damage.
///
/// Multiplayer: every machine checks only the players it controls (movement belongs to the player's
/// owner, see NetAuthority), so the pad needs no network object.
/// </summary>
public class JumpPad : MonoBehaviour
{
    [Header("Launch velocity (m/s)")]
    [Tooltip("Upward speed the pad gives. Replaces your vertical speed, so the launch is the same however you land on it. " +
             "12 m/s rises about 7.3 m (height = v² / 19.6).")]
    public float verticalVelocity = 12f;
    [Tooltip("Speed added along the pad's forward axis (the yellow mark). 0 = straight up.")]
    public float horizontalVelocity = 10f;
    [Tooltip("Keep the horizontal speed you arrived with and add to it (bunny hops and rocket jumps carry through). " +
             "Off: you leave the pad with exactly Horizontal Velocity.")]
    public bool keepMomentum = true;
    [Tooltip("The landing after a launch deals no fall damage.")]
    public bool safeLanding = true;

    [Header("Trigger zone (local space, above the pad)")]
    public Vector3 zoneCenter = new Vector3(0f, 0.6f, 0f);
    public Vector3 zoneSize = new Vector3(2.2f, 1.2f, 2.2f);
    [Tooltip("Seconds before the same player can be launched again.")]
    public float cooldown = 0.4f;

    [Header("Visuals (optional)")]
    [Tooltip("Pulses when someone is launched.")]
    public Transform glow;

    /// <summary>Raised on the machine that launched the player (pad, player).</summary>
    public static event System.Action<JumpPad, playerMotor> Launched;

    readonly Dictionary<playerMotor, float> lastLaunch = new Dictionary<playerMotor, float>();
    readonly Collider[] hits = new Collider[16];
    Vector3 glowScale;
    float pulse;

    /// <summary>How high Vertical Velocity carries a player under this gravity (m).</summary>
    public static float HeightForSpeed(float speed, float gravity)
    {
        return speed * speed / (2f * Mathf.Max(0.01f, Mathf.Abs(gravity)));
    }

    /// <summary>The horizontal velocity this pad adds (along its forward axis, flattened).</summary>
    public Vector3 HorizontalPush
    {
        get
        {
            Vector3 f = transform.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.0001f ? f.normalized * horizontalVelocity : Vector3.zero;
        }
    }

    void Awake()
    {
        if (glow != null) glowScale = glow.localScale;
    }

    void Update()
    {
        int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(zoneCenter), Vector3.Scale(zoneSize, Abs(transform.lossyScale)) * 0.5f,
            hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            playerMotor m = hits[i].GetComponentInParent<playerMotor>();
            if (m == null || !m.isActiveAndEnabled) continue;
            if (!NetAuthority.IsLocallyControlled(m.gameObject)) continue;
            Health h = m.GetComponent<Health>();
            if (h != null && h.IsDead) continue;
            float last;
            if (lastLaunch.TryGetValue(m, out last) && Time.time - last < cooldown) continue;
            // Still rising from this pad (or a rocket jump): don't add a second kick
            if (m.playerVelocity.y > verticalVelocity * 0.5f) continue;

            lastLaunch[m] = Time.time;
            m.Launch(verticalVelocity, HorizontalPush, keepMomentum, safeLanding);
            pulse = 1f;
            Sfx.At(SfxId.Jump, transform.position, 1f, 0.7f);
            if (Launched != null) Launched(this, m);
        }

        if (glow != null)
        {
            pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime * 3f);
            float idle = 1f + 0.05f * Mathf.Sin(Time.time * 4f);
            glow.localScale = glowScale * (idle + 0.35f * pulse);
        }
    }

    static Vector3 Abs(Vector3 v) { return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.5f);
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, transform.lossyScale);
        Gizmos.DrawWireCube(zoneCenter, zoneSize);
        Gizmos.matrix = Matrix4x4.identity;
        // Flight path back down to the pad's height, for a player arriving at a standstill
        float g = 9.8f;
        float vy = Mathf.Max(0f, verticalVelocity);
        Vector3 vh = HorizontalPush;
        Vector3 p = transform.position + Vector3.up * 0.2f;
        float total = Mathf.Max(0.1f, 2f * vy / g);
        for (int i = 1; i <= 20; i++)
        {
            float t = total * i / 20f;
            Vector3 q = transform.position + Vector3.up * 0.2f + vh * t + Vector3.up * (vy * t - 0.5f * g * t * t);
            Gizmos.DrawLine(p, q);
            p = q;
        }
    }
}
