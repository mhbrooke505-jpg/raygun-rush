using UnityEngine;

/// <summary>
/// A weapon in your own hands while it is equipped (HeroLoadout switches this object on and off): it comes up from
/// below and kicks, stabs, swings, is thrown, or (the cigarette) goes to the lips when used. Looks only. Built by CharacterBuilder.
/// The gas grenade and the Ray Burster have their own (HeldGrenade, HeldRayBurster).
/// </summary>
public class HeldWeapon : MonoBehaviour
{
    public enum Move { Gun, Thrust, Swing, Throw, Palm }

    [Tooltip("The weapon with the hands on it.")]
    public Transform model;
    [Tooltip("What leaves the hand when it is thrown. The hand goes on without it.")]
    public GameObject item;
    [Tooltip("A hand that does nothing but show (the Master's left).")]
    public Transform offHand;
    public Vector3 offRest, offAngles;
    [Tooltip("The forearm of the hand that swings: it turns in the wrist, its elbow stays near the side. Empty: stiff.")]
    public Transform arm;
    [Tooltip("The elbow and the wrist at rest, in camera space (m). See Settle.")]
    public Vector3 elbow, wrist;
    [Tooltip("Smoke rising from it while it is held still. Optional.")]
    public ParticleSystem wisp;
    public Move move;
    [Tooltip("Which of the player's weapons this is: 0 primary, 1 secondary, 2 melee.")]
    public int slot;
    [Tooltip("Where it is held, in camera space: right, up, forward (m).")]
    public Vector3 rest = new Vector3(0.24f, -0.24f, 0.6f);
    public Vector3 restAngles;
    [Tooltip("How long the move takes to get back to rest (s).")]
    public float duration = 0.45f;
    [Tooltip("When a thrown weapon leaves the hand (s): as long as the weapon itself waits to let go.")]
    public float release = 0.2f;
    [Tooltip("How hard a gun kicks.")]
    public float kick = 1f;

    Weapon weapon;
    float up, tip, since = 99f, force = 1f;
    const float Follow = 0.20f;         // a throwing hand goes on for this long

    void Awake() { Bind(); }

    void Bind()
    {
        HeroLoadout l = GetComponentInParent<HeroLoadout>();
        weapon = l != null ? l.GetWeapon(slot) : null;
    }

    void OnEnable()
    {
        Weapon.AnyShot += OnShot;
        up = tip = 0f;
        since = 99f;
        Pose(0f, since, 0f, 1f);
    }

    void OnDisable() { Weapon.AnyShot -= OnShot; }

    void OnShot(Weapon w, bool alt)
    {
        if (w != weapon) return;
        since = 0f;
        force = alt ? 1.5f : 1f;        // (the Master's alt fire is both barrels)
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        since += dt;
        bool have = true;
        if (move == Move.Throw && since > release + Follow)
        {
            have = CharacterModel.InHand(weapon);
            if (since - dt <= release + Follow) up = 0f;        // the next one comes up from below
        }
        if (!have) up = 0f;
        else up = Mathf.MoveTowards(up, 1f, dt * 4f);
        bool reloading = weapon != null && weapon.IsReloading && weapon.ReloadRemaining > 0.3f;
        tip = Mathf.MoveTowards(tip, reloading && since > 0.2f ? 1f : 0f, dt * 3.5f);
        Pose(up, since, tip, force);
    }

    static float Ease(float t) { return Mathf.SmoothStep(0f, 1f, t); }

