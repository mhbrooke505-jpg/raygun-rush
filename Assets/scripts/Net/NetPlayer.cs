using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

/// <summary>
/// The networked side of a player. The owning machine drives the character (input, camera, HUD);
/// every other machine shows a copy that follows the owner's transform and replays its weapon use.
/// The host owns identity (name, class) and the score.
/// </summary>
[DisallowMultipleComponent]
public class NetPlayer : NetworkBehaviour
{
    public static NetPlayer Local { get; private set; }
    public static readonly List<NetPlayer> All = new List<NetPlayer>();
    /// <summary>Raised on each machine when its own player appears.</summary>
    public static event System.Action<NetPlayer> LocalPlayerSpawned;

    // Host-written identity and score
    public readonly NetworkVariable<FixedString64Bytes> playerName = new NetworkVariable<FixedString64Bytes>();
    public readonly NetworkVariable<byte> classIndex = new NetworkVariable<byte>();
    public readonly NetworkVariable<int> kills = new NetworkVariable<int>();
    public readonly NetworkVariable<int> deaths = new NetworkVariable<int>();
    /// <summary>0 = no team (free-for-all), 1 = Red, 2 = Blue. Set by the host in team modes.</summary>
    public readonly NetworkVariable<byte> team = new NetworkVariable<byte>();

    // Owner-written presentation state
    readonly NetworkVariable<float> pitch = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    readonly NetworkVariable<byte> weaponSlot = new NetworkVariable<byte>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    /// <summary>Menus set this to take the mouse and keyboard away from the character.</summary>
    public static bool ControlsBlocked { get; set; }

    playerMotor motor;
    InputManagement input;
    HeroLoadout loadout;
    Health health;
    FarmerBoots boots;
    Camera cam;
    AudioListener listener;
    RaygunHUD hud;
    NetworkTransform netTransform;
    CharacterController cc;
    TextMeshPro nameplate;
    Vector3 lastPosition;
    bool controlsOn = true;
    bool wasDead;

    public string DisplayName
    {
        get
        {
            string n = playerName.Value.ToString();
            return string.IsNullOrEmpty(n) ? "Player " + OwnerClientId : n;
        }
    }

    public string ClassName
    {
        get
        {
            ClassRoster r = ClassRoster.Load();
            ClassRoster.Entry e = r != null ? r.Get(classIndex.Value) : null;
            return e != null ? e.displayName : "?";
        }
    }

    public bool IsDead { get { return health != null && health.IsDead; } }
    public int Team { get { return team.Value; } }
    public Health Health { get { return health; } }
    public playerMotor Motor { get { return motor; } }
    public HeroLoadout Loadout { get { return loadout; } }

    void Awake()
    {
        motor = GetComponent<playerMotor>();
        input = GetComponent<InputManagement>();
        loadout = GetComponent<HeroLoadout>();
        health = GetComponent<Health>();
        boots = GetComponentInChildren<FarmerBoots>(true);
        netTransform = GetComponent<NetworkTransform>();
        cc = GetComponent<CharacterController>();
        playerLook look = GetComponent<playerLook>();
        cam = look != null && look.cam != null ? look.cam : GetComponentInChildren<Camera>(true);
        listener = cam != null ? cam.GetComponent<AudioListener>() : GetComponentInChildren<AudioListener>(true);
        hud = GetComponentInChildren<RaygunHUD>(true);
    }

    bool hasInit;
    string initName;
    int initClass, initKills, initDeaths, initTeam;

    /// <summary>Host: call before Spawn. The values are written as the object spawns, so everyone receives them with it.</summary>
    public void ServerInit(string displayName, int classIdx, int killCount, int deathCount, int teamId = 0)
    {
        hasInit = true;
        initTeam = teamId;
        initName = displayName;
        initClass = classIdx;
        initKills = killCount;
        initDeaths = deathCount;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer && hasInit)
        {
            playerName.Value = NetHealth.ToFixed64(initName);
            classIndex.Value = (byte)Mathf.Clamp(initClass, 0, 255);
            kills.Value = initKills;
            deaths.Value = initDeaths;
            team.Value = (byte)Mathf.Clamp(initTeam, 0, 255);
            hasInit = false;
        }
        ApplyTeam();
        team.OnValueChanged += OnTeamChanged;
        All.Add(this);
        lastPosition = transform.position;
        name = DisplayName + " (" + ClassName + ")";

