using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A capture point for two teams. Stand in the circle to capture it; while your team holds it, your
/// team's clock runs down from 5:00. The first team whose clock reaches 0:00 wins.
///
///  - Capturing a neutral point (or one the enemy holds) takes Capture Time with one player on it;
///    more teammates on the point capture faster (up to Max Capturers).
///  - Both teams on the point: contested, nothing moves.
///  - An enemy capture in progress must be pushed back to zero before your own begins.
///  - Nobody on it: unfinished progress slowly drains away. The owner keeps it until someone takes it.
///
/// Teams come from TeamMember.teamId on the players (Team A Id / Team B Id); team 0 players can't capture.
/// Multiplayer: the host runs the point and every machine shows it. Works offline too.
/// </summary>
public class ControlPoint : NetworkBehaviour
{
    [System.Serializable]
    public class Team
    {
        public int teamId = 1;
        public string name = "Red";
        public Color color = new Color(0.86f, 0.17f, 0.12f);
    }

    [Header("Teams")]
    public Team teamA = new Team { teamId = 1, name = "Red", color = new Color(0.86f, 0.17f, 0.12f) };
    public Team teamB = new Team { teamId = 2, name = "Blue", color = new Color(0.20f, 0.45f, 0.95f) };

    [Header("Rules")]
    [Tooltip("Each team's clock starts here (seconds) and runs down only while that team holds the point.")]
    public float startingTime = 300f;
    [Tooltip("Seconds for one player to capture the point.")]
    public float captureTime = 8f;
    [Tooltip("Teammates beyond this many don't capture any faster.")]
    public int maxCapturers = 3;
    [Tooltip("Each extra capturer adds this fraction of one player's speed.")]
    public float extraCapturerBonus = 0.5f;
    [Tooltip("Unfinished progress drains at this fraction of capture speed when nobody is on the point.")]
    public float decayRate = 0.5f;

    [Header("Capture zone")]
    public float radius = 4f;
    [Tooltip("How far above the point's base a player still counts as on it.")]
    public float height = 3f;

    [Header("Visuals (optional)")]
    public Color neutralColor = new Color(0.75f, 0.72f, 0.65f);
    [Tooltip("Tinted with the owner's color.")]
    public Renderer[] ownerTinted;
    [Tooltip("Grows with the capture in progress, tinted with the capturing team's color.")]
    public Transform progressFill;
    public Renderer progressFillRenderer;
    [Tooltip("Shows both clocks above the point.")]
    public TextMeshPro label;

    /// <summary>Raised on every machine when a team takes the point (point, team id).</summary>
    public static event System.Action<ControlPoint, int> Captured;
    /// <summary>Raised on every machine when a team's clock runs out (point, winning team id).</summary>
    public static event System.Action<ControlPoint, int> TeamWon;

    /// <summary>Every control point in the loaded scenes.</summary>
    public static readonly List<ControlPoint> All = new List<ControlPoint>();

    // The real state lives here on the host (and offline); clients read the network copies
    int owner, capturing, winner;
    float progress, timeA, timeB;

    readonly NetworkVariable<int> netOwner = new NetworkVariable<int>(0);
    readonly NetworkVariable<int> netCapturing = new NetworkVariable<int>(0);
    readonly NetworkVariable<int> netWinner = new NetworkVariable<int>(0);
    readonly NetworkVariable<float> netProgress = new NetworkVariable<float>(0f);
    readonly NetworkVariable<float> netTimeA = new NetworkVariable<float>(0f);
    readonly NetworkVariable<float> netTimeB = new NetworkVariable<float>(0f);
    readonly NetworkVariable<bool> netContested = new NetworkVariable<bool>(false);

    int shownWinner;
    bool contested;
    readonly Collider[] hits = new Collider[64];
    readonly HashSet<Health> counted = new HashSet<Health>();
    MaterialPropertyBlock block;

    // ---------------------------------------------------------------- state (any machine)
    bool Mirror { get { return NetAuthority.IsNetworked && IsSpawned && !IsServer; } }
    bool Authority { get { return !NetAuthority.IsNetworked || (IsSpawned && IsServer); } }

