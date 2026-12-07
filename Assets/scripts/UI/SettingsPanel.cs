using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The Settings screen, shared by the main menu and the in-game pause menu. Three tabs:
///   CONTROLS - mouse sensitivity, invert-Y and every key (click a key cap, press the new key)
///   PICTURE  - resolution and display mode (with APPLY), VSync, field of view, screen shake, damage numbers, hit markers
///   SOUND    - master, effects and interface volume, 3D audio (the head model, for headphones)
/// Everything but the picture applies at once and is saved (GameSettings / KeyBindings).
/// </summary>
public class SettingsPanel : MonoBehaviour
{
    public enum Tab { Controls, Picture, Sound }

    const float RowW = 1040f, RowH = 50f, LabelW = 330f, Pitch = 62f;

    class KeyRow
    {
        public KeyBindings.Entry entry;
        public Button button;
    }

    Tab tab;
    readonly Button[] tabButtons = new Button[3];
    readonly GameObject[] pages = new GameObject[3];
    readonly List<KeyRow> keyRows = new List<KeyRow>();
    Button resetKeys;
    GameObject blocker;
    TextMeshProUGUI blockerTitle;
    bool waitForRelease;
    System.Action onBack;

    // Picture
    readonly List<Vector2Int> resolutions = new List<Vector2Int>();
    readonly List<FullScreenMode> modes = new List<FullScreenMode>();
    int resIndex, modeIndex, appliedRes, appliedMode;
    TextMeshProUGUI resText, modeText, fovNote;
    Button applyButton;
    float lastPreviewSound;

    public Tab Current { get { return tab; } }

    /// <summary>Builds the panel (1240 x 860, centred) under parent. onBack runs when BACK is pressed.</summary>
    public static SettingsPanel Build(Transform parent, System.Action onBack)
    {
        RectTransform panel = UiFactory.Rect(parent, "Settings Panel", new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(1240f, 860f));
        UiFactory.Panel(panel, 96f);
        SettingsPanel p = panel.gameObject.AddComponent<SettingsPanel>();
        p.onBack = onBack;
        p.BuildAll(panel);
        return p;
    }

    void BuildAll(RectTransform panel)
    {
        Vector2 top = new Vector2(0.5f, 1f);
        UiFactory.Heading(panel, "Title", "SETTINGS", 44f, Retro.Cream, top, new Vector2(0f, -22f), new Vector2(800f, 56f), TextAlignmentOptions.Center, 16f);

        string[] names = { "CONTROLS", "PICTURE", "SOUND" };
        for (int i = 0; i < 3; i++)
        {
            Tab t = (Tab)i;
            tabButtons[i] = UiFactory.Button(panel, names[i] + " Tab", names[i], top, new Vector2((i - 1) * 320f, -116f), new Vector2(300f, 58f),
                () => ShowTab(t), UiFactory.ButtonStyle.Secondary, 24f);
        }

        pages[0] = BuildControls(panel);
        pages[1] = BuildPicture(panel);
        pages[2] = BuildSound(panel);

        UiFactory.Button(panel, "Back", "BACK", new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(300f, 70f),
            Back, UiFactory.ButtonStyle.Primary, 28f);
        resetKeys = UiFactory.Button(panel, "Default Keys", "DEFAULT KEYS", new Vector2(0f, 0f), new Vector2(48f, 40f), new Vector2(260f, 58f),
            ResetKeys, UiFactory.ButtonStyle.Danger, 20f);

        BuildBlocker(panel);
        ShowTab(Tab.Controls);
    }

    RectTransform Page(RectTransform panel, string name)
    {
        return UiFactory.Rect(panel, name, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(RowW, 540f));
    }

