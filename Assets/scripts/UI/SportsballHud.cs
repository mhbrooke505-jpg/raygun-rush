using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sportsball overlay: both teams' scores (top centre) with a diamond in the colour of whoever has the
/// ball, what the ball is doing, your team and the rules; a marker that follows the ball (pinned to the
/// screen's edge when it is out of view); "fire to throw" while you carry it; a flash when you intercept;
/// a banner after each goal and at the end of the match. Built at runtime by Sportsball.
/// </summary>
public class SportsballHud : MonoBehaviour
{
    Sportsball mode;

    class TeamBox
    {
        public int team;
        public GameObject frame;
        public Image fill;
        public TextMeshProUGUI label;
    }

    TeamBox red, blue;
    Image possession;
    TextMeshProUGUI status, youLine, carryHint, interceptFlash;
    RectTransform canvasRect, marker;
    Image markerFill;
    TriangleGlyph markerArrow;
    GameObject banner;
    TextMeshProUGUI bannerText, bannerSub;

    static readonly Color Loose = new Color(0.97f, 0.78f, 0.14f);

    public void Init(Sportsball owner)
    {
        mode = owner;
        Build();
    }

    void Build()
    {
        Canvas canvas = UiFactory.Canvas("SPORTSBALL HUD", 45, transform);
        Transform root = canvas.transform;
        canvasRect = (RectTransform)root;
        Vector2 top = new Vector2(0.5f, 1f);
        Vector2 mid = new Vector2(0.5f, 0.5f);

        red = Box(root, TeamMember.Red, new Vector2(-128f, -14f));
        blue = Box(root, TeamMember.Blue, new Vector2(128f, -14f));

        // Diamond between the scores: who has the ball
        RectTransform mark = UiFactory.Rect(root, "Possession", top, Vector2.zero, new Vector2(34f, 34f));
        mark.pivot = mid;
        mark.anchoredPosition = new Vector2(0f, -46f);
        mark.localRotation = Quaternion.Euler(0f, 0f, 45f);
        UiFactory.Solid(mark, new Color(0.04f, 0.05f, 0.10f, 0.9f));
        RectTransform markFill = UiFactory.Rect(mark, "Fill", mid, Vector2.zero, new Vector2(24f, 24f));
        possession = UiFactory.Solid(markFill, Loose);

        status = UiFactory.Heading(root, "Status", "", 22f, Retro.Cream, top, new Vector2(0f, -88f), new Vector2(900f, 30f),
            TextAlignmentOptions.Center, 4f);
        youLine = UiFactory.Text(root, "You", "", 18f, new Color(0.95f, 0.90f, 0.80f, 0.85f), top, new Vector2(0f, -120f),
            new Vector2(1100f, 28f), TextAlignmentOptions.Center);

        // Middle of the screen
        carryHint = UiFactory.Heading(root, "Carry Hint", "", 24f, Retro.Mustard, mid, new Vector2(0f, -150f), new Vector2(1200f, 34f),
            TextAlignmentOptions.Center, 6f);
        carryHint.outlineWidth = 0.18f;
        carryHint.outlineColor = new Color32(0, 0, 0, 180);
        interceptFlash = UiFactory.Heading(root, "Intercept Flash", "", 40f, Retro.Mustard, mid, new Vector2(0f, 170f), new Vector2(1400f, 56f),
            TextAlignmentOptions.Center, 10f);
        interceptFlash.outlineWidth = 0.2f;
        interceptFlash.outlineColor = new Color32(0, 0, 0, 200);

        // The ball marker
        marker = UiFactory.Rect(root, "Ball Marker", mid, Vector2.zero, new Vector2(26f, 26f));
        RectTransform diamond = UiFactory.Rect(marker, "Diamond", mid, Vector2.zero, new Vector2(18f, 18f));
        diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
        UiFactory.Solid(diamond, new Color(0.04f, 0.05f, 0.10f, 0.85f));
        RectTransform dFill = UiFactory.Rect(diamond, "Fill", mid, Vector2.zero, new Vector2(12f, 12f));
        markerFill = UiFactory.Solid(dFill, Loose);
        RectTransform arrow = UiFactory.Rect(marker, "Arrow", mid, Vector2.zero, new Vector2(12f, 14f));
        markerArrow = arrow.gameObject.AddComponent<TriangleGlyph>();     // points right (+x) when unrotated
        markerArrow.color = Retro.Cream;

        // After a goal / the match
        RectTransform band = UiFactory.Rect(root, "Goal Banner", top, new Vector2(0f, -186f), new Vector2(4000f, 116f));
        UiFactory.Solid(band, new Color(0.04f, 0.05f, 0.10f, 0.88f));
        banner = band.gameObject;
        bannerText = UiFactory.Heading(band, "Title", "", 50f, Retro.Mustard, mid, new Vector2(0f, 18f),
            new Vector2(1600f, 64f), TextAlignmentOptions.Center, 10f);
        bannerSub = UiFactory.Text(band, "Sub", "", 24f, Retro.Cream, mid, new Vector2(0f, -34f),
            new Vector2(1600f, 36f), TextAlignmentOptions.Center);
        banner.SetActive(false);
    }

