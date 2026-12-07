using UnityEngine;

/// <summary>Weapon moments that make a sound but are not shots (see Weapon.AnyCue).</summary>
public enum WeaponCue : byte { Reload, Equip, DryFire, Cook }

/// <summary>
/// Base for every weapon. Handles fire-rate cooldown, clip/reload and owner/aim lookup.
/// Subclasses override OnFire / OnAltFire (return true if a shot actually happened).
/// </summary>
public abstract class Weapon : MonoBehaviour
{
    [Header("Weapon")]
    public string weaponName;
    public float damage;
    [Tooltip("Shots (or swings) per second. 0 = no limit.")]
    public float fireRate = 1f;
    public bool canAltFire = false;

    [Header("Ammo (Clip Size 0 = unlimited)")]
    public int clipSize = 0;
    public float reloadTime = 1.5f;
    public bool reloadContinuesWhenHolstered = false;

    [Header("References (auto-found if left empty)")]
    public GameObject owner;
    public Camera playerCamera;
    public Transform firePoint;

    /// <summary>
    /// Multiplayer: true on other players' copies. A replica only replays its owner's actions for
    /// visuals (hits it simulates are ignored, see NetAuthority) and must not start anything itself.
    /// </summary>
    [System.NonSerialized] public bool isReplica;

    /// <summary>Weapon-specific moments other machines must replay (e.g. a grenade going off in hand).</summary>
    public event System.Action<Weapon, byte> CustomAction;

    /// <summary>
    /// (weapon, alt-fire) whenever any weapon actually shoots, swings or throws, on every machine that
    /// shows it (replicas included). Sounds and recoil shake listen to this.
    /// </summary>
    public static event System.Action<Weapon, bool> AnyShot;

    /// <summary>A reload starting, the weapon being brought up, an empty click, a grenade being cooked.</summary>
    public static event System.Action<Weapon, WeaponCue> AnyCue;
    private bool firingAlt;

    private int ammo;
    private bool ammoInitialized;
    private bool reloading;
    private float reloadEnd;
    private float nextFireTime;

    // ------------------------------------------------------------ lookups
    public GameObject Owner
    {
        get
        {
            if (owner == null) owner = FindOwner();
            return owner;
        }
    }

    protected virtual GameObject FindOwner()
    {
        playerMotor m = GetComponentInParent<playerMotor>();
        if (m != null) return m.gameObject;
        return transform.root.gameObject;
    }

    public playerMotor OwnerMotor
    {
        get
        {
            GameObject o = Owner;
            return o != null ? o.GetComponent<playerMotor>() : null;
        }
    }

    protected Transform AimTransform
    {
        get
        {
            if (playerCamera != null) return playerCamera.transform;
            playerMotor m = OwnerMotor;
            if (m != null && m.cameraTransform != null) return m.cameraTransform;
            if (Camera.main != null) return Camera.main.transform;
            return transform;
        }
    }

    protected Vector3 MuzzlePosition
    {
        get
        {
            if (firePoint != null) return firePoint.position;
            Transform a = AimTransform;
            return a.position + a.forward * 0.5f;
        }
    }

    // ------------------------------------------------------------ ammo
    public int CurrentAmmo
    {
        get
        {
            InitAmmo();
            return ammo;
        }
    }

    public bool IsReloading
    {
        get
        {
            UpdateReload();
            return reloading;
        }
    }

    public virtual string AmmoLabel
    {
        get
        {
            if (clipSize <= 0) return "";
            return IsReloading ? "reloading..." : CurrentAmmo + "/" + clipSize;
        }
    }

    private void InitAmmo()
    {
        if (!ammoInitialized)
        {
            ammo = clipSize;
            ammoInitialized = true;
        }
    }

    private void UpdateReload()
    {
        if (reloading && Time.time >= reloadEnd)
        {
            reloading = false;
            ammo = clipSize;
        }
    }

    /// <summary>Seconds until the next shot is allowed by the fire rate (0: now).</summary>
    public float NextShotIn { get { return Mathf.Max(0f, nextFireTime - Time.time); } }

    /// <summary>Seconds until the current reload finishes (0 if not reloading).</summary>
    public float ReloadRemaining
    {
        get { return IsReloading ? Mathf.Max(0f, reloadEnd - Time.time) : 0f; }
    }