    /// <summary>Team id holding the point (0 = nobody yet).</summary>
    public int Owner { get { return Mirror ? netOwner.Value : owner; } }
    /// <summary>Team id whose capture is in progress (0 = none).</summary>
    public int CapturingTeam { get { return Mirror ? netCapturing.Value : capturing; } }
    /// <summary>0-1 progress of the capture in progress.</summary>
    public float Progress { get { return Mirror ? netProgress.Value : progress; } }
    /// <summary>Team id that won (0 = still playing).</summary>
    public int Winner { get { return Mirror ? netWinner.Value : winner; } }
    /// <summary>Seconds left on a team's clock.</summary>
    public float TimeLeft(int teamId)
    {
        if (teamId == teamA.teamId) return Mirror ? netTimeA.Value : timeA;
        if (teamId == teamB.teamId) return Mirror ? netTimeB.Value : timeB;
        return 0f;
    }
    /// <summary>True while both teams stand on it.</summary>
    public bool Contested { get { return Mirror ? netContested.Value : contested; } }

    public Team TeamById(int id) { return id == teamA.teamId ? teamA : id == teamB.teamId ? teamB : null; }

    // ---------------------------------------------------------------- lifecycle
    void Awake()
    {
        timeA = timeB = startingTime;
        block = new MaterialPropertyBlock();
    }

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public override void OnNetworkSpawn()
    {
        if (IsServer) Push();
        shownWinner = Winner;
    }

    /// <summary>Host/offline: back to neutral with full clocks.</summary>
    public void ResetPoint()
    {
        if (!Authority) return;
        owner = capturing = winner = 0;
        progress = 0f;
        contested = false;
        timeA = timeB = startingTime;
        Push();
    }

    void Update()
    {
        if (Authority) Tick(Time.deltaTime);
        Present();
    }

    // ---------------------------------------------------------------- rules (host / offline)
    void Tick(float dt)
    {
        if (winner != 0) { contested = false; return; }

        int a, b;
        CountPlayers(out a, out b);
        contested = a > 0 && b > 0;

        if (!contested)
        {
            int team = a > 0 ? teamA.teamId : b > 0 ? teamB.teamId : 0;
            int count = Mathf.Max(a, b);
            float rate = captureTime > 0.01f ? 1f / captureTime : 1000f;
            float speed = rate * (1f + extraCapturerBonus * (Mathf.Min(count, Mathf.Max(1, maxCapturers)) - 1));

            if (team != 0 && team == owner && progress > 0f)
            {
                // The holders stepped back on: they push the enemy's attempt back
                progress -= speed * dt;
                if (progress <= 0f) { progress = 0f; capturing = 0; }
            }
            else if (team != 0 && team != owner)
            {
                if (capturing != 0 && capturing != team)
                {
                    // Push the other team's capture back first
                    progress -= speed * dt;
                    if (progress <= 0f) { progress = 0f; capturing = 0; }
                }
                else
                {
                    capturing = team;
                    progress += speed * dt;
                    if (progress >= 1f)
                    {
                        owner = team;
                        capturing = 0;
                        progress = 0f;
                        CapturedClientRpcOrLocal(team);
                    }
                }
            }
            else if (progress > 0f)
            {
                // Nobody capturing (empty, or only the owners standing on it): the attempt fades
                progress -= rate * decayRate * dt;
                if (progress <= 0f) { progress = 0f; capturing = 0; }
            }
        }

        // The holder's clock runs down
        if (owner == teamA.teamId) timeA = Mathf.Max(0f, timeA - dt);
        else if (owner == teamB.teamId) timeB = Mathf.Max(0f, timeB - dt);

        if (owner != 0 && TimeLeftLocal(owner) <= 0f)
        {
            winner = owner;
            Debug.Log("[Control Point] " + TeamById(winner).name + " team wins.");
        }
        Push();
    }

    float TimeLeftLocal(int team) { return team == teamA.teamId ? timeA : timeB; }

    void CountPlayers(out int a, out int b)
    {
        a = b = 0;
        counted.Clear();
        // A sphere around the whole cylinder (Inside() then trims it to the cylinder)
        float halfH = height * 0.5f + 1.5f;
        Vector3 c = transform.position + Vector3.up * (height * 0.5f);
        int n = Physics.OverlapSphereNonAlloc(c, Mathf.Sqrt(radius * radius + halfH * halfH), hits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Health h = hits[i].GetComponentInParent<Health>();
            if (h == null || h.IsDead || !counted.Add(h)) continue;
            if (h.GetComponent<playerMotor>() == null) continue;   // players only, not dummies
            if (!Inside(h.transform.position)) continue;
            TeamMember tm = h.GetComponentInParent<TeamMember>();
            if (tm == null) continue;
            if (tm.teamId == teamA.teamId) a++;
            else if (tm.teamId == teamB.teamId) b++;
        }
    }

