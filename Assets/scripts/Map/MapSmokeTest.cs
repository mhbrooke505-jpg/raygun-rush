#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Play-mode check of the map prefabs (Raygun Rush > Test Map Prefabs, while playing as host or offline):
/// spawns a Control Point, Health Kit and Jump Pad next to the local player and walks through each one.
/// Logs "[MapTest] PASS/FAIL ..." lines and removes what it made.
/// </summary>
public class MapSmokeTest : MonoBehaviour
{
    int checks, failures;

    public static void Run(GameObject controlPoint, GameObject healthKit, GameObject jumpPad)
    {
        GameObject go = new GameObject("[MapSmokeTest]");
        MapSmokeTest t = go.AddComponent<MapSmokeTest>();
        t.StartCoroutine(t.Test(controlPoint, healthKit, jumpPad));
    }

    GameObject LocalPlayer()
    {
        if (NetPlayer.Local != null) return NetPlayer.Local.gameObject;
        InputManagement im = FindFirstObjectByType<InputManagement>();
        return im != null ? im.gameObject : null;
    }

    GameObject Place(GameObject prefab, Vector3 at)
    {
        // Placed copies in a scene need nothing; spawning one at runtime needs the prefab registered
        if (prefab.GetComponent<NetworkObject>() != null && NetAuthority.IsNetworked)
        {
            try { NetworkManager.Singleton.AddNetworkPrefab(prefab); }
            catch (System.Exception e) { Log("note: " + e.Message); }
        }
        GameObject go = Instantiate(prefab, at, Quaternion.identity);
        NetworkObject no = go.GetComponent<NetworkObject>();
        if (no != null && NetAuthority.IsNetworked) no.Spawn(true);
        return go;
    }

    void Remove(GameObject go)
    {
        if (go == null) return;
        NetworkObject no = go.GetComponent<NetworkObject>();
        if (no != null && no.IsSpawned) no.Despawn(true);
        else Destroy(go);
    }

    void Teleport(GameObject player, Vector3 to)
    {
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = to;
        if (cc != null) cc.enabled = true;
        playerMotor m = player.GetComponent<playerMotor>();
        if (m != null) m.ResetVelocity();
    }

