using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Rebindable keyboard / mouse controls. Every player's input (InputManagement) and the Settings
/// screen call Setup on their copy of the Player_Input actions: it adds the actions the asset lacks
/// (reload, class ability) and loads the player's saved keys. Gamepad bindings are left alone.
/// The Settings screen edits its own copy (EditAsset), saves it, and Changed tells the players to reload.
/// </summary>
public static class KeyBindings
{
    const string PrefKey = "rr.bindings";
    public const string ExtraMap = "Extra";
    public const string ReloadAction = ExtraMap + "/Reload";
    public const string AbilityAction = ExtraMap + "/Ability";

    public class Entry
    {
        public readonly string label, action, part;
        public Entry(string label, string action, string part = null)
        {
            this.label = label;
            this.action = action;
            this.part = part;
        }
    }

    /// <summary>What the Settings screen lists, in order (two columns of six).</summary>
    public static readonly Entry[] Entries =
    {
        new Entry("FORWARD", "OnFoot/movement", "up"),
        new Entry("BACK", "OnFoot/movement", "down"),
        new Entry("LEFT", "OnFoot/movement", "left"),
        new Entry("RIGHT", "OnFoot/movement", "right"),
        new Entry("JUMP", "OnFoot/Basic Jump"),
        new Entry("ABILITY", AbilityAction),
        new Entry("FIRE", "OnFoot/Fire"),
        new Entry("ALT-FIRE", "OnFoot/altFire"),
        new Entry("RELOAD", ReloadAction),
        new Entry("PRIMARY", "OnFoot/SwitchToPrimary"),
        new Entry("SECONDARY", "OnFoot/SwitchToSecondary"),
        new Entry("MELEE", "OnFoot/SwitchToMelee"),
    };

    /// <summary>Raised after the saved keys change.</summary>
    public static event System.Action Changed;

    static Player_Input editInput;
    static InputActionRebindingExtensions.RebindingOperation rebind;
    static int rebindEndFrame = -10;

    public static bool IsRebinding { get { return rebind != null; } }

    /// <summary>
    /// True while waiting for a key, and on the frame a wait ends: ESC cancels the wait,
    /// and the menus must not also treat that press as "back".
    /// </summary>
    public static bool EscapeBlocked { get { return IsRebinding || Time.frameCount - rebindEndFrame <= 1; } }

    // ---------------------------------------------------------------- setup
    /// <summary>Adds the extra actions and loads the saved keys. Call before the actions are enabled.</summary>
    public static void Setup(InputActionAsset asset)
    {
        if (asset == null) return;
        // Made in code, so nothing in a scene refers to it: keep scene loads from unloading it as "unused"
        asset.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        if (asset.FindActionMap(ExtraMap) == null)
        {
            // Built from text with fixed IDs: saved keys are matched to bindings by ID, so every copy needs the same ones
            InputActionMap[] maps = InputActionMap.FromJson(ExtraMapJson);
            if (maps.Length > 0) asset.AddActionMap(maps[0]);
        }
        Load(asset);
    }

