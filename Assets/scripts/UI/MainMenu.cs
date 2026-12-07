using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Title screens in the style of the teaser poster (atomic-age / raygun gothic):
///   Home     - the poster: logo, host / join / settings / quit
///   Hangar   - pick a class (pulp-magazine cards), callsign, then launch (host) or join, on the local network by address or online by code
///   Settings - controls and keys, picture, sound (SettingsPanel, shared with the pause menu)
/// Builds its own UI at startup (MainMenu scene).
/// </summary>
public class MainMenu : MonoBehaviour
{
    enum Screen { Home, Hangar, Settings }

    class Card
    {
        public RectTransform rect;
        public RetroPanel panel;
        public CanvasGroup group;
        public GameObject stamp;
        public GameObject hint;
        public HoverRelay hover;
        public float contentHeight;
    }

    /// <summary>A loadout line's key cap, kept so it follows the player's key bindings.</summary>
    class KeyCap
    {
        public KeyBindings.Entry entry;
        public string fixedText;
        public RectTransform cap;
        public TextMeshProUGUI text;
        public RectTransform name;
        public string shown;
    }

    const float CardPad = 28f, CardFooter = 58f, CapH = 28f;

    readonly List<Card> cards = new List<Card>();
    readonly List<KeyCap> keyCaps = new List<KeyCap>();
    GameObject homeScreen, hangarScreen, settingsScreen;
    SettingsPanel settingsPanel;
    TMP_InputField nameField, addressField, portField, codeField;
    GameObject hostGroup, joinGroup, codeGroup;
    Button launchButton, backButton, mapButton, localButton, onlineButton;
    TextMeshProUGUI hostLabel, hostText;
    TextMeshProUGUI hangarMode, statusText;
    ClassRoster roster;
    Screen screen = Screen.Home;
    bool joinMode;

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        NetPlayer.ControlsBlocked = false;

        GameSession session = GameSession.Ensure();
        roster = ClassRoster.Load();
        UiFactory.EnsureEventSystem();
        if (Camera.main == null)
        {
            GameObject camGo = new GameObject("Menu Camera");
            Camera c = camGo.AddComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Color.black;
            camGo.tag = "MainCamera";
        }
        Build();

