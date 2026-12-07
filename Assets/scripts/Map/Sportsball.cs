using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Sportsball (three against three). Place one in a map with team spawn points and Sportsball Goals (two per team).
///  - Each kickoff the ball hangs high above the middle, then drops slowly: a quick player can catch it
///    in the air before it lands.
///  - Touch the ball to grab it. While you carry it your weapons don't fire: primary fire throws it
///    where you aim, into a goal or to a teammate (who catches it by touching it).
///  - Catch a ball the other team threw before it touches anything: an interception, and a speed boost.
///  - The carrier drops the ball when they die.
///  - Low goal = 1 point, high hoop = 3. A goal scores for the team that doesn't defend it.
///  - After a goal everyone goes back to their spawn and the ball drops again. First to Score To Win
///    takes the match, then a new one starts.
/// Teams work as in King of the Hill: the host puts everyone on Red or Blue, no friendly fire.
///
/// Multiplayer: the host runs the ball (its own bounce physics, below) and the rules; every machine
/// runs the same physics from the host's latest state so the ball moves smoothly, and draws the ball
/// in the carrier's hands. Works offline too.
/// </summary>
[DefaultExecutionOrder(100)]   // after the cameras have moved: the ball in your hands doesn't lag
public class Sportsball : NetworkBehaviour
{
    public static Sportsball Instance { get; private set; }
    /// <summary>True when the loaded map plays in teams.</summary>
    public static bool TeamsActive { get { return Instance != null; } }

    [Header("Rules")]
    [Tooltip("Points a team needs to win the match.")]
    public int scoreToWin = 10;
    [Tooltip("Seconds the ball hangs in the sky before the match's first drop (players are still arriving).")]
    public float firstKickoff = 6f;
    [Tooltip("Seconds the ball hangs in the sky before it drops, after a goal.")]
    public float kickoffDelay = 3f;
    [Tooltip("Seconds between a goal and the next kickoff.")]
    public float goalPause = 4f;
    [Tooltip("Seconds between the match's end and the next match.")]
    public float matchPause = 10f;
    [Tooltip("Even out the teams at kickoff when one has 2+ more players (after someone leaves).")]
    public bool autoBalance = true;

    [Header("Ball")]
    [Tooltip("The ball's model. Created if empty.")]
    public Transform ball;
    [Tooltip("Lines and marks under the falling ball. Optional.")]
    public Material beamMaterial;
    [Tooltip("Where the ball waits before it drops.")]
    public Vector3 dropPoint = new Vector3(0f, 22f, 0f);
    [Tooltip("The kickoff ball falls no faster than this (m/s).")]
    public float dropSpeed = 6f;
    public float throwSpeed = 26f;
    [Tooltip("Share of the thrower's own velocity the ball keeps.")]
    public float inheritVelocity = 0.6f;
    [Tooltip("How far from a player's body the ball can be grabbed (m).")]
    public float grabReach = 0.45f;
    [Tooltip("The thrower can't catch their own throw for this long (s).")]
    public float regrabDelay = 0.6f;
    [Tooltip("Speed bonus for an interception (0.35 = +35%) and how long it lasts.")]
    public float interceptBoost = 0.35f;
    public float interceptBoostTime = 5f;
    [Tooltip("A loose ball nobody touches for this long drops again from the sky (stuck somewhere).")]
    public float restResetTime = 20f;
    [Tooltip("Outside this box the ball is out of bounds and drops again.")]
    public Vector3 boundsMin = new Vector3(-29f, -5f, -53f);
    public Vector3 boundsMax = new Vector3(29f, 80f, 53f);

    public const float Radius = 0.3f;
    const float Gravity = 9.81f;
    const float Skin = 0.01f;
    const float Bounce = 0.55f;      // share of the speed into a surface that comes back
    const float Grip = 0.85f;        // share of the sliding speed kept by a bounce
    const float RollDrag = 1.1f;     // per second, while on the ground
    const float StopSpeed = 0.12f;

    public enum Phase : byte { Kickoff = 0, Live = 1, Scored = 2, MatchOver = 3 }
    public enum BallState : byte { Hidden = 0, Hover = 1, Free = 2, Carried = 3 }
    enum Ev : byte { Grab = 1, Intercept = 2, Throw = 3, Goal = 4, Dropped = 5, OutOfBounds = 6, Reset = 7, Moved = 8, Released = 9 }

    /// <summary>(scoring team, points) on every machine when a goal goes in.</summary>
    public static event System.Action<int, int> GoalScored;
    /// <summary>(player) on every machine when someone intercepts a throw.</summary>
    public static event System.Action<NetPlayer> Intercepted;

    // ---------------------------------------------------------------- host / offline truth
    Phase phase = Phase.Kickoff;
    float phaseEnds;
    int scoreRed, scoreBlue, winner;
    int lastTeam, lastPoints;
    bool lastOwnGoal;
    string lastScorer = "", sentScorer = "";
    bool started;

    BallState state = BallState.Hover;
    Vector3 pos, vel, prevPos;
    bool slowFall, inFlight;
    NetPlayer carrier, thrower;
    int throwerTeam;
    float throwTime = -10f, restSince;

