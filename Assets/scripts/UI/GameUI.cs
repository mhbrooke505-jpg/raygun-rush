using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// In-game overlay on top of the player HUD: ESC menu (resume, settings, change class, leave), TAB scoreboard,
/// kill feed, respawn notice and the host's join info. Built at runtime by GameBootstrap.
/// </summary>
public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }

    const int FeedLines = 6;
    const float FeedLife = 7f;

    struct FeedEntry { public string text; public float time; }
    readonly List<FeedEntry> feed = new List<FeedEntry>();

    TextMeshProUGUI feedText;
    TextMeshProUGUI infoText;
    TextMeshProUGUI noticeText;
    TextMeshProUGUI subNoticeText;
    GameObject scoreboard;
    TextMeshProUGUI scoreText;
    GameObject pauseMenu;
    readonly List<Button> classButtons = new List<Button>();
    Button leaveButton;

    bool menuOpen;
    float deathTime = -1f;
    string killedBy = "";
    string killedWith = "";

    public bool MenuOpen { get { return menuOpen; } }

    void Awake()
    {
        Instance = this;
        Build();
        NetHealth.DeathNotice += OnDeathNotice;
        GameSession.PlayerLeft += OnPlayerLeft;
    }

    void OnDestroy()
    {
        NetHealth.DeathNotice -= OnDeathNotice;
        GameSession.PlayerLeft -= OnPlayerLeft;
        if (Instance == this) Instance = null;
        NetPlayer.ControlsBlocked = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // ---------------------------------------------------------------- layout
    static readonly string FlameHex = Retro.Hex(Retro.Mustard);
    /// <summary>Scoreboard column header (rich text, shared with the editor preview).</summary>
    public static readonly string ScoreHeader = "<color=#C9BFA9><size=80%><b>NAME<pos=44%>CLASS<pos=72%>KILLS<pos=86%>DEATHS</b></size></color>\n";
    public static string MeColor { get { return FlameHex; } }

    void Build()
    {
        Canvas canvas = UiFactory.Canvas("Game UI", 50, transform);
        Transform root = canvas.transform;

        infoText = UiFactory.Text(root, "Info", "", 18f, new Color(0.95f, 0.90f, 0.80f, 0.75f), new Vector2(0f, 1f), new Vector2(24f, -16f),
            new Vector2(1100f, 60f));
        infoText.characterSpacing = 2f;
        feedText = UiFactory.Text(root, "Kill Feed", "", 24f, Retro.Cream, new Vector2(1f, 1f), new Vector2(-24f, -16f),
            new Vector2(760f, 260f), TextAlignmentOptions.TopRight);
        feedText.textWrappingMode = TextWrappingModes.NoWrap;

        // Death / joining notice on a band across the screen
        RectTransform band = UiFactory.Rect(root, "Notice Band", new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(4000f, 136f));
        UiFactory.Solid(band, new Color(0.04f, 0.05f, 0.10f, 0.88f));
        RectTransform rule1 = UiFactory.Rect(band, "Rule Top", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4000f, 3f));
        UiFactory.Solid(rule1, Retro.Red);
        RectTransform rule2 = UiFactory.Rect(band, "Rule Bottom", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000f, 3f));
        UiFactory.Solid(rule2, Retro.Red);
        noticeBand = band.gameObject;
        noticeText = UiFactory.Heading(band, "Notice", "", 46f, Retro.Mustard, new Vector2(0.5f, 0.5f), new Vector2(0f, 22f),
            new Vector2(1600f, 64f), TextAlignmentOptions.Center, 10f);
        subNoticeText = UiFactory.Text(band, "Sub Notice", "", 26f, Retro.Cream, new Vector2(0.5f, 0.5f), new Vector2(0f, -36f),
            new Vector2(1600f, 40f), TextAlignmentOptions.Center);
        noticeBand.SetActive(false);

        // Scoreboard (hold TAB)
        RectTransform sb = UiFactory.Rect(root, "Scoreboard", new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1000f, 460f));
        UiFactory.Panel(sb, 90f);
        UiFactory.Heading(sb, "Title", "SCOREBOARD", 38f, Retro.Cream, new Vector2(0.5f, 1f), new Vector2(0f, -22f),
            new Vector2(900f, 50f), TextAlignmentOptions.Center, 14f);
        scoreText = UiFactory.Text(sb, "Rows", "", 26f, Retro.Cream, new Vector2(0.5f, 1f), new Vector2(0f, -112f),
            new Vector2(880f, 330f), TextAlignmentOptions.TopLeft);
        scoreText.lineSpacing = 12f;
        scoreboard = sb.gameObject;
        scoreboard.SetActive(false);

        // ESC menu: actions on the left, class tiles on the right
        RectTransform dim = UiFactory.Fill(root, "Pause Menu");
        UiFactory.Solid(dim, new Color(0.03f, 0.04f, 0.08f, 0.70f), true);
        pauseMenu = dim.gameObject;

        RectTransform panel = UiFactory.Rect(dim, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 560f));
        UiFactory.Panel(panel, 128f);
        Vector2 top = new Vector2(0.5f, 1f);
        UiFactory.Heading(panel, "Title", "PAUSED", 52f, Retro.Cream, top, new Vector2(0f, -24f), new Vector2(900f, 64f),
            TextAlignmentOptions.Center, 18f);
        UiFactory.Text(panel, "Note", "The game keeps running for everyone else.", 19f, new Color(0.95f, 0.90f, 0.80f, 0.6f), top,
            new Vector2(0f, -88f), new Vector2(900f, 28f), TextAlignmentOptions.Center);

        const float colX = 272f, colW = 456f;
        UiFactory.Button(panel, "Resume", "RESUME", top, new Vector2(-colX, -164f), new Vector2(colW, 76f),
            () => SetMenu(false), UiFactory.ButtonStyle.Primary, 32f);
        UiFactory.Button(panel, "Settings", "SETTINGS", top, new Vector2(-colX, -256f), new Vector2(colW, 66f),
            () => ShowSettings(true), UiFactory.ButtonStyle.Secondary, 26f);
        leaveButton = UiFactory.Button(panel, "Leave", "LEAVE GAME", top, new Vector2(-colX, -340f), new Vector2(colW, 66f),
            Leave, UiFactory.ButtonStyle.Danger, 26f);
        UiFactory.Button(panel, "Quit", "QUIT TO DESKTOP", top, new Vector2(-colX, -424f), new Vector2(colW, 66f),
            QuitGame, UiFactory.ButtonStyle.Secondary, 24f);

        RectTransform divider = UiFactory.Rect(panel, "Divider", top, new Vector2(0f, -164f), new Vector2(1.5f, 326f));
        UiFactory.Solid(divider, new Color(0.95f, 0.90f, 0.80f, 0.3f));

        UiFactory.Heading(panel, "Class Label", "CHANGE CLASS", 22f, Retro.Mustard, top, new Vector2(colX, -160f),
            new Vector2(colW, 30f), TextAlignmentOptions.Center, 8f);
        UiFactory.Text(panel, "Class Note", "You respawn as the new class.", 17f, new Color(0.95f, 0.90f, 0.80f, 0.6f), top,
            new Vector2(colX, -192f), new Vector2(colW, 24f), TextAlignmentOptions.Center);
        ClassRoster roster = ClassRoster.Load();
        int n = roster != null ? roster.Count : 0;
        for (int i = 0; i < n; i++)
        {
            int col = i % 2, row = i / 2;
            int captured = i;
            ClassRoster.Entry e = roster.classes[i];
            Button b = UiFactory.Button(panel, e.displayName, e.displayName.ToUpperInvariant(), top,
                new Vector2(colX + (col == 0 ? -116f : 116f), -230f - row * 132f), new Vector2(222f, 116f),
                () => ChangeClass(captured), UiFactory.ButtonStyle.Secondary, 28f);
            // Name sits high; the class colour stripe and role underneath
            TextMeshProUGUI label = b.GetComponentInChildren<TextMeshProUGUI>();
            label.rectTransform.offsetMin = new Vector2(0f, 46f);
            label.rectTransform.offsetMax = new Vector2(0f, -8f);
            label.characterSpacing = 4f;
            RectTransform stripe = UiFactory.Rect(b.transform, "Stripe", new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(150f, 5f));
            UiFactory.Solid(stripe, e.accent);
            TextMeshProUGUI tag = UiFactory.Text(b.transform, "Role", e.role ?? "", 15f, new Color(0.95f, 0.90f, 0.80f, 0.75f),
                new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(210f, 26f), TextAlignmentOptions.Center);
            tag.textWrappingMode = TextWrappingModes.NoWrap;
            classButtons.Add(b);
            classTags.Add(tag);
            classRoles.Add(e.role ?? "");
        }

        UiFactory.Heading(panel, "Hint", "ESC  RESUME   ·   TAB  SCORES", 15f, new Color(0.95f, 0.90f, 0.80f, 0.45f),
            new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(900f, 22f), TextAlignmentOptions.Center, 5f);
        pausePanel = panel.gameObject;

        // The same Settings screen as the main menu, in place of the pause panel
        settingsPanel = SettingsPanel.Build(dim, () => ShowSettings(false));
        settingsPanel.gameObject.SetActive(false);

        pauseMenu.SetActive(false);
    }

    GameObject noticeBand;
    GameObject pausePanel;
    SettingsPanel settingsPanel;
    readonly List<TextMeshProUGUI> classTags = new List<TextMeshProUGUI>();
    readonly List<string> classRoles = new List<string>();

    // ---------------------------------------------------------------- actions
    public void SetMenu(bool open)
    {
        if (menuOpen && !open) GameSettings.Save();
        menuOpen = open;
        ShowSettings(false);
        pauseMenu.SetActive(open);
        NetPlayer.ControlsBlocked = open;
    }

    public bool SettingsOpen { get { return settingsPanel != null && settingsPanel.gameObject.activeSelf; } }

    /// <summary>Swaps the pause panel for the Settings screen (or back).</summary>
    public void ShowSettings(bool open)
    {
        if (settingsPanel == null) return;
        settingsPanel.gameObject.SetActive(open);
        pausePanel.SetActive(!open);
    }

    void ChangeClass(int index)
    {
        GameSession.SelectedClass = index;
        NetPlayer me = NetPlayer.Local;
        if (me != null && me.classIndex.Value != index) me.RequestClass(index);
        SetMenu(false);
    }

    void Leave()
    {
        SetMenu(false);
        if (GameSession.Instance != null) GameSession.Instance.Leave();
    }

    void QuitGame()
    {
        if (GameSession.Instance != null) GameSession.Instance.Leave();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnDeathNotice(string victim, string killer, string source, bool localVictim)
    {
        AddFeed(FeedLine(victim, killer, StripSpeed(source)));

        if (localVictim)
        {
            deathTime = Time.time;
            killedBy = killer;
            killedWith = StripSpeed(source);
        }
    }

    /// <summary>Kill feed entry: killer in mustard, [weapon] in dim cream, victim in signal red.</summary>
    public static string FeedLine(string victim, string killer, string weapon)
    {
        string what = string.IsNullOrEmpty(weapon) ? "" : "  <color=#C9BFA9>[" + weapon + "]</color>";
        return string.IsNullOrEmpty(killer)
            ? "<color=#FF7A5C>" + victim + "</color>" + what
            : "<color=" + FlameHex + ">" + killer + "</color>" + what + "  <color=#FF7A5C>" + victim + "</color>";
    }

    void OnPlayerLeft(string playerName)
    {
        AddFeed("<color=#C9BFA9>" + playerName + " left the game</color>");
    }

    /// <summary>"Rocket Launcher at 12.3 m/s" -> "Rocket Launcher".</summary>
    static string StripSpeed(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        int at = s.IndexOf(" at ");
        return at > 0 ? s.Substring(0, at) : s;
    }

    public void AddFeed(string richText)
    {
        feed.Add(new FeedEntry { text = richText, time = Time.time });
        while (feed.Count > FeedLines) feed.RemoveAt(0);
    }

    // ---------------------------------------------------------------- per frame
    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !KeyBindings.EscapeBlocked)
        {
            if (SettingsOpen) ShowSettings(false);   // ESC steps back out of Settings first
            else SetMenu(!menuOpen);
        }
        bool showScores = kb != null && kb.tabKey.isPressed && !menuOpen;
        if (scoreboard.activeSelf != showScores) scoreboard.SetActive(showScores);
        if (showScores) RefreshScores();

        // Mouse: captured while playing, free while a menu is open
        bool wantLocked = !menuOpen && Application.isFocused && NetPlayer.Local != null;
        CursorLockMode mode = wantLocked ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.lockState != mode) Cursor.lockState = mode;
        if (Cursor.visible == wantLocked) Cursor.visible = !wantLocked;

        RefreshFeed();
        RefreshNotice();
        RefreshInfo();
        if (menuOpen) RefreshMenu();
    }

    void RefreshFeed()
    {
        StringBuilder sb = new StringBuilder();
        for (int i = feed.Count - 1; i >= 0; i--)
            if (Time.time - feed[i].time > FeedLife) feed.RemoveAt(i);
        for (int i = 0; i < feed.Count; i++)
        {
            float age = Time.time - feed[i].time;
            int alpha = Mathf.RoundToInt(255f * Mathf.Clamp01((FeedLife - age) / 1.5f));
            sb.Append("<alpha=#").Append(alpha.ToString("X2")).Append('>').Append(feed[i].text).Append('\n');
        }
        string t = sb.ToString();
        if (feedText.text != t) feedText.text = t;
    }

    void RefreshNotice()
    {
        string main = "", sub = "";
        GameSession s = GameSession.Instance;
        NetPlayer me = NetPlayer.Local;
        if (s == null || !s.IsRunning)
        {
            main = "NOT CONNECTED";
        }
        else if (me == null)
        {
            main = "JOINING...";
        }
        else if (me.IsDead)
        {
            main = string.IsNullOrEmpty(killedBy) ? "YOU DIED" : "ELIMINATED BY " + killedBy.ToUpperInvariant();
            float delay = me.Health != null ? me.Health.respawnDelay : 3f;
            float left = deathTime >= 0f ? Mathf.Max(0f, delay - (Time.time - deathTime)) : delay;
            sub = (string.IsNullOrEmpty(killedWith) ? "" : killedWith + "  ·  ") + "respawning in " + Mathf.CeilToInt(left);
        }
        else
        {
            deathTime = -1f;
        }
        if (noticeText.text != main) noticeText.text = main;
        if (subNoticeText.text != sub) subNoticeText.text = sub;
        bool band = !string.IsNullOrEmpty(main) && !menuOpen;
        if (noticeBand.activeSelf != band) noticeBand.SetActive(band);
    }

    void RefreshInfo()
    {
        GameSession s = GameSession.Instance;
        string t = "";
        if (s != null && s.IsRunning)
        {
            int players = NetPlayer.All.Count;
            if (s.IsHost && s.JoinCode != null)
                t = "HOSTING ONLINE  ·  join code <b>" + s.JoinCode + "</b>  ·  " + players + "/" + s.MaxPlayersHere + " players";
            else if (s.IsHost)
                t = "HOSTING  ·  join at " + string.Join(" / ", GameSession.LocalAddresses().ToArray()) + " port " + s.Transport.ConnectionData.Port +
                    "  ·  " + players + "/" + s.MaxPlayersHere + " players";
            else
                t = "CONNECTED to " + s.ConnectAddress + "  ·  " + players + " players";
            t += "\n<size=85%>ESC menu  ·  TAB scores</size>";
        }
        if (infoText.text != t) infoText.text = t;
    }

    void RefreshMenu()
    {
        NetPlayer me = NetPlayer.Local;
        for (int i = 0; i < classButtons.Count; i++)
        {
            bool current = me != null && me.classIndex.Value == i;
            classButtons[i].interactable = me != null && !current;
            string tag = current ? "<color=" + FlameHex + ">CURRENT CLASS</color>" : classRoles[i];
            if (classTags[i].text != tag) classTags[i].text = tag;        }
        GameSession s = GameSession.Instance;
        UiFactory.SetButtonLabel(leaveButton, s != null && s.IsHost ? "END GAME (host)" : "LEAVE GAME");
    }

    void RefreshScores()
    {
        List<NetPlayer> list = new List<NetPlayer>(NetPlayer.All);
        list.RemoveAll(p => p == null);
        list.Sort((a, b) =>
        {
            int t = a.Team.CompareTo(b.Team);                     // team modes: Red, then Blue
            if (t != 0) return t;
            int k = b.kills.Value.CompareTo(a.kills.Value);
            return k != 0 ? k : a.deaths.Value.CompareTo(b.deaths.Value);
        });

        StringBuilder sb = new StringBuilder();
        sb.Append(ScoreHeader);
        foreach (NetPlayer p in list)
        {
            bool me = p.IsOwner;
            bool host = p.OwnerClientId == Unity.Netcode.NetworkManager.ServerClientId;
            // Team modes: names in the team's colour (you are marked instead of highlighted)
            if (p.Team != 0)
            {
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(TeamMember.TextColorOf(p.Team))).Append('>')
                  .Append(p.DisplayName).Append("</color>");
                if (me) sb.Append(" <size=70%>(you)</size>");
                me = false;
            }
            else
            {
                sb.Append(me ? "<color=" + FlameHex + ">" : "");
                sb.Append(p.DisplayName);
            }
            if (host) sb.Append(" <size=70%>(host)</size>");
            sb.Append("<pos=44%>").Append(p.ClassName);
            sb.Append("<pos=72%>").Append(p.kills.Value);
            sb.Append("<pos=86%>").Append(p.deaths.Value);
            sb.Append(me ? "</color>" : "").Append('\n');
        }
        string t = sb.ToString();
        if (scoreText.text != t) scoreText.text = t;
    }
}