    IEnumerator Test(GameObject cpPrefab, GameObject kitPrefab, GameObject padPrefab)
    {
        GameObject me = LocalPlayer();
        if (me == null || !NetAuthority.IsServer) { Log("FAIL needs a local player on the host or offline"); Finish(); yield break; }
        Health hp = me.GetComponent<Health>();
        playerMotor motor = me.GetComponent<playerMotor>();
        // The pause menu (open to reach the editor's menus) stops the player moving: closed while testing
        menuWasOpen = GameUI.Instance != null && GameUI.Instance.MenuOpen;
        if (menuWasOpen) GameUI.Instance.SetMenu(false);
        Vector3 home = me.transform.position;
        Vector3 floor = home;
        RaycastHit hit;
        if (Physics.Raycast(home + Vector3.up * 0.5f, Vector3.down, out hit, 10f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<playerMotor>() == null)
            floor = hit.point;
        float pivotAboveFloor = home.y - floor.y;
        Vector3 side = me.transform.right;

        // ---------------------------------------------------------- control point
        TeamMember tm = me.GetComponent<TeamMember>();
        bool addedTeam = tm == null;
        if (addedTeam) tm = me.AddComponent<TeamMember>();
        int oldTeam = tm.teamId;

        GameObject cpGo = Place(cpPrefab, floor + side * 30f);
        ControlPoint cp = cpGo.GetComponent<ControlPoint>();
        cp.captureTime = 1.5f;
        cp.startingTime = 3f;
        cp.ResetPoint();
        Check("control point starts neutral with both clocks full", cp.Owner == 0 && Mathf.Approximately(cp.TimeLeft(1), 3f) && Mathf.Approximately(cp.TimeLeft(2), 3f), "");

        tm.teamId = 0;
        Teleport(me, cpGo.transform.position + Vector3.up * pivotAboveFloor);
        yield return new WaitForSeconds(0.8f);
        Check("a player with no team can't capture", cp.Progress == 0f && cp.Owner == 0, "progress " + cp.Progress.ToString("F2"));

        tm.teamId = 1;
        yield return new WaitForSeconds(0.5f);
        Check("standing on it as team 1 starts a capture", cp.CapturingTeam == 1 && cp.Progress > 0f, "progress " + cp.Progress.ToString("F2"));
        yield return Wait(() => cp.Owner == 1, 3f, "team 1 captures the point");
        float t0 = cp.TimeLeft(1);
        yield return new WaitForSeconds(0.5f);
        Check("team 1's clock runs down while it holds the point", cp.TimeLeft(1) < t0 - 0.3f, t0.ToString("F2") + " -> " + cp.TimeLeft(1).ToString("F2"));
        Check("team 2's clock does not move", Mathf.Approximately(cp.TimeLeft(2), 3f), cp.TimeLeft(2).ToString("F2"));

        // Switch sides: team 2 retakes it, and team 1's clock stops
        tm.teamId = 2;
        yield return Wait(() => cp.Owner == 2, 3f, "team 2 retakes the point");
        float a1 = cp.TimeLeft(1);
        yield return new WaitForSeconds(0.4f);
        Check("team 1's clock stops once it loses the point", Mathf.Approximately(cp.TimeLeft(1), a1), a1.ToString("F2") + " -> " + cp.TimeLeft(1).ToString("F2"));

        int wonBy = 0;
        System.Action<ControlPoint, int> onWon = (p, team) => { if (p == cp) wonBy = team; };
        ControlPoint.TeamWon += onWon;
        yield return Wait(() => cp.Winner == 2, 5f, "team 2 wins when its clock reaches 0:00");
        yield return null;
        Check("the win is announced", wonBy == 2, wonBy.ToString());
        Check("the winner's clock reads 0:00", ControlPoint.Clock(cp.TimeLeft(2)) == "0:00", ControlPoint.Clock(cp.TimeLeft(2)));
        ControlPoint.TeamWon -= onWon;
        tm.teamId = oldTeam;
        if (addedTeam) Destroy(tm);
        Remove(cpGo);

        // ---------------------------------------------------------- health kit
        GameObject kitGo = Place(kitPrefab, floor + side * 30f + me.transform.forward * 6f);
        HealthKit kit = kitGo.GetComponent<HealthKit>();
        kit.respawnTime = 1.5f;
        Teleport(me, kitGo.transform.position + Vector3.up * pivotAboveFloor);
        yield return new WaitForSeconds(0.4f);
        Check("a player at full health leaves the kit alone", kit.Available, "");

        hp.currentHealth = hp.maxHealth * 0.4f;
        float hurt = hp.currentHealth;
        yield return Wait(() => !kit.Available, 2f, "a hurt player takes the kit");
        Check("the kit heals 50% of max health", Mathf.Abs(hp.currentHealth - (hurt + hp.maxHealth * 0.5f)) < 0.5f,
            hurt.ToString("F0") + " -> " + hp.currentHealth.ToString("F0") + " of " + hp.maxHealth.ToString("F0"));
        Check("the kit's model is hidden while it is gone", kit.model != null && !kit.model.gameObject.activeSelf, "");
        yield return Wait(() => kit.Available, 3f, "the kit comes back after its respawn time");
        Check("the kit's model shows again", kit.model != null && kit.model.gameObject.activeSelf, "");
        Remove(kitGo);

        // ---------------------------------------------------------- jump pad
        // High enough that the landing would hurt (over 15 m/s for a medium class), with a push so you land off the pad
        GameObject padGo = Place(padPrefab, floor + side * 30f - me.transform.forward * 6f);
        padGo.transform.rotation = Quaternion.LookRotation(side);
        JumpPad pad = padGo.GetComponent<JumpPad>();
        float defV = pad.verticalVelocity, defH = pad.horizontalVelocity;
        for (int run = 0; run < 3; run++)
        {
            // Run 0: the prefab's own velocities. Runs 1-2: a high pad (~18 m), with and without Safe Landing.
            bool safe = run != 2;
            pad.safeLanding = safe;
            // High pad: 85% of this class's fatal speed, so the landing hurts whatever the class
            pad.verticalVelocity = run == 0 ? defV : motor.FatalSpeed * 0.85f;
            pad.horizontalVelocity = run == 0 ? defH : 6f;
            pad.keepMomentum = run == 0;
            hp.currentHealth = hp.maxHealth;
            yield return null;
            float hpBefore = hp.currentHealth;
            float peak = float.MinValue;
            Teleport(me, padGo.transform.position + Vector3.up * (pivotAboveFloor + 0.2f));
            float start = me.transform.position.y;
            float endAt = Time.time + 4f + 2.5f * pad.verticalVelocity / Mathf.Abs(motor.gravity);
            bool left = false;
            float launchH = -1f;
            while (Time.time < endAt)
            {
                peak = Mathf.Max(peak, me.transform.position.y);
                if (launchH < 0f && motor.playerVelocity.y > 1f)
                    launchH = new Vector3(motor.playerVelocity.x, 0f, motor.playerVelocity.z).magnitude;
                if (peak - start > 1f) left = true;
                if (left && motor.IsGrounded) break;
                yield return null;
            }
            yield return new WaitForSeconds(0.3f);
            float rise = peak - start;
            float flew = Vector3.Distance(Flat(me.transform.position), Flat(padGo.transform.position));
            float expectRise = JumpPad.HeightForSpeed(pad.verticalVelocity, motor.gravity);
            if (run == 0)
            {
                Check("default pad: Vertical Velocity " + defV + " m/s gives its height", rise > expectRise * 0.85f && rise < expectRise * 1.15f,
                    rise.ToString("F2") + " m vs " + expectRise.ToString("F2") + " m");
                Check("default pad: Horizontal Velocity " + defH + " m/s is added forward", launchH > defH * 0.9f && launchH < defH * 1.1f,
                    launchH.ToString("F2") + " m/s");
                Check("default pad: carries the player well forward", flew > 15f, flew.ToString("F1") + " m");
            }
            else if (safe)
            {
                Check("high pad launches the player about its height", rise > expectRise * 0.85f && rise < expectRise * 1.15f,
                    rise.ToString("F2") + " m vs " + expectRise.ToString("F2") + " m");
                Check("landing after a launch deals no fall damage", hp.currentHealth >= hpBefore - 0.01f,
                    hpBefore.ToString("F0") + " -> " + hp.currentHealth.ToString("F0"));
            }
            else
            {
                Check("(control) the same landing hurts with Safe Landing off", hp.currentHealth < hpBefore - 1f,
                    hpBefore.ToString("F0") + " -> " + hp.currentHealth.ToString("F0"));
            }
        }
        hp.currentHealth = hp.maxHealth;
        Remove(padGo);

        Teleport(me, home);
        Finish();
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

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

    static void Log(string s) { Debug.Log("[MapTest] " + s); }
}
#endif
