using UnityEngine;

/// <summary>
/// Footsteps, jumps and landings for one player. Worked out from how the player moves, so the other
/// players' copies (which only follow the network) step too. Your own are flat and quieter; everyone
/// else's are positioned, so you can hear someone coming. Added to every player by CombatFeedback.
/// </summary>
public class Footsteps : MonoBehaviour
{
    const float MinStepGap = 0.2f;

    static readonly RaycastHit[] hits = new RaycastHit[6];

    playerMotor motor;
    CharacterController cc;
    Vector3 lastPos, velocity;
    bool started, grounded = true;
    float airTime, fallSpeed, stride, lastStep;

    void OnEnable()
    {
        motor = GetComponent<playerMotor>();
        cc = GetComponent<CharacterController>();
        started = false;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        // Dead (collision is switched off while hidden): start again from wherever they reappear
        if (cc != null && !cc.enabled) { started = false; return; }

        Vector3 p = transform.position;
        if (!started)
        {
            started = true;
            lastPos = p;
            velocity = Vector3.zero;
            grounded = true;
            airTime = 0f;
            stride = 0f;
            return;
        }
        Vector3 delta = p - lastPos;
        lastPos = p;
        if (delta.sqrMagnitude > 16f) { started = false; return; }   // teleported

        bool local = CombatFeedback.Instance != null && CombatFeedback.Instance.IsLocalPlayer(gameObject);
        Vector3 v = local && motor != null ? motor.playerVelocity : delta / dt;
        // Network copies move in small uneven steps: smooth those (the local motor's velocity is exact)
        velocity = local ? v : Vector3.Lerp(velocity, v, 1f - Mathf.Exp(-dt * 25f));
        bool g = local && motor != null ? motor.IsGrounded : OnGround();

        if (!g)
        {
            if (grounded && velocity.y > 2.5f) Play(SfxId.Jump, local, 1f);
            airTime += dt;
            fallSpeed = Mathf.Min(fallSpeed, velocity.y);
        }
        else
        {
            if (!grounded && airTime > 0.12f)
            {
                float impact = -fallSpeed;
                if (impact > 3f)
                {
                    Play(SfxId.Land, local, 0.35f + 0.65f * Mathf.InverseLerp(3f, 14f, impact));
                    lastStep = Time.time;
                }
                stride = 0f;
            }
            airTime = 0f;
            fallSpeed = 0f;

            float h = new Vector2(velocity.x, velocity.z).magnitude;
            if (h > 1.2f)
            {
                stride += h * dt;
                float length = Mathf.Lerp(1.4f, 2.6f, Mathf.InverseLerp(3f, 12f, h));
                if (stride >= length && Time.time - lastStep >= MinStepGap)
                {
                    stride = 0f;
                    lastStep = Time.time;
                    Play(SfxId.Footstep, local, 0.45f + 0.55f * Mathf.InverseLerp(2f, 10f, h));
                }
            }
            else stride = 1f;   // the first step after standing still comes quickly
        }
        grounded = g;
    }

    Vector3 Feet()
    {
        if (cc == null) return transform.position;
        return transform.TransformPoint(cc.center - Vector3.up * (cc.height * 0.5f));
    }

    bool OnGround()
    {
        Vector3 feet = Feet();
        int n = Physics.RaycastNonAlloc(feet + Vector3.up * 0.3f, Vector3.down, hits, 0.55f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (hits[i].collider != null && !hits[i].collider.transform.IsChildOf(transform)) return true;
        return false;
    }

    void Play(SfxId id, bool local, float volume)
    {
        if (local) Sfx.Local(id, volume * 0.75f);
        else Sfx.At(id, Feet(), volume);
    }
}