    /// <summary>
    /// What the HUD ammo LCD shows. Returns false for weapons with no count (melee), which show "--".
    /// status is a short upper-case note (RELOAD 1.2, EMPTY, READY, ...) or "".
    /// </summary>
    public virtual bool GetAmmoDisplay(out int current, out int max, out string status)
    {
        current = 0;
        max = 0;
        status = "";
        if (clipSize <= 0) return false;

        current = CurrentAmmo;
        max = clipSize;
        if (IsReloading) status = "RELOAD " + ReloadRemaining.ToString("0.0");
        else if (current <= 0) status = "EMPTY";
        return true;
    }

    public void Reload()
    {
        InitAmmo();
        UpdateReload();
        if (clipSize <= 0 || reloading || ammo >= clipSize) return;
        reloading = true;
        reloadEnd = Time.time + reloadTime;
        RaiseCue(WeaponCue.Reload);
    }

    protected void RaiseCue(WeaponCue cue)
    {
        if (AnyCue != null) AnyCue(this, cue);
    }

    // ------------------------------------------------------------ firing
    protected virtual bool IsReady { get { return true; } }
    protected virtual int AmmoCost { get { return 1; } }
    protected virtual int AltAmmoCost { get { return 0; } }

    private bool CanTrigger()
    {
        UpdateReload();
        if (reloading || Time.time < nextFireTime) return false;
        if (!IsReady)
        {
            OnNotReady();
            return false;
        }
        return true;
    }

    /// <summary>Returns true if the press reached the weapon (it fired, started a swing, began cooking...).</summary>
    public bool Fire()
    {
        if (!CanTrigger()) return false;
        InitAmmo();
        if (clipSize > 0 && ammo < AmmoCost)
        {
            RaiseCue(WeaponCue.DryFire);
            Reload();
            return false;
        }
        if (OnFire()) RegisterShot(AmmoCost);
        return true;
    }

    /// <summary>Returns true if the alt-fire press reached the weapon.</summary>
    public bool altFire()
    {
        if (!canAltFire || !CanTrigger()) return false;
        InitAmmo();
        if (clipSize > 0 && ammo < AltAmmoCost) return false;
        if (AltFireNow()) RegisterShot(AltAmmoCost, true);
        return true;
    }

    private bool AltFireNow()
    {
        firingAlt = true;
        try { return OnAltFire(); }
        finally { firingAlt = false; }
    }

    public void FireReleased() { OnFireReleased(); }
    public void AltFireReleased() { OnAltFireReleased(); }

    // ------------------------------------------------------------ replay (multiplayer copies)
    /// <summary>Replays a press the owner's machine accepted. Skips cooldown/ammo checks (the owner already passed them).</summary>
    public void ReplayFire()
    {
        InitAmmo();
        if (OnFire()) RegisterShot(AmmoCost);
    }

    public void ReplayAltFire()
    {
        InitAmmo();
        if (AltFireNow()) RegisterShot(AltAmmoCost, true);
    }

    /// <summary>Raised on the owner's machine; other machines receive it in ReplayCustomAction.</summary>
    protected void RaiseCustomAction(byte code)
    {
        if (CustomAction != null) CustomAction(this, code);
    }

    public virtual void ReplayCustomAction(byte code) { }

    /// <summary>Spends ammo and starts the fire-rate cooldown. Called automatically when OnFire returns true.</summary>
    protected void RegisterShot(int ammoCost)
    {
        RegisterShot(ammoCost, firingAlt);
    }

    private void RegisterShot(int ammoCost, bool alt)
    {
        InitAmmo();
        if (clipSize > 0 && ammoCost > 0)
        {
            ammo = Mathf.Max(0, ammo - ammoCost);
            if (ammo <= 0) Reload();
        }
        if (fireRate > 0f) nextFireTime = Time.time + 1f / fireRate;
        if (AnyShot != null) AnyShot(this, alt);
    }

    // ------------------------------------------------------------ equip / holster
    public void Equip()
    {
        OnEquipped();
        RaiseCue(WeaponCue.Equip);
    }

    public void Holster()
    {
        if (reloading && !reloadContinuesWhenHolstered) reloading = false;
        OnHolstered();
    }

    // ------------------------------------------------------------ override points
    protected virtual void Awake() { }
    protected virtual bool OnFire() { return false; }
    protected virtual bool OnAltFire() { return false; }
    protected virtual void OnFireReleased() { }
    protected virtual void OnAltFireReleased() { }
    protected virtual void OnEquipped() { }
    protected virtual void OnHolstered() { }
    /// <summary>Called when fire/alt-fire is pressed but IsReady is false (e.g. an ability on cooldown).</summary>
    protected virtual void OnNotReady() { }
}