    /// <summary>raised: 0 below the view, 1 in hand. t: seconds since it was used. reload: 0 to 1.</summary>
    public void Pose(float raised, float t, float reload, float strength)
    {
        if (model == null) return;
        float k = Mathf.Clamp01(t / duration), down = (1f - raised) * (1f - raised), r = Ease(reload);
        bool show = raised > 0f;
        Vector3 at = rest, turn = Vector3.zero;
        switch (move)
        {
            case Move.Gun:
            {
                // A fast jolt, then a slower return
                float j = strength * kick * (k < 0.12f ? Ease(k / 0.12f) : Mathf.Pow(Mathf.Clamp01(1f - (k - 0.12f) / 0.88f), 2.5f));
                at += new Vector3(0f, 0.012f, -0.075f) * j + new Vector3(-0.03f, -0.10f, 0f) * r;
                turn = new Vector3(-8f * j + 24f * r, -10f * r, 22f * r);
                break;
            }
            case Move.Thrust:
            {
                // Straight out along the crosshair: the hit lands 0.1 s in
                float o = t < 0.10f ? Ease(t / 0.10f) : 1f - Ease((t - 0.14f) / (duration - 0.14f));
                at = Vector3.Lerp(rest, new Vector3(0.07f, -0.20f, rest.z + 0.28f), o);
                turn = new Vector3(0f, 0f, 14f * o);
                break;
            }
            case Move.Swing:
            {
                // Up on the right, across and down to the left, back
                float s = t < 0.14f ? Ease(t / 0.14f) : 1f, back = Ease((t - 0.2f) / (duration - 0.2f));
                float o = t < duration ? Mathf.Sin(Mathf.Clamp01(t / 0.14f) * Mathf.PI) : 0f;
                at = Vector3.Lerp(Vector3.Lerp(rest, rest + new Vector3(-0.34f, -0.02f, 0.10f), s) + Vector3.up * (0.13f * o), rest, back);
                turn = Vector3.Lerp(new Vector3(22f, -62f, 58f) * s + new Vector3(-30f, 0f, 0f) * o, Vector3.zero, back);
                break;
            }
            case Move.Throw when strength > 1f:
            {
                // Not thrown but smoked: up to the lips, and the hand comes away without it (SmokedCigarette goes on from there)
                float lips = Ease(t / release), away = Ease((t - release) / Follow);
                at = Vector3.Lerp(Vector3.Lerp(rest, new Vector3(0.05f, -0.21f, 0.36f), lips), new Vector3(0.26f, -0.48f, 0.40f), away);
                turn = new Vector3(0f, 40f * lips, 0f);
                break;
            }
            case Move.Throw:
            {
                // Back over the shoulder, forward, let go, and the empty hand goes on down
                if (t < release)
                {
                    float back = Ease(t / (release * 0.6f)), on = Mathf.Clamp01((t - release * 0.55f) / (release * 0.45f));
                    on *= on;
                    at += new Vector3(0.05f, 0.13f, -0.14f) * back * (1f - on) + new Vector3(-0.14f, 0.10f, 0.22f) * on;
                    turn = new Vector3(-42f * back * (1f - on) + 14f * on, 0f, 10f * back * (1f - on) - 14f * on);
                }
                else if (t < release + Follow)
                {
                    float f = (t - release) / Follow;
                    at += Vector3.Lerp(new Vector3(-0.14f, 0.10f, 0.22f), new Vector3(-0.24f, -0.42f, 0.06f), Ease(f));
                    turn = Vector3.Lerp(new Vector3(14f, 0f, -14f), new Vector3(24f, 0f, -42f), Ease(f));
                }
                break;
            }
            case Move.Palm:
            {
                // Ready at the side, then straight out, the palm first
                float o = t < 0.10f ? Ease(t / 0.10f) : 1f - Ease((t - 0.15f) / (duration - 0.15f));
                at = Vector3.Lerp(rest, new Vector3(0.05f, -0.09f, 0.62f), o);
                turn = new Vector3(-38f * o, 0f, 0f);
                break;
            }
        }
        if (item != null)
        {
            bool gone = move == Move.Throw && t >= release && t < release + Follow;
            if (item.activeSelf == gone) item.SetActive(!gone);
        }
        if (wisp != null)
        {
            ParticleSystem.EmissionModule smoke = wisp.emission;
            smoke.enabled = raised >= 1f && t > duration;       // (a fast hand would leave a row of dots)
        }
        if (offHand != null)
        {
            offHand.localPosition = offRest + Vector3.down * (0.4f * down);
            offHand.localRotation = Quaternion.Euler(offAngles);
        }
        if (model.gameObject.activeSelf != show) model.gameObject.SetActive(show);
        model.localPosition = at + Vector3.down * (0.4f * down);
        model.localRotation = Quaternion.Euler(35f * down, 0f, 0f) * Quaternion.Euler(turn) * Quaternion.Euler(restAngles);
        if (arm != null)
        {
            Vector3 sunk = Vector3.down * (0.4f * down), moved = transform.InverseTransformPoint(arm.position) - sunk - wrist;
            arm.rotation = Quaternion.LookRotation(transform.TransformPoint(elbow + sunk + moved * 0.80f) - arm.position, transform.up);
        }
    }

    /// <summary>Takes the arm as it is at rest for the place of its elbow (CharacterBuilder).</summary>
    public void Settle(Transform forearm)
    {
        arm = null;
        Pose(1f, 99f, 0f, 1f);
        arm = forearm;
        wrist = transform.InverseTransformPoint(arm.position);
        elbow = transform.InverseTransformPoint(arm.position + arm.forward * 0.40f);
    }
}
