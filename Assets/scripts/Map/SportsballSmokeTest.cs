#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using UnityEngine;

/// <summary>
/// Play-mode checks of Sportsball. Two ways to run it:
///  - Raygun Rush > Test Sportsball (Play mode), hosting the Sportsball map on your own;
///  - two processes (development builds), like NetSmokeTest:
///      -rr-host -rr-map Sportsball -rr-test ball-host
///      -rr-join 127.0.0.1 -rr-test ball-client
///    which adds the parts that need a second player: an interception across the network (and its
///    speed boost on the catcher's machine) and a throw sent from a client.
/// Covers teams, the kickoff drop caught in mid-air, the weapon lockout, throwing into the low goal (+1),
/// a 3-pointer in the high hoop, the carrier dropping the ball on death, out of bounds, and winning a match.
/// Logs "[BallTest] PASS/FAIL ..." lines; the processes exit with 0 (all passed) or 1.
/// </summary>
public class SportsballSmokeTest : MonoBehaviour
{
    int checks, failures;
    bool finished, quitWhenDone, menuWasOpen;
    const float Overall = 240f;

    public static void RunSolo()
    {
        GameObject go = new GameObject("[SportsballSmokeTest]");
        SportsballSmokeTest t = go.AddComponent<SportsballSmokeTest>();
        t.StartCoroutine(t.Host(false));
    }

    /// <summary>From the command line (-rr-test ball-host / ball-client).</summary>
    public static void Begin(bool host)
    {
        GameObject go = new GameObject("[SportsballSmokeTest]");
        DontDestroyOnLoad(go);
        SportsballSmokeTest t = go.AddComponent<SportsballSmokeTest>();
        t.quitWhenDone = true;
        t.StartCoroutine(host ? t.Host(true) : t.Client());
        t.StartCoroutine(t.Watchdog());
    }