    /// <summary>Inside the cylinder: within the radius on the ground plane and up to Height above the base.</summary>
    public bool Inside(Vector3 p)
    {
        Vector3 local = p - transform.position;
        float up = Vector3.Dot(local, Vector3.up);
        if (up < -1.5f || up > height + 1.5f) return false;   // a player's pivot sits ~1 m above their feet
        local.y = 0f;
        return local.sqrMagnitude <= radius * radius;
    }

    void Push()
    {
        if (!(IsSpawned && IsServer)) return;
        netOwner.Value = owner;
        netCapturing.Value = capturing;
        netWinner.Value = winner;
        netProgress.Value = progress;
        netTimeA.Value = timeA;
        netTimeB.Value = timeB;
        netContested.Value = contested;
    }

    void CapturedClientRpcOrLocal(int team)
    {
        if (IsSpawned && IsServer) CapturedClientRpc(team);
        else OnCaptured(team);
    }

    [ClientRpc]
    void CapturedClientRpc(int team) { OnCaptured(team); }

    void OnCaptured(int team)
    {
        Sfx.At(SfxId.KillConfirm, transform.position + Vector3.up, 1f, 0.8f);
        if (Captured != null) Captured(this, team);
    }

    // ---------------------------------------------------------------- presentation (every machine)
    void Present()
    {
        int o = Owner, w = Winner;
        if (w != shownWinner)
        {
            shownWinner = w;
            if (w != 0 && TeamWon != null) TeamWon(this, w);
        }

        Team ot = TeamById(o);
        Tint(ownerTinted, ot != null ? ot.color : neutralColor);

        if (progressFill != null)
        {
            float p = Progress;
            Team ct = TeamById(CapturingTeam);
            bool show = p > 0.001f && ct != null;
            if (progressFill.gameObject.activeSelf != show) progressFill.gameObject.SetActive(show);
            if (show)
            {
                float s = Mathf.Lerp(0.05f, 1f, p);
                progressFill.localScale = new Vector3(s, progressFill.localScale.y, s);
                if (progressFillRenderer != null) Tint(progressFillRenderer, ct.color);
            }
        }

        if (label != null)
        {
            string text;
            if (w != 0) text = Colored(TeamById(w), TeamById(w).name.ToUpperInvariant() + " WINS");
            else
                text = Colored(teamA, teamA.name.ToUpperInvariant() + " " + Clock(TimeLeft(teamA.teamId))) + "   " +
                       Colored(teamB, teamB.name.ToUpperInvariant() + " " + Clock(TimeLeft(teamB.teamId)));
            if (label.text != text) label.text = text;
            Camera cam = Camera.main;
            if (cam != null) label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.transform.position);
        }
    }

    /// <summary>m:ss, rounded up so the clock reads 0:00 only when it has run out.</summary>
    public static string Clock(float seconds)
    {
        int s = Mathf.CeilToInt(Mathf.Max(0f, seconds));
        return (s / 60) + ":" + (s % 60).ToString("00");
    }

    static string Colored(Team t, string s)
    {
        return "<color=#" + ColorUtility.ToHtmlStringRGB(t.color) + ">" + s + "</color>";
    }

    void Tint(Renderer[] rs, Color c)
    {
        if (rs == null) return;
        for (int i = 0; i < rs.Length; i++) Tint(rs[i], c);
    }

    void Tint(Renderer r, Color c)
    {
        if (r == null) return;
        r.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c);   // URP Lit / Unlit
        block.SetColor("_Color", c);       // Built-in / Standard
        r.SetPropertyBlock(block);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
        const int segs = 48;
        for (int ring = 0; ring < 2; ring++)
        {
            float y = ring == 0 ? 0f : height;
            Vector3 prev = transform.position + new Vector3(radius, y, 0f);
            for (int i = 1; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                Vector3 p = transform.position + new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
                Gizmos.DrawLine(prev, p);
                prev = p;
            }
        }
    }
}