    // ================================================================== CONTROLS
    GameObject BuildControls(RectTransform panel)
    {
        RectTransform page = Page(panel, "Controls Page");
        Vector2 top = new Vector2(0.5f, 1f);
        UiFactory.SliderRow(page, "Sensitivity", "MOUSE SENSITIVITY", top, new Vector2(0f, 0f), RowW, RowH, LabelW,
            GameSettings.MinSensitivity, GameSettings.MaxSensitivity, 0.05f,
            () => GameSettings.LookSensitivity, v => GameSettings.LookSensitivity = v, v => v.ToString("0.00") + "x");
        UiFactory.ToggleRow(page, "Invert Y", "INVERT MOUSE Y", top, new Vector2(0f, -Pitch), RowW, RowH, LabelW,
            () => GameSettings.InvertY, v => GameSettings.InvertY = v);

        RectTransform rule = UiFactory.Rect(page, "Rule", top, new Vector2(0f, -140f), new Vector2(RowW, 1.5f));
        UiFactory.Solid(rule, new Color(0.95f, 0.90f, 0.80f, 0.3f));
        UiFactory.Heading(page, "Keys Label", "KEYS", 22f, Retro.Mustard, new Vector2(0f, 1f), new Vector2(0f, -152f), new Vector2(200f, 30f),
            TextAlignmentOptions.Left, 8f);
        UiFactory.Text(page, "Keys Hint", "Click a key, then press the new one  ·  ESC cancels  ·  a key already in use swaps over", 17f,
            new Color(0.95f, 0.90f, 0.80f, 0.6f), new Vector2(1f, 1f), new Vector2(0f, -156f), new Vector2(800f, 26f), TextAlignmentOptions.Right);

        int half = (KeyBindings.Entries.Length + 1) / 2;
        for (int i = 0; i < KeyBindings.Entries.Length; i++)
        {
            KeyBindings.Entry e = KeyBindings.Entries[i];
            int col = i / half, row = i % half;
            float x = col == 0 ? 0f : RowW * 0.5f + 30f;
            float y = -198f - row * 56f;
            Vector2 tl = new Vector2(0f, 1f);
            UiFactory.Heading(page, e.label + " Label", e.label, 20f, Retro.Cream, tl, new Vector2(x, y - 6f), new Vector2(220f, 36f),
                TextAlignmentOptions.Left, 4f);
            KeyRow k = new KeyRow { entry = e };
            k.button = UiFactory.Button(page, e.label + " Key", "", tl, new Vector2(x + 230f, y), new Vector2(250f, 46f),
                () => Listen(k), UiFactory.ButtonStyle.Key, 22f);
            TextMeshProUGUI label = k.button.GetComponentInChildren<TextMeshProUGUI>();
            label.characterSpacing = 2f;
            keyRows.Add(k);
        }
        RefreshKeys();
        return page.gameObject;
    }

