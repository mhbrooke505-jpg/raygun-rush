using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// King of the Hill game mode. Place one in a map with a Control Point and team spawn points
/// (SpawnPoint.team 1 = Red, 2 = Blue). While it is in the scene:
///  - the host puts every player on Red or Blue (the smaller team) and spawns them in their team's area;
///  - teammates can't hurt each other;
///  - a round ends when a team's clock on the point runs out (that team wins the round);
///  - after the intermission the point resets, everyone respawns at full health in their spawn area,
///    teams are evened out if someone left, and the next round starts;
///  - the first team to Rounds To Win takes the match, then the score starts over.
///
/// Multiplayer: the host runs the rounds; every machine shows the state (KothHud).
/// </summary>
public class KingOfTheHill : NetworkBehaviour
{
    public static KingOfTheHill Instance { get; private set; }
    /// <summary>True when the loaded map plays in teams.</summary>
    public static bool TeamsActive { get { return Instance != null; } }

    [Tooltip("The point to fight over. Empty: the first Control Point in the scene.")]
    public ControlPoint point;
    [Tooltip("Seconds between a round's end and the next round.")]
    public float intermission = 8f;
    [Tooltip("Rounds a team needs to win the match. 0 = keep playing rounds forever.")]
    public int roundsToWin = 2;
    [Tooltip("Even out the teams between rounds when one has 2+ more players (after someone leaves).")]
    public bool autoBalance = true;

    public enum Phase : byte { Playing = 0, RoundOver = 1, MatchOver = 2 }

    /// <summary>(winning team) on every machine when a round is decided.</summary>
    public static event System.Action<int> RoundWon;
    /// <summary>(round number) on every machine when a round starts (not the first).</summary>
    public static event System.Action<int> RoundStarted;

    // Host / offline truth; clients read the copies
    Phase phase = Phase.Playing;
    int roundWinner, scoreRed, scoreBlue, round = 1;
    float nextRoundAt;

    readonly NetworkVariable<byte> netPhase = new NetworkVariable<byte>(0);
    readonly NetworkVariable<int> netRoundWinner = new NetworkVariable<int>(0);
    readonly NetworkVariable<int> netScoreRed = new NetworkVariable<int>(0);
    readonly NetworkVariable<int> netScoreBlue = new NetworkVariable<int>(0);
    readonly NetworkVariable<int> netRound = new NetworkVariable<int>(1);
    readonly NetworkVariable<float> netNextRoundIn = new NetworkVariable<float>(0f);

    int shownRound = 1;
    KothHud hud;

    bool Mirror { get { return NetAuthority.IsNetworked && IsSpawned && !IsServer; } }
    bool Authority { get { return !NetAuthority.IsNetworked || (IsSpawned && IsServer); } }

    public Phase CurrentPhase { get { return Mirror ? (Phase)netPhase.Value : phase; } }
    /// <summary>Team that won the round just played (0 while playing).</summary>
    public int RoundWinner { get { return Mirror ? netRoundWinner.Value : roundWinner; } }
    public int Round { get { return Mirror ? netRound.Value : round; } }
    public int Score(int team)
    {
        if (team == TeamMember.Red) return Mirror ? netScoreRed.Value : scoreRed;
        if (team == TeamMember.Blue) return Mirror ? netScoreBlue.Value : scoreBlue;
        return 0;
    }
    /// <summary>Seconds until the next round (0 while playing).</summary>
    public float NextRoundIn { get { return Mirror ? netNextRoundIn.Value : (phase == Phase.Playing ? 0f : Mathf.Max(0f, nextRoundAt - Time.time)); } }

    // ---------------------------------------------------------------- lifecycle
    void Awake()
    {
        Instance = this;
        if (point == null) point = FindFirstObjectByType<ControlPoint>();
        if (point == null) Debug.LogWarning("[KOTH] No Control Point in the scene.", this);
    }

    void OnEnable()
    {
        Instance = this;
        ControlPoint.TeamWon += OnTeamWon;
        ControlPoint.Captured += OnCaptured;
    }

