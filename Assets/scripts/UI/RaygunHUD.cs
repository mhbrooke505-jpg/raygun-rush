using TMPro;
using UnityEngine;

/// <summary>
/// Player HUD: heart-monitor health LCD (bottom left), raygun speed dial (bottom centre),
/// ammo LCD (bottom right) and a placeholder crosshair. Lives under the player prefab and
/// finds the player's motor / health / loadout automatically.
/// </summary>
public class RaygunHUD : MonoBehaviour
{
    [Header("Player (auto-found in parents if empty)")]
    public playerMotor motor;
    public Health health;
    public HeroLoadout loadout;

    [Header("Health")]
    public CardiographTrace cardiograph;
    public SevenSegmentDisplay healthDigits;
    public TextMeshProUGUI healthLabel;
    [Range(0f, 1f)] public float lowHealthBlink = 0.25f;

    [Header("Ammo")]
    public SevenSegmentDisplay ammoDigits;
    public SevenSegmentDisplay ammoMaxDigits;
    public TextMeshProUGUI ammoSlash;
    public TextMeshProUGUI weaponNameText;
    public TextMeshProUGUI ammoStatusText;

    [Header("Speed")]
    public NeedleDial speedDial;
    public SevenSegmentDisplay speedDigits;
    public TextMeshProUGUI speedBuffText;
    [Tooltip("Dial full scale as a multiple of the class's fatal speed.")]
    public float dialRangeOverFatal = 1.25f;
    public float speedSmoothing = 10f;

    [Header("Crosshair")]
    public Crosshair crosshair;

    [Header("LCD colours")]
    public Color lcdGreen = new Color(0.45f, 1f, 0.62f, 1f);
    public Color lcdAmber = new Color(1f, 0.78f, 0.25f, 1f);
    public Color lcdRed = new Color(1f, 0.28f, 0.22f, 1f);

    float smoothedSpeed;

    void Awake()
    {
        Bind();
    }

    /// <summary>Finds the player components (also usable from editor tools, where Awake does not run).</summary>
    public void Bind()
    {
        if (motor == null) motor = GetComponentInParent<playerMotor>();
        if (health == null) health = GetComponentInParent<Health>();
        if (loadout == null) loadout = GetComponentInParent<HeroLoadout>();
    }

    void LateUpdate()
    {
        Refresh(Time.deltaTime, Time.time);
    }

    /// <summary>Pushes the player's state into every display.</summary>
    public void Refresh(float dt, float time)
    {
        UpdateHealth(time);
        UpdateAmmo(time);
        UpdateSpeed(dt);
    }

    // ---------------------------------------------------------------- health
    void UpdateHealth(float time)
    {
        if (health == null) return;
        float max = Mathf.Max(1f, health.maxHealth);
        float hp = Mathf.Max(0f, health.currentHealth);
        float h01 = Mathf.Clamp01(hp / max);

        Color c = h01 > 0.5f ? Color.Lerp(lcdAmber, lcdGreen, (h01 - 0.5f) * 2f)
                             : Color.Lerp(lcdRed, lcdAmber, Mathf.Clamp01((h01 - 0.2f) / 0.3f));

        if (cardiograph != null)
        {
            cardiograph.health01 = h01;
            cardiograph.alive = !health.IsDead && hp > 0f;
            if (cardiograph.color != c) cardiograph.color = c;
        }

        bool blinkOff = h01 > 0f && h01 <= lowHealthBlink && Mathf.Repeat(time * 3f, 1f) > 0.6f;
        if (healthDigits != null)
        {
            healthDigits.SetText(Mathf.CeilToInt(hp).ToString());
            healthDigits.SetColors(blinkOff ? Dim(c) : c);
        }
        if (healthLabel != null) healthLabel.color = c;
    }

    // ---------------------------------------------------------------- ammo
    void UpdateAmmo(float time)
    {
        Weapon w = loadout != null ? loadout.GetCurrentWeapon() : null;

        if (weaponNameText != null)
        {
            string n = w != null && !string.IsNullOrEmpty(w.weaponName) ? w.weaponName.ToUpperInvariant() : "";
            if (weaponNameText.text != n) weaponNameText.text = n;
        }

        int cur = 0, max = 0;
        string status = "";
        bool counted = w != null && w.GetAmmoDisplay(out cur, out max, out status);
        if (!counted) { cur = 0; max = 0; status = w != null ? "MELEE" : ""; }

        Color c = lcdGreen;
        if (counted && (cur <= 0 || w.IsReloading)) c = lcdRed;
        else if (counted && max > 1 && cur <= Mathf.Max(1, max / 4)) c = lcdAmber;
        bool blink = counted && w.IsReloading && Mathf.Repeat(time * 2.5f, 1f) > 0.55f;

        if (ammoDigits != null)
        {
            ammoDigits.SetText(counted ? cur.ToString() : "--");
            ammoDigits.SetColors(blink ? Dim(c) : c);
        }
        if (ammoMaxDigits != null)
        {
            ammoMaxDigits.SetText(counted ? max.ToString() : "--");
            ammoMaxDigits.SetColors(lcdGreen);
        }
        if (ammoSlash != null) ammoSlash.color = lcdGreen;
        if (ammoStatusText != null)
        {
            if (ammoStatusText.text != status) ammoStatusText.text = status;
            ammoStatusText.color = c;
        }
    }

    // ---------------------------------------------------------------- speed
    void UpdateSpeed(float dt)
    {
        if (motor == null) return;
        float speed = motor.CurrentSpeed;
        smoothedSpeed = dt > 0f ? Mathf.Lerp(smoothedSpeed, speed, 1f - Mathf.Exp(-speedSmoothing * dt)) : speed;

        float fatal = Mathf.Max(0.01f, motor.FatalSpeed);
        float range = fatal * dialRangeOverFatal;

        if (speedDial != null)
        {
            speedDial.fatalFraction = 1f / dialRangeOverFatal;
            speedDial.safeFraction = GameConstants.ImpactSafeRatio / dialRangeOverFatal;
            speedDial.value01 = Mathf.Clamp(smoothedSpeed / range, 0f, 1.1f);
        }

        bool fatalNow = smoothedSpeed >= fatal;
        bool hurtNow = smoothedSpeed >= fatal * GameConstants.ImpactSafeRatio;
        Color c = fatalNow ? lcdRed : hurtNow ? lcdAmber : lcdGreen;
        if (speedDigits != null)
        {
            speedDigits.SetText(Mathf.Min(smoothedSpeed, 99.9f).ToString("0.0"));
            speedDigits.SetColors(c);
        }

        if (speedBuffText != null)
        {
            string b = motor.SpeedBonus > 0.001f ? "+" + Mathf.RoundToInt(motor.SpeedBonus * 100f) + "%" : "";
            if (speedBuffText.text != b) speedBuffText.text = b;
        }
    }

    static Color Dim(Color c)
    {
        return new Color(c.r, c.g, c.b, c.a * 0.15f);
    }
}
