#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using UnityEngine;

/// <summary>
/// Play-mode check of King of the Hill (Raygun Rush > Test KOTH Mode, while hosting the KOTH map):
/// team assignment, team spawns, friendly fire, a full round (capture, clock, win, intermission, reset and
/// respawn), then a match win and the new match. Runs with short clocks and puts the real ones back.
/// Logs "[KothTest] PASS/FAIL ..." lines.
/// </summary>
public class KothSmokeTest : MonoBehaviour
{
    int checks, failures;

    public static void Run()
    {
        GameObject go = new GameObject("[KothSmokeTest]");
        go.AddComponent<KothSmokeTest>().StartCoroutine(go.GetComponent<KothSmokeTest>().Test());
    }

    IEnumerator Test()
    {
        KingOfTheHill mode = KingOfTheHill.Instance;
        NetPlayer me = NetPlayer.Local;
        if (mode == null || mode.point == null || me == null || !NetAuthority.IsServer)
        {
            Log("FAIL needs the KOTH map running as host with your player spawned");
            Finish();
            yield break;
        }
        ControlPoint cp = mode.point;
        Health hp = me.Health;
        // The pause menu hides the HUD banner (it is open to reach the editor's menus): closed while testing
        menuWasOpen = GameUI.Instance != null && GameUI.Instance.MenuOpen;
        if (menuWasOpen) GameUI.Instance.SetMenu(false);

        // ---------------------------------------------------------- teams and spawns
        int team = me.Team;
        TeamMember tm = me.GetComponent<TeamMember>();
        Check("you were put on a team", team == TeamMember.Red || team == TeamMember.Blue, TeamMember.NameOf(team));
        Check("your TeamMember matches (friendly fire, capturing)", tm != null && tm.teamId == team, tm != null ? tm.teamId.ToString() : "none");
        Check("you started in your team's spawn area", NearestSpawnTeam(me.transform.position) == team, "");
        int enemy = team == TeamMember.Red ? TeamMember.Blue : TeamMember.Red;
        Vector3 p; Quaternion r;
        SpawnPoint.Pick(out p, out r, enemy, null);
        Check("the other team spawns on its own side", NearestSpawnTeam(p) == enemy && Vector3.Distance(p, me.transform.position) > 60f,
            Vector3.Distance(p, me.transform.position).ToString("F0") + " m away");

        GameObject mate = Target("Teammate", team), foe = Target("Enemy", enemy);
        Check("teammates can't hurt each other", !DamageUtil.IsEnemy(me.gameObject, mate.GetComponent<Health>()), "");
        Check("enemies can", DamageUtil.IsEnemy(me.gameObject, foe.GetComponent<Health>()), "");
        Destroy(mate);
        Destroy(foe);

        // ---------------------------------------------------------- a round
        float oldStart = cp.startingTime, oldCapture = cp.captureTime, oldPause = mode.intermission;
        cp.startingTime = 3f;
        cp.captureTime = 1f;
        mode.intermission = 2f;
        cp.ResetPoint();
        int round0 = mode.Round, score0 = mode.Score(team);

        Teleport(me, cp.transform.position + Vector3.up * 1.1f);
        yield return Wait(() => cp.Owner == team, 4f, "standing on the point captures it for your team");
        yield return new WaitForSeconds(0.6f);
        ScreenCapture.CaptureScreenshot("Temp/koth_holding.png");
        yield return Wait(() => mode.CurrentPhase != KingOfTheHill.Phase.Playing, 6f, "your clock runs out and the round ends");
        Check("your team won the round", mode.RoundWinner == team && mode.Score(team) == score0 + 1,
            "winner " + TeamMember.NameOf(mode.RoundWinner) + ", score " + mode.Score(team));
        yield return new WaitForSeconds(0.5f);    // the HUD redraws after the round state changes
        Check("the round-over banner is up", Banner(), "");
        ScreenCapture.CaptureScreenshot("Temp/koth_banner.png");

        hp.currentHealth = hp.maxHealth * 0.3f;
        yield return Wait(() => mode.Round == round0 + 1 || mode.Round == 1 && round0 > 1, 5f, "the next round starts after the intermission");
        yield return new WaitForSeconds(0.3f);
        Check("the point is neutral again with full clocks", cp.Owner == 0 && Mathf.Approximately(cp.TimeLeft(team), cp.startingTime), "");
        Check("everyone is back in their spawn area", NearestSpawnTeam(me.transform.position) == team &&
            me.transform.position.y > 2.5f && Mathf.Abs(me.transform.position.z) > 40f, me.transform.position.ToString("F1"));
        Check("at full health", hp.currentHealth >= hp.maxHealth - 0.01f, hp.currentHealth.ToString("F0"));
        Check("the banner is gone", !Banner(), "");

        // ---------------------------------------------------------- the match
        if (mode.roundsToWin > 0 && mode.CurrentPhase == KingOfTheHill.Phase.Playing)
        {
            // Win rounds until the match is decided
            int guard = 0;
            while (mode.CurrentPhase != KingOfTheHill.Phase.MatchOver && guard++ < mode.roundsToWin + 1)
            {
                Teleport(me, cp.transform.position + Vector3.up * 1.1f);
                yield return Wait(() => mode.CurrentPhase != KingOfTheHill.Phase.Playing, 8f, "round " + mode.Round + " won");
                if (mode.CurrentPhase == KingOfTheHill.Phase.RoundOver)
                    yield return Wait(() => mode.CurrentPhase == KingOfTheHill.Phase.Playing, 5f, "next round");
            }
            Check("first to " + mode.roundsToWin + " wins the match", mode.CurrentPhase == KingOfTheHill.Phase.MatchOver &&
                mode.Score(team) == mode.roundsToWin, "score " + mode.Score(team));
            yield return Wait(() => mode.CurrentPhase == KingOfTheHill.Phase.Playing, 6f, "a new match starts");
            Check("the new match starts at round 1, 0 - 0", mode.Round == 1 && mode.Score(TeamMember.Red) == 0 && mode.Score(TeamMember.Blue) == 0,
                "round " + mode.Round + ", " + mode.Score(TeamMember.Red) + " - " + mode.Score(TeamMember.Blue));
        }

        cp.startingTime = oldStart;
        cp.captureTime = oldCapture;
        mode.intermission = oldPause;
        cp.ResetPoint();

        // ---------------------------------------------------------- every jump pad on the map
        foreach (JumpPad pad in FindObjectsByType<JumpPad>(FindObjectsSortMode.InstanceID))
        {
            hp.currentHealth = hp.maxHealth;
            Teleport(me, pad.transform.position + Vector3.up * 1.3f);
            float start = me.transform.position.y, peak = start, end = Time.time + 7f;
            bool left = false;
            while (Time.time < end)
            {
                peak = Mathf.Max(peak, me.transform.position.y);
                if (peak - start > 1f) left = true;
                if (left && me.Motor.IsGrounded) break;
                yield return null;
            }
            yield return new WaitForSeconds(0.2f);
            Vector3 at = me.transform.position;
            string n = pad.name.ToLowerInvariant();
            bool inside = Mathf.Abs(at.x) < 28f && Mathf.Abs(at.z) < 52f && at.y > 0f;
            bool where = n.Contains("catwalk") ? at.y > 4.5f                                   // up on the catwalk
                       : n.Contains("hill") && n.Contains("balcony") ? Mathf.Abs(at.x) < 7f && Mathf.Abs(at.z) < 7f && at.y > 1.8f   // on the hill
                       : n.Contains("spawn") ? at.y < 1.5f && Mathf.Abs(at.z) > 7f && Mathf.Abs(at.z) < 33f                          // open ground short of the hill
                       : true;
            Check("'" + pad.name + "' lands where intended, unhurt", left && inside && where && hp.currentHealth >= hp.maxHealth - 0.01f,
                "landed at " + at.ToString("F1") + ", hp " + hp.currentHealth.ToString("F0"));
        }
        Vector3 home; Quaternion homeRot;
        SpawnPoint.Pick(out home, out homeRot, team, null);
        Teleport(me, home);
        Finish();
    }