    // ---------------------------------------------------------------- network copies
    readonly NetworkVariable<byte> netPhase = new NetworkVariable<byte>(0);
    readonly NetworkVariable<int> netScoreRed = new NetworkVariable<int>(0);
    readonly NetworkVariable<int> netScoreBlue = new NetworkVariable<int>(0);
    readonly NetworkVariable<float> netTimer = new NetworkVariable<float>(0f);
    readonly NetworkVariable<int> netWinner = new NetworkVariable<int>(0);
    readonly NetworkVariable<int> netLastGoal = new NetworkVariable<int>(0);   // team | points << 4 | own goal << 8
    readonly NetworkVariable<FixedString64Bytes> netLastScorer = new NetworkVariable<FixedString64Bytes>();
    readonly NetworkVariable<byte> netBallState = new NetworkVariable<byte>(1);
    readonly NetworkVariable<Vector3> netBallPos = new NetworkVariable<Vector3>(Vector3.zero);
    readonly NetworkVariable<Vector3> netBallVel = new NetworkVariable<Vector3>(Vector3.zero);
    readonly NetworkVariable<ulong> netCarrier = new NetworkVariable<ulong>(0);
    readonly NetworkVariable<byte> netBallFlags = new NetworkVariable<byte>(0);   // 1 = slow fall, 2 = thrown and untouched

    // ---------------------------------------------------------------- client simulation and looks
    Vector3 simPos, simPrev, simVel, seenPos, seenVel, renderOffset, renderPos;
    byte seenState = 255;
    bool haveRender;
    Renderer ballRenderer;
    LineRenderer beam;
    Transform landingMark;
    SportsballHud hud;
    float localInterceptAt = -10f, localThrowAt = -10f;

    bool Mirror { get { return NetAuthority.IsNetworked && IsSpawned && !IsServer; } }
    bool Authority { get { return !NetAuthority.IsNetworked || (IsSpawned && IsServer); } }

    // ---------------------------------------------------------------- state (any machine)
    public Phase CurrentPhase { get { return Mirror ? (Phase)netPhase.Value : phase; } }
    public int Score(int team)
    {
        if (team == TeamMember.Red) return Mirror ? netScoreRed.Value : scoreRed;
        if (team == TeamMember.Blue) return Mirror ? netScoreBlue.Value : scoreBlue;
        return 0;
    }
    /// <summary>The team that won the match (0 until it is decided).</summary>
    public int Winner { get { return Mirror ? netWinner.Value : winner; } }
    /// <summary>Whole seconds until the ball drops / the next kickoff / the next match (0 while live).</summary>
    public float Timer
    {
        get { return Mirror ? netTimer.Value : (phase == Phase.Live ? 0f : Mathf.Ceil(Mathf.Max(0f, phaseEnds - Time.time))); }
    }
    public BallState Ball { get { return Mirror ? (BallState)netBallState.Value : state; } }
    /// <summary>The player holding the ball, or null.</summary>
    public NetPlayer Carrier
    {
        get
        {
            if (Ball != BallState.Carried) return null;
            return Mirror ? FindPlayer(netCarrier.Value) : carrier;
        }
    }
    /// <summary>True while your own player holds the ball.</summary>
    public bool LocalCarrying { get { NetPlayer c = Carrier; return c != null && c == NetPlayer.Local; } }
    /// <summary>A throw that hasn't touched anything yet (catching an enemy's is an interception).</summary>
    public bool BallInFlight { get { return Mirror ? (netBallFlags.Value & 2) != 0 : inFlight; } }
    /// <summary>The kickoff drop (slow, straight down).</summary>
    public bool BallDropping { get { return Ball == BallState.Hover || (Ball == BallState.Free && (Mirror ? (netBallFlags.Value & 1) != 0 : slowFall)); } }
    /// <summary>Where the ball is drawn on this machine.</summary>
    public Vector3 BallPosition { get { return haveRender ? renderPos : (Mirror ? netBallPos.Value : pos); } }
    public int LastGoalTeam { get { return Mirror ? netLastGoal.Value & 15 : lastTeam; } }
    public int LastGoalPoints { get { return Mirror ? (netLastGoal.Value >> 4) & 15 : lastPoints; } }
    public bool LastGoalOwn { get { return Mirror ? (netLastGoal.Value >> 8 & 1) != 0 : lastOwnGoal; } }
    public string LastScorer { get { return Mirror ? netLastScorer.Value.ToString() : lastScorer; } }
    /// <summary>Time.time when your player last intercepted the ball (for the HUD).</summary>
    public float LocalInterceptAt { get { return localInterceptAt; } }

    // ---------------------------------------------------------------- lifecycle
    void Awake()
    {
        Instance = this;
        pos = prevPos = dropPoint;     // a joining client shows it here until the host's word arrives
        SetupBall();
    }

    void OnEnable()
    {
        Instance = this;
        HeroLoadout.FireOverride = OnFireButton;
    }

