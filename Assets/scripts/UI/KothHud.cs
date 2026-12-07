using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// King of the Hill overlay (top centre): both team clocks with the holder highlighted, the point's state,
/// capture progress, your team and the round score; a banner between rounds. Built at runtime by KingOfTheHill.
/// </summary>
public class KothHud : MonoBehaviour
{
    KingOfTheHill mode;

    class TeamBox
    {
        public int team;
        public GameObject frame;
        public Image fill;
        public TextMeshProUGUI clock;
    }

    TeamBox red, blue;
    Image pointMark;
    TextMeshProUGUI status, youLine;
    GameObject barRoot;
    RectTransform barFill;
    Image barFillImg;
    GameObject banner;
    TextMeshProUGUI bannerText, bannerSub;

    const float BarWidth = 360f;

    public void Init(KingOfTheHill owner)
    {
        mode = owner;
        Build();
    }

    void Build()
    {
        Canvas canvas = UiFactory.Canvas("KOTH HUD", 45, transform);
        Transform root = canvas.transform;
        Vector2 top = new Vector2(0.5f, 1f);

        red = Box(root, TeamMember.Red, new Vector2(-128f, -14f));
        blue = Box(root, TeamMember.Blue, new Vector2(128f, -14f));

        // Diamond between the clocks in the holder's colour
        RectTransform mark = UiFactory.Rect(root, "Point Mark", top, Vector2.zero, new Vector2(34f, 34f));
        mark.pivot = new Vector2(0.5f, 0.5f);
        mark.anchoredPosition = new Vector2(0f, -46f);
        mark.localRotation = Quaternion.Euler(0f, 0f, 45f);
        UiFactory.Solid(mark, new Color(0.04f, 0.05f, 0.10f, 0.9f));
        RectTransform markFill = UiFactory.Rect(mark, "Fill", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));
        pointMark = UiFactory.Solid(markFill, TeamMember.ColorOf(0));

        status = UiFactory.Heading(root, "Status", "", 22f, Retro.Cream, top, new Vector2(0f, -88f), new Vector2(760f, 30f),
            TextAlignmentOptions.Center, 4f);

        RectTransform track = UiFactory.Rect(root, "Capture Bar", top, new Vector2(0f, -122f), new Vector2(BarWidth + 6f, 14f));
        UiFactory.Solid(track, new Color(0.04f, 0.05f, 0.10f, 0.85f));
        barRoot = track.gameObject;
        barFill = UiFactory.Rect(track, "Fill", new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(0f, 8f));
        barFillImg = UiFactory.Solid(barFill, Color.white);

        youLine = UiFactory.Text(root, "You", "", 18f, new Color(0.95f, 0.90f, 0.80f, 0.85f), top, new Vector2(0f, -142f),
            new Vector2(900f, 28f), TextAlignmentOptions.Center);