    // ================================================================== host
    IEnumerator Host(bool withClient)
    {
        Log("host test started" + (withClient ? " (waiting for a client)" : ""));
        yield return Wait(() => Sportsball.Instance != null && NetPlayer.Local != null && (!withClient || Other() != null), 90f,
            withClient ? "the Sportsball map is running and a client joined" : "the Sportsball map is running with your player");
        Sportsball mode = Sportsball.Instance;
        NetPlayer me = NetPlayer.Local;
        NetPlayer other = withClient ? Other() : null;
        if (mode == null || me == null || !NetAuthority.IsServer || (withClient && other == null))
        {
            Check("needs the Sportsball map hosted, with your player", false, "");
            Finish();
            yield break;
        }
        CloseMenu();

        // ---------------------------------------------------------- the map and the teams
        int team = me.Team, enemy = team == TeamMember.Red ? TeamMember.Blue : TeamMember.Red;
        Check("you are on a team", team == TeamMember.Red || team == TeamMember.Blue, TeamMember.NameOf(team));
        if (other != null) Check("the second player is on the other team", other.Team == enemy, TeamMember.NameOf(other.Team));
        Check("the game takes 6 players (3v3)", GameSession.Instance != null && GameSession.Instance.MaxPlayersHere == 6,
            GameSession.Instance != null ? GameSession.Instance.MaxPlayersHere.ToString() : "");
        Check("no control point, no King of the Hill", FindObjectsByType<ControlPoint>(FindObjectsSortMode.None).Length == 0 &&
            KingOfTheHill.Instance == null, "");
        Check("four goals", SportsballGoal.All.Count == 4, SportsballGoal.All.Count.ToString());
        Check("the teams are enemies (team damage is off only between teammates)",
            other == null || DamageUtil.IsEnemy(me.gameObject, other.Health), "");
        SportsballGoal enemyLow = Goal(enemy, 1), enemyHoop = Goal(enemy, 3);
        if (enemyLow == null || enemyHoop == null) { Check("found the other team's goals", false, ""); Finish(); yield break; }

        float oldGoal = mode.goalPause, oldKick = mode.kickoffDelay, oldMatch = mode.matchPause;
        int oldWin = mode.scoreToWin;
        mode.goalPause = 2f;
        mode.kickoffDelay = 2f;
        mode.matchPause = 3f;

        int shots = 0;
        System.Action<Weapon, bool> onShot = (w, alt) => { if (w != null && w.GetComponentInParent<NetPlayer>() == NetPlayer.Local) shots++; };
        Weapon.AnyShot += onShot;
        int intercepts = 0;
        NetPlayer interceptor = null;
        System.Action<NetPlayer> onIntercept = np => { intercepts++; interceptor = np; };
        Sportsball.Intercepted += onIntercept;

        try
        {
            // ------------------------------------------------------ kickoff: catch the drop in the air
            if (mode.CurrentPhase != Sportsball.Phase.Kickoff) mode.ServerKickoff(3f, false);
            Check("before the drop the ball hangs high over the middle", mode.Ball == Sportsball.BallState.Hover &&
                mode.BallPosition.y > 15f && Flat(mode.BallPosition).magnitude < 1f, mode.BallPosition.ToString("F1"));
            yield return Wait(() => mode.CurrentPhase == Sportsball.Phase.Live, 12f, "the ball drops");
            yield return new WaitForSeconds(0.5f);
            Vector3 b = mode.BallPosition;
            Check("it falls slowly from the sky", mode.BallDropping && b.y > 10f, b.ToString("F1"));
            Teleport(me, new Vector3(b.x, b.y - 1.6f, b.z), Quaternion.identity);
            yield return Wait(() => mode.Carrier == me, 3f, "you caught it in mid-air, before it landed");
            Check("...high above the ground", me.transform.position.y > 6f, me.transform.position.ToString("F1"));
            yield return new WaitForSeconds(0.6f);   // hold it a moment (a client watches for it)

            // ------------------------------------------------------ in your hand it only turns with your view
            Transform eye = me.GetComponent<playerLook>().cam.transform;
            yield return new WaitForEndOfFrame();
            Quaternion held = Quaternion.Inverse(eye.rotation) * mode.ball.rotation;
            float turned = 0f, drift = 0f;
            Vector3 ballAt = eye.InverseTransformPoint(mode.ball.position);
            for (int i = 0; i < 30; i++)
            {
                me.transform.Rotate(0f, 7f, 0f);
                CharacterController body = me.GetComponent<CharacterController>();
                if (body != null) body.Move(me.transform.forward * 0.05f);
                yield return new WaitForEndOfFrame();
                turned = Mathf.Max(turned, Quaternion.Angle(held, Quaternion.Inverse(eye.rotation) * mode.ball.rotation));
                drift = Mathf.Max(drift, Vector3.Distance(ballAt, eye.InverseTransformPoint(mode.ball.position)));
            }
            Check("the ball in your hand does not spin when you turn and move", mode.Carrier == me && turned < 0.5f && drift < 0.02f,
                turned.ToString("F2") + " degrees, " + (drift * 100f).ToString("F1") + " cm");

            // ------------------------------------------------------ carrying: no shooting; fire throws
            me.Loadout.FireCurrentWeapon();
            yield return new WaitForSeconds(0.1f);
            Check("with the ball, fire throws it instead of shooting", mode.Carrier != me && shots == 0, shots + " shots");
            mode.ServerGiveBall(me);
            me.Loadout.altFireCurrentWeapon();
            me.Loadout.ReleaseAltFireCurrentWeapon();
            yield return new WaitForSeconds(0.1f);
            Check("with the ball, alt-fire does nothing (you keep it, nothing fires)", mode.Carrier == me && shots == 0, shots + " shots");

            // ------------------------------------------------------ a throw into the low goal
            int mine0 = mode.Score(team);
            Stand(me, enemyLow, 6f);
            yield return new WaitForSeconds(0.2f);
            me.Loadout.FireCurrentWeapon();
            yield return Wait(() => mode.Score(team) == mine0 + 1, 3f, "a throw into the other team's low goal scores 1");
            Check("your weapon never fired while you had the ball", shots == 0, shots.ToString());
            Check("the goal pause starts, the ball is gone", mode.CurrentPhase == Sportsball.Phase.Scored && mode.Ball == Sportsball.BallState.Hidden,
                mode.CurrentPhase + " / " + mode.Ball);
            yield return new WaitForSeconds(0.4f);
            Check("the goal banner is up", Banner(), "");
            Check("the banner says who scored", mode.LastGoalTeam == team && mode.LastGoalPoints == 1 && mode.LastScorer == me.DisplayName,
                mode.LastScorer);
            yield return Wait(() => mode.CurrentPhase == Sportsball.Phase.Kickoff, 4f, "after the goal comes a new kickoff");
            yield return new WaitForSeconds(0.3f);
            Check("everyone is back in their spawn area", NearestSpawnTeam(me.transform.position) == team, me.transform.position.ToString("F1"));
            Check("the banner is gone", !Banner(), "");
            yield return Wait(() => mode.CurrentPhase == Sportsball.Phase.Live, 5f, "the ball drops again");

            // ------------------------------------------------------ an interception (needs the client)
            if (other != null)
            {
                Vector3 spot = new Vector3(0f, 2.3f, 5f);
                if (team == TeamMember.Blue) spot.z = -5f;
                yield return Wait(() => other != null && Flat(other.transform.position - spot).magnitude < 1f, 30f,
                    "the client went to its spot on the hill");
                yield return new WaitForSeconds(1f);
                Vector3 at = new Vector3(0f, 2.3f, -spot.z * 0.2f);
                Teleport(me, at, Quaternion.LookRotation(Flat(spot - at)));
                mode.ServerGiveBall(me);
                yield return new WaitForSeconds(0.3f);
                int theirs0 = mode.Score(enemy);
                me.Loadout.FireCurrentWeapon();
                yield return Wait(() => mode.Carrier == other, 3f, "the other team caught your throw: an interception");
                Check("it counted as an interception", intercepts == 1 && interceptor == other, intercepts.ToString());
                yield return Wait(() => mode.Score(enemy) == theirs0 + 1, 40f, "the client's throw scored for its team");
                yield return Wait(() => mode.CurrentPhase == Sportsball.Phase.Live, 8f, "next kickoff");
            }

            // ------------------------------------------------------ a 3-pointer
            int mine1 = mode.Score(team);
            Vector3 hoop = enemyHoop.transform.position;
            Vector3 from = hoop + enemyHoop.transform.forward * 31.2f;
            from.y = 2f;
            const float t = 1.6f;
            Vector3 launch = new Vector3((hoop.x - from.x) / t, (hoop.y - from.y + 0.5f * 9.81f * t * t) / t, (hoop.z - from.z) / t);
            mode.ServerLaunch(from, launch, me);
            yield return Wait(() => mode.Score(team) == mine1 + 3, 4f, "a throw through the high hoop scores 3 (" + launch.magnitude.ToString("F1") + " m/s)");
            yield return Wait(() => mode.CurrentPhase == Sportsball.Phase.Live, 8f, "next kickoff");

            // ------------------------------------------------------ the carrier dies: the ball drops
            mode.ServerGiveBall(me);
            yield return null;
            me.Health.TakeDamage(new DamageInfo(100000f, null, DamageType.Generic, me.transform.position, "BallTest"));
            yield return Wait(() => mode.Ball == Sportsball.BallState.Free && mode.Carrier == null, 2f, "the carrier died and dropped the ball");
            yield return Wait(() => !me.IsDead, 8f, "you respawned");

            // ------------------------------------------------------ out of bounds
            mode.ServerLaunch(new Vector3(5f, 30f, 0f), new Vector3(0f, 20f, team == TeamMember.Red ? 60f : -60f), null);
            yield return Wait(() => mode.CurrentPhase == Sportsball.Phase.Kickoff, 3f, "a ball thrown out of the arena drops again from the middle");

            // ------------------------------------------------------ the match
            mode.scoreToWin = Mathf.Max(mode.Score(TeamMember.Red), mode.Score(TeamMember.Blue)) + 1;
            Vector3 mouth = enemyLow.MouthCenter + enemyLow.transform.forward * 5f;
            mouth.y = 1f;
            mode.ServerLaunch(mouth, -enemyLow.transform.forward * 15f, me);
            yield return Wait(() => mode.CurrentPhase == Sportsball.Phase.MatchOver, 3f, "reaching the target score wins the match");
            Check("your team won", mode.Winner == team, TeamMember.NameOf(mode.Winner));
            yield return new WaitForSeconds(0.4f);
            Check("the match banner is up", Banner(), "");
            yield return Wait(() => mode.CurrentPhase == Sportsball.Phase.Kickoff, 6f, "a new match starts");
            Check("at 0 - 0", mode.Score(TeamMember.Red) == 0 && mode.Score(TeamMember.Blue) == 0, mode.Score(TeamMember.Red) + " - " + mode.Score(TeamMember.Blue));
        }
        finally
        {
            Weapon.AnyShot -= onShot;
            Sportsball.Intercepted -= onIntercept;
            mode.goalPause = oldGoal;
            mode.kickoffDelay = oldKick;
            mode.matchPause = oldMatch;
            mode.scoreToWin = oldWin;
        }

        if (withClient) yield return Wait(() => Other() == null, 60f, "the client finished and left");
        Finish();
    }