    bool Banner()
    {
        KothHud hud = FindFirstObjectByType<KothHud>();
        Transform b = hud != null ? hud.transform.Find("KOTH HUD/Round Banner") : null;
        return b != null && b.gameObject.activeSelf;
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

    static GameObject Target(string n, int team)
    {
        // Far below the map, out of everything's way (it must stay active: lookups skip inactive objects)
        GameObject go = new GameObject("[KothTest " + n + "]");
        go.transform.position = new Vector3(0f, -500f, 0f);
        go.AddComponent<Health>();
        go.AddComponent<TeamMember>().teamId = team;
        return go;
    }

    static void Teleport(NetPlayer np, Vector3 to)
    {
        CharacterController cc = np.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        np.transform.position = to;
        if (cc != null) cc.enabled = true;
        if (np.Motor != null) np.Motor.ResetVelocity();
    }

    IEnumerator Wait(System.Func<bool> cond, float timeout, string what)
    {
        float end = Time.time + timeout;
        while (Time.time < end)
        {
            if (cond()) { Check(what, true, ""); yield break; }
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

    bool menuWasOpen;

    void Finish()
    {
        if (menuWasOpen && GameUI.Instance != null) GameUI.Instance.SetMenu(true);
        Log("RESULT " + (failures == 0 ? "PASS" : "FAIL") + " - " + (checks - failures) + "/" + checks + " checks passed");
        Destroy(gameObject);
    }

    static void Log(string s) { Debug.Log("[KothTest] " + s); }
}
#endif