    void BuildBlocker(RectTransform panel)
    {
        RectTransform b = UiFactory.Fill(panel, "Press A Key", 6f, 6f, 6f, 6f);
        UiFactory.Solid(b, new Color(0.03f, 0.04f, 0.08f, 0.86f), true);
        RectTransform sign = UiFactory.Rect(b, "Sign", new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(760f, 190f));
        UiFactory.Panel(sign, 0f, 18f).frameColor = Retro.Mustard;
        blockerTitle = UiFactory.Heading(sign, "Title", "", 34f, Retro.Mustard, new Vector2(0.5f, 0.5f), new Vector2(0f, 24f),
            new Vector2(700f, 50f), TextAlignmentOptions.Center, 8f);
        UiFactory.Text(sign, "Sub", "Press a key or mouse button  ·  ESC cancels", 21f, Retro.Cream, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -36f), new Vector2(700f, 34f), TextAlignmentOptions.Center);
        blocker = b.gameObject;
        blocker.SetActive(false);
    }

    void Listen(KeyRow k)
    {
        if (KeyBindings.IsRebinding || waitForRelease) return;
        UiFactory.SetButtonLabel(k.button, "...");
        UiFactory.StyleButton(k.button, UiFactory.ButtonStyle.Primary);
        blockerTitle.text = "PRESS A KEY FOR " + k.entry.label;
        blocker.SetActive(true);
        KeyBindings.StartRebind(k.entry, ok =>
        {
            UiFactory.StyleButton(k.button, UiFactory.ButtonStyle.Key);
            RefreshKeys();
            if (ok) Sfx.Ui(SfxId.UiClick);
            waitForRelease = true;   // the blocker eats the rest of a mouse click
        });
    }

    void RefreshKeys()
    {
        foreach (KeyRow k in keyRows) UiFactory.SetButtonLabel(k.button, KeyBindings.KeyName(k.entry));
    }

    void ResetKeys()
    {
        KeyBindings.ResetAll();
        RefreshKeys();
    }

    // ================================================================== PICTURE
    GameObject BuildPicture(RectTransform panel)
    {
        RectTransform page = Page(panel, "Picture Page");
        Vector2 top = new Vector2(0.5f, 1f);
        LoadDisplayOptions();

        resText = UiFactory.SelectorRow(page, "Resolution", "RESOLUTION", top, new Vector2(0f, 0f), RowW, RowH, LabelW, 360f, StepResolution);
        modeText = UiFactory.SelectorRow(page, "Display Mode", "DISPLAY", top, new Vector2(0f, -Pitch), RowW, RowH, LabelW, 360f, StepMode);
        UiFactory.ToggleRow(page, "VSync", "VSYNC", top, new Vector2(0f, -2f * Pitch), RowW, RowH, LabelW,
            () => GameSettings.VSync, v => GameSettings.VSync = v);
        applyButton = UiFactory.Button(page, "Apply", "APPLY", new Vector2(0f, 1f), new Vector2(LabelW, -3f * Pitch), new Vector2(200f, RowH),
            ApplyDisplay, UiFactory.ButtonStyle.Accent, 22f);
        UiFactory.Text(page, "Apply Note", Application.isEditor
                ? "In the editor the Game view sets size and VSync; these apply in the built game."
                : "Resolution and display changes wait for APPLY.", 17f,
            new Color(0.95f, 0.90f, 0.80f, 0.6f), new Vector2(0f, 1f), new Vector2(LabelW + 220f, -3f * Pitch - 12f), new Vector2(480f, 26f));

        RectTransform rule = UiFactory.Rect(page, "Rule", top, new Vector2(0f, -4f * Pitch - 8f), new Vector2(RowW, 1.5f));
        UiFactory.Solid(rule, new Color(0.95f, 0.90f, 0.80f, 0.3f));

        float y = -4f * Pitch - 26f;
        UiFactory.SliderRow(page, "Field Of View", "FIELD OF VIEW", top, new Vector2(0f, y), RowW, RowH, LabelW,
            GameSettings.MinFov, GameSettings.MaxFov, 1f, () => GameSettings.FieldOfView, v => GameSettings.FieldOfView = v,
            v => Mathf.RoundToInt(v) + "°", 90f);
        fovNote = UiFactory.Text(page, "FOV Note", "", 16f, new Color(0.95f, 0.90f, 0.80f, 0.55f), new Vector2(0f, 1f),
            new Vector2(LabelW, y - RowH + 6f), new Vector2(600f, 22f));
        y -= Pitch + 18f;
        UiFactory.SliderRow(page, "Screen Shake", "SCREEN SHAKE", top, new Vector2(0f, y), RowW, RowH, LabelW,
            0f, 1f, 0.05f, () => GameSettings.ScreenShake, v => GameSettings.ScreenShake = v, Percent, 90f);
        y -= Pitch;
        UiFactory.ToggleRow(page, "Damage Numbers", "DAMAGE NUMBERS", top, new Vector2(0f, y), RowW, RowH, LabelW,
            () => GameSettings.DamageNumbers, v => GameSettings.DamageNumbers = v);
        y -= Pitch;
        UiFactory.ToggleRow(page, "Hit Markers", "HIT MARKERS", top, new Vector2(0f, y), RowW, RowH, LabelW,
            () => GameSettings.HitMarkers, v => GameSettings.HitMarkers = v);

        RefreshDisplay();
        RefreshFovNote();
        return page.gameObject;
    }

    static string Percent(float v) { return Mathf.RoundToInt(v * 100f) + "%"; }

    void LoadDisplayOptions()
    {
        resolutions.Clear();
        foreach (Resolution r in Screen.resolutions)
        {
            Vector2Int v = new Vector2Int(r.width, r.height);
            if (v.x >= 640 && v.y >= 480 && !resolutions.Contains(v)) resolutions.Add(v);
        }
        Vector2Int cur = new Vector2Int(Screen.width, Screen.height);
        if (!resolutions.Contains(cur)) resolutions.Add(cur);
        resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        resIndex = appliedRes = resolutions.IndexOf(cur);

        modes.Clear();
        modes.Add(FullScreenMode.FullScreenWindow);
        if (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor)
            modes.Add(FullScreenMode.ExclusiveFullScreen);
        modes.Add(FullScreenMode.Windowed);
        FullScreenMode m = Screen.fullScreenMode;
        if (m == FullScreenMode.MaximizedWindow) m = FullScreenMode.Windowed;
        modeIndex = appliedMode = Mathf.Max(0, modes.IndexOf(m));
    }

    void StepResolution(int d)
    {
        if (resolutions.Count == 0) return;
        resIndex = (resIndex + d + resolutions.Count) % resolutions.Count;
        RefreshDisplay();
    }

    void StepMode(int d)
    {
        modeIndex = (modeIndex + d + modes.Count) % modes.Count;
        RefreshDisplay();
    }

    void ApplyDisplay()
    {
        if (resolutions.Count == 0) return;
        Vector2Int r = resolutions[resIndex];
        Screen.SetResolution(r.x, r.y, modes[modeIndex]);
        appliedRes = resIndex;
        appliedMode = modeIndex;
        RefreshDisplay();
    }

    static string ModeName(FullScreenMode m)
    {
        switch (m)
        {
            case FullScreenMode.ExclusiveFullScreen: return "EXCLUSIVE";
            case FullScreenMode.Windowed: return "WINDOWED";
            case FullScreenMode.MaximizedWindow: return "MAXIMIZED";
            default: return "FULLSCREEN";
        }
    }

    void RefreshDisplay()
    {
        if (resText != null && resolutions.Count > 0)
        {
            Vector2Int r = resolutions[resIndex];
            resText.text = r.x + " × " + r.y;
        }
        if (modeText != null) modeText.text = ModeName(modes[modeIndex]);
        if (applyButton != null) applyButton.interactable = resIndex != appliedRes || modeIndex != appliedMode;
    }

    // ================================================================== SOUND
    GameObject BuildSound(RectTransform panel)
    {
        RectTransform page = Page(panel, "Sound Page");
        Vector2 top = new Vector2(0.5f, 1f);
        UiFactory.SliderRow(page, "Master", "MASTER VOLUME", top, new Vector2(0f, 0f), RowW, RowH, LabelW, 0f, 1f, 0.05f,
            () => GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; PreviewSound(false); }, Percent, 90f);
        UiFactory.SliderRow(page, "Effects", "EFFECTS", top, new Vector2(0f, -Pitch), RowW, RowH, LabelW, 0f, 1f, 0.05f,
            () => GameSettings.EffectsVolume, v => { GameSettings.EffectsVolume = v; PreviewSound(false); }, Percent, 90f);
        UiFactory.SliderRow(page, "Interface", "INTERFACE", top, new Vector2(0f, -2f * Pitch), RowW, RowH, LabelW, 0f, 1f, 0.05f,
            () => GameSettings.InterfaceVolume, v => { GameSettings.InterfaceVolume = v; PreviewSound(true); }, Percent, 90f);
        UiFactory.ToggleRow(page, "3D Audio", "3D AUDIO", top, new Vector2(0f, -3f * Pitch), RowW, RowH, LabelW,
            () => GameSettings.SpatialAudio, v => { GameSettings.SpatialAudio = v; PreviewPlaced(); });
        UiFactory.Text(page, "Sound Note", "Weapons, blasts, hits and footsteps are EFFECTS; menu clicks are INTERFACE. 3D AUDIO lets you " +
            "hear where a sound is (ahead, behind, above, below) and is made for headphones: on speakers, turn it off. " +
            "Walls muffle sounds and rooms echo.", 17f, new Color(0.95f, 0.90f, 0.80f, 0.6f), new Vector2(0f, 1f), new Vector2(LabelW, -4f * Pitch - 4f),
            new Vector2(RowW - LabelW, 80f));
        return page.gameObject;
    }

    void PreviewSound(bool ui)
    {
        if (!Application.isPlaying || Time.unscaledTime - lastPreviewSound < 0.12f) return;
        lastPreviewSound = Time.unscaledTime;
        if (ui) Sfx.Ui(SfxId.UiClick);
        else Sfx.Local(SfxId.Punch, 0.8f);
    }

    /// <summary>A sound behind you and to your right, so switching 3D audio is heard.</summary>
    void PreviewPlaced()
    {
        if (!Application.isPlaying) return;
        lastPreviewSound = Time.unscaledTime;
        Sfx.Near(SfxId.Punch, new Vector3(2.5f, 0f, -1.5f), 0.9f);
    }

    // ================================================================== navigation
    public void ShowTab(Tab t)
    {
        KeyBindings.CancelRebind();
        tab = t;
        for (int i = 0; i < 3; i++)
        {
            pages[i].SetActive(i == (int)t);
            UiFactory.StyleButton(tabButtons[i], i == (int)t ? UiFactory.ButtonStyle.Primary : UiFactory.ButtonStyle.Secondary);
        }
        resetKeys.gameObject.SetActive(t == Tab.Controls);
        if (t == Tab.Picture) RefreshDisplay();
    }

    void Back()
    {
        KeyBindings.CancelRebind();
        GameSettings.Save();
        if (onBack != null) onBack();
    }

    void OnEnable()
    {
        if (keyRows.Count > 0) RefreshKeys();
        if (pages[1] != null) { LoadDisplayOptions(); RefreshDisplay(); }
    }

    void OnDisable()
    {
        KeyBindings.CancelRebind();
        waitForRelease = false;
        if (blocker != null) blocker.SetActive(false);
        GameSettings.Save();
    }

    void Update()
    {
        if (blocker == null) return;
        if (waitForRelease)
        {
            Mouse m = Mouse.current;
            bool held = m != null && (m.leftButton.isPressed || m.rightButton.isPressed || m.middleButton.isPressed);
            if (!held && !KeyBindings.EscapeBlocked) waitForRelease = false;
        }
        bool block = KeyBindings.IsRebinding || waitForRelease;
        if (blocker.activeSelf != block) blocker.SetActive(block);

        if (tab == Tab.Picture) RefreshFovNote();
    }

    void RefreshFovNote()
    {
        if (fovNote == null) return;
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        string t = "Vertical angle  ·  " + Mathf.RoundToInt(GameSettings.HorizontalFov(GameSettings.FieldOfView, aspect)) +
                   "° across this screen";
        if (fovNote.text != t) fovNote.text = t;
    }
}
