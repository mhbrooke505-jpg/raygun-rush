using UnityEngine;
using UnityEngine.InputSystem;

public class InputManagement : MonoBehaviour
{
    private Player_Input playerInput;
    private Player_Input.OnFootActions onFoot;
    private InputActionMap extra;
    private InputAction reload;
    private InputAction ability;
    private playerMotor motor;
    private playerLook look;
    private HeroLoadout heroLoadout;
    private bool jumpHeld = false;

    /// <summary>True on the frame the class ability key (Farmer charge, default Left Shift) is pressed.</summary>
    public bool AbilityPressedThisFrame { get { return ability != null && ability.enabled && ability.WasPressedThisFrame(); } }

    void Awake()
    {
        playerInput = new Player_Input();
        // Reload / ability actions and the player's own keys (Settings > Controls)
        KeyBindings.Setup(playerInput.asset);
        onFoot = playerInput.OnFoot;
        extra = playerInput.asset.FindActionMap(KeyBindings.ExtraMap);
        reload = playerInput.asset.FindAction(KeyBindings.ReloadAction);
        ability = playerInput.asset.FindAction(KeyBindings.AbilityAction);
        motor = GetComponent<playerMotor>();
        look = GetComponent<playerLook>();
        heroLoadout = GetComponent<HeroLoadout>();

        // Jump input
        onFoot.BasicJump.performed += ctx =>
        {
            motor.BasicJump();
            jumpHeld = true;
        };
        onFoot.BasicJump.canceled += ctx =>
        {
            jumpHeld = false;
        };

        // Fire: press and release (release is needed for cooking grenades)
        onFoot.Fire.performed += ctx => { if (heroLoadout != null) heroLoadout.FireCurrentWeapon(); };
        onFoot.Fire.canceled += ctx => { if (heroLoadout != null) heroLoadout.ReleaseFireCurrentWeapon(); };
        onFoot.altFire.performed += ctx => { if (heroLoadout != null) heroLoadout.altFireCurrentWeapon(); };
        onFoot.altFire.canceled += ctx => { if (heroLoadout != null) heroLoadout.ReleaseAltFireCurrentWeapon(); };

        // Weapon slots and reload
        onFoot.SwitchToPrimary.performed += ctx => { if (heroLoadout != null) heroLoadout.SwitchToPrimary(); };
        onFoot.SwitchToSecondary.performed += ctx => { if (heroLoadout != null) heroLoadout.SwitchToSecondary(); };
        onFoot.SwitchToMelee.performed += ctx => { if (heroLoadout != null) heroLoadout.SwitchToMelee(); };
        if (reload != null) reload.performed += ctx => { if (heroLoadout != null) heroLoadout.ReloadCurrentWeapon(); };

        KeyBindings.Changed += OnKeysChanged;
    }

    void OnDestroy()
    {
        KeyBindings.Changed -= OnKeysChanged;
        if (playerInput != null) playerInput.Dispose();
    }

    private void OnKeysChanged()
    {
        if (playerInput != null) KeyBindings.Load(playerInput.asset);
    }

    void FixedUpdate()
    {
        motor.ProcessMove(onFoot.movement.ReadValue<Vector2>(), jumpHeld);
    }

    void LateUpdate()
    {
        look.processLook(onFoot.look.ReadValue<Vector2>());
    }

    private void OnEnable()
    {
        onFoot.Enable();
        if (extra != null) extra.Enable();
    }

    private void OnDisable()
    {
        onFoot.Disable();
        if (extra != null) extra.Disable();
        jumpHeld = false;
    }
}