    void OnDisable()
    {
        if (HeroLoadout.FireOverride == (System.Func<HeroLoadout, LoadoutAction, bool>)OnFireButton) HeroLoadout.FireOverride = null;
    }

    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (hud != null) Destroy(hud.gameObject);
        base.OnDestroy();
    }

    void Start()
    {
        hud = new GameObject("[Sportsball HUD]").AddComponent<SportsballHud>();
        hud.Init(this);
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            StartIfNeeded();
            Push();
        }
    }

    void StartIfNeeded()
    {
        if (started) return;
        started = true;
        StartKickoff(firstKickoff, false);
    }

    // ================================================================== the ball's own physics
    // Not a Rigidbody: the ball must not knock players about or set off rockets, and every machine
    // must be able to run exactly the same thing. It bounces off the level and ignores players
    // (they catch it instead), dummies, projectiles and triggers.
    static readonly RaycastHit[] castHits = new RaycastHit[24];
    static readonly Collider[] overlapHits = new Collider[24];
    static readonly Dictionary<int, bool> solidCache = new Dictionary<int, bool>();

    static bool Solid(Collider c)
    {
        if (c == null || c.isTrigger || c is CharacterController) return false;
        Rigidbody rb = c.attachedRigidbody;
        if (rb != null && !rb.isKinematic) return false;          // projectiles, props
        int id = c.GetInstanceID();
        bool solid;
        if (!solidCache.TryGetValue(id, out solid))
        {
            solid = c.GetComponentInParent<Health>() == null;       // players, dummies
            if (solidCache.Count > 4096) solidCache.Clear();
            solidCache[id] = solid;
        }
        return solid;
    }

    static bool Cast(Vector3 from, Vector3 dir, float dist, out RaycastHit best)
    {
        best = default(RaycastHit);
        bool found = false;
        float bd = float.MaxValue;
        int n = Physics.SphereCastNonAlloc(from, Radius, dir, castHits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = castHits[i];
            if (!Solid(h.collider)) continue;
            if (h.distance <= 0f && h.point == Vector3.zero) continue;   // already overlapping: Depenetrate's job
            if (h.distance < bd) { bd = h.distance; best = h; found = true; }
        }
        return found;
    }

    /// <summary>Push the ball out of anything solid it overlaps (a throw against a wall, a correction).</summary>
    static void Depenetrate(ref Vector3 p, ref Vector3 v)
    {
        int n = Physics.OverlapSphereNonAlloc(p, Radius, overlapHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = overlapHits[i];
            if (!Solid(c)) continue;
            MeshCollider mc = c as MeshCollider;
            if (mc != null && !mc.convex) continue;     // ClosestPoint needs a convex shape
            Vector3 cp = c.ClosestPoint(p);
            Vector3 d = p - cp;
            float m = d.magnitude;
            if (m < 0.0001f)
            {
                // The centre is inside: lift it out over the top
                p.y = c.bounds.max.y + Radius + Skin;
                if (v.y < 0f) v.y = 0f;
                continue;
            }
            if (m >= Radius) continue;
            Vector3 nrm = d / m;
            p = cp + nrm * (Radius + Skin);
            float vn = Vector3.Dot(v, nrm);
            if (vn < 0f) v -= nrm * vn;
        }
    }

    /// <summary>
    /// One physics step of a loose ball. maxFall &gt; 0 caps the falling speed (the kickoff drop).
    /// impact: the fastest speed into a surface this step. Returns true if it touched anything.
    /// </summary>
    public static bool Step(ref Vector3 p, ref Vector3 v, float dt, float maxFall, out float impact)
    {
        impact = 0f;
        Depenetrate(ref p, ref v);
        v.y -= Gravity * dt;
        if (maxFall > 0f && v.y < -maxFall) v.y = -maxFall;

        bool touched = false, grounded = false, level = false;
        float remaining = dt;
        for (int i = 0; i < 4 && remaining > 0f; i++)
        {
            Vector3 move = v * remaining;
            float dist = move.magnitude;
            if (dist < 0.00001f) break;
            Vector3 dir = move / dist;
            RaycastHit hit;
            if (!Cast(p, dir, dist + Skin, out hit)) { p += move; break; }

            float travel = Mathf.Max(0f, hit.distance - Skin);
            p += dir * travel;
            remaining *= 1f - Mathf.Clamp01(travel / dist);
            touched = true;
            Vector3 n = hit.normal;
            if (n.y > 0.6f) grounded = true;
            if (n.y > 0.99f) level = true;
            float vn = Vector3.Dot(v, n);
            if (vn < 0f)
            {
                impact = Mathf.Max(impact, -vn);
                Vector3 normalPart = n * vn;
                Vector3 tangent = v - normalPart;
                // Slow touches just stop the ball going in (it rolls or rests); fast ones bounce
                v = -vn > 1.5f ? tangent * Grip - normalPart * Bounce : tangent;
            }
        }
        if (grounded)
        {
            v *= Mathf.Exp(-RollDrag * dt);
            // Comes to rest on level ground only: on a ramp or the spawn roof it keeps rolling down
            if (level && v.sqrMagnitude < StopSpeed * StopSpeed) v = Vector3.zero;
        }
        return touched;
    }

    // ================================================================== rules (host / offline)
    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        if (Authority) ServerTick(dt);
        else if (Mirror) ClientTick(dt);
    }

    void Update()
    {
        if (Authority)
        {
            StartIfNeeded();
            Push();
        }
    }

    void ServerTick(float dt)
    {
        if (!started) return;
        prevPos = pos;
        switch (phase)
        {
            case Phase.Kickoff:
                state = BallState.Hover;
                pos = prevPos = dropPoint;
                vel = Vector3.zero;
                if (Time.time >= phaseEnds)
                {
                    phase = Phase.Live;
                    state = BallState.Free;
                    slowFall = true;
                    inFlight = false;
                    thrower = null;
                    throwerTeam = 0;
                    restSince = Time.time;
                    Announce(Ev.Released, null, 0, 0, pos);
                }
                break;

            case Phase.Live:
                if (state == BallState.Carried)
                {
                    if (carrier == null || !carrier.IsSpawned || carrier.IsDead || carrier.Team == 0) Drop();
                    else
                    {
                        pos = prevPos = CarrierCenter(carrier);
                        vel = carrier.Motor != null ? carrier.Motor.playerVelocity : Vector3.zero;
                        return;
                    }
                }
                if (state == BallState.Free) TickLoose(dt);
                break;

            default:
                state = BallState.Hidden;
                if (Time.time >= phaseEnds)
                {
                    if (phase == Phase.MatchOver)
                    {
                        scoreRed = scoreBlue = 0;
                        winner = 0;
                        Debug.Log("[Sportsball] A new match starts.");
                    }
                    StartKickoff(kickoffDelay, true);
                }
                break;
        }
    }

    void TickLoose(float dt)
    {
        Vector3 from = pos;
        float impact;
        if (Step(ref pos, ref vel, dt, slowFall ? dropSpeed : 0f, out impact))
        {
            slowFall = false;
            inFlight = false;
        }
        if (impact > 2.5f) Bounced(pos, impact);

        for (int i = 0; i < SportsballGoal.All.Count; i++)
        {
            SportsballGoal g = SportsballGoal.All[i];
            if (g != null && g.Crossed(from, pos)) { Scored(g); return; }
        }
        if (!InBounds(pos))
        {
            Debug.Log("[Sportsball] Ball out of bounds at " + pos.ToString("F1") + ": it drops again.");
            Announce(Ev.OutOfBounds, null, 0, 0, pos);
            StartKickoff(kickoffDelay, false);
            return;
        }
        if (vel.sqrMagnitude > 0.04f) restSince = Time.time;
        else if (Time.time - restSince > restResetTime)
        {
            Debug.Log("[Sportsball] Nobody reached the ball at " + pos.ToString("F1") + " for " + restResetTime + " s: it drops again.");
            Announce(Ev.Reset, null, 0, 0, pos);
            StartKickoff(kickoffDelay, false);
            return;
        }
        TryGrab();
    }

    bool InBounds(Vector3 p)
    {
        return p.x >= boundsMin.x && p.y >= boundsMin.y && p.z >= boundsMin.z &&
               p.x <= boundsMax.x && p.y <= boundsMax.y && p.z <= boundsMax.z;
    }

    void TryGrab()
    {
        NetPlayer best = null;
        float bestGap = float.MaxValue;
        for (int i = 0; i < NetPlayer.All.Count; i++)
        {
            NetPlayer np = NetPlayer.All[i];
            if (np == null || np.IsDead || np.Team == 0) continue;
            if (np == thrower && Time.time - throwTime < regrabDelay) continue;
            float gap = GapTo(np, pos);
            if (gap <= grabReach && gap < bestGap) { bestGap = gap; best = np; }
        }
        if (best != null) Grab(best);
    }

    /// <summary>Distance from the ball's surface to the player's body (negative = overlapping).</summary>
    static float GapTo(NetPlayer np, Vector3 ballPos)
    {
        CharacterController cc = np.GetComponent<CharacterController>();
        Vector3 a, b;
        float r;
        Capsule(np, cc, out a, out b, out r);
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(ballPos - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(ballPos, a + ab * t) - r - Radius;
    }

    static void Capsule(NetPlayer np, CharacterController cc, out Vector3 a, out Vector3 b, out float r)
    {
        Transform t = np.transform;
        if (cc == null)
        {
            a = t.position + Vector3.up * 0.5f;
            b = t.position + Vector3.up * 1.5f;
            r = 0.5f;
            return;
        }
        Vector3 s = t.lossyScale;
        r = cc.radius * Mathf.Max(s.x, s.z);
        float half = Mathf.Max(0f, cc.height * 0.5f * s.y - r);
        Vector3 c = t.TransformPoint(cc.center);
        a = c - Vector3.up * half;
        b = c + Vector3.up * half;
    }

    /// <summary>Middle of a player's chest: where a carried ball "is" for the rules (always inside their body).</summary>
    static Vector3 CarrierCenter(NetPlayer np)
    {
        CharacterController cc = np.GetComponent<CharacterController>();
        Vector3 c = cc != null ? np.transform.TransformPoint(cc.center) : np.transform.position + Vector3.up;
        return c + Vector3.up * 0.3f;
    }

    void Grab(NetPlayer np)
    {
        bool intercept = inFlight && throwerTeam != 0 && np.Team != throwerTeam;
        state = BallState.Carried;
        carrier = np;
        thrower = null;
        throwerTeam = 0;
        slowFall = false;
        inFlight = false;
        Debug.Log("[Sportsball] " + np.DisplayName + (intercept ? " intercepted the ball." : " has the ball."));
        Announce(intercept ? Ev.Intercept : Ev.Grab, np, np.Team, 0, pos);
        pos = CarrierCenter(np);
    }

    /// <summary>The carrier died or left: the ball falls from where they were.</summary>
    void Drop()
    {
        NetPlayer was = carrier;
        Vector3 v = was != null && was.Motor != null ? was.Motor.playerVelocity * 0.5f : Vector3.zero;
        v.y = Mathf.Max(v.y, 0f) + 2f;
        state = BallState.Free;
        vel = v;
        thrower = was;
        throwerTeam = was != null ? was.Team : 0;
        throwTime = Time.time;
        inFlight = false;
        slowFall = false;
        carrier = null;
        restSince = Time.time;
        Debug.Log("[Sportsball] " + (was != null ? was.DisplayName : "The carrier") + " dropped the ball.");
        Announce(Ev.Dropped, was, throwerTeam, 0, pos);
    }

    /// <summary>Host/offline: the carrier throws from origin (their eyes) along dir.</summary>
    public void ServerThrow(NetPlayer np, Vector3 origin, Vector3 dir, Vector3 carrierVelocity)
    {
        if (!Authority || phase != Phase.Live || state != BallState.Carried || np == null || carrier != np) return;
        if (!Finite(origin) || !Finite(dir) || !Finite(carrierVelocity)) return;

        Vector3 chest = CarrierCenter(np);
        if ((origin - chest).sqrMagnitude > 9f) origin = chest + Vector3.up * 0.5f;
        // Start inside the thrower's body: never on the far side of a wall they are touching
        Vector3 toOrigin = origin - chest;
        float d = toOrigin.magnitude;
        RaycastHit hit;
        if (d > 0.001f && Cast(chest, toOrigin / d, d, out hit)) origin = chest + toOrigin / d * Mathf.Max(0f, hit.distance - Skin);

        if (dir.sqrMagnitude < 0.0001f) dir = np.transform.forward;
        dir.Normalize();
        carrierVelocity = Vector3.ClampMagnitude(carrierVelocity, 20f);

        pos = prevPos = origin;
        vel = dir * throwSpeed + carrierVelocity * inheritVelocity;
        state = BallState.Free;
        thrower = np;
        throwerTeam = np.Team;
        throwTime = Time.time;
        inFlight = true;
        slowFall = false;
        carrier = null;
        restSince = Time.time;
        Announce(Ev.Throw, np, throwerTeam, 0, origin);
    }

    static bool Finite(Vector3 v)
    {
        return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }

    void Scored(SportsballGoal g)
    {
        int team = g.ScoringTeam;
        bool own = thrower != null && throwerTeam == g.team;
        if (team == TeamMember.Red) scoreRed += g.points;
        else scoreBlue += g.points;
        lastTeam = team;
        lastPoints = g.points;
        lastOwnGoal = own;
        lastScorer = thrower != null ? thrower.DisplayName : "";

        bool match = scoreToWin > 0 && Mathf.Max(scoreRed, scoreBlue) >= scoreToWin;
        winner = match ? (scoreRed >= scoreToWin && scoreRed >= scoreBlue ? TeamMember.Red : TeamMember.Blue) : 0;
        phase = match ? Phase.MatchOver : Phase.Scored;
        phaseEnds = Time.time + Mathf.Max(1f, match ? matchPause : goalPause);
        state = BallState.Hidden;
        carrier = null;
        inFlight = slowFall = false;
        Debug.Log("[Sportsball] " + TeamMember.NameOf(team) + " scores " + g.points + (own ? " (own goal)" : "") +
                  (lastScorer.Length > 0 ? " - " + lastScorer : "") + ". Red " + scoreRed + " - " + scoreBlue + " Blue" +
                  (match ? ". " + TeamMember.NameOf(winner) + " wins the match." : "."));
        Announce(Ev.Goal, thrower, team, g.points | (own ? 16 : 0) | (match ? 32 : 0), pos);
        Push();
    }

    void StartKickoff(float delay, bool respawn)
    {
        phase = Phase.Kickoff;
        phaseEnds = Time.time + Mathf.Max(0f, delay);
        state = BallState.Hover;
        pos = prevPos = dropPoint;
        vel = Vector3.zero;
        carrier = thrower = null;
        throwerTeam = 0;
        slowFall = inFlight = false;
        if (respawn)
        {
            if (autoBalance) BalanceTeams();
            RespawnEveryone();
        }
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
            NetPlayer pick = null;
            foreach (NetPlayer np in NetPlayer.All)
                if (np != null && np.Team == from && (pick == null || np.kills.Value < pick.kills.Value)) pick = np;
            if (pick == null) return;
            s.ServerSetTeam(pick.OwnerClientId, to);
            Debug.Log("[Sportsball] Moved " + pick.DisplayName + " to " + TeamMember.NameOf(to) + " to even the teams.");
            Announce(Ev.Moved, pick, to, 0, pick.transform.position);
        }
    }

    void Push()
    {
        if (!(IsSpawned && IsServer)) return;
        netPhase.Value = (byte)phase;
        netScoreRed.Value = scoreRed;
        netScoreBlue.Value = scoreBlue;
        netTimer.Value = phase == Phase.Live ? 0f : Mathf.Ceil(Mathf.Max(0f, phaseEnds - Time.time));
        netWinner.Value = winner;
        netLastGoal.Value = (lastTeam & 15) | (lastPoints & 15) << 4 | (lastOwnGoal ? 1 : 0) << 8;
        string scorer = lastScorer ?? "";
        if (scorer != sentScorer)
        {
            sentScorer = scorer;
            netLastScorer.Value = NetHealth.ToFixed64(scorer);
        }
        netBallState.Value = (byte)state;
        // A carried ball is drawn in the carrier's hands on each machine: no need to send where it is
        if (state != BallState.Carried)
        {
            netBallPos.Value = pos;
            netBallVel.Value = vel;
        }
        netCarrier.Value = state == BallState.Carried && carrier != null && carrier.IsSpawned ? carrier.NetworkObjectId : 0;
        netBallFlags.Value = (byte)((slowFall ? 1 : 0) | (inFlight ? 2 : 0));
    }

    // ================================================================== test hooks (host / offline)
    /// <summary>Host: put the ball in this player's hands now.</summary>
    public void ServerGiveBall(NetPlayer np)
    {
        if (!Authority || np == null) return;
        if (phase != Phase.Live) { phase = Phase.Live; }
        prevPos = pos;
        Grab(np);
        Push();
    }

    /// <summary>Host: send the ball flying from here, as if 'by' threw it (null = nobody).</summary>
    public void ServerLaunch(Vector3 from, Vector3 velocity, NetPlayer by)
    {
        if (!Authority) return;
        phase = Phase.Live;
        state = BallState.Free;
        pos = prevPos = from;
        vel = velocity;
        thrower = by;
        throwerTeam = by != null ? by.Team : 0;
        throwTime = Time.time;
        inFlight = by != null;
        slowFall = false;
        carrier = null;
        restSince = Time.time;
        Push();
    }

    /// <summary>Host: start a kickoff now (the ball hangs for 'delay' seconds, then drops).</summary>
    public void ServerKickoff(float delay, bool respawn)
    {
        if (Authority) StartKickoff(delay, respawn);
    }

    // ================================================================== throwing (the carrier's machine)
    /// <summary>HeroLoadout asks before a fire button reaches the weapon: the carrier throws instead.</summary>
    bool OnFireButton(HeroLoadout lo, LoadoutAction action)
    {
        NetPlayer me = NetPlayer.Local;
        if (me == null || lo == null || lo.gameObject != me.gameObject || !LocalCarrying) return false;
        if (action == LoadoutAction.Fire) RequestThrow(me);
        return true;      // alt-fire and releases do nothing while you hold the ball
    }

    void RequestThrow(NetPlayer me)
    {
        if (Time.time - localThrowAt < 0.25f) return;     // one throw per click while the host answers
        localThrowAt = Time.time;
        playerLook look = me.GetComponent<playerLook>();
        Transform eye = look != null && look.cam != null ? look.cam.transform : me.transform;
        Vector3 origin = eye.position;
        Vector3 dir = eye.forward;
        Vector3 v = me.Motor != null ? me.Motor.playerVelocity : Vector3.zero;
        Sfx.At(SfxId.KunaiThrow, origin, 1f, 0.7f);
        if (IsSpawned && !IsServer) ThrowServerRpc(origin, dir, v);
        else ServerThrow(me, origin, dir, v);
    }

    [ServerRpc(RequireOwnership = false)]
    void ThrowServerRpc(Vector3 origin, Vector3 dir, Vector3 carrierVelocity, ServerRpcParams p = default)
    {
        NetPlayer np = carrier;
        if (state != BallState.Carried || np == null || np.OwnerClientId != p.Receive.SenderClientId) return;
        ServerThrow(np, origin, dir, carrierVelocity);
    }

    // ================================================================== events (every machine)
    void Announce(Ev ev, NetPlayer who, int team, int extra, Vector3 at)
    {
        ulong id = who != null && who.IsSpawned ? who.NetworkObjectId : 0;
        string n = who != null ? who.DisplayName : "";
        if (IsSpawned && IsServer) EventClientRpc((byte)ev, id, NetHealth.ToFixed64(n), team, extra, at);
        else if (!NetAuthority.IsNetworked) OnEvent(ev, who, n, team, extra, at);
    }

    [ClientRpc]
    void EventClientRpc(byte ev, ulong who, FixedString64Bytes playerName, int team, int extra, Vector3 at)
    {
        OnEvent((Ev)ev, who != 0 ? FindPlayer(who) : null, playerName.ToString(), team, extra, at);
    }

    void OnEvent(Ev ev, NetPlayer who, string playerName, int team, int extra, Vector3 at)
    {
        bool mine = who != null && who == NetPlayer.Local;
        string pn = team != 0 ? "<color=" + TeamHex(team) + ">" + playerName + "</color>" : playerName;
        switch (ev)
        {
            case Ev.Grab:
                Sfx.At(SfxId.Cloth, at, 0.9f, 0.8f);
                break;

            case Ev.Intercept:
                Sfx.At(SfxId.Cloth, at, 1f, 0.8f);
                AddFeed(pn + " <color=#F7C724>INTERCEPTED</color> <color=#C9BFA9>the ball</color>");
                if (mine)
                {
                    localInterceptAt = Time.time;
                    Sfx.Ui(SfxId.KillConfirm, 0.7f);
                    // Speed buffs only work on the machine that moves the player: this one
                    if (who.Motor != null) who.Motor.ApplySpeedBonus("Interception", interceptBoost, interceptBoostTime);
                }
                if (Intercepted != null) Intercepted(who);
                break;

            case Ev.Throw:
                if (!mine) Sfx.At(SfxId.KunaiThrow, at, 1f, 0.7f);
                break;

            case Ev.Goal:
            {
                int points = extra & 15;
                bool own = (extra & 16) != 0, match = (extra & 32) != 0;
                string what = points >= 3 ? "a <color=#F7C724>3-POINTER</color>" : "<color=#F7C724>1 POINT</color>";
                string line = KingOfTheHill.TeamTag(team) + " <color=#C9BFA9>scores</color> " + what;
                if (own && playerName.Length > 0) line += " <color=#C9BFA9>(own goal by</color> " + pn + "<color=#C9BFA9>)</color>";
                else if (playerName.Length > 0) line += " <color=#C9BFA9>-</color> " + pn;
                AddFeed(line);
                if (match) AddFeed(KingOfTheHill.TeamTag(team) + " <color=#F7C724>WINS THE MATCH</color>");
                Sfx.Ui(SfxId.KillConfirm, 1f);
                Sfx.At(SfxId.GrenadeBounce, at, 1f, 0.5f);
                if (GoalScored != null) GoalScored(team, points);
                break;
            }

            case Ev.Dropped:
                Sfx.At(SfxId.GrenadeBounce, at, 0.6f, 0.55f);
                break;

            case Ev.OutOfBounds:
                AddFeed("<color=#C9BFA9>Ball out of bounds - it drops again from the middle</color>");
                break;

            case Ev.Reset:
                AddFeed("<color=#C9BFA9>Nobody reached the ball - it drops again from the middle</color>");
                break;

            case Ev.Moved:
                AddFeed(pn + " <color=#C9BFA9>moved to</color> " + KingOfTheHill.TeamTag(team) + " <color=#C9BFA9>to even the teams</color>");
                break;

            case Ev.Released:
                Sfx.At(SfxId.Jump, at, 0.5f, 0.6f);
                break;
        }
    }

    static string TeamHex(int team) { return "#" + ColorUtility.ToHtmlStringRGB(TeamMember.TextColorOf(team)); }

    static void AddFeed(string s)
    {
        if (GameUI.Instance != null) GameUI.Instance.AddFeed(s);
    }

    static NetPlayer FindPlayer(ulong id)
    {
        for (int i = 0; i < NetPlayer.All.Count; i++)
        {
            NetPlayer np = NetPlayer.All[i];
            if (np != null && np.IsSpawned && np.NetworkObjectId == id) return np;
        }
        return null;
    }

    static void Bounced(Vector3 at, float impact)
    {
        Sfx.At(SfxId.GrenadeBounce, at, Mathf.Clamp01(impact / 12f) * 0.9f + 0.1f, 0.6f);
    }

    // ================================================================== client: follow the host's ball
    void ClientTick(float dt)
    {
        byte st = netBallState.Value;
        if (st == (byte)BallState.Free)
        {
            Vector3 np = netBallPos.Value, nv = netBallVel.Value;
            if (seenState != st || np != seenPos || nv != seenVel)
            {
                // New word from the host: carry on from there, easing out the difference on screen
                Vector3 shown = haveRender ? renderPos : np;
                bool wasFree = seenState == (byte)BallState.Free;
                seenPos = np;
                seenVel = nv;
                simPos = simPrev = np;
                simVel = nv;
                renderOffset = wasFree ? shown - np : Vector3.zero;
                if (renderOffset.sqrMagnitude > 9f) renderOffset = Vector3.zero;
            }
            simPrev = simPos;
            float impact;
            Step(ref simPos, ref simVel, dt, (netBallFlags.Value & 1) != 0 ? dropSpeed : 0f, out impact);
            if (impact > 2.5f) Bounced(simPos, impact);
        }
        seenState = st;
    }

    // ================================================================== looks (every machine)
    void SetupBall()
    {
        if (ball == null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Ball";
            go.transform.SetParent(transform, false);
            ball = go.transform;
        }
        foreach (Collider c in ball.GetComponentsInChildren<Collider>(true)) Destroy(c);
        ball.localScale = Vector3.one * Radius * 2f;
        ballRenderer = ball.GetComponentInChildren<Renderer>();

        Material lineMat = beamMaterial != null ? beamMaterial : ballRenderer != null ? ballRenderer.sharedMaterial : null;
        GameObject b = new GameObject("Ball Drop Line");
        b.transform.SetParent(transform, false);
        beam = b.AddComponent<LineRenderer>();
        beam.useWorldSpace = true;
        beam.positionCount = 2;
        beam.widthMultiplier = 0.07f;
        beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beam.receiveShadows = false;
        if (lineMat != null) beam.sharedMaterial = lineMat;
        beam.enabled = false;

        GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        mark.name = "Ball Landing Mark";
        Destroy(mark.GetComponent<Collider>());
        mark.transform.SetParent(transform, false);
        mark.transform.localScale = new Vector3(1.4f, 0.01f, 1.4f);
        Renderer mr = mark.GetComponent<Renderer>();
        if (lineMat != null) mr.sharedMaterial = lineMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        landingMark = mark.transform;
        mark.SetActive(false);
    }

    /// <summary>How a carried ball sits in the hand.</summary>
    static readonly Quaternion HeldTurn = Quaternion.Euler(-20f, 30f, 10f);

    void LateUpdate()
    {
        if (ball == null) return;
        BallState bs = Ball;
        bool show = true;
        float scale = Radius * 2f;
        Transform holder = null;    // the ball turns with this
        Vector3 at;
        switch (bs)
        {
            case BallState.Hover:
                at = (Mirror ? netBallPos.Value : pos) + Vector3.up * Mathf.Sin(Time.time * 2.2f) * 0.15f;
                break;
            case BallState.Free:
                if (Mirror)
                {
                    renderOffset *= Mathf.Exp(-10f * Time.deltaTime);
                    at = Vector3.Lerp(simPrev, simPos, FixedAlpha()) + renderOffset;
                }
                else at = Vector3.Lerp(prevPos, pos, FixedAlpha());
                break;
            case BallState.Carried:
            {
                NetPlayer c = Carrier;
                if (c == null || c.IsDead) { show = false; at = renderPos; break; }
                if (c == NetPlayer.Local)
                {
                    // In your own hands: low on the left of the view, clear of the weapon
                    playerLook look = c.GetComponent<playerLook>();
                    Transform eye = look != null && look.cam != null ? look.cam.transform : c.transform;
                    at = eye.position + eye.forward * 0.55f - eye.right * 0.26f - eye.up * 0.24f;
                    scale = 0.3f;
                    holder = eye;
                }
                else
                {
                    holder = c.transform;
                    at = CarrierCenter(c) - Vector3.up * 0.15f + c.transform.forward * 0.6f - c.transform.right * 0.2f;
                }
                break;
            }
            default:
                show = false;
                at = renderPos;
                break;
        }

        if (ballRenderer != null && ballRenderer.enabled != show) ballRenderer.enabled = show;
        ball.position = at;
        ball.localScale = Vector3.one * scale;
        if (holder != null) ball.rotation = holder.rotation * HeldTurn;     // held still: it only moves with the view
        else if (bs == BallState.Hover) ball.Rotate(Vector3.up, 60f * Time.deltaTime, Space.World);
        else if (bs == BallState.Free && haveRender)
        {
            // Roll along with the movement
            Vector3 moved = at - renderPos;
            Vector3 axis = Vector3.Cross(Vector3.up, moved);
            if (axis.sqrMagnitude > 0.0000001f && moved.sqrMagnitude < 4f)
                ball.Rotate(axis.normalized, axis.magnitude / Radius * Mathf.Rad2Deg, Space.World);
        }
        renderPos = at;
        haveRender = show;

        // A line straight down from the dropping ball and a ring where it will land
        bool drop = show && BallDropping;
        RaycastHit hit;
        bool ground = drop && Physics.Raycast(at, Vector3.down, out hit, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                      ? SetGround(at, hit.point) : false;
        if (beam.enabled != ground) beam.enabled = ground;
        if (landingMark.gameObject.activeSelf != ground) landingMark.gameObject.SetActive(ground);
    }

    bool SetGround(Vector3 from, Vector3 groundPoint)
    {
        beam.SetPosition(0, from);
        beam.SetPosition(1, groundPoint);
        landingMark.position = groundPoint + Vector3.up * 0.02f;
        return true;
    }

    static float FixedAlpha()
    {
        return Mathf.Clamp01((Time.time - Time.fixedTime) / Mathf.Max(0.0001f, Time.fixedDeltaTime));
    }
}