    TeamBox Box(Transform root, int team, Vector2 pos)
    {
        Vector2 top = new Vector2(0.5f, 1f);
        TeamBox b = new TeamBox { team = team };
        RectTransform frame = UiFactory.Rect(root, TeamMember.NameOf(team) + " Ball Frame", top, pos + new Vector2(0f, 4f), new Vector2(228f, 72f));
        UiFactory.Solid(frame, Retro.Mustard);
        b.frame = frame.gameObject;
        RectTransform box = UiFactory.Rect(root, TeamMember.NameOf(team) + " Score", top, pos, new Vector2(220f, 64f));
        b.fill = UiFactory.Solid(box, TeamMember.ColorOf(team));
        b.label = UiFactory.Heading(box, "Score", "", 32f, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(210f, 60f),
            TextAlignmentOptions.Center, 3f);
        b.label.outlineWidth = 0.15f;
        b.label.outlineColor = new Color32(0, 0, 0, 160);
        return b;
    }

    void LateUpdate()
    {
        if (mode == null) { Destroy(gameObject); return; }
        bool menu = GameUI.Instance != null && GameUI.Instance.MenuOpen;
        Sportsball.Phase ph = mode.CurrentPhase;
        Sportsball.BallState bs = mode.Ball;
        NetPlayer carrier = mode.Carrier;
        int holder = carrier != null ? carrier.Team : 0;
        NetPlayer me = NetPlayer.Local;
        int myTeam = me != null ? me.Team : 0;
        bool mine = carrier != null && carrier == me;

        RefreshBox(red, holder);
        RefreshBox(blue, holder);
        possession.color = holder != 0 ? TeamMember.ColorOf(holder) : Loose;

        // What the ball is doing
        string s;
        if (ph == Sportsball.Phase.Kickoff) s = "BALL DROPS IN " + Mathf.Max(1, Mathf.CeilToInt(mode.Timer)) + "  ·  CATCH IT IN THE AIR";
        else if (ph == Sportsball.Phase.Scored) s = "NEXT DROP IN " + Mathf.CeilToInt(mode.Timer);
        else if (ph == Sportsball.Phase.MatchOver) s = "MATCH OVER";
        else if (mine) s = "<color=#F7C724>YOU HAVE THE BALL</color>";
        else if (carrier != null)
            s = Colored(holder, (carrier.DisplayName + " has the ball").ToUpperInvariant()) +
                (myTeam != 0 ? (holder == myTeam ? "  ·  GET OPEN" : "  ·  TAKE IT BACK") : "");
        else if (mode.BallDropping) s = "THE BALL IS DROPPING  ·  GRAB IT";
        else s = "LOOSE BALL  ·  GRAB IT";
        if (status.text != s) status.text = s;

        string you = myTeam != 0 ? "YOU ARE " + Colored(myTeam, TeamMember.NameOf(myTeam).ToUpperInvariant()) + "  ·  " : "";
        you += "SCORE IN THE OTHER TEAM'S GOALS:  LOW GOAL 1  ·  HIGH HOOP 3";
        if (mode.scoreToWin > 0) you += "  ·  FIRST TO " + mode.scoreToWin;
        if (youLine.text != you) youLine.text = you;

        string hint = mine && !menu ? "FIRE: THROW  ·  INTO A GOAL OR TO A TEAMMATE" : "";
        if (carryHint.text != hint) carryHint.text = hint;

        float since = Time.time - mode.LocalInterceptAt;
        string flash = since < 2.5f && !menu ? "INTERCEPTION!  +" + Mathf.RoundToInt(mode.interceptBoost * 100f) + "% SPEED" : "";
        if (interceptFlash.text != flash) interceptFlash.text = flash;

        UpdateMarker(bs, mine, holder, menu);

        // Banner after a goal and at the end of the match
        bool showBanner = (ph == Sportsball.Phase.Scored || ph == Sportsball.Phase.MatchOver) && !menu;
        if (banner.activeSelf != showBanner) banner.SetActive(showBanner);
        if (showBanner)
        {
            string title, sub;
            if (ph == Sportsball.Phase.MatchOver)
            {
                int w = mode.Winner;
                title = Colored(w, TeamMember.NameOf(w).ToUpperInvariant() + " TEAM") + " WINS THE MATCH";
                sub = (myTeam == 0 ? "" : myTeam == w ? "VICTORY  ·  " : "DEFEAT  ·  ") +
                      mode.Score(TeamMember.Red) + " - " + mode.Score(TeamMember.Blue) + "  ·  new match in " + Mathf.CeilToInt(mode.Timer);
            }
            else
            {
                int t = mode.LastGoalTeam;
                int pts = mode.LastGoalPoints;
                title = Colored(t, TeamMember.NameOf(t).ToUpperInvariant() + " SCORES") + (pts >= 3 ? "  ·  3-POINTER!" : "  ·  +1");
                string by = mode.LastScorer;
                sub = by.Length == 0 ? "" : mode.LastGoalOwn ? "own goal by " + by + "  ·  " : "by " + by + "  ·  ";
                sub += "next drop in " + Mathf.CeilToInt(mode.Timer);
            }
            if (bannerText.text != title) bannerText.text = title;
            if (bannerSub.text != sub) bannerSub.text = sub;
        }
    }