    const string ExtraMapJson = @"{ ""maps"": [ {
        ""name"": ""Extra"", ""id"": ""5b7a2f0e-3c41-4d8e-9a61-7e2d1c9b4f10"",
        ""actions"": [
            { ""name"": ""Reload"", ""type"": ""Button"", ""id"": ""a3c1e9d2-6b84-4f0a-8d27-1e5b9c3f7a21"" },
            { ""name"": ""Ability"", ""type"": ""Button"", ""id"": ""c8e4b1f7-2d96-4a3c-b5e0-9f7a6d2c1b32"" } ],
        ""bindings"": [
            { ""name"": """", ""id"": ""e1d7a4c9-5f23-4b8e-a6c0-3d9b2f8e7c43"", ""path"": ""<Keyboard>/r"", ""action"": ""Reload"" },
            { ""name"": """", ""id"": ""f6b2c8e1-9a47-4d3f-8c15-2a7e5b9d4f54"", ""path"": ""<Keyboard>/leftShift"", ""action"": ""Ability"" } ]
    } ] }";

    /// <summary>Replaces the asset's key overrides with the saved ones. Disables it for a moment if it was on.</summary>
    public static void Load(InputActionAsset asset)
    {
        if (asset == null) return;
        List<InputActionMap> wasOn = new List<InputActionMap>();
        foreach (InputActionMap m in asset.actionMaps)
            if (m.enabled) { wasOn.Add(m); m.Disable(); }

        asset.RemoveAllBindingOverrides();
        string json = PlayerPrefs.GetString(PrefKey, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { asset.LoadBindingOverridesFromJson(json); }
            catch (System.Exception e) { Debug.LogWarning("[Keys] Saved key bindings could not be read, using the defaults: " + e.Message); }
        }
        foreach (InputActionMap m in wasOn) m.Enable();
    }

    /// <summary>The copy the Settings screen shows and edits.</summary>
    public static InputActionAsset EditAsset
    {
        get
        {
            if (editInput == null || editInput.asset == null)
            {
                editInput = new Player_Input();
                Setup(editInput.asset);
            }
            return editInput.asset;
        }
    }

    // ---------------------------------------------------------------- lookups
    /// <summary>Index of the entry's keyboard / mouse binding on its action, or -1.</summary>
    public static int BindingIndex(InputAction action, string part)
    {
        if (action == null) return -1;
        var bindings = action.bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            InputBinding b = bindings[i];
            if (b.isComposite) continue;
            if (part != null) { if (!b.isPartOfComposite || b.name != part) continue; }
            else if (b.isPartOfComposite) continue;
            string p = b.path ?? "";
            if (p.StartsWith("<Keyboard>") || p.StartsWith("<Mouse>")) return i;
        }
        return -1;
    }

    static bool Find(InputActionAsset asset, Entry e, out InputAction action, out int index)
    {
        action = asset != null ? asset.FindAction(e.action) : null;
        index = BindingIndex(action, e.part);
        return index >= 0;
    }

    /// <summary>The control path an entry is bound to right now (in the edit copy), e.g. "&lt;Keyboard&gt;/w".</summary>
    public static string PathOf(Entry e)
    {
        InputAction a;
        int i;
        return Find(EditAsset, e, out a, out i) ? a.bindings[i].effectivePath : "";
    }

    /// <summary>Key cap text: "W", "SPACE", "L-CLICK"...</summary>
    public static string KeyName(string path)
    {
        if (string.IsNullOrEmpty(path)) return "-";
        string lower = path.ToLowerInvariant();
        if (lower.Contains("mouse"))
        {
            if (lower.EndsWith("/leftbutton")) return "L-CLICK";
            if (lower.EndsWith("/rightbutton")) return "R-CLICK";
            if (lower.EndsWith("/middlebutton")) return "M-CLICK";
            if (lower.EndsWith("/backbutton")) return "MOUSE 4";
            if (lower.EndsWith("/forwardbutton")) return "MOUSE 5";
        }
        string s = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        return string.IsNullOrEmpty(s) ? path : s.ToUpperInvariant();
    }

    /// <summary>Key cap text for an entry in the saved bindings.</summary>
    public static string KeyName(Entry e) { return KeyName(PathOf(e)); }

    /// <summary>Key cap text for an action by name (e.g. KeyBindings.AbilityAction), for hints.</summary>
    public static string KeyName(string actionName, string part)
    {
        foreach (Entry e in Entries)
            if (e.action == actionName && e.part == part) return KeyName(e);
        return "-";
    }

    // ---------------------------------------------------------------- editing
    /// <summary>Waits for the next key or mouse button and binds it to the entry. ESC cancels.</summary>
    public static void StartRebind(Entry e, System.Action<bool> done)
    {
        CancelRebind();
        InputAction action;
        int index;
        if (!Find(EditAsset, e, out action, out index))
        {
            if (done != null) done(false);
            return;
        }
        string before = action.bindings[index].effectivePath;
        action.Disable();

        rebind = action.PerformInteractiveRebinding(index)
            .WithExpectedControlType("Button")
            .WithControlsHavingToMatchPath("<Keyboard>")
            .WithControlsHavingToMatchPath("<Mouse>")
            .WithControlsExcluding("<Keyboard>/anyKey")
            .WithControlsExcluding("<Mouse>/press")
            .WithControlsExcluding("<Pointer>/press")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.05f)
            .OnComplete(op => Finish(e, before, true, done))
            .OnCancel(op => Finish(e, before, false, done));
        rebind.Start();
    }

    public static void CancelRebind()
    {
        if (rebind != null) rebind.Cancel();
    }

    static void Finish(Entry e, string before, bool completed, System.Action<bool> done)
    {
        if (rebind != null)
        {
            rebind.Dispose();
            rebind = null;
        }
        rebindEndFrame = Time.frameCount;

        if (completed)
        {
            string now = PathOf(e);
            if (!SamePath(now, before))
            {
                // The key was already in use: the other control takes this one's old key (a swap)
                foreach (Entry other in Entries)
                {
                    if (other == e) continue;
                    InputAction a;
                    int i;
                    if (Find(EditAsset, other, out a, out i) && SamePath(a.bindings[i].effectivePath, now))
                        a.ApplyBindingOverride(i, before);
                }
                Save();
            }
        }
        if (done != null) done(completed);
    }

    static bool SamePath(string a, string b)
    {
        return string.Equals(Normalize(a), Normalize(b), System.StringComparison.OrdinalIgnoreCase);
    }

    static string Normalize(string p)
    {
        if (string.IsNullOrEmpty(p)) return "";
        // "/Keyboard/w" and "<Keyboard>/w" name the same key
        if (p.StartsWith("/")) { int s = p.IndexOf('/', 1); if (s > 0) p = "<" + p.Substring(1, s - 1) + ">" + p.Substring(s); }
        return p;
    }

    /// <summary>Puts every key back to the default.</summary>
    public static void ResetAll()
    {
        CancelRebind();
        EditAsset.RemoveAllBindingOverrides();
        PlayerPrefs.DeleteKey(PrefKey);
        PlayerPrefs.Save();
        if (Changed != null) Changed();
    }

    static void Save()
    {
        PlayerPrefs.SetString(PrefKey, EditAsset.SaveBindingOverridesAsJson());
        PlayerPrefs.Save();
        if (Changed != null) Changed();
    }
}