        if (IsOwner)
        {
            Local = this;
            // Netcode moves the new object to its spawn point after creating it, but a CharacterController
            // remembers where it was created until it is switched off and on
            if (cc != null && cc.enabled) { cc.enabled = false; cc.enabled = true; }
            if (loadout != null) loadout.ActionPerformed += OnLocalAction;
            SetControls(true);
            if (LocalPlayerSpawned != null) LocalPlayerSpawned(this);
        }
        else
        {
            SetupReplica();
        }
    }

    public override void OnNetworkDespawn()
    {
        team.OnValueChanged -= OnTeamChanged;
        All.Remove(this);
        if (loadout != null) loadout.ActionPerformed -= OnLocalAction;
        if (Local == this) Local = null;
    }

    /// <summary>Someone else's player on this machine: no input, camera, sound listener or HUD; a name tag instead.</summary>
    void SetupReplica()
    {
        if (input != null) input.enabled = false;
        if (boots != null) boots.enabled = false;
        if (cam != null) cam.enabled = false;
        if (listener != null) listener.enabled = false;
        if (hud != null) hud.gameObject.SetActive(false);
        foreach (Weapon w in GetComponentsInChildren<Weapon>(true)) w.isReplica = true;
        if (loadout != null) loadout.RemoveViewModels();
        CharacterModel body = GetComponentInChildren<CharacterModel>(true);
        if (body != null) body.ShowToOthers();
        CreateNameplate();
    }

    void CreateNameplate()
    {
        GameObject go = new GameObject("Nameplate");
        go.transform.SetParent(transform, false);
        float top = cc != null ? cc.center.y + cc.height * 0.5f : 1f;
        go.transform.localPosition = new Vector3(0f, top + 0.45f, 0f);
        nameplate = go.AddComponent<TextMeshPro>();
        nameplate.alignment = TextAlignmentOptions.Center;
        nameplate.fontSize = 3f;
        nameplate.textWrappingMode = TextWrappingModes.NoWrap;
        nameplate.rectTransform.sizeDelta = new Vector2(6f, 1f);
        nameplate.outlineWidth = 0.2f;
        nameplate.outlineColor = new Color32(0, 0, 0, 200);
        RefreshNameplate();
    }

    // ---------------------------------------------------------------- team
    void OnTeamChanged(byte before, byte after) { ApplyTeam(); }

    /// <summary>Mirror the networked team into TeamMember (friendly fire, capture points) on this machine.</summary>
    void ApplyTeam()
    {
        TeamMember tm = GetComponent<TeamMember>();
        if (tm == null) tm = gameObject.AddComponent<TeamMember>();
        tm.teamId = team.Value;
    }

    /// <summary>Host: move this player to another team (they keep playing where they are).</summary>
    public void ServerSetTeam(int teamId)
    {
        if (!IsServer) return;
        team.Value = (byte)Mathf.Clamp(teamId, 0, 255);
        ApplyTeam();
    }

    void RefreshNameplate()
    {
        if (nameplate == null) return;
        int tid = team.Value;
        string nameText = tid != 0 ? "<color=#" + ColorUtility.ToHtmlStringRGB(TeamMember.TextColorOf(tid)) + ">" + DisplayName + "</color>" : DisplayName;
        string t = nameText + "\n<size=70%><color=#F7C724>" + ClassName.ToUpperInvariant() + "</color></size>";
        if (nameplate.text != t) nameplate.text = t;
    }

    // ---------------------------------------------------------------- per frame
    void Update()
    {
        if (!IsSpawned) return;
        if (IsOwner)
        {
            bool dead = IsDead;
            if (dead && !wasDead && loadout != null && loadout.GetCurrentWeapon() != null)
                loadout.GetCurrentWeapon().Holster();   // drop a cooking grenade, cancel a burst...
            wasDead = dead;
            SetControls(!ControlsBlocked && !dead);
        }
        else
        {
            // Estimate the copy's velocity from its movement (thrown grenades inherit it, melee reads it)
            float dt = Time.deltaTime;
            if (dt > 0f && motor != null)
            {
                Vector3 v = (transform.position - lastPosition) / dt;
                if (v.sqrMagnitude > 10000f) v = Vector3.zero;   // teleported
                motor.playerVelocity = Vector3.Lerp(motor.playerVelocity, v, 1f - Mathf.Exp(-12f * dt));
            }
            lastPosition = transform.position;
        }
    }

    void LateUpdate()
    {
        if (!IsSpawned) return;
        if (IsOwner)
        {
            if (cam != null)
            {
                float x = cam.transform.localEulerAngles.x;
                if (x > 180f) x -= 360f;
                if (Mathf.Abs(x - pitch.Value) > 0.25f) pitch.Value = x;
            }
            if (loadout != null)
            {
                byte slot = (byte)loadout.GetCurrentWeaponIndex();
                if (slot != weaponSlot.Value) weaponSlot.Value = slot;
            }
        }
        else
        {
            if (cam != null) cam.transform.localRotation = Quaternion.Euler(pitch.Value, 0f, 0f);
            if (loadout != null && loadout.GetCurrentWeaponIndex() != weaponSlot.Value) loadout.SwitchToIndex(weaponSlot.Value);
            if (nameplate != null)
            {
                RefreshNameplate();
                Camera view = Camera.main;
                if (view != null) nameplate.transform.rotation = Quaternion.LookRotation(nameplate.transform.position - view.transform.position);
            }
        }
    }

    void SetControls(bool on)
    {
        if (on == controlsOn && input != null && input.enabled == on) return;
        controlsOn = on;
        if (input != null) input.enabled = on;
        if (boots != null) boots.enabled = on;
    }

    // ---------------------------------------------------------------- weapon replication
    void OnLocalAction(LoadoutAction action, byte slot, byte code)
    {
        if (!IsSpawned || !IsOwner) return;
        Transform aim = cam != null ? cam.transform : transform;
        ActionServerRpc((byte)action, slot, code, aim.rotation);
    }

    [ServerRpc]
    void ActionServerRpc(byte action, byte slot, byte code, Quaternion aim)
    {
        if (action > (byte)LoadoutAction.Custom || slot > 2) return;
        ActionClientRpc(action, slot, code, aim);
    }

    /// <summary>How many other players' weapon actions this machine has replayed (diagnostics).</summary>
    public static int RemoteActionsReplayed { get; private set; }

    [ClientRpc]
    void ActionClientRpc(byte action, byte slot, byte code, Quaternion aim)
    {
        if (IsOwner || loadout == null) return;
        RemoteActionsReplayed++;
        if (cam != null) cam.transform.rotation = aim;      // aim exactly where the owner aimed
        loadout.Replay((LoadoutAction)action, slot, code);
    }

    // ---------------------------------------------------------------- class change
    public void RequestClass(int index)
    {
        if (IsOwner) ChangeClassServerRpc((byte)Mathf.Clamp(index, 0, 255));
    }

    [ServerRpc]
    void ChangeClassServerRpc(byte index)
    {
        GameSession s = GameSession.Instance;
        if (s != null) s.ServerChangeClass(OwnerClientId, index);
    }

    // ---------------------------------------------------------------- teleport (respawn)
    /// <summary>Host: move this player. Only the owner may move an owner-driven transform, so ask it.</summary>
    public void ServerTeleport(Vector3 position, Quaternion rotation)
    {
        if (!IsServer) return;
        if (IsOwner) OwnerTeleport(position, rotation);
        else
        {
            ClientRpcParams p = new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new ulong[] { OwnerClientId } }
            };
            TeleportClientRpc(position, rotation, p);
        }
    }

    [ClientRpc]
    void TeleportClientRpc(Vector3 position, Quaternion rotation, ClientRpcParams p = default)
    {
        if (IsOwner) OwnerTeleport(position, rotation);
    }

    void OwnerTeleport(Vector3 position, Quaternion rotation)
    {
        if (cc != null) cc.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        if (netTransform != null && netTransform.IsSpawned && netTransform.CanCommitToTransform)
            netTransform.Teleport(position, rotation, transform.localScale);
        if (cc != null) cc.enabled = true;
        if (motor != null) motor.ResetVelocity();
        lastPosition = position;
    }
}
