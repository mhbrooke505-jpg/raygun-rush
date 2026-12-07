using UnityEngine;
using TMPro;

public enum LoadoutAction : byte { Fire, FireRelease, AltFire, AltFireRelease, Custom }

public class HeroLoadout : MonoBehaviour
{
    [Header("Weapons")]
    public Weapon primaryWeapon;
    public Weapon secondaryWeapon;
    public Weapon meleeWeapon;

    [Header("Weapon Models (Visual)")]
    public GameObject primaryWeaponModel;
    public GameObject secondaryWeaponModel;
    public GameObject meleeWeaponModel;

    [Header("HUD (optional)")]
    public TextMeshProUGUI ammoText;

    /// <summary>
    /// Raised when this player's weapon use actually did something: (action, weapon slot 0-2, custom code).
    /// Multiplayer sends these to the other machines, which replay them with Replay().
    /// </summary>
    public event System.Action<LoadoutAction, byte, byte> ActionPerformed;

    private Weapon currentWeapon;
    private int currentWeaponIndex = 0; // 0 = primary, 1 = secondary, 2 = melee

    void Awake()
    {
        Subscribe(primaryWeapon);
        Subscribe(secondaryWeapon);
        Subscribe(meleeWeapon);
    }

    void OnDestroy()
    {
        Unsubscribe(primaryWeapon);
        Unsubscribe(secondaryWeapon);
        Unsubscribe(meleeWeapon);
    }

    void Subscribe(Weapon w) { if (w != null) w.CustomAction += OnWeaponCustomAction; }
    void Unsubscribe(Weapon w) { if (w != null) w.CustomAction -= OnWeaponCustomAction; }

    void Start()
    {
        // Start with primary weapon equipped by default (unless something already chose one)
        if (currentWeapon == null) SwitchToPrimary();
    }

    void Update()
    {
        if (ammoText != null)
        {
            ammoText.text = currentWeapon != null
                ? currentWeapon.weaponName + "  " + currentWeapon.AmmoLabel
                : "";
        }
    }

    public void SwitchToPrimary()
    {
        if (primaryWeapon != null) SetActiveWeapon(primaryWeapon, primaryWeaponModel, 0);
        else SwitchToSecondary();
    }

    public void SwitchToSecondary()
    {
        if (secondaryWeapon != null) SetActiveWeapon(secondaryWeapon, secondaryWeaponModel, 1);
        else SwitchToMelee();
    }

    public void SwitchToMelee()
    {
        if (meleeWeapon != null) SetActiveWeapon(meleeWeapon, meleeWeaponModel, 2);
    }

    /// <summary>0 = primary, 1 = secondary, 2 = melee.</summary>
    public void SwitchToIndex(int index)
    {
        if (index == 0) SwitchToPrimary();
        else if (index == 1) SwitchToSecondary();
        else SwitchToMelee();
    }

    public Weapon GetWeapon(int index)
    {
        return index == 0 ? primaryWeapon : index == 1 ? secondaryWeapon : index == 2 ? meleeWeapon : null;
    }

    private void SetActiveWeapon(Weapon weapon, GameObject weaponModel, int weaponIndex)
    {
        if (currentWeapon != null && currentWeapon != weapon) currentWeapon.Holster();

        // Deactivate all weapon models
        if (primaryWeaponModel != null) primaryWeaponModel.SetActive(false);
        if (secondaryWeaponModel != null) secondaryWeaponModel.SetActive(false);
        if (meleeWeaponModel != null) meleeWeaponModel.SetActive(false);

        bool changed = currentWeapon != weapon;
        currentWeapon = weapon;
        currentWeaponIndex = weaponIndex;

        if (weaponModel != null) weaponModel.SetActive(true);
        if (changed) weapon.Equip();
    }

    /// <summary>
    /// A game mode can take over the fire buttons (Sportsball: the ball carrier throws instead of shooting).
    /// Called with this loadout and the press/release; return true to keep it from reaching the weapon.
    /// </summary>
    public static System.Func<HeroLoadout, LoadoutAction, bool> FireOverride;

    bool Overridden(LoadoutAction action)
    {
        System.Func<HeroLoadout, LoadoutAction, bool> f = FireOverride;
        return f != null && f(this, action);
    }

    public void FireCurrentWeapon()
    {
        if (Overridden(LoadoutAction.Fire)) return;
        if (currentWeapon != null && currentWeapon.Fire()) Raise(LoadoutAction.Fire, 0);
    }

    public void ReleaseFireCurrentWeapon()
    {
        if (currentWeapon == null || Overridden(LoadoutAction.FireRelease)) return;
        currentWeapon.FireReleased();
        Raise(LoadoutAction.FireRelease, 0);
    }

    public void altFireCurrentWeapon()
    {
        if (Overridden(LoadoutAction.AltFire)) return;
        if (currentWeapon != null && currentWeapon.canAltFire && currentWeapon.altFire()) Raise(LoadoutAction.AltFire, 0);
    }

    public void ReleaseAltFireCurrentWeapon()
    {
        if (currentWeapon == null || !currentWeapon.canAltFire || Overridden(LoadoutAction.AltFireRelease)) return;
        currentWeapon.AltFireReleased();
        Raise(LoadoutAction.AltFireRelease, 0);
    }

    public void ReloadCurrentWeapon()
    {
        if (currentWeapon != null) currentWeapon.Reload();
    }

    private void Raise(LoadoutAction action, byte code)
    {
        if (ActionPerformed != null) ActionPerformed(action, (byte)currentWeaponIndex, code);
    }

    private void OnWeaponCustomAction(Weapon w, byte code)
    {
        int slot = w == primaryWeapon ? 0 : w == secondaryWeapon ? 1 : 2;
        if (ActionPerformed != null) ActionPerformed(LoadoutAction.Custom, (byte)slot, code);
    }

    /// <summary>Plays another machine's action on this copy of the player (visuals only, see NetAuthority).</summary>
    public void Replay(LoadoutAction action, byte slot, byte code)
    {
        if (slot != currentWeaponIndex || currentWeapon == null) SwitchToIndex(slot);
        Weapon w = GetWeapon(slot);
        if (w == null) return;
        switch (action)
        {
            case LoadoutAction.Fire: w.ReplayFire(); break;
            case LoadoutAction.FireRelease: w.FireReleased(); break;
            case LoadoutAction.AltFire: if (w.canAltFire) w.ReplayAltFire(); break;
            case LoadoutAction.AltFireRelease: if (w.canAltFire) w.AltFireReleased(); break;
            case LoadoutAction.Custom: w.ReplayCustomAction(code); break;
        }
    }

    /// <summary>Another player's copy: nobody looks through these eyes, so the weapons in front of them go.</summary>
    public void RemoveViewModels()
    {
        if (primaryWeaponModel != null) primaryWeaponModel.SetActive(false);
        if (secondaryWeaponModel != null) secondaryWeaponModel.SetActive(false);
        if (meleeWeaponModel != null) meleeWeaponModel.SetActive(false);
        primaryWeaponModel = secondaryWeaponModel = meleeWeaponModel = null;
    }

    // Getters for UI or other systems
    public Weapon GetCurrentWeapon() { return currentWeapon; }
    public int GetCurrentWeaponIndex() { return currentWeaponIndex; }
    public string GetCurrentWeaponName() { return currentWeapon != null ? currentWeapon.weaponName : "None"; }
}