        // Command-line quick start (-rr-host / -rr-join <address>), handled once per run
        if (!session.IsRunning) GameSession.RunCommandLineOnce();
    }

    // ================================================================== layout (1920 x 1080 reference)
    void Build()
    {
        Canvas canvas = UiFactory.Canvas("Main Menu", 0, transform);
        Transform root = canvas.transform;

        RectTransform bg = UiFactory.Fill(root, "Background");
        UiFactory.Solid(bg, new Color(0.04f, 0.035f, 0.04f, 1f));
        RectTransform sceneRt = UiFactory.Fill(root, "Poster");
        PosterScene scene = sceneRt.gameObject.AddComponent<PosterScene>();

        // The streamliner flies inside the sign (clipped to it)
        RectTransform sky = UiFactory.Fill(root, "Sky", scene.border, scene.border, scene.border, scene.border);
        sky.gameObject.AddComponent<RectMask2D>();
        RectTransform shipRt = UiFactory.Rect(sky, "Streamliner", Vector2.zero, Vector2.zero, new Vector2(300f, 64f));
        shipRt.pivot = new Vector2(0.8f, 0.5f);
        PosterRocket ship = shipRt.gameObject.AddComponent<PosterRocket>();
        ship.from = new Vector2(-0.12f, 0.74f);
        ship.to = new Vector2(1.12f, 0.90f);
        ship.Place(0.55f);

        homeScreen = BuildHome(root);
        hangarScreen = BuildHangar(root);
        settingsScreen = BuildSettings(root);

        statusText = UiFactory.Text(root, "Status", "", 26f, Retro.Mustard, new Vector2(0.5f, 0f), Vector2.zero,
            new Vector2(1500f, 44f), TextAlignmentOptions.Center, true);

        SelectClass(Mathf.Clamp(GameSession.SelectedClass, 0, Mathf.Max(0, (roster != null ? roster.Count : 0) - 1)));
        Show(Screen.Home);
    }

    GameObject BuildHome(Transform root)
    {
        RectTransform home = UiFactory.Fill(root, "Home");
        Vector2 tl = new Vector2(0f, 1f);

        RaygunLogo.Build(home, tl, new Vector2(96f, -210f), 360f);
        UiFactory.Heading(home, "Tagline", "ATOMIC-AGE ARENA MAYHEM  ·  UP TO 8 PLAYERS", 22f, Retro.Cream, tl,
            new Vector2(150f, -592f), new Vector2(900f, 34f), TextAlignmentOptions.Left, 6f);

        Vector2 size = new Vector2(380f, 82f);
        UiFactory.Button(home, "Host", "HOST A GAME", tl, new Vector2(150f, -660f), size, () => OpenHangar(false), UiFactory.ButtonStyle.Primary, 30f);
        UiFactory.Button(home, "Join", "JOIN A GAME", tl, new Vector2(560f, -660f), size, () => OpenHangar(true), UiFactory.ButtonStyle.Accent, 30f);
        UiFactory.Button(home, "Settings", "SETTINGS", tl, new Vector2(150f, -762f), size, () => Show(Screen.Settings), UiFactory.ButtonStyle.Secondary, 28f);
        UiFactory.Button(home, "Quit", "QUIT", tl, new Vector2(560f, -762f), size, Quit, UiFactory.ButtonStyle.Danger, 28f);

        UiFactory.Heading(home, "Edition", "BETA PROTOTYPE  ·  LOCAL AND ONLINE MULTIPLAYER", 16f, new Color(0.95f, 0.90f, 0.80f, 0.7f),
            tl, new Vector2(64f, -58f), new Vector2(700f, 24f), TextAlignmentOptions.Left, 5f);
        return home.gameObject;
    }

    GameObject BuildHangar(Transform root)
    {
        RectTransform hangar = UiFactory.Fill(root, "Hangar", 24f, 24f, 24f, 24f);
        UiFactory.Solid(hangar, new Color(0.04f, 0.05f, 0.10f, 0.74f), true);
        Vector2 top = new Vector2(0.5f, 1f), tl = new Vector2(0f, 1f);

        RaygunLogo.Build(hangar, tl, new Vector2(44f, -16f), 90f);
        UiFactory.Heading(hangar, "Header", "CHOOSE YOUR CHARACTER", 42f, Retro.Cream, top, new Vector2(0f, -26f), new Vector2(1000f, 56f));
        hangarMode = UiFactory.Heading(hangar, "Mode", "", 20f, Retro.Mustard, top, new Vector2(0f, -84f), new Vector2(1000f, 30f));
        backButton = UiFactory.Button(hangar, "Back", "BACK", new Vector2(1f, 1f), new Vector2(-40f, -32f), new Vector2(200f, 62f),
            () => Show(Screen.Home), UiFactory.ButtonStyle.Secondary, 24f);

        int n = roster != null ? roster.Count : 0;
        float gap = 24f;
        float cardW = n > 0 ? Mathf.Min(430f, (1792f - (n - 1) * gap) / n) : 430f;
        float total = n * cardW + Mathf.Max(0, n - 1) * gap;
        StatRange range = StatRange.Of(roster);
        for (int i = 0; i < n; i++)
        {
            float x = -total * 0.5f + cardW * 0.5f + i * (cardW + gap);
            BuildCard(hangar, i, new Vector2(x, -130f), cardW, range);
        }
        // Every card as tall as the fullest one, within the room above the launch panel
        float tallest = 0f;
        foreach (Card c in cards) tallest = Mathf.Max(tallest, c.contentHeight);
        float h = Mathf.Min(tallest + CardFooter, 1032f - 130f - 262f);
        foreach (Card c in cards) c.rect.sizeDelta = new Vector2(c.rect.sizeDelta.x, h);
        if (tallest + CardFooter > h) Debug.LogWarning("[Menu] Class card text runs " + (tallest + CardFooter - h).ToString("F0") + " px past the card.");
        if (n == 0)
            UiFactory.Text(hangar, "NoClasses", "No classes found: run Raygun Rush > Set Up Prototype Classes in the editor.", 28f,
                UiFactory.Red, top, new Vector2(0f, -400f), new Vector2(1400f, 60f), TextAlignmentOptions.Center);

        BuildLaunchPanel(hangar);
        return hangar.gameObject;
    }

    struct StatRange
    {
        public float health, speed, mass;
        public static StatRange Of(ClassRoster r)
        {
            StatRange s = new StatRange { health = 1f, speed = 0.01f, mass = 1f };
            if (r == null) return s;
            foreach (ClassRoster.Entry e in r.classes)
            {
                if (e == null || e.stats == null) continue;
                s.health = Mathf.Max(s.health, CardHealth(e));
                s.speed = Mathf.Max(s.speed, e.stats.speedMultiplier);
                s.mass = Mathf.Max(s.mass, e.stats.mass);
            }
            return s;
        }
    }

    /// <summary>The health a class spawns with: its ClassStats, plus the Farmer's shield when it is set to add health.</summary>
    static float CardHealth(ClassRoster.Entry e)
    {
        float h = e.stats != null ? e.stats.maxHealth : 0f;
        FarmerShield shield = e.prefab != null ? e.prefab.GetComponentInChildren<FarmerShield>(true) : null;
        if (shield != null && shield.mode == ShieldMode.HealthBoost) h += shield.healthBonus;
        return h;
    }

    void BuildCard(Transform parent, int index, Vector2 pos, float width, StatRange range)
    {
        ClassRoster.Entry e = roster.classes[index];
        Card card = new Card();
        Vector2 top = new Vector2(0.5f, 1f), tl = new Vector2(0f, 1f);
        float textW = width - CardPad * 2f;

        RectTransform rt = UiFactory.Rect(parent, e.displayName + " Card", top, pos, new Vector2(width, 600f));
        card.rect = rt;
        card.group = rt.gameObject.AddComponent<CanvasGroup>();
        card.panel = UiFactory.Panel(rt, 0f, 18f);

        // Masthead: a cream block with the name, like a pulp magazine cover, and the class colour beneath
        RectTransform mast = UiFactory.Rect(rt, "Masthead", top, new Vector2(0f, -16f), new Vector2(width - 32f, 88f));
        UiFactory.Solid(mast, Retro.Cream);
        RectTransform stripe = UiFactory.Rect(rt, "Stripe", top, new Vector2(0f, -104f), new Vector2(width - 32f, 8f));
        UiFactory.Solid(stripe, e.accent);
        UiFactory.Heading(mast, "Name", e.displayName.ToUpperInvariant(), 50f, Retro.Navy, new Vector2(0f, 0.5f), new Vector2(18f, -6f),
            new Vector2(width - 130f, 76f), TextAlignmentOptions.Left, 4f);
        UiFactory.Heading(mast, "Issue", "No." + (index + 1), 18f, Retro.Red, new Vector2(1f, 1f), new Vector2(-14f, -10f),
            new Vector2(80f, 24f), TextAlignmentOptions.Right, 2f);

        UiFactory.Heading(rt, "Role", (e.role ?? "").ToUpperInvariant(), 19f, Retro.Mustard, top, new Vector2(0f, -122f),
            new Vector2(width - 40f, 28f), TextAlignmentOptions.Center, 3f);
        float y = -156f;

        // Who they are, in a line or two
        if (!string.IsNullOrEmpty(e.blurb))
        {
            TextMeshProUGUI blurb = UiFactory.Text(rt, "Blurb", e.blurb, 17f, Retro.CreamDim, tl, new Vector2(CardPad, y),
                new Vector2(textW, 10f), TextAlignmentOptions.Center);
            blurb.fontStyle = FontStyles.Italic;
            blurb.lineSpacing = 2f;
            y -= FitHeight(blurb, textW) + 14f;
        }

        if (e.stats != null)
        {
            float hp = CardHealth(e);
            StatBar(rt, "HEALTH", Mathf.RoundToInt(hp).ToString(), hp / range.health, e.accent, y, width);
            StatBar(rt, "SPEED", Mathf.RoundToInt(e.stats.speedMultiplier * 100f) + "%", e.stats.speedMultiplier / range.speed, e.accent, y - 30f, width);
            StatBar(rt, "MASS", Mathf.RoundToInt(e.stats.mass) + " kg", e.stats.mass / range.mass, e.accent, y - 60f, width);
            y -= 98f;
        }

        // LOADOUT, set into the rule
        RectTransform ruleL = UiFactory.Rect(rt, "Rule Left", tl, new Vector2(CardPad, y - 9f), new Vector2(textW * 0.5f - 62f, 1.5f));
        UiFactory.Solid(ruleL, new Color(0.95f, 0.90f, 0.80f, 0.3f));
        RectTransform ruleR = UiFactory.Rect(rt, "Rule Right", new Vector2(1f, 1f), new Vector2(-CardPad, y - 9f), new Vector2(textW * 0.5f - 62f, 1.5f));
        UiFactory.Solid(ruleR, new Color(0.95f, 0.90f, 0.80f, 0.3f));
        UiFactory.Heading(rt, "Loadout", "LOADOUT", 14f, new Color(0.95f, 0.90f, 0.80f, 0.6f), top, new Vector2(0f, y), new Vector2(120f, 20f),
            TextAlignmentOptions.Center, 5f);
        y -= 32f;

        foreach (string raw in (e.kit ?? "").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            string[] parts = line.Split('|');
            if (parts.Length >= 3 && parts[0].Trim() != "*")
                y -= KitItem(rt, parts[0].Trim(), parts[1].Trim(), parts[2].Trim(), y, textW) + 9f;
            else
                y -= KitTrait(rt, parts.Length >= 2 ? parts[1].Trim() : line, y, textW, e.accent) + 4f;
        }
        card.contentHeight = -y;

        // Footer: a rubber stamp when picked, a quiet hint otherwise
        TextMeshProUGUI stamp = UiFactory.Heading(rt, "Stamp", "SELECTED", 28f, Retro.Mustard, new Vector2(0.5f, 0f), new Vector2(0f, 20f),
            new Vector2(240f, 50f), TextAlignmentOptions.Center, 10f);
        Outline so = stamp.gameObject.AddComponent<Outline>();
        so.effectColor = new Color(0.46f, 0.10f, 0.08f, 0.9f);
        so.effectDistance = new Vector2(2f, -2f);
        stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f);
        card.stamp = stamp.gameObject;
        card.hint = UiFactory.Heading(rt, "Hint", "CLICK TO SELECT", 16f, new Color(0.95f, 0.90f, 0.80f, 0.5f), new Vector2(0.5f, 0f),
            new Vector2(0f, 26f), new Vector2(300f, 26f), TextAlignmentOptions.Center, 5f).gameObject;

        // The whole card is the button
        RectTransform hit = UiFactory.Fill(rt, "Click");
        Image hitImg = UiFactory.Solid(hit, new Color(1f, 1f, 1f, 0f), true);
        Button b = hit.gameObject.AddComponent<Button>();
        b.targetGraphic = hitImg;
        ColorBlock cb = b.colors;
        cb.normalColor = new Color(1f, 1f, 1f, 0f);
        cb.highlightedColor = new Color(1f, 1f, 1f, 0.05f);
        cb.pressedColor = new Color(1f, 1f, 1f, 0.10f);
        cb.selectedColor = new Color(1f, 1f, 1f, 0f);
        b.colors = cb;
        Navigation nav = b.navigation;
        nav.mode = Navigation.Mode.None;
        b.navigation = nav;
        int captured = index;
        b.onClick.AddListener(() => { Sfx.Ui(SfxId.UiClick); SelectClass(captured); });
        card.hover = hit.gameObject.AddComponent<HoverRelay>();
        card.hover.changed = on =>
        {
            if (on) Sfx.Ui(SfxId.UiHover, 0.5f);
            SelectClass(GameSession.SelectedClass);
        };

        cards.Add(card);
    }

    /// <summary>Sizes t's box to its wrapped text at width w and returns the height.</summary>
    static float FitHeight(TextMeshProUGUI t, float w)
    {
        float h = Mathf.Ceil(t.GetPreferredValues(t.text, w, 0f).y);
        t.rectTransform.sizeDelta = new Vector2(w, h);
        return h;
    }

    /// <summary>"[key] Name" over a detail line. Returns the height used.</summary>
    float KitItem(RectTransform card, string key, string name, string detail, float y, float w)
    {
        Vector2 tl = new Vector2(0f, 1f);
        KeyCap k = new KeyCap();
        foreach (KeyBindings.Entry entry in KeyBindings.Entries)
            if (string.Equals(entry.label, key, System.StringComparison.OrdinalIgnoreCase)) k.entry = entry;
        k.fixedText = key.ToUpperInvariant();

        // A little typewriter key cap with the player's key on it
        k.cap = UiFactory.Rect(card, name + " Key", tl, new Vector2(CardPad, y), new Vector2(40f, CapH));
        SignShape cap = k.cap.gameObject.AddComponent<SignShape>();
        cap.color = Retro.Cream;
        cap.edgeColor = new Color(0.02f, 0.02f, 0.04f, 0.8f);
        cap.chamfer = 5f;
        cap.depth = 3f;
        cap.raycastTarget = false;
        k.text = UiFactory.Text(k.cap, "Key", "", 14f, Retro.Navy, TextAlignmentOptions.Center, true);
        UiFactory.Stretch(k.text.rectTransform);
        k.text.rectTransform.offsetMin = new Vector2(0f, cap.depth);
        k.text.textWrappingMode = TextWrappingModes.NoWrap;
        k.text.characterSpacing = 1f;

        TextMeshProUGUI title = UiFactory.Text(card, name + " Name", name, 20f, Retro.Cream, tl, new Vector2(CardPad + 50f, y + 1f),
            new Vector2(w - 50f, CapH), TextAlignmentOptions.Left, true);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.overflowMode = TextOverflowModes.Ellipsis;
        k.name = title.rectTransform;
        keyCaps.Add(k);
        RefreshKeyCap(k, w);

        TextMeshProUGUI d = UiFactory.Text(card, name + " Detail", detail, 16f, new Color(0.95f, 0.90f, 0.80f, 0.72f), tl,
            new Vector2(CardPad, y - CapH - 4f), new Vector2(w, 10f));
        return CapH + 4f + FitHeight(d, w);
    }

    /// <summary>A trait line with a diamond bullet in the class colour. Returns the height used.</summary>
    static float KitTrait(RectTransform card, string text, float y, float w, Color accent)
    {
        Vector2 tl = new Vector2(0f, 1f);
        RectTransform dot = UiFactory.Rect(card, "Bullet", tl, new Vector2(CardPad + 3f, y - 7f), new Vector2(8f, 8f));
        UiFactory.Solid(dot, accent);
        dot.pivot = new Vector2(0.5f, 0.5f);
        dot.anchoredPosition = new Vector2(CardPad + 5f, y - 10f);
        dot.localRotation = Quaternion.Euler(0f, 0f, 45f);
        TextMeshProUGUI t = UiFactory.Text(card, "Trait", text, 16f, Retro.Cream, tl, new Vector2(CardPad + 18f, y), new Vector2(w - 18f, 10f));
        return FitHeight(t, w - 18f);
    }

    /// <summary>Puts the current key on a loadout key cap (it follows Settings > Controls) and lines the name up after it.</summary>
    void RefreshKeyCap(KeyCap k, float w)
    {
        string s = k.entry != null ? KeyBindings.KeyName(k.entry) : k.fixedText;
        if (s == k.shown) return;
        k.shown = s;
        k.text.text = s;
        float capW = Mathf.Max(CapH + 6f, Mathf.Ceil(k.text.GetPreferredValues(s).x) + 18f);
        k.cap.sizeDelta = new Vector2(capW, CapH);
        k.name.anchoredPosition = new Vector2(CardPad + capW + 10f, k.name.anchoredPosition.y);
        k.name.sizeDelta = new Vector2(w - capW - 10f, k.name.sizeDelta.y);
    }

    void RefreshKeyCaps()
    {
        foreach (KeyCap k in keyCaps)
            RefreshKeyCap(k, ((RectTransform)k.cap.parent).rect.width - CardPad * 2f);
    }

    /// <summary>A meter of lit segments, like a dial-less gauge on a control desk.</summary>
    static void StatBar(RectTransform card, string label, string value, float fraction, Color accent, float y, float width)
    {
        Vector2 tl = new Vector2(0f, 1f);
        UiFactory.Heading(card, label + " Label", label, 16f, Retro.CreamDim, tl, new Vector2(CardPad, y), new Vector2(100f, 24f),
            TextAlignmentOptions.Left, 3f);
        const int segments = 10;
        const float gap = 3f, h = 12f;
        float trackW = width - CardPad * 2f - 110f - 84f;
        float segW = (trackW - gap * (segments - 1)) / segments;
        int lit = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(fraction) * segments), 1, segments);
        Color dim = new Color(accent.r * 0.22f + 0.03f, accent.g * 0.22f + 0.035f, accent.b * 0.22f + 0.06f, 1f);
        for (int i = 0; i < segments; i++)
        {
            RectTransform seg = UiFactory.Rect(card, label + " Segment " + (i + 1), tl, new Vector2(CardPad + 110f + i * (segW + gap), y - 6f),
                new Vector2(segW, h));
            UiFactory.Solid(seg, i < lit ? accent : dim);
        }
        UiFactory.Text(card, label + " Value", value, 18f, Retro.Cream, new Vector2(1f, 1f), new Vector2(-CardPad, y), new Vector2(84f, 24f),
            TextAlignmentOptions.Right, true);
    }

    void BuildLaunchPanel(RectTransform parent)
    {
        RectTransform panel = UiFactory.Rect(parent, "Launch Panel", new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(1792f, 172f));
        UiFactory.Panel(panel);
        Vector2 tl = new Vector2(0f, 1f);

        UiFactory.Heading(panel, "Name Label", "CALLSIGN", 20f, Retro.Mustard, tl, new Vector2(48f, -24f), new Vector2(320f, 28f), TextAlignmentOptions.Left, 5f);
        nameField = UiFactory.Input(panel, "Name", GameSession.PlayerName, "Your name", tl, new Vector2(48f, -60f), new Vector2(340f, 66f), 16);
        nameField.onEndEdit.AddListener(v => { GameSession.PlayerName = v; nameField.text = GameSession.PlayerName; });

        // Local network or online
        localButton = UiFactory.Button(panel, "Local", "LOCAL NETWORK", tl, new Vector2(420f, -24f), new Vector2(210f, 58f), () => SetOnline(false),
            UiFactory.ButtonStyle.Secondary, 18f);
        onlineButton = UiFactory.Button(panel, "Online", "ONLINE", tl, new Vector2(420f, -90f), new Vector2(210f, 58f), () => SetOnline(true),
            UiFactory.ButtonStyle.Secondary, 18f);

        // Host: where others connect
        RectTransform host = UiFactory.Rect(panel, "Host Info", tl, new Vector2(660f, -20f), new Vector2(600f, 140f));
        hostGroup = host.gameObject;
        hostLabel = UiFactory.Heading(host, "Label", "", 20f, Retro.Mustard, tl, Vector2.zero, new Vector2(590f, 28f), TextAlignmentOptions.Left, 5f);
        hostText = UiFactory.Text(host, "Address", "", 28f, Retro.Cream, tl, new Vector2(0f, -40f), new Vector2(590f, 40f), TextAlignmentOptions.Left, true);
        hostText.enableAutoSizing = true;       // (a computer can have several addresses)
        hostText.fontSizeMin = 16f;
        hostText.fontSizeMax = 28f;
        // Map: click to cycle
        mapButton = UiFactory.Button(host, "Map", "", tl, new Vector2(0f, -84f), new Vector2(590f, 52f), NextMap,
            UiFactory.ButtonStyle.Secondary, 20f);
        RefreshMapButton();

        // Join: the host's address
        RectTransform join = UiFactory.Rect(panel, "Join Fields", tl, new Vector2(660f, -24f), new Vector2(600f, 110f));
        joinGroup = join.gameObject;
        UiFactory.Heading(join, "Address Label", "HOST ADDRESS", 20f, Retro.Mustard, tl, Vector2.zero, new Vector2(400f, 28f), TextAlignmentOptions.Left, 5f);
        UiFactory.Heading(join, "Port Label", "PORT", 20f, Retro.Mustard, tl, new Vector2(410f, 0f), new Vector2(170f, 28f), TextAlignmentOptions.Left, 5f);
        addressField = UiFactory.Input(join, "Address", GameSession.JoinAddress, "127.0.0.1", tl, new Vector2(0f, -36f), new Vector2(390f, 66f), 64);
        portField = UiFactory.Input(join, "Port", GameSession.Port.ToString(), "7777", tl, new Vector2(410f, -36f), new Vector2(170f, 66f), 5);
        portField.contentType = TMP_InputField.ContentType.IntegerNumber;

        // Join online: the host's code
        RectTransform byCode = UiFactory.Rect(panel, "Code Field", tl, new Vector2(660f, -24f), new Vector2(600f, 110f));
        codeGroup = byCode.gameObject;
        UiFactory.Heading(byCode, "Code Label", "JOIN CODE FROM THE HOST", 20f, Retro.Mustard, tl, Vector2.zero, new Vector2(590f, 28f), TextAlignmentOptions.Left, 5f);
        codeField = UiFactory.Input(byCode, "Code", "", "ABC123", tl, new Vector2(0f, -36f), new Vector2(390f, 66f), 12);
        codeField.onEndEdit.AddListener(v => codeField.text = OnlinePlay.CleanCode(v));

        launchButton = UiFactory.Button(panel, "Launch", "LAUNCH", new Vector2(1f, 0.5f), new Vector2(-48f, 0f), new Vector2(460f, 108f),
            LaunchOrCancel, UiFactory.ButtonStyle.Primary, 40f);
    }

    GameObject BuildSettings(Transform root)
    {
        RectTransform settings = UiFactory.Fill(root, "Settings", 24f, 24f, 24f, 24f);
        UiFactory.Solid(settings, new Color(0.04f, 0.05f, 0.10f, 0.66f), true);
        settingsPanel = SettingsPanel.Build(settings, () => Show(Screen.Home));
        return settings.gameObject;
    }

    // ================================================================== navigation
    void Show(Screen s)
    {
        screen = s;
        homeScreen.SetActive(s == Screen.Home);
        hangarScreen.SetActive(s == Screen.Hangar);
        settingsScreen.SetActive(s == Screen.Settings);
        if (s == Screen.Hangar)
        {
            RefreshConnection();
            UiFactory.StyleButton(launchButton, joinMode ? UiFactory.ButtonStyle.Accent : UiFactory.ButtonStyle.Primary);
            RefreshKeyCaps();   // keys may have been changed in Settings
        }
        // Status sits under the buttons on the poster, above the launch panel in the hangar
        RectTransform st = statusText.rectTransform;
        if (s == Screen.Hangar)
        {
            st.anchorMin = st.anchorMax = st.pivot = new Vector2(0.5f, 0f);
            st.anchoredPosition = new Vector2(0f, 216f);
            statusText.alignment = TextAlignmentOptions.Center;
        }
        else
        {
            st.anchorMin = st.anchorMax = st.pivot = new Vector2(0f, 1f);
            st.anchoredPosition = new Vector2(150f, -866f);
            statusText.alignment = TextAlignmentOptions.Left;
        }
        statusText.gameObject.SetActive(s != Screen.Settings);
    }

    void SetOnline(bool online)
    {
        GameSession.PlayOnline = online;
        GameSession.LastEndReason = null;
        RefreshConnection();
    }

    /// <summary>Shows what is needed for the way we play: an address on the local network, a code online.</summary>
    void RefreshConnection()
    {
        bool online = GameSession.PlayOnline;
        hostGroup.SetActive(!joinMode);
        joinGroup.SetActive(joinMode && !online);
        codeGroup.SetActive(joinMode && online);
        UiFactory.StyleButton(localButton, online ? UiFactory.ButtonStyle.Secondary : UiFactory.ButtonStyle.Accent);
        UiFactory.StyleButton(onlineButton, online ? UiFactory.ButtonStyle.Accent : UiFactory.ButtonStyle.Secondary);
        hostLabel.text = online ? "OTHER PLAYERS JOIN WITH A CODE" : "OTHER PLAYERS JOIN AT";
        hostText.text = online ? "The code shows at the top left once you launch"
            : string.Join("   /   ", GameSession.LocalAddresses().ToArray()) + "   port " + GameSession.Port;
        hangarMode.text = (joinMode ? "JOINING A GAME" : "HOSTING A GAME") + "  ·  " + (online ? "OVER THE INTERNET" : "ON YOUR NETWORK");
    }

    void OpenHangar(bool join)
    {
        joinMode = join;
        Show(Screen.Hangar);
    }

    /// <summary>Editor preview hook (MenuPreview): "home", "host", "join", "host_online", "join_online", "settings", "settings_picture" or "settings_sound".</summary>
    void PreviewScreen(string which)
    {
        if (which.StartsWith("host") || which.StartsWith("join"))
        {
            bool was = GameSession.PlayOnline;
            GameSession.PlayOnline = which.EndsWith("online");
            OpenHangar(which.StartsWith("join"));
            GameSession.PlayOnline = was;
        }
        else if (which.StartsWith("settings"))
        {
            Show(Screen.Settings);
            settingsPanel.ShowTab(which == "settings_picture" ? SettingsPanel.Tab.Picture
                : which == "settings_sound" ? SettingsPanel.Tab.Sound : SettingsPanel.Tab.Controls);
        }
        else Show(Screen.Home);
    }

    // ================================================================== actions
    void SelectClass(int index)
    {
        GameSession.SelectedClass = index;
        for (int i = 0; i < cards.Count; i++)
        {
            bool on = i == index;
            bool hot = !on && cards[i].hover != null && cards[i].hover.Hovered;
            cards[i].panel.frameColor = on ? Retro.Mustard : hot ? Retro.Cream : Retro.Red;
            cards[i].panel.frame = on ? 6f : hot ? 5f : 4f;
            cards[i].panel.SetVerticesDirty();
            cards[i].group.alpha = 1f;
            cards[i].stamp.SetActive(on);
            cards[i].hint.SetActive(!on);
        }
    }

    bool SaveFields()
    {
        GameSession.PlayerName = nameField.text;
        nameField.text = GameSession.PlayerName;
        if (joinMode && !GameSession.PlayOnline)
        {
            GameSession.JoinAddress = addressField.text;
            int port;
            if (!int.TryParse(portField.text, out port) || port < 1 || port > 65535)
            {
                GameSession.LastEndReason = "The port must be a number from 1 to 65535.";
                return false;
            }
            GameSession.Port = (ushort)port;
        }
        GameSettings.Save();
        PlayerPrefs.Save();
        return true;
    }

    void NextMap()
    {
        GameSession.SelectedMap = (GameSession.SelectedMap + 1) % GameSession.MapScenes.Length;
        RefreshMapButton();
    }

    void RefreshMapButton()
    {
        UiFactory.SetButtonLabel(mapButton, "MAP:  " + GameSession.MapTitles[GameSession.SelectedMap] + "   >");
    }

    void LaunchOrCancel()
    {
        GameSession s = GameSession.Instance;
        if (s.IsBusy)
        {
            if (joinMode || s.Preparing) s.Leave("Cancelled.");
            return;
        }
        if (roster == null || roster.Count == 0 || !SaveFields()) return;
        if (GameSession.PlayOnline)
        {
            if (joinMode) s.StartClientOnline(codeField.text);
            else s.StartHostOnline();
            return;
        }
        if (!joinMode)
        {
            s.StartHost();
            return;
        }
        if (string.IsNullOrEmpty(GameSession.JoinAddress))
        {
            GameSession.LastEndReason = "Type the host's address first.";
            return;
        }
        s.StartClient(GameSession.JoinAddress);
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ================================================================== per frame
    void Update()
    {
        GameSession s = GameSession.Instance;
        bool busy = s != null && s.IsBusy, stoppable = busy && (joinMode || s.Preparing);

        if (statusText != null)
        {
            string msg;
            Color col;
            if (busy && !string.IsNullOrEmpty(s.Status)) { msg = s.Status.ToUpperInvariant(); col = Retro.Mustard; }
            else if (!string.IsNullOrEmpty(GameSession.LastEndReason)) { msg = GameSession.LastEndReason; col = new Color(1f, 0.45f, 0.35f); }
            else { msg = ""; col = Retro.Mustard; }
            if (statusText.text != msg) statusText.text = msg;
            statusText.color = col;
        }
        if (launchButton != null)
        {
            UiFactory.SetButtonLabel(launchButton, stoppable ? "CANCEL" : joinMode ? "JOIN" : "LAUNCH");
            launchButton.interactable = stoppable || !busy;
        }
        if (backButton != null) backButton.interactable = !busy;
        if (nameField != null) nameField.interactable = localButton.interactable = onlineButton.interactable = mapButton.interactable = codeField.interactable = !busy;

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && screen != Screen.Home && !busy && !KeyBindings.EscapeBlocked)
        {
            GameSettings.Save();
            Show(Screen.Home);
        }
    }
}