    // ================================================================== client
    IEnumerator Client()
    {
        Log("client test started");
        yield return Wait(() => Sportsball.Instance != null && NetPlayer.Local != null && Other() != null, 90f, "joined the Sportsball game");
        Sportsball mode = Sportsball.Instance;
        NetPlayer me = NetPlayer.Local;
        NetPlayer host = Other();
        if (mode == null || me == null || host == null) { Finish(); yield break; }
        CloseMenu();
        int team = me.Team, hostTeam = host.Team;
        Check("you and the host are on different teams", team != 0 && hostTeam != 0 && team != hostTeam,
            TeamMember.NameOf(team) + " / " + TeamMember.NameOf(hostTeam));
        Check("the Sportsball HUD is up", FindFirstObjectByType<SportsballHud>() != null, "");
        yield return Wait(() => mode.Ball != Sportsball.BallState.Hidden, 15f, "the ball shows on this machine");

        int shots = 0;
        System.Action<Weapon, bool> onShot = (w, alt) => { if (w != null && w.GetComponentInParent<NetPlayer>() == NetPlayer.Local) shots++; };
        Weapon.AnyShot += onShot;
        try
        {
            // The host catches the drop: the ball shows in its hands here
            yield return Wait(() => mode.Carrier == host, 40f, "the host's catch shows here");
            yield return new WaitForSeconds(0.2f);
            if (mode.Carrier == host)
                Check("the ball is drawn at the host's player", Vector3.Distance(mode.BallPosition, host.transform.position) < 2.5f,
                    Vector3.Distance(mode.BallPosition, host.transform.position).ToString("F2") + " m");

            yield return Wait(() => mode.Score(hostTeam) >= 1, 40f, "the host's goal reached this machine");
            Check("the goal pause shows here too", mode.CurrentPhase == Sportsball.Phase.Scored || mode.CurrentPhase == Sportsball.Phase.Kickoff,
                mode.CurrentPhase.ToString());
            yield return Wait(() => mode.CurrentPhase == Sportsball.Phase.Live, 15f, "the next drop");

            // Stand on the hill and catch the host's throw
            Vector3 spot = new Vector3(0f, 2.3f, team == TeamMember.Blue ? 5f : -5f);
            Teleport(me, spot, Quaternion.LookRotation(new Vector3(0f, 0f, -spot.z)));
            yield return Wait(() => mode.Carrier == me, 40f, "you intercepted the host's throw");
            yield return new WaitForSeconds(0.2f);
            Check("the interception sped you up", me.Motor.SpeedBonus >= mode.interceptBoost - 0.01f, "+" + (me.Motor.SpeedBonus * 100f).ToString("F0") + "%");
            Check("you know you have the ball", mode.LocalCarrying, "");

            // Throw it into the host's low goal from here (the host scores it)
            SportsballGoal target = Goal(hostTeam, 1);
            int mine0 = mode.Score(team);
            Stand(me, target, 6f);
            yield return new WaitForSeconds(1f);      // the host sees you there before the throw
            me.Loadout.FireCurrentWeapon();
            yield return Wait(() => mode.Score(team) == mine0 + 1, 5f, "your throw went in (decided by the host, score came back)");
            Check("your weapon never fired while you had the ball", shots == 0, shots.ToString());

            yield return Wait(() => mode.CurrentPhase == Sportsball.Phase.MatchOver, 120f, "the match ending reached this machine");
            Check("the right team won", mode.Winner == hostTeam, TeamMember.NameOf(mode.Winner));
            yield return Wait(() => mode.Score(TeamMember.Red) == 0 && mode.Score(TeamMember.Blue) == 0, 15f, "the new match starts at 0 - 0 here");
        }
        finally { Weapon.AnyShot -= onShot; }
        Finish();
    }