    void UpdateMarker(Sportsball.BallState bs, bool mine, int holder, bool menu)
    {
        Camera cam = Camera.main;
        bool show = !menu && !mine && cam != null && (bs == Sportsball.BallState.Free || bs == Sportsball.BallState.Hover ||
                                                      bs == Sportsball.BallState.Carried);
        if (marker.gameObject.activeSelf != show) marker.gameObject.SetActive(show);
        if (!show) return;

        markerFill.color = holder != 0 ? TeamMember.ColorOf(holder) : Loose;
        Vector3 world = mode.BallPosition + Vector3.up * (bs == Sportsball.BallState.Carried ? 1.2f : 0.6f);
        Vector3 sp = cam.WorldToScreenPoint(world);
        bool behind = sp.z < 0f;
        if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }

        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out local);
        Vector2 half = canvasRect.rect.size * 0.5f - new Vector2(40f, 40f);
        bool off = behind || Mathf.Abs(local.x) > half.x || Mathf.Abs(local.y) > half.y;
        if (off)
        {
            // Pin to the edge, in the direction of the ball
            if (behind && local.sqrMagnitude < 1f) local = Vector2.down;
            float k = Mathf.Min(half.x / Mathf.Max(0.001f, Mathf.Abs(local.x)), half.y / Mathf.Max(0.001f, Mathf.Abs(local.y)));
            local *= Mathf.Min(1f, k);
            float ang = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
            markerArrow.rectTransform.anchoredPosition = local.normalized * 20f;
            markerArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ang);
        }
        if (markerArrow.enabled != off) markerArrow.enabled = off;
        marker.anchoredPosition = local;
    }

    void RefreshBox(TeamBox b, int holder)
    {
        bool has = holder == b.team;
        if (b.frame.activeSelf != has) b.frame.SetActive(has);
        Color c = TeamMember.ColorOf(b.team);
        b.fill.color = has ? c : new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f, 0.9f);
        string t = TeamMember.NameOf(b.team).ToUpperInvariant() + "  " + mode.Score(b.team);
        if (b.label.text != t) b.label.text = t;
    }

    static string Colored(int team, string s)
    {
        return "<color=#" + ColorUtility.ToHtmlStringRGB(TeamMember.TextColorOf(team)) + ">" + s + "</color>";
    }
}