    void OnDisable()
    {
        ControlPoint.TeamWon -= OnTeamWon;
        ControlPoint.Captured -= OnCaptured;
    }

    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (hud != null) Destroy(hud.gameObject);
        base.OnDestroy();
    }

    void Start()
    {
        hud = new GameObject("[KOTH HUD]").AddComponent<KothHud>();
        hud.Init(this);
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) Push();
        shownRound = Round;
    }

    // ---------------------------------------------------------------- events from the point
    void OnTeamWon(ControlPoint p, int team)
    {
        if (p != point) return;
        if (RoundWon != null) RoundWon(team);
        AddFeed(TeamTag(team) + " <color=#F7C724>WINS THE ROUND</color>");
        if (!Authority || phase != Phase.Playing) return;

        roundWinner = team;
        if (team == TeamMember.Red) scoreRed++;
        else if (team == TeamMember.Blue) scoreBlue++;
        bool match = roundsToWin > 0 && Mathf.Max(scoreRed, scoreBlue) >= roundsToWin;
        phase = match ? Phase.MatchOver : Phase.RoundOver;
        nextRoundAt = Time.time + Mathf.Max(1f, match ? intermission * 1.5f : intermission);
        Debug.Log("[KOTH] Round " + round + " won by " + TeamMember.NameOf(team) + " (Red " + scoreRed + " - " + scoreBlue + " Blue)" +
                  (match ? ". " + TeamMember.NameOf(team) + " wins the match." : "."));
        Push();
    }

    void OnCaptured(ControlPoint p, int team)
    {
        if (p != point) return;
        AddFeed(TeamTag(team) + " <color=#C9BFA9>captured the point</color>");
    }

    // ---------------------------------------------------------------- rounds (host / offline)
    void Update()
    {
        if (Authority)
        {
            if (phase != Phase.Playing && Time.time >= nextRoundAt) StartNextRound();
            Push();
        }

        int r = Round;
        if (r != shownRound)
        {
            shownRound = r;
            AddFeed("<color=#F7C724>ROUND " + r + "</color> <color=#C9BFA9>- take the hill!</color>");
            if (RoundStarted != null) RoundStarted(r);
        }
    }

    /// <summary>Host/offline: reset the point and everyone, and start the next round now.</summary>
    public void StartNextRound()
    {
        if (!Authority) return;
        if (phase == Phase.MatchOver)
        {
            scoreRed = scoreBlue = 0;
            round = 0;
        }
        round++;
        phase = Phase.Playing;
        roundWinner = 0;
        if (point != null) point.ResetPoint();
        if (autoBalance) BalanceTeams();
        RespawnEveryone();
        Debug.Log("[KOTH] Round " + round + " starts.");
        Push();
    }

    /// <summary>Everyone back to their team's spawn area at full health (the dead come back too).</summary>
    void RespawnEveryone()
    {
        List<Vector3> taken = new List<Vector3>();
        for (int i = 0; i < NetPlayer.All.Count; i++)
        {
            NetPlayer np = NetPlayer.All[i];
            if (np == null || np.Health == null) continue;
            Vector3 p;
            Quaternion r;
            SpawnPoint.Pick(out p, out r, np.Team, taken);
            taken.Add(p);
            np.Health.RespawnAt(p, r);
        }
    }

    /// <summary>One team has 2+ more players (someone left): move players over until it is even.</summary>
    void BalanceTeams()
    {
        GameSession s = GameSession.Instance;
        if (s == null || !NetAuthority.IsNetworked) return;
        for (int guard = 0; guard < 8; guard++)
        {
            int red, blue;
            s.TeamCounts(out red, out blue);
            if (Mathf.Abs(red - blue) < 2) return;
            int from = red > blue ? TeamMember.Red : TeamMember.Blue;
            int to = from == TeamMember.Red ? TeamMember.Blue : TeamMember.Red;
            // Move the player with the fewest kills (least disruptive)
            NetPlayer pick = null;
            foreach (NetPlayer np in NetPlayer.All)
                if (np != null && np.Team == from && (pick == null || np.kills.Value < pick.kills.Value)) pick = np;
            if (pick == null) return;
            s.ServerSetTeam(pick.OwnerClientId, to);
            Debug.Log("[KOTH] Moved " + pick.DisplayName + " to " + TeamMember.NameOf(to) + " to even the teams.");
            if (IsSpawned && IsServer) MovedClientRpc(NetHealth.ToFixed64(pick.DisplayName), to);
        }
    }

    static string MovedLine(string playerName, int to)
    {
        return playerName + " <color=#C9BFA9>moved to</color> " + TeamTag(to) + " <color=#C9BFA9>to even the teams</color>";
    }

    [ClientRpc]
    void MovedClientRpc(Unity.Collections.FixedString64Bytes playerName, int to) { AddFeed(MovedLine(playerName.ToString(), to)); }

    void Push()
    {
        if (!(IsSpawned && IsServer)) return;
        netPhase.Value = (byte)phase;
        netRoundWinner.Value = roundWinner;
        netScoreRed.Value = scoreRed;
        netScoreBlue.Value = scoreBlue;
        netRound.Value = round;
        netNextRoundIn.Value = phase == Phase.Playing ? 0f : Mathf.Ceil(Mathf.Max(0f, nextRoundAt - Time.time));
    }

    // ---------------------------------------------------------------- feed
    public static string TeamTag(int team)
    {
        return "<color=#" + ColorUtility.ToHtmlStringRGB(TeamMember.TextColorOf(team)) + ">" + TeamMember.NameOf(team).ToUpperInvariant() + " TEAM</color>";
    }

    static void AddFeed(string s)
    {
        if (GameUI.Instance != null) GameUI.Instance.AddFeed(s);
    }
}