    // ================================================================== helpers
    static SportsballGoal Goal(int team, int points)
    {
        foreach (SportsballGoal g in SportsballGoal.All)
            if (g != null && g.team == team && g.points == points) return g;
        return null;
    }

    /// <summary>On the ground in front of a goal, this far out, facing it.</summary>
    static void Stand(NetPlayer np, SportsballGoal g, float distance)
    {
        Vector3 p = g.MouthCenter + g.transform.forward * distance;
        p.y = 1.1f;
        Teleport(np, p, Quaternion.LookRotation(Flat(-g.transform.forward)));
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    static NetPlayer Other()
    {
        foreach (NetPlayer p in NetPlayer.All)
            if (p != null && !p.IsOwner) return p;
        return null;
    }

    static void Teleport(NetPlayer np, Vector3 to, Quaternion rot)
    {
        CharacterController cc = np.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        np.transform.SetPositionAndRotation(to, rot);
        if (cc != null) cc.enabled = true;
        if (np.Motor != null) np.Motor.ResetVelocity();
    }

    static int NearestSpawnTeam(Vector3 pos)
    {
        SpawnPoint best = null;
        float bd = float.MaxValue;
        foreach (SpawnPoint s in SpawnPoint.All)
        {
            float d = Vector3.Distance(s.transform.position, pos);
            if (d < bd) { bd = d; best = s; }
        }
        return best != null && bd < 4f ? best.team : -1;
    }

    bool Banner()
    {
        SportsballHud hud = FindFirstObjectByType<SportsballHud>();
        Transform b = hud != null ? hud.transform.Find("SPORTSBALL HUD/Goal Banner") : null;
        return b != null && b.gameObject.activeSelf;
    }

    void CloseMenu()
    {
        // The pause menu hides the HUD banners
        menuWasOpen = GameUI.Instance != null && GameUI.Instance.MenuOpen;
        if (menuWasOpen) GameUI.Instance.SetMenu(false);
    }

    IEnumerator Wait(System.Func<bool> cond, float timeout, string what)
    {
        float end = Time.realtimeSinceStartup + timeout;
        while (Time.realtimeSinceStartup < end)
        {
            bool ok = false;
            try { ok = cond(); }
            catch (System.Exception e) { Log("exception while waiting for '" + what + "': " + e.Message); }
            if (ok) { Check(what, true, ""); yield break; }
            yield return null;
        }
        Check(what, false, "timed out after " + timeout + " s");
    }

    void Check(string what, bool pass, string detail)
    {
        checks++;
        if (!pass) failures++;
        Log((pass ? "PASS " : "FAIL ") + what + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
    }

    void Finish()
    {
        if (finished) return;
        finished = true;
        if (menuWasOpen && GameUI.Instance != null && !quitWhenDone) GameUI.Instance.SetMenu(true);
        Log("RESULT " + (failures == 0 ? "PASS" : "FAIL") + " - " + (checks - failures) + "/" + checks + " checks passed");
        if (quitWhenDone) StartCoroutine(Exit(failures == 0 ? 0 : 1));
        else Destroy(gameObject);
    }

    IEnumerator Exit(int code)
    {
        if (GameSession.Instance != null) GameSession.Instance.Leave();
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit(code);
    }

    IEnumerator Watchdog()
    {
        yield return new WaitForSecondsRealtime(Overall);
        if (finished) yield break;
        Check("whole test finished in time", false, Overall + " s");
        Finish();
    }

    static void Log(string s) { Debug.Log("[BallTest] " + s); }
}
#endif