        // Between rounds
        // Below the clocks, above the death notice band (GameUI)
        RectTransform band = UiFactory.Rect(root, "Round Banner", top, new Vector2(0f, -186f), new Vector2(4000f, 116f));
        UiFactory.Solid(band, new Color(0.04f, 0.05f, 0.10f, 0.88f));
        banner = band.gameObject;
        bannerText = UiFactory.Heading(band, "Title", "", 50f, Retro.Mustard, new Vector2(0.5f, 0.5f), new Vector2(0f, 18f),
            new Vector2(1600f, 64f), TextAlignmentOptions.Center, 10f);
        bannerSub = UiFactory.Text(band, "Sub", "", 24f, Retro.Cream, new Vector2(0.5f, 0.5f), new Vector2(0f, -34f),
            new Vector2(1600f, 36f), TextAlignmentOptions.Center);
        banner.SetActive(false);
    }

    TeamBox Box(Transform root, int team, Vector2 pos)
    {
        Vector2 top = new Vector2(0.5f, 1f);
        TeamBox b = new TeamBox { team = team };
        RectTransform frame = UiFactory.Rect(root, TeamMember.NameOf(team) + " Holder Frame", top, pos + new Vector2(0f, 4f), new Vector2(228f, 72f));
        UiFactory.Solid(frame, Retro.Mustard);
        b.frame = frame.gameObject;
        RectTransform box = UiFactory.Rect(root, TeamMember.NameOf(team) + " Clock", top, pos, new Vector2(220f, 64f));
        b.fill = UiFactory.Solid(box, TeamMember.ColorOf(team));
        b.clock = UiFactory.Heading(box, "Clock", "", 32f, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(210f, 60f),
            TextAlignmentOptions.Center, 3f);
        b.clock.outlineWidth = 0.15f;
        b.clock.outlineColor = new Color32(0, 0, 0, 160);
        return b;
    }

    void LateUpdate()
    {
        if (mode == null) { Destroy(gameObject); return; }
        ControlPoint cp = mode.point;
        int owner = cp != null ? cp.Owner : 0;
        int capturing = cp != null ? cp.CapturingTeam : 0;
        float progress = cp != null ? cp.Progress : 0f;
        bool contested = cp != null && cp.Contested;

        RefreshBox(red, cp, owner);
        RefreshBox(blue, cp, owner);
        pointMark.color = TeamMember.ColorOf(owner);

        // What the point is doing
        string s;
        if (cp == null) s = "NO CONTROL POINT";
        else if (cp.Winner != 0) s = TeamMember.NameOf(cp.Winner).ToUpperInvariant() + " TEAM'S CLOCK RAN OUT";
        else if (contested) s = "<color=#F7C724>CONTESTED</color>";
        else if (capturing != 0 && progress > 0f)
            s = Colored(capturing, TeamMember.NameOf(capturing).ToUpperInvariant() + " CAPTURING") + "  " + Mathf.RoundToInt(progress * 100f) + "%";
        else if (owner != 0) s = Colored(owner, TeamMember.NameOf(owner).ToUpperInvariant() + " HOLDS THE POINT");
        else s = "POINT NEUTRAL  ·  STAND ON IT TO CAPTURE";
        if (status.text != s) status.text = s;

        bool bar = cp != null && capturing != 0 && progress > 0.001f;
        if (barRoot.activeSelf != bar) barRoot.SetActive(bar);
        if (bar)
        {
            barFill.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(progress), 8f);
            barFillImg.color = TeamMember.ColorOf(capturing);
        }

        // Your team and the score
        NetPlayer me = NetPlayer.Local;
        int myTeam = me != null ? me.Team : 0;
        string you = myTeam != 0 ? "YOU ARE " + Colored(myTeam, TeamMember.NameOf(myTeam).ToUpperInvariant()) + "  ·  " : "";
        you += "ROUND " + mode.Round + "  ·  " + Colored(TeamMember.Red, "RED " + mode.Score(TeamMember.Red)) + " - " +
               Colored(TeamMember.Blue, mode.Score(TeamMember.Blue) + " BLUE");
        if (mode.roundsToWin > 0) you += "  ·  FIRST TO " + mode.roundsToWin;
        if (youLine.text != you) youLine.text = you;

        // Banner between rounds
        KingOfTheHill.Phase ph = mode.CurrentPhase;
        bool showBanner = ph != KingOfTheHill.Phase.Playing && (GameUI.Instance == null || !GameUI.Instance.MenuOpen);
        if (banner.activeSelf != showBanner) banner.SetActive(showBanner);
        if (showBanner)
        {
            int w = mode.RoundWinner;
            bool won = myTeam != 0 && myTeam == w;
            string title = Colored(w, TeamMember.NameOf(w).ToUpperInvariant() + " TEAM") +
                           (ph == KingOfTheHill.Phase.MatchOver ? " WINS THE MATCH" : " WINS THE ROUND");
            string sub = (myTeam == 0 ? "" : won ? "VICTORY  ·  " : "DEFEAT  ·  ") +
                         (ph == KingOfTheHill.Phase.MatchOver ? "new match in " : "next round in ") + Mathf.CeilToInt(mode.NextRoundIn);
            if (bannerText.text != title) bannerText.text = title;
            if (bannerSub.text != sub) bannerSub.text = sub;
        }
    }

    void RefreshBox(TeamBox b, ControlPoint cp, int owner)
    {
        bool holding = owner == b.team;
        if (b.frame.activeSelf != holding) b.frame.SetActive(holding);
        Color c = TeamMember.ColorOf(b.team);
        // Bright while holding (clock running), dimmed otherwise
        b.fill.color = holding ? c : new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, 0.85f);
        string t = TeamMember.NameOf(b.team).ToUpperInvariant() + "  " + (cp != null ? ControlPoint.Clock(cp.TimeLeft(b.team)) : "-:--");
        if (b.clock.text != t) b.clock.text = t;
    }

    static string Colored(int team, string s)
    {
        return "<color=#" + ColorUtility.ToHtmlStringRGB(TeamMember.TextColorOf(team)) + ">" + s + "</color>";
    }
}
